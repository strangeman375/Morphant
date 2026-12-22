namespace Morphant.Generator.UnitTests.MappingCompletenessDiagnosticsTests;

[TestFixture]
internal sealed class ConventionMismatchTests
{
    private const string Source = """
#nullable enable
#pragma warning disable CS1591
using Morphant;
public sealed class Source
{
    public string? Name { get; set; }
    public int code { get; set; }
    public Child Child { get; set; } = new();
    public long Id { get; set; }
}
public sealed class Child { public long Count { get; set; } }
public sealed class Destination
{
    public Destination(int id) { Id = id; }
    public int Id { get; set; }
    public int Code { get; set; }
    public string Name { get; set; } = "";
    public int ChildCount { get; set; }
    public int Other { get; set; }
}
[MorphantMapper]
public partial class Mapper : TypeMapper
{
    protected override void Configure(MapperBuilder b) =>
        b.Map<Source, Destination>().Construct(s => new((int)s.Id))/*rules*/;
}
""";

    [TestCase("ConstructUsing(s =>")]
    [TestCase("ResolveUsing((s, p) =>")]
    public void Factory_excludes_init_only_members_from_implicit_conventions(string factory)
    {
        var source = $$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;
public sealed class Source { public long Value { get; set; } }
public sealed class Destination { public int Value { get; init; } }
[MorphantMapper]
public partial class Mapper : TypeMapper
{
    protected override void Configure(MapperBuilder b) =>
        b.Map<Source, Destination>().{{factory}} new Destination { Value = (int)s.Value });
}
""";
        var created = MappingCompletenessDiagnosticsGeneratorTest.Run(source);
        Assert.That(created.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(created.EffectiveDiagnostics, Is.Empty);

        var writable = MappingCompletenessDiagnosticsGeneratorTest.Run(
            source.Replace("get; init;", "get; set;"), driver: created.Driver);
        Assert.That(writable.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(writable.EffectiveDiagnostics.Single().Id, Is.EqualTo("MORPH0067"));
        var restored = MappingCompletenessDiagnosticsGeneratorTest.Run(source, driver: writable.Driver);
        Assert.That(restored.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(restored.EffectiveDiagnostics, Is.Empty);
    }

    [Test]
    public void Reports_case_nullability_and_flattening_but_respects_constructor_coverage()
    {
        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(Source);
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics.Select(d => d.Id),
            Is.EqualTo(new[] { "MORPH0067", "MORPH0067", "MORPH0067" }));
        var messages = result.EffectiveDiagnostics.Select(d => d.GetMessage()).ToArray();
        Assert.That(messages, Has.Some.Contains("differs in case"));
        Assert.That(messages, Has.Some.Contains("nullability warning"));
        Assert.That(messages, Has.Some.Contains("Child.Count"));
    }

    [TestCase(".MemberSelection(MemberSelection.Explicit)")]
    [TestCase(".Members(s => new() { Code = s.code, Name = s.Name ?? string.Empty, ChildCount = Ignore() })")]
    public void Suppresses_inactive_conventions_and_recovers_after_an_edit(string rules)
    {
        var initial = MappingCompletenessDiagnosticsGeneratorTest.Run(Source);
        var edit = Source.Replace("/*rules*/", rules);
        var updated = MappingCompletenessDiagnosticsGeneratorTest.Run(edit, driver: initial.Driver);
        var clean = MappingCompletenessDiagnosticsGeneratorTest.Run(edit);
        Assert.That(updated.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(updated.EffectiveDiagnostics, Is.Empty);
        Assert.That(clean.EffectiveDiagnostics, Is.Empty);
        var restored = MappingCompletenessDiagnosticsGeneratorTest.Run(Source, driver: updated.Driver);
        Assert.That(restored.EffectiveDiagnostics.Select(d => d.ToString()),
            Is.EqualTo(initial.EffectiveDiagnostics.Select(d => d.ToString())));
    }
}
