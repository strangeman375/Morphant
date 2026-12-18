#nullable enable
#pragma warning disable CS1591
using System;
using Morphant;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.PreviousAvailability
{
    public sealed class Source
    {
        public bool Enabled { get; set; }
        public string Calls { get; private set; } = "";

        public bool Probe(string name)
        {
            Calls += name;
            return Enabled;
        }
    }

    public sealed class Destination
    {
        public string Name { get; set; } = "initial";
    }

    [MorphantMapper]
    public partial class ConditionalMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .Members((source, previous) =>
                {
                    if (source.Probe("L") && previous.HasValue)
                        return new() { Name = "left" };
                    if (previous.HasValue && !source.Probe("R"))
                        return new() { Name = "right" };
                    return new() { Name = "new" };
                });
    }

    [MorphantMapper]
    public partial class SwitchMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .Resolve((source, previous) =>
                {
                    switch (previous.HasValue)
                    {
                        case true when source.Probe("R"): return previous.Value;
                        case false: return new();
                    }
                    return new();
                })
                .Members((source, previous, result, context) =>
                {
                    switch (previous.HasValue)
                    {
                        case true when source.Probe("M"): return new() { Name = "reuse" };
                        case false: return new() { Name = context.Operation.ToString() };
                    }
                    return new() { Name = "replacement" };
                });
    }

    public static class Scenario
    {
        public static void Verify(bool useSwitch, string operation, bool enabled,
            string expectedCalls, string expectedName, bool reuse)
        {
            ITypeMapper<Source, Destination> mapper = useSwitch
                ? new SwitchMapper() : new ConditionalMapper();
            var source = new Source { Enabled = enabled };
            var existing = new Destination();
            var result = operation switch
            {
                "Create" => mapper.Create(source),
                "UpdateNull" => mapper.Update(source, null),
                "UpdateExisting" => mapper.Update(source, existing),
                _ => throw new ArgumentOutOfRangeException(nameof(operation))
            };

            if (source.Calls != expectedCalls || result.Name != expectedName ||
                ReferenceEquals(existing, result) != reuse || !reuse && existing.Name != "initial")
                throw new InvalidOperationException(
                    $"Calls '{source.Calls}', name '{result.Name}', existing '{existing.Name}', reused {ReferenceEquals(result, existing)}.");
        }
    }
}
