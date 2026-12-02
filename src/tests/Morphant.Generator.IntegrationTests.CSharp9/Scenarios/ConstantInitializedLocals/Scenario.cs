#nullable enable
#pragma warning disable CS1591
using System;
using Morphant;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.ConstantInitializedLocals
{
    public sealed class Source
    {
        public string Calls { get; private set; } = "";
        public string First() { Calls += "1"; return "first"; }
        public string Second() { Calls += "2"; return "second"; }
    }

    public sealed class Destination
    {
        public Destination(string name) => Name = name;
        public string Name { get; set; }
    }

    public readonly struct Choice
    {
        [ThreadStatic] private static int conversions;
        public static int Conversions => conversions;
        public bool Value { get; }
        private Choice(bool value) => Value = value;
        public static implicit operator Choice(bool value)
        {
            conversions++;
            return new Choice(value);
        }
    }

    [MorphantMapper]
    public partial class ConstructMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .Construct(source =>
                {
                    bool flag = true;
                    return new(flag ? source.First() : source.Second());
                })
                .Members(source =>
                {
                    bool useFirst = false;
                    if (useFirst) return new() { Name = source.First() };
                    return new() { Name = source.Second() };
                });
    }

    [MorphantMapper]
    public partial class ResolveMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>().Resolve((source, previous) =>
            {
                bool flag = true;
                Choice choice = true;
                if (previous.HasValue) return previous.Value;
                return new(flag && choice.Value ? source.First() : source.Second());
            });
    }

    public static class Scenario
    {
        public static void VerifyMembers(bool update)
        {
            ITypeMapper<Source, Destination> mapper = new ConstructMapper();
            var source = new Source();
            var existing = new Destination("existing");
            var result = update ? mapper.Update(source, existing) : mapper.Create(source);
            if (source.Calls != (update ? "2" : "12") || result.Name != "second" ||
                update && !ReferenceEquals(result, existing))
                throw new InvalidOperationException($"Unexpected member result {result.Name}, calls {source.Calls}.");
        }

        public static void VerifyResolve(bool update)
        {
            ITypeMapper<Source, Destination> mapper = new ResolveMapper();
            var source = new Source();
            var existing = new Destination("existing");
            var before = Choice.Conversions;
            var result = update ? mapper.Update(source, existing) : mapper.Create(source);
            if (Choice.Conversions != before + 1 || source.Calls != (update ? "" : "1") ||
                result.Name != (update ? "existing" : "first") || update && !ReferenceEquals(result, existing))
                throw new InvalidOperationException($"Unexpected resolved result {result.Name}, calls {source.Calls}.");
        }
    }
}
