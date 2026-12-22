namespace Morphant.Generator.UnitTests.MappingSettingsDiagnosticsTests;

[TestFixture]
internal sealed class CSharpValueTests
{
    [TestCase("MappingMode(MappingMode.Default)")]
    [TestCase("MappingMode(MappingMode.Create)")]
    [TestCase("MappingMode(MappingMode.Update)")]
    [TestCase("MappingMode(MappingMode.CreateAndUpdate)")]
    [TestCase("MappingMode(Combined)")]
    [TestCase("NullSourceHandling(NullSourceHandling.Default)")]
    [TestCase("NullSourceHandling(NullSourceHandling.ReturnNull)")]
    [TestCase("NullSourceHandling(NullSourceHandling.ReturnDestination)")]
    [TestCase("NullSourceHandling(NullSourceHandling.Throw)")]
    [TestCase("NullDestinationHandling(NullDestinationHandling.Default)")]
    [TestCase("NullDestinationHandling(NullDestinationHandling.Create)")]
    [TestCase("NullDestinationHandling(NullDestinationHandling.Throw)")]
    [TestCase("ConstructorSelection(ConstructorSelection.Default)")]
    [TestCase("ConstructorSelection(ConstructorSelection.Explicit)")]
    [TestCase("ConstructorSelection(ConstructorSelection.Parameterless)")]
    [TestCase("ConstructorSelection(ConstructorSelection.Single)")]
    [TestCase("ConstructorSelection(ConstructorSelection.Unambiguous)")]
    [TestCase("ConstructorSelection(ConstructorSelection.Greediest)")]
    [TestCase("ConstructorSelection(ConstructorSelection.Largest)")]
    [TestCase("MemberSelection(MemberSelection.Default)")]
    [TestCase("MemberSelection(MemberSelection.Auto)")]
    [TestCase("MemberSelection(MemberSelection.Explicit)")]
    [TestCase("Flattening(Flattening.Default)")]
    [TestCase("Flattening(Flattening.Auto)")]
    [TestCase("Flattening(Flattening.None)")]
    [TestCase("UnmappedMemberValidation(UnmappedMemberValidation.Default)")]
    [TestCase("UnmappedMemberValidation(UnmappedMemberValidation.None)")]
    [TestCase("UnmappedMemberValidation(UnmappedMemberValidation.Source)")]
    [TestCase("UnmappedMemberValidation(UnmappedMemberValidation.Destination)")]
    [TestCase("UnmappedMemberValidation(UnmappedMemberValidation.Strict)")]
    public void Accepts_each_declared_value_and_mapping_mode_combination(string call)
    {
        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591

using Morphant;
using System;

namespace TestCase
{
    public sealed class Source { }
    public sealed class Destination { }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        private const MappingMode Combined =
            MappingMode.Create | MappingMode.Update;

        protected override void Configure(MapperBuilder builder)
        {
            builder.{{call}};

            builder.Map<Source, Destination>(Combined)
                .ConstructorSelection(ConstructorSelection.Unambiguous);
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
    public void Reports_each_effective_nonconstant_or_unknown_value()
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
    public sealed class Destination1 { }
    public sealed class Destination2 { }
    public sealed class Destination3 { }
    public sealed class Destination4 { }
    public sealed class Destination5 { }
    public sealed class Destination6 { }
    public sealed class Destination7 { }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            var mode = MappingMode.Create;
            var nullSource = NullSourceHandling.Throw;
            var nullDestination = NullDestinationHandling.Throw;
            var constructor = ConstructorSelection.Greediest;
            var members = MemberSelection.Explicit;
            var flattening = Flattening.None;
            var unmapped = UnmappedMemberValidation.Strict;

            builder.Map<Source, Destination1>(mode);
            builder.Map<Source, Destination2>()
                .NullSourceHandling(nullSource);
            builder.Map<Source, Destination3>()
                .NullDestinationHandling(nullDestination);
            builder.Map<Source, Destination4>()
                .ConstructorSelection(constructor);
            builder.Map<Source, Destination5>()
                .MemberSelection(members);
            builder.Map<Source, Destination6>()
                .Flattening(flattening);
            builder.Map<Source, Destination7>()
                .UnmappedMemberValidation(unmapped);
        }
    }
}
""";

        var result = MappingSettingsDiagnosticsGeneratorTest.Run(source);
        var diagnostics = result.Diagnostics;

        Assert.Multiple(() =>
        {
            Assert.That(
                diagnostics.Select(static diagnostic => diagnostic.Id),
                Is.EqualTo(Enumerable.Repeat("MORPH0021", 7)));
            Assert.That(
                diagnostics.Select(diagnostic =>
                    MappingSettingsDiagnosticsGeneratorTest.SourceText(
                        diagnostic.Location)),
                Is.EqualTo(new[]
                {
                    "mode",
                    "nullSource",
                    "nullDestination",
                    "constructor",
                    "members",
                    "flattening",
                    "unmapped"
                }));
            Assert.That(
                diagnostics.Select(static diagnostic =>
                    diagnostic.GetMessage()),
                Is.EqualTo(new[]
                {
                    "Setting 'MappingMode' must be a supported " +
                    "compile-time constant.",
                    "Setting 'NullSourceHandling' must be a " +
                    "supported compile-time constant.",
                    "Setting 'NullDestinationHandling' must be a " +
                    "supported compile-time constant.",
                    "Setting 'ConstructorSelection' must be a " +
                    "supported compile-time constant.",
                    "Setting 'MemberSelection' must be a supported " +
                    "compile-time constant.",
                    "Setting 'Flattening' must be a supported " +
                    "compile-time constant.",
                    "Setting 'UnmappedMemberValidation' must be a " +
                    "supported compile-time constant."
                }));
            Assert.That(diagnostics, Has.All.Property("AdditionalLocations").Empty);
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Reports_negative_and_unknown_constants_for_every_setting()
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
    public sealed class Destination1 { }
    public sealed class Destination2 { }
    public sealed class Destination3 { }
    public sealed class Destination4 { }
    public sealed class Destination5 { }
    public sealed class Destination6 { }
    public sealed class Destination7 { }
    public sealed class Destination8 { }
    public sealed class Destination9 { }
    public sealed class Destination10 { }
    public sealed class Destination11 { }
    public sealed class Destination12 { }
    public sealed class Destination13 { }
    public sealed class Destination14 { }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<Source, Destination1>((MappingMode)(-1));
            builder.Map<Source, Destination2>((MappingMode)4);
            builder.Map<Source, Destination3>()
                .NullSourceHandling((NullSourceHandling)(-1));
            builder.Map<Source, Destination4>()
                .NullSourceHandling((NullSourceHandling)int.MaxValue);
            builder.Map<Source, Destination5>()
                .NullDestinationHandling((NullDestinationHandling)(-1));
            builder.Map<Source, Destination6>()
                .NullDestinationHandling(
                    (NullDestinationHandling)int.MaxValue);
            builder.Map<Source, Destination7>()
                .ConstructorSelection((ConstructorSelection)(-1));
            builder.Map<Source, Destination8>()
                .ConstructorSelection((ConstructorSelection)int.MaxValue);
            builder.Map<Source, Destination9>()
                .MemberSelection((MemberSelection)(-1));
            builder.Map<Source, Destination10>()
                .MemberSelection((MemberSelection)int.MaxValue);
            builder.Map<Source, Destination11>()
                .Flattening((Flattening)(-1));
            builder.Map<Source, Destination12>()
                .Flattening((Flattening)int.MaxValue);
            builder.Map<Source, Destination13>()
                .UnmappedMemberValidation(
                    (UnmappedMemberValidation)(-1));
            builder.Map<Source, Destination14>()
                .UnmappedMemberValidation(
                    (UnmappedMemberValidation)int.MaxValue);
        }
    }
}
""";

