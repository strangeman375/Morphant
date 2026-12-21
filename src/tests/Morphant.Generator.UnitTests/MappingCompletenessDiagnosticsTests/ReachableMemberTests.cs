namespace Morphant.Generator.UnitTests.MappingCompletenessDiagnosticsTests;

[TestFixture]
internal sealed class ReachableMemberTests
{
    [TestCase("if (previous.HasValue) return new(); return new() { Name = Auto() };")]
    [TestCase("if (!previous.HasValue) return new() { Name = Auto() }; return new();")]
    [TestCase("if (previous.HasValue) return new(); return new() { Name = source.Name };")]
    [TestCase("if (source.Name == \"skip\") return new(); return new() { Name = Ignore() };")]
    [TestCase("if (source.Name == \"skip\") return new() { Name = Ignore() }; return new();")]
    [TestCase("if (source.Name == \"skip\" && previous.HasValue) return new(); return new() { Name = Auto() };")]
    [TestCase("var enabled = previous.HasValue; var parsed = bool.TryParse(\"true\", out enabled); if (enabled) return new() { Name = source.Name }; return new();")]
    [TestCase("var enabled = previous.HasValue; var parsed = bool.TryParse(\"true\", out enabled); var selected = enabled; return new() { Name = selected ? source.Name : \"default\" };")]
    public void All_reachable_rules_count_including_branches_with_identical_runtime_actions(string body)
    {
        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(MembersSource(body, "Create"));

        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics, Is.Empty);
    }

    [TestCase("Auto()")]
    [TestCase("source.Name")]
    [TestCase("Ignore()")]
    public void A_rule_for_existing_destinations_does_not_cover_create(string value)
    {
        var body = $"if (previous.HasValue) return new() {{ Name = {value} }}; return new();";
        var create = MappingCompletenessDiagnosticsGeneratorTest.Run(MembersSource(body, "Create"));
        var edited = MembersSource(body, "CreateAndUpdate");
        var both = MappingCompletenessDiagnosticsGeneratorTest.Run(edited, driver: create.Driver);
        var clean = MappingCompletenessDiagnosticsGeneratorTest.Run(edited);

        Assert.That(create.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(create.EffectiveDiagnostics.Select(d => d.Id), Is.EqualTo(new[] { "MORPH0047", "MORPH0048" }));
        Assert.That(both.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(both.EffectiveDiagnostics.Select(d => d.Id),
            Is.EqualTo(value == "Ignore()" ? new[] { "MORPH0047" } : Array.Empty<string>()));
        Assert.That(both.EffectiveDiagnostics.Select(d => d.ToString()),
            Is.EqualTo(clean.EffectiveDiagnostics.Select(d => d.ToString())));
        Assert.That(both.TypeMapperSource, Is.EqualTo(clean.TypeMapperSource));
    }

    [TestCase("return new() { Name = previous.HasValue ? source.Name : \"default\" };")]
    [TestCase("var label = !previous.HasValue ? \"default\" : source.Name; return new() { Name = label };")]
    [TestCase("if (previous.HasValue) throw new System.Exception(source.Name); throw new System.Exception();")]
    [TestCase("switch (previous.HasValue) { case true: throw new System.Exception(source.Name); default: throw new System.Exception(); }")]
    [TestCase("throw new System.Exception(previous.HasValue ? source.Name : \"default\");")]
    public void Reads_only_with_a_previous_value_count_only_when_reuse_is_possible(string body)
    {
        var source = MembersSource(body, "Create", "Source");
        var disabled = MappingCompletenessDiagnosticsGeneratorTest.Run(MembersSource(body, "Create", "None"));
        var create = MappingCompletenessDiagnosticsGeneratorTest.Run(source, driver: disabled.Driver);
        var both = MappingCompletenessDiagnosticsGeneratorTest.Run(
            MembersSource(body, "CreateAndUpdate", "Source"), driver: create.Driver);
        var restored = MappingCompletenessDiagnosticsGeneratorTest.Run(source, driver: both.Driver);
        var clean = MappingCompletenessDiagnosticsGeneratorTest.Run(source);

        foreach (var run in new[] { disabled, create, both, restored, clean })
            Assert.That(run.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(disabled.EffectiveDiagnostics, Is.Empty);
        Assert.That(both.EffectiveDiagnostics, Is.Empty);
        foreach (var run in new[] { create, restored, clean })
        {
            var warning = run.EffectiveDiagnostics.Single();
            Assert.That(warning.Id, Is.EqualTo("MORPH0047"));
            Assert.That(MappingCompletenessDiagnosticsGeneratorTest.SourceText(warning.Location), Is.EqualTo("Source"));
            Assert.That(MappingCompletenessDiagnosticsGeneratorTest.SourceText(warning.AdditionalLocations.Single()),
                Is.EqualTo("Name"));
            Assert.That(run.TypeMapperSource, Is.EqualTo(disabled.TypeMapperSource));
        }
    }

    [Test]
    public void A_read_in_the_evaluated_part_of_a_known_conditional_still_counts()
    {
        const string body = "return new() { Name = (source.Name == \"stop\" && previous.HasValue) ? \"a\" : \"b\" };";
        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(MembersSource(body, "Create"));

        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics, Is.Empty);
    }

    private static string MembersSource(string body, string mode, string validation = "Strict") =>
        // lang=c#
$$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;

public sealed class Source { public string Name => "name"; }
public sealed class Destination { public string Name { get; set; } = ""; }

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, Destination>(MappingMode.{{mode}})
            .UnmappedMemberValidation(UnmappedMemberValidation.{{validation}})
            .MemberSelection(MemberSelection.Explicit)
            .Members((source, previous) => { {{body}} });
}
""";

    [TestCase("class", "Destination", "Auto()", "previous.HasValue")]
    [TestCase("struct", "Destination", "Auto()", "previous.HasValue")]
    [TestCase("struct", "Destination?", "Auto()", "previous.HasValue")]
    [TestCase("class", "Destination", "source.Id", "previous.HasValue")]
    [TestCase("class", "Destination", "source.Id", "previous.TryGetValue(out var current)", "current")]
    [TestCase("class", "Destination", "source.Id", "context.Operation == MappingOperation.Update")]
    [TestCase("class", "Destination", "Auto()", "context.Operation == MappingOperation.Update")]
    public void Resolve_counts_constructor_arguments_only_when_replacing(
        string kind, string destination, string argument, string reuse, string existing = "previous.Value")
    {
        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;
using Morphant.Context;

public sealed class Source { public int Id => 42; }

public {{kind}} Destination
{
    public Destination(int id, string name = "initial", int count = 3)
    {
        Id = id;
        Name = name;
        Count = count;
    }

    public int Id { get; set; }
    public string Name { get; }
    public int Count { get; }
}

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, {{destination}}>(MappingMode.Update)
            .NullDestinationHandling(NullDestinationHandling.Throw)
            .MemberSelection(MemberSelection.Explicit)
            .UnmappedMemberValidation(UnmappedMemberValidation.Strict)
            .Resolve((source, previous, context) =>
            {
                return new({{argument}}, Ignore());
            });
}
""";
        var replaced = MappingCompletenessDiagnosticsGeneratorTest.Run(source);
        var reused = MappingCompletenessDiagnosticsGeneratorTest.Run(source.Replace(
            "return new(", $"if ({reuse}) return {existing}; return new("), driver: replaced.Driver);

        Assert.That(replaced.CompilerWarningsAndErrors, Is.Empty);
        var missing = replaced.EffectiveDiagnostics.Single();
        Assert.That(missing.Id, Is.EqualTo("MORPH0048"));
        Assert.That(missing.GetMessage(), Does.Contain("Destination.Count"));
        Assert.That(reused.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(reused.EffectiveDiagnostics.Select(d => d.Id), Is.EqualTo(new[] { "MORPH0047", "MORPH0048" }));
        Assert.That(reused.EffectiveDiagnostics[0].GetMessage(), Does.Contain("Source.Id"));
        Assert.That(reused.EffectiveDiagnostics[1].GetMessage(), Does.Contain("Destination.Id"));
    }

    [TestCase("Destination", ".Construct(source => new(source.Id, source.RawName))", true)]
    [TestCase("(int Id, string? Name)", ".Construct(source => new(source.Id, source.RawName))", true)]
    [TestCase("Destination", ".Resolve((source, previous) => new(source.Id, source.RawName))", false)]
    [TestCase("(int Id, string? Name)", ".Resolve((source, previous) => new(source.Id, source.RawName))", false)]
    public void An_explicit_argument_suppresses_the_conventional_member_read_only_on_construction(
        string destination, string policy, bool reuse)
    {
        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;

public sealed class Source
{
    public int Id => 42;
    public string Name => "convention";
    public string RawName => "raw";
}

public sealed class Destination
{
    public Destination(int id, string name) { Id = id; Name = name; }
    public int Id { get; set; }
    public string Name { get; set; }
}

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, {{destination}}>(MappingMode.CreateAndUpdate)
            .UnmappedMemberValidation(UnmappedMemberValidation.Strict)
            {{policy}};
}
""";
        var both = MappingCompletenessDiagnosticsGeneratorTest.Run(source);
        var create = MappingCompletenessDiagnosticsGeneratorTest.Run(
            source.Replace("MappingMode.CreateAndUpdate", "MappingMode.Create"), driver: both.Driver);

        Assert.That(create.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(create.EffectiveDiagnostics.Single().Id, Is.EqualTo("MORPH0047"));
        Assert.That(create.EffectiveDiagnostics.Single().GetMessage(), Does.Contain("Source.Name"));
        Assert.That(both.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(both.EffectiveDiagnostics.Select(d => d.Id), Is.EqualTo(reuse
            ? Array.Empty<string>() : new[] { "MORPH0047" }));
    }

    [TestCase("Create", "")]
    [TestCase("Create", ".Construct(_ => new(Auto()))")]
    [TestCase("Update", ".Resolve((_, previous) => new(Auto()))")]
    [TestCase("Update", ".Resolve((_, previous) => new(ByConvention()))")]
    public void A_constructor_read_counts_even_without_a_matching_destination_member(string mode, string policy)
    {
        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;

public sealed class Source { public int Id => 42; }
public sealed class Destination
{
    public Destination(int id) => Key = id;
    public int Key { get; }
}

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, Destination>(MappingMode.{{mode}})
            .NullDestinationHandling(NullDestinationHandling.Throw)
            .MemberSelection(MemberSelection.Explicit)
            .UnmappedMemberValidation(UnmappedMemberValidation.Strict){{policy}};
}
""";
        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(source);

        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics, Is.Empty);
    }

    [Test]
    public void Tuple_replacement_counts_auto_but_not_the_default_of_an_ignored_argument()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591
using Morphant;

public sealed class Source { public int Id => 42; }

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, (int Id, string? Name)>(MappingMode.Update)
            .MemberSelection(MemberSelection.Explicit)
            .UnmappedMemberValidation(UnmappedMemberValidation.Strict)
            .Resolve((source, previous) => new(Auto(), Ignore()));
}
""";

        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(source);

        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        var missing = result.EffectiveDiagnostics.Single();
        Assert.That(missing.Id, Is.EqualTo("MORPH0048"));
        Assert.That(missing.GetMessage(), Does.Contain("'Name'"));
    }
}
