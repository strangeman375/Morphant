namespace Morphant.Generator.UnitTests.MappingSettingsDiagnosticsTests;

[TestFixture]
internal sealed class ApplicabilityTests
{
    [TestCase("Update", ".NullDestinationHandling(NullDestinationHandling.Throw)",
        ".Resolve((s, p) => { if (!p.HasValue) return new(ByConvention()); return p.Value; })", true)]
    [TestCase("Update", ".NullDestinationHandling(NullDestinationHandling.Throw)",
        ".Resolve((s, p) => { if (p.HasValue) return new(ByConvention()); return new(5); })", false)]
    [TestCase("Update", "", ".Resolve((s, p) => { if (!p.HasValue) return new(ByConvention()); return p.Value; })", false)]
    [TestCase("Create", "", ".Resolve((s, p) => { if (p.HasValue) return new(ByConvention()); return new(5); })", true)]
    [TestCase("Create", "", ".Construct((s, c) => { if (c.Operation == MappingOperation.Update) return new(ByConvention()); return new(5); })", true)]
    [TestCase("Update", "", ".Construct((s, c) => { if (c.Operation == MappingOperation.Update) return new(ByConvention()); return new(5); })", false)]
    [TestCase("Create", "", ".Construct(s => { if (s.Id > 0) return new(ByConvention()); return new(5); })", false)]
    [TestCase("Create", "", ".Resolve((s, p) => { if (p.TryGetValue(out var child)) return new(ByConvention()); return new(5); })", true)]
    [TestCase("Create", "", ".Resolve((s, p) => { if (p.HasValue) return new(ByConvention()); return new(ByConvention()); })", false)]
    [TestCase("Update", ".NullDestinationHandling(NullDestinationHandling.Throw)",
        ".Resolve((s, p) => { if (!p.HasValue) return new((ByConvention())); return p.Value; })", true)]
    public void Constructor_selection_needs_a_reachable_convention_branch(
        string mode, string handling, string policy, bool inapplicable)
    {
        var source = $$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;
using Morphant.Context;
public sealed class Source { public int Id => 9; }
public sealed class Destination { public Destination(int id) { } }
[MorphantMapper]
public partial class Mapper : TypeMapper
{
    protected override void Configure(MapperBuilder b) =>
        b.Map<Source, Destination>(MappingMode.{{mode}}){{handling}}
            .ConstructorSelection(ConstructorSelection.Single){{policy}};
}
""";
        var result = MappingSettingsDiagnosticsGeneratorTest.Run(source);
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        if (inapplicable)
        {
            var diagnostic = result.EffectiveDiagnostics.Single();
            Assert.That(diagnostic.Id, Is.EqualTo("MORPH0023"));
            Assert.That(MappingSettingsDiagnosticsGeneratorTest.SourceText(diagnostic.Location),
                Is.EqualTo("ConstructorSelection"));

            var corrected = source.Replace(".ConstructorSelection(ConstructorSelection.Single)", "");
            var restored = MappingSettingsDiagnosticsGeneratorTest.Run(corrected, driver: result.Driver);
            Assert.That(restored.CompilerWarningsAndErrors, Is.Empty);
            Assert.That(restored.EffectiveDiagnostics, Is.Empty);
            Assert.That(Sources(restored), Is.EqualTo(Sources(MappingSettingsDiagnosticsGeneratorTest.Run(corrected))));
            var repeated = MappingSettingsDiagnosticsGeneratorTest.Run(source, driver: restored.Driver);
            Assert.That(repeated.EffectiveDiagnostics.Single().Id, Is.EqualTo("MORPH0023"));
            Assert.That(Sources(repeated), Is.EqualTo(Sources(result)));
        }
        else
            Assert.That(result.EffectiveDiagnostics, Is.Empty);

        static (string, string)[] Sources(MappingSettingsDiagnosticsGeneratorResult run) =>
            run.GeneratedSources.OrderBy(g => g.HintName, StringComparer.Ordinal)
                .Select(g => (g.HintName, g.SourceText.ToString())).ToArray();
    }

    [Test]
    public void Every_explicit_non_mode_setting_is_inapplicable_to_local_Convert()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase
{
    public sealed class Source { }
    public sealed class Destination { }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>(MappingMode.Create)
                .NullSourceHandling(NullSourceHandling.Default)
                .NullDestinationHandling(NullDestinationHandling.Throw)
                .ConstructorSelection((ConstructorSelection)int.MaxValue)
                .MemberSelection(MemberSelection.Auto)
                .Flattening(Flattening.None)
                .UnmappedMemberValidation(UnmappedMemberValidation.Strict)
                .Convert(source => new Destination());
    }
}
""";

        var result = MappingSettingsDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(
                result.Diagnostics.Select(static diagnostic => diagnostic.Id),
                Is.EqualTo(Enumerable.Repeat("MORPH0023", 6)));
            Assert.That(
                result.Diagnostics.Select(diagnostic =>
                    MappingSettingsDiagnosticsGeneratorTest.SourceText(
                        diagnostic.Location)),
                Is.EqualTo(new[]
                {
                    "ConstructorSelection",
                    "Flattening",
                    "MemberSelection",
                    "NullDestinationHandling",
                    "NullSourceHandling",
                    "UnmappedMemberValidation"
                }));
            Assert.That(
                result.Diagnostics.SelectMany(static diagnostic =>
                    diagnostic.AdditionalLocations).Select(location =>
                    MappingSettingsDiagnosticsGeneratorTest.SourceText(
                        location)),
                Is.EqualTo(Enumerable.Repeat("Convert", 6)));
            Assert.That(
                result.Diagnostics.Select(static diagnostic =>
                    diagnostic.GetMessage()),
                Has.All.Contain("a Convert mapping"));
            Assert.That(
                result.Diagnostics.Select(static diagnostic =>
                    diagnostic.GetMessage()),
                Has.All.Contain(
                    "TestCase.Source -> TestCase.Destination"));
            Assert.That(
                result.Diagnostics.Select(static diagnostic =>
                    diagnostic.GetMessage()),
                Has.All.Contain("TestCase.TestMapper"));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Explicit_ConstructorSelection_is_inapplicable_without_structured_construction_surface()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase
{
    public sealed class Source { }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, int>()
                .ConstructorSelection(ConstructorSelection.Default);
    }
}
""";

        var result = MappingSettingsDiagnosticsGeneratorTest.Run(source);
        var diagnostic = result.Diagnostics.Single();

        Assert.Multiple(() =>
        {
            Assert.That(diagnostic.Id, Is.EqualTo("MORPH0023"));
            Assert.That(
                MappingSettingsDiagnosticsGeneratorTest.SourceText(
                    diagnostic.Location),
                Is.EqualTo("ConstructorSelection"));
            Assert.That(
                MappingSettingsDiagnosticsGeneratorTest.SourceText(
                    diagnostic.AdditionalLocations.Single()),
                Is.EqualTo("int"));
            Assert.That(
                diagnostic.GetMessage(),
                Is.EqualTo(
                    "Setting 'ConstructorSelection' does not apply to this " +
                    "destination type for mapping 'TestCase.Source -> int' " +
                    "in mapper 'TestCase.TestMapper'."));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Root_settings_are_harmless_no_ops_for_manual_and_opaque_pairs()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase
{
    public sealed class SourceA { }
    public sealed class DestinationA { }
    public sealed class SourceB { }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            var invalidConstructor = ConstructorSelection.Greediest;

            builder.ConstructorSelection(invalidConstructor);

            builder.Map<SourceA, DestinationA>()
                .Convert(source => new DestinationA());
            builder.Map<SourceB, int>();
        }
    }
}
""";

