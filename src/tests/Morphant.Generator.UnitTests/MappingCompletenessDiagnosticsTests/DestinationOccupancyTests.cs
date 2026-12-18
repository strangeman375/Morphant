namespace Morphant.Generator.UnitTests.MappingCompletenessDiagnosticsTests;

using Microsoft.CodeAnalysis.CSharp;

[TestFixture]
internal sealed class DestinationOccupancyTests
{
    [Test]
    public void Counts_convention_Auto_Value_and_member_Ignore_rules()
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
        public int Conventional { get; set; }
        public int Automatic { get; set; }
        public int Explicit { get; set; }
        public int Unused { get; set; }
    }

    public sealed class Destination
    {
        public int Conventional { get; set; }
        public int Automatic { get; set; }
        public int Explicit { get; set; }
        public int Ignored { get; set; }
        public int Unmapped { get; set; }
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .UnmappedMemberValidation(UnmappedMemberValidation.Strict)
                .Members(source => new()
                {
                    Automatic = Auto(),
                    Explicit = Value(source.Explicit),
                    Ignored = Ignore()
                });
    }
}
""";

        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(
                result.CompletenessDiagnostics.Select(static diagnostic =>
                    diagnostic.Id),
                Is.EqualTo(new[] { "MORPH0047", "MORPH0048" }));
            Assert.That(
                result.CompletenessDiagnostics[0].GetMessage(),
                Does.Contain("TestCase.Source.Unused"));
            Assert.That(
                result.CompletenessDiagnostics[1].GetMessage(),
                Does.Contain("TestCase.Destination.Unmapped"));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Ignoring_a_parameter_covers_a_get_only_member_but_omission_does_not()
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
        public int Id { get; set; }
    }

    public sealed class OmittedDestination
    {
        public OmittedDestination(
            int id,
            string optional = "",
            params int[] rest)
        {
            Id = id;
            Optional = optional;
            Rest = rest;
        }

        public int Id { get; }
        public string Optional { get; }
        public int[] Rest { get; }
    }

    public sealed class IgnoredDestination
    {
        public IgnoredDestination(
            int id,
            string optional = "",
            params int[] rest)
        {
            Id = id;
            Optional = optional;
            Rest = rest;
        }

        public int Id { get; }
        public string Optional { get; }
        public int[] Rest { get; }
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<Source, OmittedDestination>()
                .UnmappedMemberValidation(
                    UnmappedMemberValidation.Destination);

            builder.Map<Source, IgnoredDestination>()
                .UnmappedMemberValidation(
                    UnmappedMemberValidation.Destination)
                .Construct(source => new(
                    Auto(),
                    Ignore(),
                    Ignore()));
        }
    }
}
""";

        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(
                result.CompletenessDiagnostics.Length,
                Is.EqualTo(2));
            Assert.That(
                result.CompletenessDiagnostics.Select(static diagnostic =>
                    diagnostic.GetMessage()),
                Is.EqualTo(new[]
                {
                    "Destination member " +
                    "'TestCase.OmittedDestination.Optional' is not " +
                    "mapped by mapping 'TestCase.Source -> " +
                    "TestCase.OmittedDestination'.",
                    "Destination member " +
                    "'TestCase.OmittedDestination.Rest' is not " +
                    "mapped by mapping 'TestCase.Source -> " +
                    "TestCase.OmittedDestination'."
                }));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [TestCase(".Construct(_ => new(Ignore(), Ignore()))")]
    [TestCase(".Resolve((_, previous) => new(ByConvention(), new() { child = Ignore(), name = Ignore() }))")]
    public void A_read_only_update_target_cannot_be_ignored_independently_but_an_init_property_can(
        string construction)
    {
        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;

public sealed class Source { }
public sealed class Child { public int Id { get; set; } }
public sealed class Destination
{
    public Destination(Child? child = null, string name = "") { Child = child; Name = name; }
    public Child? Child { get; }
    public string Name { get; init; }
}

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, Destination>()
            .UnmappedMemberValidation(UnmappedMemberValidation.Destination)
            .MemberSelection(MemberSelection.Explicit)
            {{construction}};
}
""";
        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(source);
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics.Select(diagnostic => diagnostic.Id),
            Is.EqualTo(new[] { "MORPH0048" }));
        Assert.That(result.CompletenessDiagnostics.Single().GetMessage(), Does.Contain("Destination.Name"));
    }

    [TestCase("Destination")]
    [TestCase("Destination?")]
    public void Destination_validation_checks_struct_members_without_constructor_parameters(
        string destination)
    {
        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;

public sealed class Source { public int Id => 42; }
public struct Destination
{
    public int Id { get; set; }
    public int Other { get; set; }
}

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, {{destination}}>()
            .UnmappedMemberValidation(UnmappedMemberValidation.Destination);
}
""";
        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(source);
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        var diagnostic = result.EffectiveDiagnostics.Single();
        Assert.That(diagnostic.Id, Is.EqualTo("MORPH0048"));
        Assert.That(diagnostic.GetMessage(), Is.EqualTo(
            $"Destination member 'Destination.Other' is not mapped by mapping 'Source -> {destination}'."));
        Assert.That(MappingCompletenessDiagnosticsGeneratorTest.SourceText(diagnostic.Location),
            Is.EqualTo(destination));
        Assert.That(MappingCompletenessDiagnosticsGeneratorTest.SourceText(diagnostic.AdditionalLocations.Single()),
            Is.EqualTo("Other"));
    }

    [TestCase("Destination")]
    [TestCase("Destination?")]
    public void Ignoring_struct_parameters_covers_only_members_without_a_writable_rule(
        string destination)
    {
        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;

public sealed class Source { }
public struct Destination
{
    public Destination(int id, string name = "", string note = "")
    {
        Id = id;
        Name = name;
        Note = note;
        Other = 0;
    }

    public int Id { get; }
    public string Name { get; set; }
    public string Note { get; }
    public int Other;
}

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, {{destination}}>()
            .UnmappedMemberValidation(UnmappedMemberValidation.Strict)
            .MemberSelection(MemberSelection.Explicit)
            .Construct(_ => new(1, Ignore(), Ignore()));
}
""";
        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(source);
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics.Select(diagnostic => diagnostic.Id),
            Is.EqualTo(new[] { "MORPH0048", "MORPH0048" }));
        Assert.That(result.CompletenessDiagnostics.Select(diagnostic => diagnostic.GetMessage()),
            Is.EqualTo(new[]
            {
                $"Destination member 'Destination.Name' is not mapped by mapping 'Source -> {destination}'.",
                $"Destination member 'Destination.Other' is not mapped by mapping 'Source -> {destination}'."
            }));
        Assert.That(result.CompletenessDiagnostics.Select(diagnostic =>
                MappingCompletenessDiagnosticsGeneratorTest.SourceText(diagnostic.Location)),
            Is.All.EqualTo(destination));
    }

    [TestCase("Destination", "Auto()", "ByConvention()")]
    [TestCase("(int Id, string? Name)", "1, Auto()", "ByConvention(), new() { Id = 1 }")]
    public void Only_explicit_Auto_reads_the_source_when_the_member_is_ignored(
        string destination, string request, string implicitArguments)
    {
        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;

public sealed class Source { public string Name => "unused"; }
public sealed class Destination
{
    public Destination(string name = "") => Name = name;
    public string Name { get; set; }
}

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, {{destination}}>()
            .UnmappedMemberValidation(UnmappedMemberValidation.Strict)
            .Construct(_ => new({{implicitArguments}}))
            .Members(_ => new() { Name = Ignore() });
}
""";
        var mappedSource = source.Replace(implicitArguments, request);
        var mapped = MappingCompletenessDiagnosticsGeneratorTest.Run(mappedSource);
        var ignored = MappingCompletenessDiagnosticsGeneratorTest.Run(source, driver: mapped.Driver);
        var restored = MappingCompletenessDiagnosticsGeneratorTest.Run(mappedSource, driver: ignored.Driver);

        Assert.That(mapped.EffectiveDiagnostics, Is.Empty);
        Assert.That(mapped.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(ignored.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(ignored.EffectiveDiagnostics.Select(diagnostic => diagnostic.Id),
            Is.EqualTo(new[] { "MORPH0047" }));
        Assert.That(ignored.CompletenessDiagnostics.Single().GetMessage(), Does.Contain("Source.Name"));
        Assert.That(restored.EffectiveDiagnostics, Is.Empty);
        Assert.That(restored.CompilerWarningsAndErrors, Is.Empty);
    }

    [Test]
    public void Create_only_init_rule_occupies_the_pair_wide_member()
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
        public int Value { get; set; }
    }

    public sealed class Destination
    {
        public int Value { get; init; }
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .UnmappedMemberValidation(UnmappedMemberValidation.Strict)
                .Members(source => new() { Value = source.Value });
    }
}
""";

        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(result.CompletenessDiagnostics, Is.Empty);
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void SetsRequiredMembers_and_initializer_do_not_imply_occupancy()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using System.Diagnostics.CodeAnalysis;
using Morphant;

namespace TestCase
{
    public sealed class Source { }

    public sealed class Destination
    {
        [SetsRequiredMembers]
        public Destination() { }

        public required int Required { get; init; }
        public int Initialized { get; set; } = 42;
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .MemberSelection(MemberSelection.Explicit)
                .UnmappedMemberValidation(
                    UnmappedMemberValidation.Destination);
    }
}
""";

        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(
            source,
            languageVersion: LanguageVersion.CSharp11);

        Assert.Multiple(() =>
        {
            Assert.That(
                result.CompletenessDiagnostics.Count(static diagnostic =>
                    diagnostic.GetMessage().Contains(
                        "TestCase.Destination.Required",
                        StringComparison.Ordinal)),
                Is.EqualTo(1));
            Assert.That(
                result.CompletenessDiagnostics.Count(static diagnostic =>
                    diagnostic.GetMessage().Contains(
                        "TestCase.Destination.Initialized",
                        StringComparison.Ordinal)),
                Is.EqualTo(1));
            Assert.That(
                result.EffectiveDiagnostics.Any(static diagnostic =>
                    diagnostic.Id == "MORPH0041"),
                Is.False);
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Creation_only_rule_does_not_occupy_an_update_only_pair()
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
        public int Value { get; set; }
    }

    public sealed class Destination
    {
        public int Value { get; init; }
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.MappingMode(MappingMode.Update);
            builder.NullDestinationHandling(NullDestinationHandling.Throw);
            builder.Map<Source, Destination>()
                .MemberSelection(MemberSelection.Explicit)
                .UnmappedMemberValidation(UnmappedMemberValidation.Strict)
                .Members(source => new() { Value = source.Value });
        }
    }
}
""";

        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(
                result.CompletenessDiagnostics.Select(static diagnostic =>
                    diagnostic.Id),
                Is.EqualTo(new[] { "MORPH0047", "MORPH0048" }));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }
}
