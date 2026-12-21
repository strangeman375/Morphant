// Compiled integration scenario: CallbackDiagnosticsTests::Executes_terminal_branches_and_local_out_arguments
#nullable enable
#pragma warning disable CS1591, CS0162, CS0429

using System;
using Morphant;
using Morphant.Context;
using Morphant.Markers;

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
    public sealed record Existing(int Value);
    public sealed record ChildSource(int Value);
    public sealed record ChildDestination(int Value);

    public sealed class Parsed
    {
        public int Flag { get; set; }
        public int Operation { get; set; }
    }

    public sealed class WithRules
    {
        public ChildDestination? Child { get; set; }
        public ChildDestination? Other { get; set; }
        public int Value { get; set; }
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        private static int Consume(ValueMarker<int> marker) =>
            throw new InvalidOperationException("The unreachable branch ran.");

        protected override void Configure(MapperBuilder builder)
        {
            var unavailable = Environment.TickCount;

            builder.Map<ChildSource, ChildDestination>();
            builder.Map<Source, Parsed>()
                .Resolve((source, previous) =>
                {
                    var current = (Parsed?)null;
                    if (source.Flag && previous.TryGetValue(out current))
                        return current;
                    return new();
                })
                .Members((source, previous, result, context) =>
                {
                    var enabled = previous.HasValue;
                    var parsed = bool.TryParse(source.Text, out enabled);
                    var selected = enabled;
                    var operation = context.Operation;
                    var recognized = Enum.TryParse(source.Text, out operation);
                    return new()
                    {
                        Flag = parsed ? (selected ? 10 : 22) : -1,
                        Operation = recognized ? (operation == MappingOperation.Create ? 1 : 2) : -1
                    };
                });

            builder.Map<Source, WithRules>()
                .Members((source, previous, result) =>
                {
                    var child = Create<ChildDestination>(new ChildSource(23));
                    var selected = true ? child : Create<ChildDestination>(new ChildSource(0));
                    var other = source.Flag ? child : Create<ChildDestination>(new ChildSource(42));
                    return new()
                    {
                        Child = selected,
                        Other = other,
                        Value = false ? Consume(Value<int>(0)) : 7
                    };
                });

            builder.Map<Source, Destination>()
                .Construct(source =>
                {
                    if (true)
                        return new((System.Int32)7);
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
                            return new() { Value = int.TryParse(source.Text, out _) ? 1 : default(global::System.Int32) };
                    }
                });

            builder.Map<Source, Existing>()
                .Resolve((source, previous) =>
                {
                    var current = (Existing?)null;
                    if (previous.TryGetValue(out current) && current.Value > 0)
                        return current;
                    return new(5);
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
        public static void VerifyReassignedLocals()
        {
            ITypeMapper<Source, Parsed> mapper = new TestMapper();
            foreach (var (text, flag, operation) in new[]
                     {
                         ("true", 10, -1), ("false", 22, -1),
                         ("Create", -1, 1), ("Update", -1, 2)
                     })
            {
                var input = new Source(true, text);
                var created = mapper.Create(input);
                var reuse = new Source(true, text);
                var replace = new Source(false, text);
                var destination = new Parsed();
                var updated = mapper.Update(reuse, destination);
                var replacement = mapper.Update(replace, destination);
                if (!ReferenceEquals(destination, updated) || ReferenceEquals(destination, replacement) ||
                    input.Reads != 1 || reuse.Reads != 1 || replace.Reads != 1)
                    throw new InvalidOperationException("Resolve lost the guard or selected the wrong destination.");

                foreach (var result in new[] { created, updated, replacement })
                    if (result.Flag != flag || result.Operation != operation)
                        throw new InvalidOperationException($"Mapping ignored the out value for '{text}'.");
            }
        }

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

            ITypeMapper<Source, WithRules> rules = mapper;
            var first = rules.Create(new Source(true, ""));
            var second = rules.Update(new Source(false, ""), new WithRules());
            if (first.Child?.Value != 23 || first.Other?.Value != 23 || first.Value != 7 ||
                second.Child?.Value != 23 || second.Other?.Value != 42 || second.Value != 7)
                throw new InvalidOperationException("A local rule selected the wrong value.");

            ITypeMapper<Source, Existing> existing = mapper;
            var saved = new Existing(21);
            var input = new Source(false, "");
            if (existing.Create(input, context).Value != 5 ||
                !ReferenceEquals(saved, existing.Update(input, saved, context)) ||
                existing.Update(input, new Existing(-1), context).Value != 5)
                throw new InvalidOperationException("Resolve lost the existing out binding.");

            var previous = new Other(20);
            if (resolve.Create(new Source(true, ""), context).Value != 4 ||
                resolve.Create(new Source(false, ""), context).Value != 3 ||
                !ReferenceEquals(previous, resolve.Update(new Source(true, ""), previous, context)) ||
                resolve.Update(new Source(false, ""), previous, context).Value != 3)
                throw new InvalidOperationException("Resolve chose the wrong destination.");
        }
    }
}
