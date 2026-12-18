namespace Morphant.Generator.UnitTests.CallbackDiagnosticsTests;

[TestFixture]
internal sealed class FactoryTransferTests
{
    [TestCase("ConstructUsing", "source")]
    [TestCase("ResolveUsing", "(source, previous)")]
    public void Transfer_errors_follow_the_failing_callback_across_edits(string factory, string parameters)
    {
        const string invalid = "new Holder { Items = { source.Id }, After = source.Id }";
        const string valid = "new Holder()";
        var factoryBody = parameters + " => new Destination { Item = " + invalid + " }";
        const string membersBody = "source => new() { Item = " + invalid + " }";

        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591
using System;
using System.Collections;
using System.Runtime.CompilerServices;
using Morphant;

public sealed class Source { public int Id => 42; }

public sealed class Bag : IEnumerable
{
    public IEnumerator GetEnumerator() => Array.Empty<int>().GetEnumerator();
    public void Add<T>(T value, [CallerMemberName] object? member = null) { }
    public void Add(int value, object? member) => throw new InvalidOperationException();
}

public sealed class Holder
{
    public Bag Items { get; } = new();
    public int After { get; init; }
}

public sealed class Destination
{
    public Holder Item { get; set; } = new();
}

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, Destination>()
            .{{factory}}({{factoryBody}})
            .Members({{membersBody}});
}
""";
        var validFactory = factoryBody.Replace(invalid, valid);
        var validMembers = membersBody.Replace(invalid, valid);
        var membersOnly = CallbackDiagnosticsGeneratorTest.Run(source.Replace(factoryBody, validFactory));
        var both = CallbackDiagnosticsGeneratorTest.Run(source, driver: membersOnly.Driver);
        var factoryOnly = CallbackDiagnosticsGeneratorTest.Run(
            source.Replace(membersBody, validMembers), driver: both.Driver);
        var repaired = CallbackDiagnosticsGeneratorTest.Run(
            source.Replace(factoryBody, validFactory).Replace(membersBody, validMembers), driver: factoryOnly.Driver);

        Verify(membersOnly, ("Members", membersBody));
        Verify(both, (factory, factoryBody), ("Members", membersBody));
        Verify(factoryOnly, (factory, factoryBody));
        Verify(repaired);
    }

    private static void Verify(
        CallbackDiagnosticsGeneratorResult result,
        params (string Callback, string Expression)[] expected)
    {
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics.Select(diagnostic => (
                diagnostic.Id, diagnostic.GetMessage(),
                CallbackDiagnosticsGeneratorTest.SourceText(diagnostic.Location))),
            Is.EquivalentTo(expected.Select(item => (
                "MORPH0030",
                item.Callback + " for mapping 'Source -> Destination' cannot be used by mapper 'TestMapper': " +
                    "the generated mapping reports compiler diagnostic 'CS8852'.",
                item.Expression))));
    }
}
