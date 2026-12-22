#nullable enable
using System;
using Microsoft.Extensions.DependencyInjection;
using Morphant;
using Morphant.Context;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.LocalNestedDispatch
{
    public record ItemDto(int Value);
    public sealed record LineDto(int Value) : ItemDto(Value);
    public sealed record Line(int Value);
    public sealed record OrderDto(LineDto Line);
    public sealed record Order(Line Line);
    public sealed record ReceiptDto(LineDto Line);

    [MorphantMapper]
    public partial class BaseMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<LineDto, Line>().Convert((_, __, context) =>
                new Line(context.Operation == MappingOperation.Create ? -1 : -2));
            builder.Map<OrderDto, Order>().Construct(source => new(Create<Line>(source.Line)));
            builder.Map<ReceiptDto, Line>().Convert((source, previous, context) =>
                previous.TryGetValue(out var line)
                    ? context.Mapper.Map(source!.Line, line)
                    : context.Mapper.Map<LineDto, Line>(source!.Line));
        }
    }

    [MorphantMapper]
    public sealed partial class OrderMapper : BaseMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            base.Configure(builder);
#pragma warning disable MORPH0068
            builder.Map<LineDto, Line>().Convert((source, _, context) =>
#pragma warning restore MORPH0068
                new Line(source!.Value + (context.Operation == MappingOperation.Update ? 10 : 0)));
        }
    }

    [MorphantMapper]
    public sealed partial class ItemMapper : BaseMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            base.Configure(builder);
            builder.Map<ItemDto, Line>().Convert(_ => new Line(100));
        }
    }

    public static class Scenario
    {
        public static void VerifyOverlappingSources(bool useDi)
        {
            var current = new ItemMapper();
            var dto = new LineDto(7);
            var order = new OrderDto(dto);
            var receipt = new ReceiptDto(dto);
            var previous = new Line(0);
            if (useDi)
            {
                using var provider = new ServiceCollection()
                    .AddSingleton<ITypeMapper<OrderDto, Order>>(current)
                    .AddSingleton<ITypeMapper<ReceiptDto, Line>>(current)
                    .AddSingleton<ITypeMapper<LineDto, Line>>(current)
                    .AddSingleton<ITypeMapper<ItemDto, Line>>(current)
                    .BuildServiceProvider();
                var mapper = new Mapper(provider);
                VerifyResults(mapper.Map<OrderDto, Order>(order), mapper.Map(receipt, previous),
                    mapper.Map<LineDto, Line>(dto), mapper.Map<ItemDto, Line>(dto));
            }
            else
            {
                VerifyResults(current.Create<OrderDto, Order>(order), current.Update(receipt, previous),
                    current.Create<LineDto, Line>(dto), current.Create<ItemDto, Line>(dto));
            }
        }

        private static void VerifyResults(Order order, Line updated, Line exact, Line broad)
        {
            if (order.Line.Value != -1 || updated.Value != -2 || exact.Value != -1 || broad.Value != 100)
                throw new InvalidOperationException(
                    $"Expected (-1, -2, -1, 100), got ({order.Line.Value}, {updated.Value}, {exact.Value}, {broad.Value}).");
        }

        public static void Verify(int childRegistrations)
        {
            var current = new OrderMapper();
            var services = new ServiceCollection()
                .AddSingleton<ITypeMapper<OrderDto, Order>>(current)
                .AddSingleton<ITypeMapper<ReceiptDto, Line>>(current);
            if (childRegistrations >= 1)
                services.AddSingleton<ITypeMapper<LineDto, Line>>(new BaseMapper());
            if (childRegistrations == 2)
                services.AddSingleton<ITypeMapper<LineDto, Line>>(current);

            using var provider = services.BuildServiceProvider();
            var mapper = new Mapper(provider);
            var line = new LineDto(7);
            var order = new OrderDto(line);
            var receipt = new ReceiptDto(line);
            if (mapper.Map<OrderDto, Order>(order).Line.Value != 7 ||
                mapper.Map(receipt, new Line(0)).Value != 17 ||
                current.Create<OrderDto, Order>(order).Line.Value != 7 ||
                current.Update(receipt, new Line(0)).Value != 17)
                throw new InvalidOperationException("The inherited mapping lost the derived pair or its operation.");
        }
    }
}
