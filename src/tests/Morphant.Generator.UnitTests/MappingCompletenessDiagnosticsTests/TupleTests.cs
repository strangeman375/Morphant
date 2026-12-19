namespace Morphant.Generator.UnitTests.MappingCompletenessDiagnosticsTests;

[TestFixture]
internal sealed class TupleTests
{
    private const string IgnoreName = ".Construct(source => new(source.Id, Ignore()))";
    private const string ReplaceIgnoringName = ".Resolve((source, previous) => new(source.Id, Ignore()))";

    [TestCase("Create", IgnoreName)]
    [TestCase("Create", ".MemberSelection(MemberSelection.Explicit)" + IgnoreName)]
    [TestCase("Update", ReplaceIgnoringName)]
    [TestCase("Create", IgnoreName, "(int Id, string? Name)?")]
    [TestCase("Update", ReplaceIgnoringName, "(int Id, string? Name)?")]
    public void Ignored_tuple_argument_leaves_both_names_unmapped(
        string mode, string policy, string tuple = "(int Id, string? Name)")
    {
        var source = NamedTupleSource(mode, policy, tuple);
        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(source);

        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics.Select(diagnostic => diagnostic.Id),
            Is.EqualTo(new[] { "MORPH0047", "MORPH0048" }));
        Assert.That(result.EffectiveDiagnostics.Select(diagnostic =>
            MappingCompletenessDiagnosticsGeneratorTest.SourceText(diagnostic.AdditionalLocations.Single())),
            Is.EqualTo(new[] { "Name", "string? Name" }));
    }

    [TestCase("None")]
    [TestCase("Source", "MORPH0047")]
    [TestCase("Destination", "MORPH0048")]
    public void Ignored_tuple_argument_respects_the_selected_validation(string validation, params string[] expected)
    {
        var source = NamedTupleSource("Create", IgnoreName, validation: validation);
        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(source);

        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics.Select(diagnostic => diagnostic.Id), Is.EqualTo(expected));
    }

    [TestCase("CreateAndUpdate", IgnoreName)]
    [TestCase("Update", ".Resolve((source, previous) => { if (previous.HasValue && source.Id > 0) " +
                        "return previous.Value; return new(source.Id, Ignore()); })")]
    [TestCase("Create", IgnoreName + ".Members(_ => new() { Name = Auto() })")]
    [TestCase("Create", IgnoreName + ".Members(_ => new() { Name = Ignore() })", "MORPH0047")]
    public void Reachable_member_rules_still_count_after_an_ignored_tuple_argument(
        string mode, string policy, params string[] expected)
    {
        var source = NamedTupleSource("Create", IgnoreName);
        var original = MappingCompletenessDiagnosticsGeneratorTest.Run(source);
        var edited = MappingCompletenessDiagnosticsGeneratorTest.Run(
            NamedTupleSource(mode, policy), driver: original.Driver);
        var restored = MappingCompletenessDiagnosticsGeneratorTest.Run(source, driver: edited.Driver);

        Assert.That(original.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(original.EffectiveDiagnostics.Select(diagnostic => diagnostic.Id),
            Is.EqualTo(new[] { "MORPH0047", "MORPH0048" }));
        Assert.That(edited.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(edited.EffectiveDiagnostics.Select(diagnostic => diagnostic.Id), Is.EqualTo(expected));
        Assert.That(restored.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(restored.EffectiveDiagnostics.Select(diagnostic => diagnostic.ToString()),
            Is.EqualTo(original.EffectiveDiagnostics.Select(diagnostic => diagnostic.ToString())));
        Assert.That(restored.TypeMapperSource, Is.EqualTo(original.TypeMapperSource));
    }

    private static string NamedTupleSource(
        string mode, string policy, string tuple = "(int Id, string? Name)", string validation = "Strict") =>
        // lang=c#
$$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;

public sealed class Source
{
    public int Id => 42;
    public string Name => "source";
}

[MorphantMapper]
public partial class Mapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, {{tuple}}>(MappingMode.{{mode}})
            .UnmappedMemberValidation(UnmappedMemberValidation.{{validation}})
            {{policy}};
}
""";

    [TestCase("(int Id, string? Name)", "Name")]
    [TestCase("(int Id, string? Name)?", "Name")]
    [TestCase("System.Tuple<int, string?>", "element #2 (Item2)")]
    public void Ignoring_a_constructor_argument_leaves_the_element_independently_configurable(
        string tuple, string element)
    {
        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;

public sealed class Source { }

[MorphantMapper]
public partial class Mapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, {{tuple}}>()
            .UnmappedMemberValidation(UnmappedMemberValidation.Destination)
            .MemberSelection(MemberSelection.Explicit)
            .Construct(_ => new(1, Ignore()));
}
""";
        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(source);
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics.Select(diagnostic => diagnostic.Id),
            Is.EqualTo(new[] { "MORPH0048" }));
        Assert.That(result.CompletenessDiagnostics.Single().GetMessage(),
            Does.Contain($"Destination member '{element}'"));
    }

    [Test]
    public void Treats_an_alias_and_its_underlying_Item_name_as_one_source_element()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase
{
    public sealed class Destination
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<(int Id, string Name), Destination>()
                .Members(source => new()
                {
                    Id = source.Item1,
                    Name = source.Item2
                })
                .UnmappedMemberValidation(UnmappedMemberValidation.Strict);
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
    public void Counts_initial_constructor_reads_even_when_members_replace_the_element()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase
{
    public sealed record Source(int Initial, string Kept, int Replacement);

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, (int, string)>()
                .Construct(source => new(source.Initial, source.Kept))
                .Members(source => new()
                {
                    Item1 = source.Replacement
                })
                .UnmappedMemberValidation(UnmappedMemberValidation.Source);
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
    public void Reports_unnamed_tuple_elements_instead_of_matching_Item_names()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase
{
    public sealed class Destination
    {
        public int Item1 { get; set; }

        public string Item2 { get; set; } = string.Empty;
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<(int, string), Destination>()
                .UnmappedMemberValidation(UnmappedMemberValidation.Strict);
    }
}
""";

        var result = MappingCompletenessDiagnosticsGeneratorTest.Run(source);

        Assert.That(
            result.CompletenessDiagnostics.Length,
            Is.EqualTo(4),
            string.Join(
                Environment.NewLine,
                result.EffectiveDiagnostics.Select(static diagnostic =>
                    diagnostic.Id + ": " + diagnostic.GetMessage())));

        Assert.Multiple(() =>
        {
            Assert.That(
                result.CompletenessDiagnostics.Select(
                    static diagnostic => diagnostic.Id),
                Is.EqualTo(new[]
                {
                    "MORPH0047",
                    "MORPH0047",
                    "MORPH0048",
                    "MORPH0048"
                }));
            Assert.That(
                result.CompletenessDiagnostics.Select(
                    static diagnostic => diagnostic.GetMessage()),
                Is.EqualTo(new[]
                {
                    "Source member 'element #1 (Item1)' is not used by " +
                    "mapping 'System.ValueTuple<int, string> -> " +
                    "TestCase.Destination'.",
                    "Source member 'element #2 (Item2)' is not used by " +
                    "mapping 'System.ValueTuple<int, string> -> " +
                    "TestCase.Destination'.",
                    "Destination member 'TestCase.Destination.Item1' is not " +
                    "mapped by mapping 'System.ValueTuple<int, string> -> " +
                    "TestCase.Destination'.",
                    "Destination member 'TestCase.Destination.Item2' is not " +
                    "mapped by mapping 'System.ValueTuple<int, string> -> " +
                    "TestCase.Destination'."
                }));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }
}