        var result = MappingSettingsDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(result.Diagnostics, Is.Empty);
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void ConstructorSelection_distinguishes_invalid_values_from_unavailable_selection()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase
{
    public sealed class Source { }
    public sealed class ExplicitDestination { }
    public sealed class RuntimeDestination { }
    public sealed class ConventionDestination { }
    public sealed class ByConventionDestination
    {
        public ByConventionDestination(int id) { }
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            var invalid = ConstructorSelection.Greediest;

            builder.Map<Source, ExplicitDestination>()
                .ConstructorSelection(invalid)
                .Construct(source => new());

            builder.Map<Source, RuntimeDestination>()
                .ConstructorSelection(invalid)
                .ConstructUsing(source => new RuntimeDestination());

            builder.Map<Source, ConventionDestination>()
                .ConstructorSelection(invalid);

            builder.Map<Source, ByConventionDestination>()
                .ConstructorSelection(invalid)
                .Construct(source => new(ByConvention()));
        }
    }
}
""";

        var result = MappingSettingsDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(
                result.Diagnostics.Select(static diagnostic => diagnostic.Id),
                Is.EqualTo(new[] { "MORPH0021", "MORPH0021", "MORPH0023", "MORPH0023" }));
            Assert.That(
                result.Diagnostics.Select(diagnostic =>
                    MappingSettingsDiagnosticsGeneratorTest.Line(
                        diagnostic.Location)),
                Is.EqualTo(new[] { 33, 36, 25, 29 }));
            Assert.That(
                result.Diagnostics.Select(diagnostic =>
                    MappingSettingsDiagnosticsGeneratorTest.SourceText(
                        diagnostic.Location)),
                Is.EqualTo(new[] { "invalid", "invalid", "ConstructorSelection", "ConstructorSelection" }));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void NullDestinationHandling_requires_Update_but_other_declarative_settings_do_not()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase
{
    public sealed class Source { }
    public sealed class CreateOnlyDestination { }
    public sealed class UpdateDestination { }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            var invalidNullDestination = NullDestinationHandling.Create;
            var invalidMemberSelection = MemberSelection.Auto;

            builder.Map<Source, CreateOnlyDestination>(MappingMode.Create)
                .NullDestinationHandling(invalidNullDestination)
                .MemberSelection(invalidMemberSelection);

            builder.Map<Source, UpdateDestination>(MappingMode.Update)
                .NullDestinationHandling(invalidNullDestination);
        }
    }
}
""";

        var result = MappingSettingsDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(
                result.Diagnostics.Select(static diagnostic =>
                    diagnostic.GetMessage()),
                Is.EqualTo(new[]
                {
                    "Setting 'MemberSelection' must be a supported " +
                    "compile-time constant.",
                    "Setting 'NullDestinationHandling' must be a " +
                    "supported compile-time constant.",
                    "Setting 'NullDestinationHandling' does not apply to a mapping with Update disabled " +
                    "for mapping 'TestCase.Source -> TestCase.CreateOnlyDestination' in mapper 'TestCase.TestMapper'."
                }));
            Assert.That(
                result.Diagnostics.Select(diagnostic =>
                    MappingSettingsDiagnosticsGeneratorTest.SourceText(
                        diagnostic.Location)),
                Is.EqualTo(new[]
                {
                    "invalidMemberSelection",
                    "invalidNullDestination",
                    "NullDestinationHandling"
                }));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [TestCase(".Construct(s => new())", "ConstructorSelection")]
    [TestCase(".Resolve((s, previous) => new())", "ConstructorSelection")]
    [TestCase(".ConstructUsing(s => new Destination())", "ConstructorSelection")]
    [TestCase(".ResolveUsing((s, previous) => new Destination())", "ConstructorSelection")]
    [TestCase(".NullDestinationHandling(NullDestinationHandling.Default)", "NullDestinationHandling")]
    public void Explicit_settings_require_a_supported_operation(string rule, string name)
    {
        var selection = name == "ConstructorSelection"
            ? ".ConstructorSelection(ConstructorSelection.Default)" : "";
        var source = $$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;
public sealed class Source { }
public sealed class Destination { }
[MorphantMapper]
public partial class Mapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        builder.MappingMode(MappingMode.Create);
        builder.Map<Source, Destination>(){{selection}}{{rule}};
    }
}
""";
        var result = MappingSettingsDiagnosticsGeneratorTest.Run(source);
        var diagnostic = result.Diagnostics.Single();
        Assert.That(diagnostic.Id, Is.EqualTo("MORPH0023"));
        Assert.That(MappingSettingsDiagnosticsGeneratorTest.SourceText(diagnostic.Location), Is.EqualTo(name));
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
    }

    [Test]
    public void Invalid_MappingMode_suppresses_dependent_value_diagnostics()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase
{
    public sealed class Source { }
    public sealed class Destination { }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            var invalidMode = MappingMode.Create;
            var invalidMembers = MemberSelection.Auto;

            builder.Map<Source, Destination>(invalidMode)
                .MemberSelection(invalidMembers);
        }
    }
}
""";

        var result = MappingSettingsDiagnosticsGeneratorTest.Run(source);
        var diagnostic = result.Diagnostics.Single();

        Assert.Multiple(() =>
        {
            Assert.That(diagnostic.Id, Is.EqualTo("MORPH0021"));
            Assert.That(
                MappingSettingsDiagnosticsGeneratorTest.SourceText(
                    diagnostic.Location),
                Is.EqualTo("invalidMode"));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Mixed_manual_and_declarative_plan_keeps_only_mapping_mode_ownership()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase
{
    public sealed class Source { }
    public sealed class Destination { }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            var invalidMode = MappingMode.Create;
            var invalidMembers = MemberSelection.Auto;

            builder.Map<Source, Destination>(invalidMode)
                .MemberSelection(invalidMembers)
                .Construct(source => new())
                .Convert(source => new Destination());
        }
    }
}
""";

        var result = MappingSettingsDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(
                result.Diagnostics.Select(static diagnostic => diagnostic.Id),
                Is.EqualTo(new[] { "MORPH0020", "MORPH0021" }));
            Assert.That(
                MappingSettingsDiagnosticsGeneratorTest.SourceText(
                    result.Diagnostics[1].Location),
                Is.EqualTo("invalidMode"));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }
}
