namespace Morphant.Generator.UnitTests.MappingCompletenessDiagnosticsTests;

[TestFixture]
internal sealed class BrokenConstructionTests
{
    private const string Input = """
#nullable enable
#pragma warning disable CS1591
using Morphant;
public sealed class Person { public string Name { get; set; } = ""; }
public sealed class Card { public string Name { get; set; } = ""; }
public sealed class Purchase
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Flag { get; set; } = "";
    public Person Buyer { get; set; } = new();
}
public sealed class Receipt
{
    public Receipt(int number, string key) { }
    public int Flag { get; set; }
    public Card Buyer { get; set; } = new();
}
[MorphantMapper]
public sealed partial class SalesMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        builder.Map<Person, Card>();
        builder.Map<Purchase, Receipt>()
            .UnmappedMemberValidation(UnmappedMemberValidation.Strict)
            .Construct(s => new(s.Id))
            .Members(s => new() { Buyer = Map() });
    }
}
""";

    [TestCase("Construct(s => new(s.Id))", "Map()", "CS1503", "s.Id")]
    [TestCase("Resolve((s, p) => new(s.Id))", "Map<Card>()", "CS1503", "s.Id")]
    [TestCase("ConstructUsing(s => new Receipt(s.Id))", "Map(s.Buyer)", "CS7036", "Receipt")]
    [TestCase("ResolveUsing((s, p) => new Receipt(s.Id))", "Ignore()", "CS7036", "Receipt")]
    public void Broken_result_keeps_only_the_independent_convention_warning(
        string policy, string rule, string error, string location)
    {
        var input = Input.Replace("Construct(s => new(s.Id))", policy)
            .Replace("Buyer = Map()", "Buyer = " + rule)
            .Replace(".UnmappedMemberValidation(UnmappedMemberValidation.Strict)", "");
        var working = input.Replace("int number, string key", "int number");
        var before = MappingCompletenessDiagnosticsGeneratorTest.Run(working);
        Assert.That(before.CompilerWarningsAndErrors, Is.Empty);
        AssertFlagMismatch(before);

        var broken = MappingCompletenessDiagnosticsGeneratorTest.Run(input, driver: before.Driver);
        AssertCompilerError(broken, error, location);
        AssertFlagMismatch(broken);

        var fixedInput = input.Replace("(s.Id)", "(s.Id, s.Code)");
        var repaired = MappingCompletenessDiagnosticsGeneratorTest.Run(fixedInput, driver: broken.Driver);
        Assert.That(repaired.CompilerWarningsAndErrors, Is.Empty);
        AssertFlagMismatch(repaired);
    }

    [TestCase("Map()")]
    [TestCase("Map(s.Buyer)")]
    public void Strict_validation_preserves_independent_source_and_destination_warnings(string rule)
    {
        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(Input.Replace("Buyer = Map()", "Buyer = " + rule));
        AssertCompilerError(result, "CS1503", "s.Id");
        Assert.That(Diagnostics(result), Is.EqualTo(new[]
        {
            ("MORPH0047", "Source member 'Purchase.Code' is not used by mapping 'Purchase -> Receipt'.", "Purchase"),
            ("MORPH0047", "Source member 'Purchase.Flag' is not used by mapping 'Purchase -> Receipt'.", "Purchase"),
            ("MORPH0048", "Destination member 'Receipt.Flag' is not mapped by mapping 'Purchase -> Receipt'.", "Receipt")
        }));
    }

