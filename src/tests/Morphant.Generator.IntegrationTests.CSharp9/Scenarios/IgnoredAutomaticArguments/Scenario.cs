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

    [MorphantMapper]
    public partial class Mapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<Source, Options>()
                .Resolve((source, previous) =>
                {
                    if (source.Reuse && previous.HasValue) return previous.Value;
                    return new(Auto(), Auto(), Auto());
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
                    return new(source.Id, Auto());
                })
                .Members(_ => new() { Item2 = Ignore() });
        }
    }

    public static class Scenario
    {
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