        var result = MappingSettingsDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(
                result.Diagnostics.Select(static diagnostic => diagnostic.Id),
                Is.EqualTo(Enumerable.Repeat("MORPH0021", 14)));
            Assert.That(
                result.Diagnostics.Select(static diagnostic =>
                    diagnostic.GetMessage().Split('\'')[1]),
                Is.EqualTo(new[]
                {
                    "MappingMode",
                    "MappingMode",
                    "NullSourceHandling",
                    "NullSourceHandling",
                    "NullDestinationHandling",
                    "NullDestinationHandling",
                    "ConstructorSelection",
                    "ConstructorSelection",
                    "MemberSelection",
                    "MemberSelection",
                    "Flattening",
                    "Flattening",
                    "UnmappedMemberValidation",
                    "UnmappedMemberValidation"
                }));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Identical_repeats_in_a_connected_mapper_point_to_the_first_call_once()
    {
        const string source = """
#nullable enable
#pragma warning disable CS1591
using Morphant;
public abstract class Common : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        builder.MappingMode(MappingMode.Create);
        builder.MappingMode(MappingMode.Create);
        builder.MappingMode(MappingMode.Update);
    }
}
public sealed class Target { }
[MorphantMapper]
public partial class Mapper : Common
{
    protected override void Configure(MapperBuilder builder)
    {
        base.Configure(builder);
        builder.Map<int, Target>(MappingMode.Create);
        builder.Map<string, Target>(MappingMode.Update);
    }
}
""";
        var result = MappingSettingsDiagnosticsGeneratorTest.Run(source);
        Assert.That(result.Diagnostics.Select(d => d.Id), Is.EqualTo(new[] { "MORPH0066", "MORPH0066" }));
        Assert.That(result.Diagnostics.Select(d => MappingSettingsDiagnosticsGeneratorTest.Line(d.Location)),
            Is.EqualTo(new[] { 9, 10 }));
        Assert.That(result.Diagnostics.Select(d => MappingSettingsDiagnosticsGeneratorTest.Line(
            d.AdditionalLocations.Single())), Is.EqualTo(new[] { 8, 8 }));
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
    }