    [Test]
    public void Broken_constructor_keeps_whole_source_and_aliased_reads()
    {
        var expected = new[]
        {
            ("MORPH0048", "Destination member 'Receipt.Flag' is not mapped by mapping 'Purchase -> Receipt'.", "Receipt")
        };
        var whole = Input.Replace("int number", "Purchase purchase").Replace("new(s.Id)", "new(s)");
        var alias = Input.Replace("s => new() { Buyer = Map() }",
            "s => { var copy = s; return new() { Buyer = Map(copy.Buyer) }; }");
        foreach (var (input, location) in new[] { (whole, "s"), (alias, "s.Id") })
        {
            var before = MappingCompletenessDiagnosticsGeneratorTest.Run(input.Replace(", string key", ""));
            Assert.That(before.CompilerWarningsAndErrors, Is.Empty);
            Assert.That(Diagnostics(before), Is.EqualTo(expected));
            var broken = MappingCompletenessDiagnosticsGeneratorTest.Run(input, driver: before.Driver);
            AssertCompilerError(broken, "CS1503", location);
            Assert.That(Diagnostics(broken), Is.EqualTo(expected));
        }
    }

    [Test]
    public void Nameof_does_not_hide_an_unused_source_after_a_constructor_edit()
    {
        var input = Input.Replace("Buyer = Map()", "Buyer = Map(), Flag = nameof(s.Code).Length");
        var before = MappingCompletenessDiagnosticsGeneratorTest.Run(input.Replace(", string key", ""));
        var broken = MappingCompletenessDiagnosticsGeneratorTest.Run(input, driver: before.Driver);
        Assert.That(before.CompilerWarningsAndErrors, Is.Empty);
        AssertCompilerError(broken, "CS1503", "s.Id");
        var expected = new[]
        {
            ("MORPH0047", "Source member 'Purchase.Code' is not used by mapping 'Purchase -> Receipt'.", "Purchase"),
            ("MORPH0047", "Source member 'Purchase.Flag' is not used by mapping 'Purchase -> Receipt'.", "Purchase")
        };
        Assert.That(Diagnostics(before), Is.EqualTo(expected));
        Assert.That(Diagnostics(broken), Is.EqualTo(expected));
    }

    [Test]
    public void Removing_members_restores_the_missing_destination_warning_while_constructor_is_invalid()
    {
        var input = Input.Replace("Strict", "Destination");
        var before = MappingCompletenessDiagnosticsGeneratorTest.Run(input);
        AssertCompilerError(before, "CS1503", "s.Id");
        var flag = ("MORPH0048", "Destination member 'Receipt.Flag' is not mapped by mapping 'Purchase -> Receipt'.", "Receipt");
        Assert.That(Diagnostics(before), Is.EqualTo(new[] { flag }));
        var noMembers = input.Replace(".Members(s => new() { Buyer = Map() })", "");
        var edited = MappingCompletenessDiagnosticsGeneratorTest.Run(noMembers, driver: before.Driver);
        AssertCompilerError(edited, "CS1503", "s.Id");
        Assert.That(Diagnostics(edited), Is.EqualTo(new[]
        {
            flag,
            ("MORPH0048", "Destination member 'Receipt.Buyer' is not mapped by mapping 'Purchase -> Receipt'.", "Receipt")
        }));
    }

    private static void AssertFlagMismatch(MappingCompletenessDiagnosticsGeneratorResult result)
    {
        Assert.That(Diagnostics(result), Is.EqualTo(new[]
        {
            ("MORPH0067", "Convention skips 'Receipt.Flag' in mapping 'Purchase -> Receipt' because " +
                "'Flag' (string) has no supported implicit conversion to 'int'. " +
                "Use an explicit value, a nested mapping or Ignore().", "Receipt")
        }));
    }

    private static void AssertCompilerError(MappingCompletenessDiagnosticsGeneratorResult result, string id, string text)
    {
        Assert.That(result.CompilerWarningsAndErrors.Select(d => (d.Id,
            MappingCompletenessDiagnosticsGeneratorTest.SourceText(d.Location))), Is.EqualTo(new[] { (id, text) }));
    }

    private static IEnumerable<(string, string, string)> Diagnostics(MappingCompletenessDiagnosticsGeneratorResult result) =>
        result.EffectiveDiagnostics.Select(d => (d.Id, d.GetMessage(),
            MappingCompletenessDiagnosticsGeneratorTest.SourceText(d.Location)));
}
