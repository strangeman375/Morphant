namespace Morphant.Generator.UnitTests.InheritanceDiagnosticsTests;

[TestFixture]
internal sealed class HiddenBaseTests
{
    [TestCase("", "", false)]
    [TestCase(".MemberSelection(MemberSelection.Explicit)", "", true)]
    [TestCase(".Members(s => new() { Value = 42 })", "", true)]
    [TestCase(".Members(s => new() { Value = 42 })", ".IncludeBase<Source, Destination>()", false)]
    public void Reports_only_replaced_configuration(string rule, string include, bool warn)
    {
        var source = $$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;
public sealed class Source { public int Value { get; set; } }
public sealed class Destination { public int Value { get; set; } }
public abstract class Common : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, Destination>(){{rule}};
}
[MorphantMapper]
public partial class Mapper : Common
{
    protected override void Configure(MapperBuilder builder)
    {
        base.Configure(builder);
        builder.Map<Source, Destination>(){{include}};
    }
}
""";
        var result = InheritanceDiagnosticsGeneratorTest.Run(source);
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics.Select(d => d.Id),
            Is.EqualTo(warn ? new[] { "MORPH0068" } : Array.Empty<string>()));
        if (warn)
        {
            var diagnostic = result.EffectiveDiagnostics.Single();
            Assert.That(diagnostic.Location.SourceSpan.Start, Is.EqualTo(source.LastIndexOf("Map<", StringComparison.Ordinal)));
            Assert.That(diagnostic.AdditionalLocations.Single().SourceSpan.Start,
                Is.EqualTo(source.IndexOf("Map<", StringComparison.Ordinal)));
        }
    }
}
