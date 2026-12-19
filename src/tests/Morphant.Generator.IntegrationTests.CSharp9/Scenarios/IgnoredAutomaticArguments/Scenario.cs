#nullable enable
#pragma warning disable CS1591

using System;
using Morphant;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.IgnoredAutomaticArguments
{
    public sealed class Source
    {
        public int Id => 42;
        public string Name => throw new InvalidOperationException("Read ignored Name.");
        public int[] Tags => throw new InvalidOperationException("Read ignored Tags.");
        public bool Reuse { get; set; }
    }

    public sealed class Options
    {
        public Options(int id, string name = "initial", params int[] tags)
        {
            Id = id;
            Name = name;
            Tags = tags;
        }

        public int Id { get; }
        public string Name { get; set; }
        public int[] Tags { get; set; }
    }

    public sealed class Overloads
    {
        public Overloads(int id) => Id = id;
        public Overloads(int id, string name) => throw new InvalidOperationException("Selected ignored overload.");
        public int Id { get; }
        public string Name { get; set; } = "short";
    }

    public sealed class TrackedSource
    {
        public string Reads { get; private set; } = "";
        public bool Skip { get; set; }
        public bool Reuse { get; set; }
        public bool SkipName { get { Reads += "guard "; return Skip; } }
        public string Name { get { Reads += "name "; return " supplied "; } }
    }

    public class TrackedDestination
    {
        private string _name;
        public TrackedDestination(string name = "initial") => _name = name.Trim();
        public int Writes { get; private set; }
        public string Name { get => _name; set { Writes++; _name = value; } }
    }

    public sealed class DefaultDestination : TrackedDestination { }

    public sealed class OverloadedDestination : TrackedDestination
    {
        public OverloadedDestination() => throw new InvalidOperationException("Lost the explicit Auto argument.");
        public OverloadedDestination(string name = "initial") : base(name) { }
    }

    [MorphantMapper]
    public partial class Mapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<TrackedSource, TrackedDestination>()
                .Members(source =>
                {
                    if (source.SkipName) return new() { Name = Ignore() };
                    return new();
                });
            builder.Map<TrackedSource, OverloadedDestination>()
                .Resolve((source, previous) =>
                {
                    if (source.Reuse && previous.HasValue) return previous.Value;
                    return new(Auto());
                })
                .Members(_ => new() { Name = Ignore() });
            builder.Map<TrackedSource, (int Id, string? Name)>()
                .Construct(_ => new(42, Auto()))
                .Members(_ => new() { Name = Ignore() });
            builder.Map<Source, Options>()
                .Resolve((source, previous) =>
                {
                    if (source.Reuse && previous.HasValue) return previous.Value;
                    return new(ByConvention());
                })
                .Members(_ => new() { Name = Ignore(), Tags = Ignore() });
            builder.Map<Source, Overloads>()
                .ConstructorSelection(ConstructorSelection.Greediest)
                .Members(_ => new() { Name = Ignore() });
            builder.Map<Source, (int Id, string? Name)>()
                .Construct(_ => new(ByConvention()))
                .Members(_ => new() { Name = Ignore() });
            builder.Map<Source, Tuple<int, string?>>()
                .Resolve((source, previous) =>
                {
                    if (source.Reuse && previous.HasValue) return previous.Value;
                    return new(source.Id, Ignore());
                })
                .Members(_ => new() { Item2 = Ignore() });
        }
    }

    [MorphantMapper]
    public partial class ConditionalSetterMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<TrackedSource, DefaultDestination>()
                .Members(source =>
                {
                    if (source.SkipName) return new() { Name = Ignore() };
                    return new();
                });
            builder.Map<TrackedSource, TrackedDestination>()
                .Resolve((source, previous) =>
                {
                    if (source.Reuse && previous.HasValue) return previous.Value;
                    return new(Ignore());
                })
                .Members(source =>
                {
                    switch (source.SkipName)
                    {
                        case true: return new() { Name = Ignore() };
                        default: return new();
                    }
                });
        }
    }

    public static class Scenario
    {
        public static void VerifyConditionalSetter(bool skip)
        {
            var mapper = new ConditionalSetterMapper();
            ITypeMapper<TrackedSource, DefaultDestination> defaults = mapper;
            ITypeMapper<TrackedSource, TrackedDestination> resolved = mapper;
            var source = new TrackedSource { Skip = skip };
            var existing = new TrackedDestination("kept");
            var expectedReads = "";
            Verify(defaults.Create(source), "initial");
            Verify(resolved.Create(source), "initial");
            Verify(resolved.Update(source, null), "initial");
            var replacement = resolved.Update(source, existing);
            if (ReferenceEquals(replacement, existing) || existing.Writes != 0)
                throw new InvalidOperationException("Expected a fresh destination.");
            Verify(replacement, "initial");

            source.Reuse = true;
            var reused = resolved.Update(source, existing);
            if (!ReferenceEquals(reused, existing))
                throw new InvalidOperationException("Expected the existing destination.");
            Verify(reused, "kept");

            void Verify(TrackedDestination destination, string initial)
            {
                expectedReads += skip ? "guard " : "guard name ";
                if (source.Reads != expectedReads ||
                    destination.Name != (skip ? initial : " supplied ") || destination.Writes != (skip ? 0 : 1))
                    throw new InvalidOperationException("Unexpected reads or setter calls after conditional Ignore.");
            }
        }

        public static void VerifyConditionalIgnore(bool skip)
        {
            ITypeMapper<TrackedSource, TrackedDestination> mapper = new Mapper();
            var source = new TrackedSource { Skip = skip };
            var created = mapper.Create(source);
            var expectedReads = skip ? "guard " : "guard name ";
            if (source.Reads != expectedReads || created.Name != (skip ? "initial" : "supplied") || created.Writes != 0)
                throw new InvalidOperationException("Unexpected reads or setter call during conditional construction.");

            var existing = new TrackedDestination("kept");
            var updated = mapper.Update(source, existing);
            if (!ReferenceEquals(updated, existing) || source.Reads != expectedReads + expectedReads ||
                updated.Name != (skip ? "kept" : " supplied ") || updated.Writes != (skip ? 0 : 1))
                throw new InvalidOperationException("Unexpected conditional update.");
        }

        public static void VerifyExplicitAuto()
        {
            var mapper = new Mapper();
            ITypeMapper<TrackedSource, OverloadedDestination> objects = mapper;
            var source = new TrackedSource();
            var created = objects.Create(source);
            var replacement = objects.Update(source, created);
            if (ReferenceEquals(created, replacement) || created.Name != "supplied" || replacement.Name != "supplied" ||
                source.Reads != "name name " || created.Writes != 0 || replacement.Writes != 0)
                throw new InvalidOperationException("Explicit Auto must read Name once per construction.");

            source.Reuse = true;
            if (!ReferenceEquals(objects.Update(source, created), created) || created.Writes != 0 ||
                source.Reads != "name name ")
                throw new InvalidOperationException("Reuse must skip the constructor and the ignored setter.");

            ITypeMapper<TrackedSource, (int Id, string? Name)> tuples = mapper;
            if (tuples.Create(source) != (42, " supplied ") || tuples.Update(source, (42, "kept")) != (42, "kept") ||
                source.Reads != "name name name ")
                throw new InvalidOperationException("A named tuple must request Name only on creation.");
        }

        public static void VerifyObjects()
        {
            var mapper = new Mapper();
            ITypeMapper<Source, Options> options = mapper;
            var source = new Source();
            var created = options.Create(source);
            if (created.Id != 42 || created.Name != "initial" || created.Tags.Length != 0)
                throw new InvalidOperationException("Optional or params argument was supplied.");

            var existing = new Options(3, "kept", 1);
            var replacement = options.Update(source, existing);
            if (ReferenceEquals(existing, replacement) || replacement.Name != "initial" || replacement.Tags.Length != 0)
                throw new InvalidOperationException("Replacement lost the constructor defaults.");

            source.Reuse = true;
            if (!ReferenceEquals(existing, options.Update(source, existing)) || existing.Name != "kept" || existing.Tags[0] != 1)
                throw new InvalidOperationException("An ignored member was written on reuse.");

            ITypeMapper<Source, Overloads> overloads = mapper;
            var selected = overloads.Create(source);
            if (selected.Id != 42 || selected.Name != "short")
                throw new InvalidOperationException("Greediest did not pick the applicable constructor.");
        }

        public static void VerifyTuples()
        {
            var mapper = new Mapper();
            var source = new Source();
            ITypeMapper<Source, (int Id, string? Name)> values = mapper;
            if (values.Create(source) != (42, (string?)null) || values.Update(source, (3, "kept")) != (42, "kept"))
                throw new InvalidOperationException("Ignored named element was read or overwritten.");

            ITypeMapper<Source, Tuple<int, string?>> tuples = mapper;
            var existing = new Tuple<int, string?>(3, "kept");
            var replacement = tuples.Update(source, existing);
            if (tuples.Create(source).Item2 != null || replacement.Item1 != 42 || replacement.Item2 != null)
                throw new InvalidOperationException("Ignored tuple element was not defaulted.");
            source.Reuse = true;
            if (!ReferenceEquals(existing, tuples.Update(source, existing)) || existing.Item2 != "kept")
                throw new InvalidOperationException("Ignored tuple element changed on reuse.");
        }
    }
}
