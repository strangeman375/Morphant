namespace Morphant.Generator.UnitTests.MappingCompletenessDiagnosticsTests;

[TestFixture]
internal sealed class InferredNestedSourceTests
{
    private const string Input = """
#nullable enable
#pragma warning disable CS1591
using Morphant;
public sealed class Person { public string Name { get; set; } = ""; }
public sealed class Card { public string Name { get; set; } = ""; }
public sealed class Purchase
{
    public Person Buyer { get; set; } = new();
    public int Unused { get; set; }
}
public sealed class Receipt
{
    public Receipt(Card buyer) => Buyer = buyer;
    public Card Buyer { get; set; }
}
[MorphantMapper]
public sealed partial class SalesMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        builder.Map<Person, Card>();
        builder.Map<Purchase, Receipt>()
            .UnmappedMemberValidation(UnmappedMemberValidation.Strict)
            /*rules*/;
    }
}
""";

    [TestCase(".Construct(s => new(new Card())).Members(s => new() { Buyer = Map() })")]
    [TestCase(".Construct(s => new(new Card())).Members(s => new() { Buyer = Map<Card>() })")]
    [TestCase(".Construct(s => new(Map()))")]
    [TestCase(".Construct(s => new(Map<Card>()))")]
    [TestCase(".Resolve((s, previous) => { if (previous.HasValue) return previous.Value; return new(Map()); })")]
    public void Reachable_inferred_read_counts_only_the_selected_source(string rules)
    {
        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(Input.Replace("/*rules*/", rules));
        AssertUnused(result, "Unused");
    }

    [Test]
    public void Disabling_creation_removes_the_inferred_read_until_reenabled()
    {
        var input = Input.Replace("Strict", "Source").Replace("/*rules*/", ".Construct(s => new(Map()))");
        var disabled = input.Replace("Map<Purchase, Receipt>()",
            "Map<Purchase, Receipt>(MappingMode.Update).NullDestinationHandling(NullDestinationHandling.Throw)");

        var initial = MappingCompletenessDiagnosticsGeneratorTest.Run(input);
        AssertUnused(initial, "Unused");
        var edited = MappingCompletenessDiagnosticsGeneratorTest.Run(disabled, driver: initial.Driver);
        Assert.That(edited.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(edited.EffectiveDiagnostics.Select(d => (d.Id, d.GetMessage(),
            MappingCompletenessDiagnosticsGeneratorTest.SourceText(d.Location))), Is.EqualTo(new[]
        {
            ("MORPH0047", "Source member 'Purchase.Buyer' is not used by mapping 'Purchase -> Receipt'.", "Purchase"),
            ("MORPH0047", "Source member 'Purchase.Unused' is not used by mapping 'Purchase -> Receipt'.", "Purchase"),
            ("MORPH0067", "Convention skips 'Receipt.Buyer' in mapping 'Purchase -> Receipt' because " +
                "'Buyer' (Person) has no supported implicit conversion to 'Card'. " +
                "Use an explicit value, a nested mapping or Ignore().", "Receipt")
        }));
        var restored = MappingCompletenessDiagnosticsGeneratorTest.Run(input, driver: edited.Driver);
        AssertUnused(restored, "Unused");
    }

    private static void AssertUnused(MappingCompletenessDiagnosticsGeneratorResult result, string name)
    {
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics.Select(d => (d.Id, d.GetMessage(),
            MappingCompletenessDiagnosticsGeneratorTest.SourceText(d.Location))),
            Is.EqualTo(new[] { ("MORPH0047",
                $"Source member 'Purchase.{name}' is not used by mapping 'Purchase -> Receipt'.", "Purchase") }));
    }
}