    [Test]
    public void Reports_repeated_defaults_at_mapper_and_mapping_levels()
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
    public sealed class DestinationB { }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            var invalidRoot = MemberSelection.Auto;
            var invalidPair = NullSourceHandling.Throw;

            builder.MemberSelection(invalidRoot);
            builder.MemberSelection(MemberSelection.Default);
            builder.Map<SourceA, DestinationA>();

            builder.Map<SourceB, DestinationB>()
                .NullSourceHandling(invalidPair)
                .NullSourceHandling(NullSourceHandling.Default);
        }
    }
}
""";

        var result = MappingSettingsDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(result.Diagnostics.Select(d => d.Id),
                Is.EqualTo(new[] { "MORPH0066", "MORPH0066" }));
            Assert.That(result.Diagnostics.Select(d =>
                    MappingSettingsDiagnosticsGeneratorTest.SourceText(d.Location)),
                Is.EqualTo(new[] { "MemberSelection", "NullSourceHandling" }));
            Assert.That(result.Diagnostics.Select(d =>
                    MappingSettingsDiagnosticsGeneratorTest.Line(d.AdditionalLocations.Single())),
                Is.EqualTo(new[] { 21, 26 }));
            Assert.That(result.Diagnostics.Select(d =>
                    MappingSettingsDiagnosticsGeneratorTest.Line(d.Location)),
                Is.EqualTo(new[] { 22, 27 }));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Invalid_outer_origin_is_deduplicated()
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
    public sealed class DestinationB { }
    public sealed class SourceC { }
    public sealed class DestinationC { }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            var invalid = MemberSelection.Auto;

            builder.MemberSelection(invalid);

            builder.Map<SourceA, DestinationA>();
            builder.Map<SourceB, DestinationB>();
            builder.Map<SourceC, DestinationC>()
                .MemberSelection(MemberSelection.Auto);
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
                Is.EqualTo("invalid"));
            Assert.That(diagnostic.AdditionalLocations, Is.Empty);
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Compiler_owned_binding_failures_and_same_named_APIs_are_excluded()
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
            builder.MemberSelection(42);
            new OtherBuilder().MemberSelection(global::System.DateTime.Now);
            builder.Map<Source, Destination>();
        }
    }

    public sealed class OtherBuilder
    {
        public OtherBuilder MemberSelection(
            global::System.DateTime value) => this;
    }
}
""";

        var result = MappingSettingsDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(result.Diagnostics, Is.Empty);
            Assert.That(
                result.CompilerWarningsAndErrors.Select(
                    static diagnostic => diagnostic.Id),
                Is.EqualTo(new[] { "CS1503" }));
        });
    }
}
