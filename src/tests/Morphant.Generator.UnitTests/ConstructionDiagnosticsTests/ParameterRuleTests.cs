namespace Morphant.Generator.UnitTests.ConstructionDiagnosticsTests;

[TestFixture]
internal sealed class ParameterRuleTests
{
    [Test]
    public void Omitting_an_optional_argument_cannot_silently_change_the_overload()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591
using Morphant;
public sealed class Source { public string Name => "value"; }
public sealed class Destination
{
    public Destination() { }
    public Destination(string name = "initial") => Name = name;
    public string Name { get; set; } = "";
}

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, Destination>()
            .Construct(_ => new(Ignore()))
            .Members(_ => new() { Name = Ignore() });
}
""";
        var result = ConstructionDiagnosticsGeneratorTest.Run(source);
        var diagnostic = result.EffectiveDiagnostics.Single();
        Assert.That(diagnostic.Id, Is.EqualTo("MORPH0037"));
        Assert.That(ConstructionDiagnosticsGeneratorTest.SourceText(diagnostic.Location), Is.EqualTo("Ignore"));
        Assert.That(diagnostic.GetMessage(),
            Does.EndWith("omitting this argument does not bind to constructor 'Destination(string name)'."));
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
    }

    [TestCase("Construct(s")]
    [TestCase("Resolve((s, _)")]
    public void Explicit_Auto_keeps_the_overload_and_omissions_report_the_affected_call(string callback)
    {
        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;
public sealed class Source { public int Id => 1; public string Name => "value"; }
public sealed class Destination
{
    public Destination(int id) { }
    public Destination(int id, string name = "initial", int count = 0) => Name = name;
    public string Name { get; set; } = "";
}

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, Destination>()
            .{{callback}} => new(s.Id, Auto()))
            .Members(_ => new() { Name = Ignore() });
}
""";
        var valid = ConstructionDiagnosticsGeneratorTest.Run(source);
        var single = ConstructionDiagnosticsGeneratorTest.Run(
            source.Replace("Auto()", "Ignore()"), driver: valid.Driver);
        var multiple = ConstructionDiagnosticsGeneratorTest.Run(
            source.Replace("Auto()", "Ignore(), Ignore()"), driver: single.Driver);
        var restored = ConstructionDiagnosticsGeneratorTest.Run(source, driver: multiple.Driver);

        foreach (var run in new[] { valid, single, multiple, restored })
            Assert.That(run.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(valid.EffectiveDiagnostics, Is.Empty);
        Assert.That(restored.EffectiveDiagnostics, Is.Empty);
        Check(single, "Ignore");
        Check(multiple, "new(s.Id, Ignore(), Ignore())");

        static void Check(ConstructionDiagnosticsGeneratorResult run, string location)
        {
            var error = run.EffectiveDiagnostics.Single();
            Assert.That(error.Id, Is.EqualTo("MORPH0037"));
            Assert.That(ConstructionDiagnosticsGeneratorTest.SourceText(error.Location), Is.EqualTo(location));
            Assert.That(error.GetMessage(), Does.Contain("does not bind to constructor 'Destination(int id, string name, int count)'"));
        }
    }

    [TestCase("Destination", "Name", "new(Auto())")]
    [TestCase("Destination", "Name", "new(ByConvention(), new() { name = Auto() })")]
    [TestCase("(int Id, string? Name)", "Name", "new(1, Auto())")]
    [TestCase("System.Tuple<int, string?>", "Item2", "new(1, Auto())")]
    [TestCase("(int, string?)", "Item2", "new(1, Auto())")]
    public void Ignoring_the_member_does_not_make_an_explicit_request_optional(
        string destination, string member, string construction)
    {
        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;
public sealed class Source { public string Item2 => "no positional conventions"; }
public sealed class Destination
{
    public Destination(string name = "initial") => Name = name;
    public string Name { get; set; }
}

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, {{destination}}>()
            .Construct(_ => {{construction}})
            .Members(_ => new() { {{member}} = Ignore() });
}
""";
        var result = ConstructionDiagnosticsGeneratorTest.Run(source);
        var diagnostic = result.EffectiveDiagnostics.Single();
        Assert.That(diagnostic.Id, Is.EqualTo("MORPH0037"));
        Assert.That(ConstructionDiagnosticsGeneratorTest.SourceText(diagnostic.Location), Is.EqualTo("Auto"));
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
    }

    [Test]
    public void Reports_precise_explicit_and_ByConvention_rule_failures()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase
{
    public sealed class Source
    {
        public int Value { get; init; }
        public string Text { get; init; } = string.Empty;
    }

    public sealed class AAuto
    {
        public AAuto(int missing) { }
    }

    public sealed class BIgnore
    {
        public BIgnore(int value) { }
    }

    public sealed class CMissingParameter
    {
        public CMissingParameter() { }
        public CMissingParameter(int value) { }
    }

    public sealed class DTypedMarker
    {
        public DTypedMarker(object value) { }
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<Source, AAuto>()
                .Construct(source => new(Auto()));
            builder.Map<Source, BIgnore>()
                .Construct(source => new(Ignore()));
            builder.Map<Source, CMissingParameter>()
                .ConstructorSelection(ConstructorSelection.Parameterless)
                .Construct(source => new(
                    ByConvention(),
                    new() { value = source.Value }));
            builder.Map<Source, DTypedMarker>()
                .Construct(source => new(Value<string>(source.Text)));
        }
    }
}
""";

        var result = ConstructionDiagnosticsGeneratorTest.Run(source);
        var diagnostics = result.ConstructionDiagnostics;

        Assert.Multiple(() =>
        {
            Assert.That(
                diagnostics.Select(static diagnostic => diagnostic.Id),
                Is.EqualTo(Enumerable.Repeat("MORPH0037", 4)));
            Assert.That(
                diagnostics.Select(diagnostic =>
                    ConstructionDiagnosticsGeneratorTest.SourceText(
                        diagnostic.Location)),
                Is.EqualTo(new[]
                {
                    "Auto",
                    "Ignore",
                    "value",
                    "Value"
                }));
            Assert.That(
                diagnostics.Select(static diagnostic =>
                    diagnostic.GetMessage()),
                Has.Exactly(1).Contains(
                    "Auto could not find exactly one compatible source " +
                    "member"));
            Assert.That(
                diagnostics.Select(static diagnostic =>
                    diagnostic.GetMessage()),
                Has.Exactly(1).Contains(
                    "Ignore can only omit an optional or params parameter"));
            Assert.That(
                diagnostics.Select(static diagnostic =>
                    diagnostic.GetMessage()),
                Has.Exactly(1).Contains(
                    "selected constructor " +
                    "'TestCase.CMissingParameter()' does not declare " +
                    "this parameter"));
            Assert.That(
                diagnostics.Select(static diagnostic =>
                    diagnostic.GetMessage()),
                Has.Exactly(1).Contains(
                    "specified type 'string' does not match " +
                    "parameter type 'object'"));
            Assert.That(
                diagnostics.Select(static diagnostic =>
                    diagnostic.AdditionalLocations.Count),
                Is.All.EqualTo(1));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Keeps_compiler_binding_errors_and_valid_rules_outside_MORPH0037()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase
{
    public sealed class Source
    {
        public int Value { get; init; }
    }

    public sealed class ValidDestination
    {
        public ValidDestination(int value, string label = "", params int[] rest)
        {
        }
    }

    public sealed class InvalidDestination
    {
        public InvalidDestination(int value) { }
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<Source, ValidDestination>()
                .Construct(source => new(
                    Value(source.Value),
                    Ignore(),
                    Ignore()));
            builder.Map<Source, InvalidDestination>()
                .Construct(source => new(MissingValue));
        }
    }
}
""";

        var result = ConstructionDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(result.ConstructionDiagnostics, Is.Empty);
            Assert.That(
                result.CompilerWarningsAndErrors.Select(static diagnostic =>
                    diagnostic.Id),
                Does.Contain("CS0103"));
        });
    }
}
