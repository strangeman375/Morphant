#nullable enable
#pragma warning disable CS1591
using Morphant;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.DiscardedConditions
{
    public sealed class Source
    {
        public bool Local { get; set; }
        public string Effects { get; set; } = "";
        public bool Reuse { get { Effects += "b"; return false; } }
        public Truth Test() => new Truth(this);
        public Converted Convert() => new Converted(this);
    }

    public readonly struct Truth
    {
        private readonly Source owner;
        public Truth(Source owner) => this.owner = owner;
        public static bool operator true(Truth value) { value.owner.Effects += "t"; return false; }
        public static bool operator false(Truth value) => true;
    }

    public readonly struct Converted
    {
        private readonly Source owner;
        public Converted(Source owner) => this.owner = owner;
        public static implicit operator bool(Converted value) { value.owner.Effects += "c"; return false; }
    }

    public sealed class Destination
    {
        public Destination(int value) => Value = value;
        public int Value { get; }
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>().Resolve((source, previous) =>
            {
                if (source.Local)
                {
                    bool _ = source.Local;
                    if (source.Reuse && previous.HasValue) return previous.Value;
                    return new(_ ? 1 : 0);
                }

                if (source.Test())
                {
                    if (previous.HasValue) return previous.Value;
                }
                if (source.Convert())
                {
                    if (previous.HasValue) return previous.Value;
                }
                if (source.Reuse && previous.HasValue) return previous.Value;
                return new(2);
            });
    }
    public static class Scenario
    {
        public static void Verify(bool local, bool update)
        {
            ITypeMapper<Source, Destination> mapper = new TestMapper();
            var source = new Source { Local = local };
            var result = update ? mapper.Update(source, new Destination(9)) : mapper.Create(source);
            if (result.Value != (local ? 1 : 2) || source.Effects != (local ? "b" : "tcb"))
                throw new System.InvalidOperationException($"Unexpected result {result.Value} and effects '{source.Effects}'.");
        }
    }
}
