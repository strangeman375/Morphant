#nullable enable
using System;
using Microsoft.Extensions.DependencyInjection;
using Morphant;
using Morphant.Context;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.LocalNestedDispatch
{
    public sealed record LineDto(int Value);
    public sealed record Line(int Value);
    public sealed record OrderDto(LineDto Line);
    public sealed record Order(Line Line);
    public sealed record ReceiptDto(LineDto Line);

    [MorphantMapper]
    public partial class BaseMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<LineDto, Line>().Convert(_ => new Line(-1));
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
            builder.Map<LineDto, Line>().Convert((source, _, context) =>
                new Line(source!.Value + (context.Operation == MappingOperation.Update ? 10 : 0)));
        }
    }

    public static class Scenario
    {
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
