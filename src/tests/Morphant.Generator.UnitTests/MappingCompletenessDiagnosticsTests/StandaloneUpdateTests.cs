namespace Morphant.Generator.UnitTests.MappingCompletenessDiagnosticsTests;

[TestFixture]
internal sealed class StandaloneUpdateTests
{
    [TestCase(".ConstructUsing(_ => new Tuple<Child, int>(new Child(), 7))")]
    [TestCase(".ResolveUsing((_, previous) => previous.TryGetValue(out var current) " +
              "? current : new Tuple<Child, int>(new Child(), 7))")]
    public void Standalone_update_covers_only_the_selected_element_of_a_factory_tuple(string factory)
    {
        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591
using System;
using Morphant;
using TupleMembers = Morphant.Generated.N_36edee0aae058932a845c0f08bdda685.TupleMembers;

public sealed class Source { public int Child => 1; }
public sealed class Child { public int Id { get; set; } }

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, Tuple<Child, int>>()
            .UnmappedMemberValidation(UnmappedMemberValidation.Strict)
            .MemberSelection(MemberSelection.Explicit)
            {{factory}}
            .Members((source, previous) =>
            {
                var members = new TupleMembers();
                Update<Child>(source.Child, members.Item1);
                return members;
            });
}
""";
        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(source);

        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        var diagnostic = result.EffectiveDiagnostics.Single();
        Assert.That(diagnostic.Id, Is.EqualTo("MORPH0048"));
        Assert.That(diagnostic.GetMessage(), Is.EqualTo(
            "Destination member 'element #2 (Item2)' is not mapped by mapping 'Source -> System.Tuple<Child, int>'."));
        Assert.That(MappingCompletenessDiagnosticsGeneratorTest.SourceText(diagnostic.Location),
            Is.EqualTo("Tuple<Child, int>"));
    }

    [TestCase("source, previous", "if (previous.HasValue)")]
    [TestCase("source, previous", "if (!(!previous.HasValue))")]
    [TestCase("source, previous", "if (!previous.HasValue) return members;")]
    [TestCase("source, previous", "switch (previous.HasValue) { case false: return members; }")]
    [TestCase("source, previous", "var reuse = previous.HasValue; if (reuse)")]
    [TestCase("source, previous, result, context", "if (context.Operation == MappingOperation.Update)")]
    [TestCase("source, previous, result, context",
        "if (context.Operation == MappingOperation.Update && !previous.HasValue)")]
    public void Only_reachable_standalone_updates_cover_a_tuple_element(string parameters, string guard)
    {
        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591
using System;
using Morphant;
using Morphant.Context;
using TupleMembers = Morphant.Generated.N_36edee0aae058932a845c0f08bdda685.TupleMembers;

public sealed class Source { public int Child => 1; }
public sealed class Child { public int Id { get; set; } }

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        builder.MappingMode(MappingMode.Create);
        builder.NullDestinationHandling(NullDestinationHandling.Create);
        builder.Map<Source, Tuple<Child, int>>()
            .UnmappedMemberValidation(UnmappedMemberValidation.Destination)
            .MemberSelection(MemberSelection.Explicit)
            .ConstructUsing(_ => new Tuple<Child, int>(new Child(), 7))
            .Members(({{parameters}}) =>
            {
                var members = new TupleMembers { Item2 = Ignore() };
                {{guard}}
                    Update<Child>(source.Child, members.Item1);
                return members;
            });
    }
}
""";
        var create = MappingCompletenessDiagnosticsGeneratorTest.Run(source);
        var update = MappingCompletenessDiagnosticsGeneratorTest.Run(
            source.Replace("MappingMode.Create", "MappingMode.Update"), driver: create.Driver);

        Assert.That(create.CompilerWarningsAndErrors, Is.Empty);
        var diagnostic = create.EffectiveDiagnostics.Single();
        Assert.That(diagnostic.Id, Is.EqualTo("MORPH0048"));
        Assert.That(diagnostic.GetMessage(), Does.Contain("element #1 (Item1)"));
        Assert.That(update.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(update.EffectiveDiagnostics, Is.Empty);
    }

