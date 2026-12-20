// Compiled integration scenario: CallbackDiagnosticsTests::Executes_terminal_branches_and_local_out_arguments
#nullable enable
#pragma warning disable CS1591, CS0162

using System;
using Morphant;
using Morphant.Context;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.DeclarativeBranches
{
    public sealed class Source
    {
        private readonly bool _flag;

        public Source(bool flag, string text)
        {
            _flag = flag;
            Text = text;
        }

        public string Text { get; }
        public int Reads { get; private set; }
        public bool Flag => ++Reads == 1 ? _flag : throw new InvalidOperationException();
    }

    public sealed class Destination
    {
        public Destination(int seed) => Seed = seed;
        public int Seed { get; }
        public int Value { get; set; }
    }

    public sealed record Other(int Value);

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            var unavailable = Environment.TickCount;

            builder.Map<Source, Destination>()
                .Construct(source =>
                {
                    if (true)
                        return new(7);
                })
                .Members((source, previous, result) =>
                {
                    if (false)
                    {
                        result.Value++;
                        Console.WriteLine(unavailable);
                    }

                    var value = -1;
                    switch (source.Flag)
                    {
                        case true:
                            if (int.TryParse(source.Text, out value))
                                return new() { Value = value };
                            return new() { Value = -2 };
                        case false:
                            return new() { Value = int.TryParse(source.Text, out _) ? 1 : 0 };
                    }
                });

            builder.Map<Source, Other>()
                .Resolve((source, previous) =>
                {
                    switch (source.Flag)
                    {
                        case false:
                            return new(3);
                        case true:
                            if (previous.TryGetValue(out _))
                                return previous.Value;
                            return new(4);
                    }
                });
        }
    }

    public static class Scenario
    {
        public static void Verify()
        {
            var mapper = new TestMapper();
            ITypeMapper<Source, Destination> members = mapper;
            ITypeMapper<Source, Other> resolve = mapper;
            var context = default(MappingContext);

            foreach (var (flag, text, expected) in new[]
                     {
                         (true, "23", 23), (true, "abc", -2),
                         (false, "23", 1), (false, "abc", 0)
                     })
            {
                var source = new Source(flag, text);
                var created = members.Create(source, context);
                if (created.Seed != 7 || created.Value != expected || source.Reads != 1)
                    throw new InvalidOperationException("Unexpected Create branch or value.");

                var update = new Source(flag, text);
                var destination = new Destination(9);
                var updated = members.Update(update, destination, context);
                if (!ReferenceEquals(destination, updated) ||
                    updated.Seed != 9 || updated.Value != expected || update.Reads != 1)
                    throw new InvalidOperationException("Unexpected Update branch or value.");
            }

            var previous = new Other(20);
            if (resolve.Create(new Source(true, ""), context).Value != 4 ||
                resolve.Create(new Source(false, ""), context).Value != 3 ||
                !ReferenceEquals(previous, resolve.Update(new Source(true, ""), previous, context)) ||
                resolve.Update(new Source(false, ""), previous, context).Value != 3)
                throw new InvalidOperationException("Resolve chose the wrong destination.");
        }
    }
}
