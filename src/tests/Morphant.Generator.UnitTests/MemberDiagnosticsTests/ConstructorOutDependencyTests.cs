namespace Morphant.Generator.UnitTests.MemberDiagnosticsTests;

[TestFixture]
internal sealed class ConstructorOutDependencyTests
{
    private const string ParseFirst = "Ok = int.TryParse(s.Text, out n), Value = n";
    private const string ReadFirst = "Value = n, Ok = int.TryParse(s.Text, out n)";
    private const string Ordinary = "int value";

    [TestCase(Ordinary, "", ParseFirst, "Value", "Ok")]
    [TestCase(Ordinary, "", "Ok = int.TryParse(s.Text, out ((n))), Value = n", "Value", "Ok")]
    [TestCase(Ordinary, ".Construct(s => new(Auto()))", ParseFirst, "Value", "Ok")]
    [TestCase(Ordinary, ".Construct(s => new(ByConvention()))", ParseFirst, "Value", "Ok")]
    [TestCase("int value, bool ok", "", ParseFirst, "Value", "Ok")]
    [TestCase("bool ok", "", ReadFirst, "Ok", "Value")]
    [TestCase("bool ok, int value", "", ReadFirst, "Ok", "Value")]
    public void Reports_the_moved_rule_and_the_rule_it_crosses(
        string parameters, string policy, string rules, string moved, string other)
    {
        var result = MemberDiagnosticsGeneratorTest.Run(Consumer(parameters, policy, rules));
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics.Select(d => d.Id), Is.EqualTo(new[] { "MORPH0042" }));
        var diagnostic = result.MemberDiagnostics.Single();
        Assert.Multiple(() =>
        {
            Assert.That(MemberDiagnosticsGeneratorTest.SourceText(diagnostic.Location), Is.EqualTo(moved));
            Assert.That(diagnostic.AdditionalLocations.Select(MemberDiagnosticsGeneratorTest.SourceText),
                Is.EqualTo(new[] { other }));
            Assert.That(diagnostic.GetMessage(), Is.EqualTo(
                $"Rule for destination member '{moved}' cannot be applied in mapping 'Source -> Destination': " +
                $"the constructor would evaluate this rule before '{other}', reversing the read and 'out' write " +
                "to local 'n'. Affected cases: Create; Update without an existing destination."));
        });
    }

    [TestCase(".Resolve((s, p) => p.HasValue ? new(Auto()) : new(1))", "Update with an existing destination")]
    [TestCase(".Resolve((s, p) => new(Auto()))", "Create; Update without an existing destination; Update with an existing destination")]
    [TestCase(".Resolve((s, p) => { if (p.HasValue) return p.Value; return new(Auto()); })", "Create; Update without an existing destination")]
    [TestCase(".NullDestinationHandling(NullDestinationHandling.Throw)", "Create")]
    public void Reports_only_affected_constructions(string policy, string cases)
    {
        var result = MemberDiagnosticsGeneratorTest.Run(Consumer(Ordinary, policy, ParseFirst));
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics.Select(d => d.Id), Is.EqualTo(new[] { "MORPH0042" }));
        Assert.That(result.MemberDiagnostics.Single().GetMessage(), Does.EndWith($"Affected cases: {cases}."));
    }

    [TestCase(Ordinary, "", ReadFirst)]
    [TestCase("bool ok, int value", "", ParseFirst)]
    [TestCase("int value, bool ok", "", ReadFirst)]
    [TestCase(Ordinary, ".Construct(s => new(123))", ParseFirst)]
    [TestCase(Ordinary, ".ConstructUsing(s => new Destination(123))", ParseFirst)]
    [TestCase(Ordinary, "", "Ok = int.TryParse(s.Text, out n), Value = nameof(n).Length")]
    [TestCase(Ordinary, "", "Ok = int.TryParse(s.Text, out _), Value = n")]
    [TestCase(Ordinary, "", "Ok = true, Value = int.TryParse(s.Text, out n) ? n : 0")]
    [TestCase(Ordinary, "", "Ok = false && int.TryParse(s.Text, out n), Value = n")]
    [TestCase(Ordinary, "", "Ok = int.TryParse(s.Text, out n), Value = int.TryParse(s.Text, out n) ? n : 0")]
    public void Keeps_independent_or_ordered_rules(string parameters, string policy, string rules)
    {
        var result = MemberDiagnosticsGeneratorTest.Run(Consumer(parameters, policy, rules));
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics, Is.Empty);
    }

    [TestCase("Ok = p.HasValue && int.TryParse(s.Text, out n), Value = n")]
    [TestCase("Ok = p.HasValue && int.TryParse(s.Text, out (n)), Value = n")]
    [TestCase("Ok = new Destination(0) { Ok = p.HasValue && int.TryParse(s.Text, out n) }.Ok, Value = n")]
    [TestCase("Ok = new Destination(0) { Ok = int.TryParse(s.Text, out n) }.Ok, Value = p.HasValue ? n : 7")]
    [TestCase("Ok = int.TryParse(s.Text, out n), Value = p.HasValue ? n : 7")]
    [TestCase("Ok = int.TryParse(s.Text, out n), Value = p.HasValue switch { true => n, _ => 7 }")]
    public void Keeps_accesses_that_can_only_coincide_on_reuse(string rules)
    {
        var result = MemberDiagnosticsGeneratorTest.Run(Consumer(Ordinary, "", rules, "(s, p)"));
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics, Is.Empty);
    }

    [Test]
    public void Keeps_a_value_saved_before_the_rules()
    {
        var source = Consumer(Ordinary, "", "Ok = int.TryParse(s.Text, out n), Value = before",
            declaration: "int n = 0; var before = n;");
        var result = MemberDiagnosticsGeneratorTest.Run(source);
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics, Is.Empty);
    }

    [TestCase("var")]
    [TestCase("int")]
    public void Keeps_the_out_declaration_with_a_call_before_the_initializer(string type)
    {
        var source = Consumer(Ordinary, "", "Ok = ok, Value = parsed",
            declaration: $"var ok = int.TryParse(s.Text, out {type} parsed);");
        var result = MemberDiagnosticsGeneratorTest.Run(source);
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics, Is.Empty);
    }

    [TestCase("var")]
    [TestCase("int")]
    public void Reports_a_read_moved_before_an_inline_out_declaration(string type)
    {
        var rules = $"Ok = int.TryParse(s.Text, out {type} n), Value = n";
        var invalid = MemberDiagnosticsGeneratorTest.Run(Consumer(Ordinary, "", rules, declaration: ""));
        Assert.That(invalid.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(invalid.EffectiveDiagnostics.Select(d => d.Id), Is.EqualTo(new[] { "MORPH0042" }));

        var ordered = MemberDiagnosticsGeneratorTest.Run(Consumer("bool ok, int value", "", rules, declaration: ""));
        Assert.That(ordered.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(ordered.EffectiveDiagnostics, Is.Empty);
    }

    [TestCase("", "Ok = c.Operation == MappingOperation.Create && int.TryParse(s.Text, out n), Value = n",
        "Create")]
    [TestCase("", "Ok = int.TryParse(s.Text, out n), Value = c.Operation == MappingOperation.Update ? n : 7",
        "Update without an existing destination")]
    [TestCase(".Resolve((s, p) => new(Auto()))", "Ok = p.HasValue && int.TryParse(s.Text, out n), Value = n",
        "Update with an existing destination")]
    public void Limits_conflicts_to_paths_with_both_accesses(string policy, string rules, string cases)
    {
        var result = MemberDiagnosticsGeneratorTest.Run(Consumer(Ordinary, policy, rules, "(s, p, r, c)"));
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics.Select(d => d.Id), Is.EqualTo(new[] { "MORPH0042" }));
        Assert.That(result.MemberDiagnostics.Single().GetMessage(), Does.EndWith($"Affected cases: {cases}."));
    }

    private static string Consumer(
        string parameters, string policy, string rules, string lambda = "s", string declaration = "int n = 0;") =>
        // lang=c#
$$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;
using Morphant.Context;

public sealed class Source { public string Text => "17"; }
public sealed class Destination
{
    public Destination({{parameters}}) { }
    public int Value { get; set; }
    public bool Ok { get; set; }
}

[MorphantMapper]
public partial class Mapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, Destination>()
            {{policy}}.Members({{lambda}} =>
            {
                {{declaration}}
                return new() { {{rules}} };
            });
}
""";
}