    [TestCase("if (source.Enabled && previous.HasValue)", "", true)]
    [TestCase("if (previous.HasValue && source.Enabled)", "", false)]
    [TestCase("var reuse = previous.HasValue; if (source.Enabled && reuse)", "", true)]
    [TestCase("if (source.Enabled && context.Operation == MappingOperation.Update)", "", true)]
    [TestCase("switch (source.Enabled) { case true when previous.HasValue:", "return members; }", true)]
    [TestCase("var operation = context.Operation; switch (source.Enabled) { case true when operation == MappingOperation.Update:",
        "return members; }", true)]
    public void Guard_evaluation_and_standalone_update_have_independent_coverage(
        string guard, string end, bool readsEnabled)
    {
        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591
using System;
using Morphant;
using Morphant.Context;
using TupleMembers = Morphant.Generated.N_36edee0aae058932a845c0f08bdda685.TupleMembers;

public sealed class Source { public bool Enabled => true; public int Child => 1; }
public sealed class Child { public int Id { get; set; } }

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        builder.MappingMode(MappingMode.Create);
        builder.Map<Source, Tuple<Child, int>>()
            .UnmappedMemberValidation(UnmappedMemberValidation.Strict)
            .MemberSelection(MemberSelection.Explicit)
            .ConstructUsing(_ => new Tuple<Child, int>(new Child(), 7))
            .Members((source, previous, result, context) =>
            {
                var members = new TupleMembers { Item2 = Ignore() };
                {{guard}}
                    Update<Child>(source.Child, members.Item1);
                {{end}}
                return members;
            });
    }
}
""";
        var create = MappingCompletenessDiagnosticsGeneratorTest.Run(source);
        var both = MappingCompletenessDiagnosticsGeneratorTest.Run(
            source.Replace("MappingMode.Create", "MappingMode.CreateAndUpdate"), driver: create.Driver);

        Assert.That(create.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(create.EffectiveDiagnostics.Select(d => d.Id), Is.EqualTo(readsEnabled
            ? new[] { "MORPH0047", "MORPH0048" }
            : new[] { "MORPH0047", "MORPH0047", "MORPH0048" }));
        if (!readsEnabled)
            Assert.That(create.EffectiveDiagnostics[0].GetMessage(), Does.Contain("Source.Enabled"));
        Assert.That(create.EffectiveDiagnostics[^2].GetMessage(), Does.Contain("Source.Child"));
        Assert.That(create.EffectiveDiagnostics[^1].GetMessage(), Does.Contain("element #1 (Item1)"));
        Assert.That(both.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(both.EffectiveDiagnostics, Is.Empty);
    }

    [TestCase(".Construct(_ => new())")]
    [TestCase(".Resolve((_, previous) => { if (previous.HasValue) return previous.Value; return new(); })")]
    public void Sequential_updates_cover_get_only_members_and_track_edits_to_an_aliased_target(string construction)
    {
        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;
using DestinationMembers = Morphant.Generated.N_a1c9cee3b1dc92ef822276c414f2d6da.DestinationMembers;

public sealed class Source { public int Child => 1; }
public sealed class Child { public int Id { get; set; } }
public sealed class Destination
{
    public Destination(Child? child = null, Child? clone = null)
    {
        Child = child ?? new Child();
        Clone = clone;
    }

    public Child Child { get; }
    public Child? Clone { get; }
}

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, Destination>()
            .UnmappedMemberValidation(UnmappedMemberValidation.Destination)
            .MemberSelection(MemberSelection.Explicit)
            {{construction}}
            .Members((source, previous, result) =>
            {
                var members = new DestinationMembers();
                Update<Child>(source.Child, members.Child);
                Update<Child>(result.Clone?.Id ?? source.Child, members.Clone_);
                return members;
            });
}
""";
        var both = MappingCompletenessDiagnosticsGeneratorTest.Run(source);
        var repeated = MappingCompletenessDiagnosticsGeneratorTest.Run(
            source.Replace("members.Clone_", "members.Child"), driver: both.Driver);
        var restored = MappingCompletenessDiagnosticsGeneratorTest.Run(source, driver: repeated.Driver);

        Assert.That(both.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(both.EffectiveDiagnostics, Is.Empty);
        Assert.That(repeated.CompilerWarningsAndErrors, Is.Empty);
        var diagnostic = repeated.EffectiveDiagnostics.Single();
        Assert.That(diagnostic.Id, Is.EqualTo("MORPH0048"));
        Assert.That(diagnostic.GetMessage(), Is.EqualTo(
            "Destination member 'Destination.Clone' is not mapped by mapping 'Source -> Destination'."));
        Assert.That(MappingCompletenessDiagnosticsGeneratorTest.SourceText(diagnostic.AdditionalLocations.Single()),
            Is.EqualTo("Clone"));
        Assert.That(restored.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(restored.EffectiveDiagnostics, Is.Empty);
    }

    [Test]
    public void Strict_counts_the_update_and_exception_expression_even_without_a_return()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591
using Morphant;
using DestinationMembers = Morphant.Generated.N_a1c9cee3b1dc92ef822276c414f2d6da.DestinationMembers;

public sealed class Source
{
    public int Child => 1;
    public string Message => "stop";
}

public sealed class Child { public int Id { get; set; } }
public sealed class Destination
{
    public Destination(Child? child = null) => Child = child ?? new Child();
    public Child Child { get; }
}

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, Destination>()
            .UnmappedMemberValidation(UnmappedMemberValidation.Strict)
            .Construct(source => new())
            .Members((source, previous) =>
            {
                var members = new DestinationMembers();
                Update<Child>(source.Child, members.Child);
                throw new System.InvalidOperationException(source.Message);
            });
}
""";
        var updated = MappingCompletenessDiagnosticsGeneratorTest.Run(source);
        var skipped = MappingCompletenessDiagnosticsGeneratorTest.Run(
            source.Replace("Update<Child>(source.Child, members.Child);", "_ = source.Child;"),
            driver: updated.Driver);

        Assert.That(updated.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(updated.EffectiveDiagnostics, Is.Empty);
        Assert.That(skipped.CompilerWarningsAndErrors, Is.Empty);
        var diagnostic = skipped.EffectiveDiagnostics.Single();
        Assert.That(diagnostic.Id, Is.EqualTo("MORPH0048"));
        Assert.That(MappingCompletenessDiagnosticsGeneratorTest.SourceText(diagnostic.AdditionalLocations.Single()),
            Is.EqualTo("Child"));
    }
}
