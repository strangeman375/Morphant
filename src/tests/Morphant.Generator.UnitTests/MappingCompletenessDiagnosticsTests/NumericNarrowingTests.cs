using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Morphant.Generator.UnitTests.MappingCompletenessDiagnosticsTests;

[TestFixture]
internal sealed class NumericNarrowingTests
{
    [TestCase(false)]
    [TestCase(true)]
    public void Narrowing_uses_one_warning_with_or_without_destination_validation(bool validate)
    {
        // lang=c#
        const string template =
"""
#nullable enable
#pragma warning disable CS1591
using Morphant;
public sealed class Source
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
}
public sealed class Destination
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}
[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        builder.Map<Source, Destination>()__VALIDATION__;
    }
}
""";
        var source = template.Replace("__VALIDATION__", validate
            ? ".UnmappedMemberValidation(UnmappedMemberValidation.Destination)" : "");
        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
            Assert.That(result.EffectiveDiagnostics.Select(static diagnostic => diagnostic.Id),
                Is.EqualTo(new[] { validate ? "MORPH0048" : "MORPH0067" }));
        });
        var diagnostic = result.EffectiveDiagnostics.Single();
        if (!validate)
            Assert.That(diagnostic.GetMessage(), Does.Contain("no supported implicit conversion"));

        Assert.That(diagnostic.Severity, Is.EqualTo(DiagnosticSeverity.Warning));
        Assert.That(diagnostic.Location.SourceSpan,
            Is.EqualTo(new TextSpan(source.IndexOf("Destination>()", StringComparison.Ordinal),
                "Destination".Length)));
    }
}
