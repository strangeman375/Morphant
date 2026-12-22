#nullable enable
using Morphant;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.FactoryMemberOperations
{
    public sealed class Input { public int Value { get; set; } }
    public sealed class Child { public int Value { get; set; } }
    public sealed class Immutable { public int Value { get; init; } }

    public sealed class Source
    {
        public long Number { get; set; }
        public Input Child { get; set; } = new();
        public Input Preserved { get; set; } = new();
        public Input Replaced { get; set; } = new();
    }

    public sealed class Destination
    {
        public int Number { get; init; }
        public Child Child { private get; set; } = new();
        public Immutable Preserved { get; set; } = new() { Value = 17 };
        public Immutable Replaced { get; set; } = new() { Value = 23 };
        public int ReadChild() => Child.Value;
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<Input, Child>(MappingMode.Create);
            builder.Map<Input, Immutable>().Resolve((source, previous) =>
            {
                if (previous.HasValue) return previous.Value;
                return new();
            });
            builder.Map<Source, Destination>(MappingMode.Create)
                .ConstructUsing(source => new Destination { Number = checked((int)source.Number) })
                .Members(source => new()
                {
                    Child = Map(),
#pragma warning disable MORPH0072 // Exercise intentional reuse alongside explicit replacement.
                    Preserved = Map(),
#pragma warning restore MORPH0072
                    Replaced = Create(source.Replaced)
                });
        }
    }

    public static class Scenario
    {
        public static Destination Create()
        {
            ITypeMapper<Source, Destination> mapper = new TestMapper();
            return mapper.Create(new Source
            {
                Number = 31,
                Child = new Input { Value = 37 },
                Preserved = new Input { Value = 41 },
                Replaced = new Input { Value = 43 }
            });
        }
    }
}
