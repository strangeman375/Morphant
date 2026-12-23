// Compiled integration scenario: MemberDiagnosticsTests::Preserves_ordered_paths_after_suppressing_a_constructor_out_conflict
#nullable enable
#pragma warning disable CS1591
#pragma warning disable MORPH0042

using System;
using Morphant;
using Morphant.Context;
using Morphant.Exceptions;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.MemberOutDependencies
{
    public sealed class Source
    {
        public bool Replace { get; set; }
        public bool ParseFirst { get; set; }
        public int Reads { get; private set; }

        public string Text
        {
            get
            {
                Reads++;
                return "17";
            }
        }
    }

    public sealed class Destination
    {
        public Destination(int value) => Value = value;

        public int Value { get; set; }
        public bool Ok { get; set; }
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .Resolve((s, p) =>
                {
                    if (!s.Replace && p.HasValue) return p.Value;
                    return new(Auto());
                })
                .Members(s =>
                {
                    if (s.ParseFirst)
                    {
                        var ok = int.TryParse(s.Text, out var parsed);
                        return new() { Ok = ok, Value = parsed };
                    }

                    int n = 0;
                    return new() { Ok = int.TryParse(s.Text, out n), Value = n };
                });
    }

    public static class Scenario
    {
        public static void Verify()
        {
            ITypeMapper<Source, Destination> mapper = new TestMapper();
            var previous = new Destination(9);
            var invalid = new Source { Replace = true };
            ExpectConflict(() => mapper.Create(invalid), MappingOperation.Create);
            ExpectConflict(() => _ = mapper.Update(invalid, null), MappingOperation.Update);
            ExpectConflict(() => mapper.Update(invalid, previous), MappingOperation.Update);
            if (invalid.Reads != 0 || previous.Ok || previous.Value != 9)
                throw new InvalidOperationException("A rejected rule ran before the mapping failed.");

            var reuse = new Source();
            var result = mapper.Update(reuse, previous);
            if (!ReferenceEquals(previous, result) || !result.Ok || result.Value != 17 || reuse.Reads != 1)
                throw new InvalidOperationException("Reuse must parse once before assigning Value.");

            var safe = new Source { Replace = true, ParseFirst = true };
            var created = mapper.Create(safe);
            var replaced = mapper.Update(safe, previous);
            if (!created.Ok || created.Value != 17 || !replaced.Ok || replaced.Value != 17 ||
                ReferenceEquals(replaced, previous) || safe.Reads != 2)
                throw new InvalidOperationException("Parsing before the initializer must allow construction.");
        }

        private static void ExpectConflict(Action action, MappingOperation operation)
        {
            try
            {
                action();
            }
            catch (MappingConfigurationException error) when (
                error.Operation == operation &&
                error.SourceType == typeof(Source) &&
                error.DestinationType == typeof(Destination))
            {
                return;
            }

            throw new InvalidOperationException("Expected a mapping configuration error.");
        }
    }
}
