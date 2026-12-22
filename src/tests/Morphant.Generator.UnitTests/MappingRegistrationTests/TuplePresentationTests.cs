using Microsoft.CodeAnalysis;

namespace Morphant.Generator.UnitTests.MappingRegistrationTests;

[TestFixture]
internal sealed class TuplePresentationTests
{
    [Test]
    public void Diagnoses_different_presentations_in_unrelated_mappers()
    {
        // lang=c#
        const string source =
"""
using Morphant;

#pragma warning disable CS1591

namespace TestCase;

[MorphantMapper]
public partial class FirstMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<(int X, int Y), (int Left, int Top)>().Convert(s => (s.Item1, s.Item2));
}

[MorphantMapper]
public partial class SecondMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<(int A, int B), (int Width, int Height)>().Convert(s => (s.Item1, s.Item2));
}
""";

        var result = MappingRegistrationGeneratorTest.Run(source);
        Assert.Multiple(() =>
        {
            Assert.That(
                result.Diagnostics.Select(static diagnostic => diagnostic.Id),
                Is.EqualTo(new[] { "MORPH0056" }));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Shares_identical_recursive_presentations()
    {
        // lang=c#
        const string source =
"""
using Morphant;

#pragma warning disable CS1591

namespace TestCase;

[MorphantMapper]
public partial class FirstMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<
            ((int Id, string Name) Item, int Count),
            (int Count, (int Id, string Name) Item)>();
}

[MorphantMapper]
public partial class SecondMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<
            ((int Id, string Name) Item, int Count),
            (int Count, (int Id, string Name) Item)>();
}
""";

        var result = MappingRegistrationGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(
                result.Diagnostics.Where(static diagnostic =>
                    diagnostic.Id == "MORPH0056"),
                Is.Empty);
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Detects_a_nested_alias_difference()
    {
        // lang=c#
        const string source =
"""
using Morphant;

#pragma warning disable CS1591

namespace TestCase;

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        builder.Map<
            ((int X, int Y) Point, int Count),
            (int Count, (int X, int Y) Point)>();
        builder.Map<
            ((int Left, int Top) Point, int Count),
            (int Count, (int X, int Y) Point)>();
    }
}
""";

        var result = MappingRegistrationGeneratorTest.Run(source);

        Assert.That(
            result.Diagnostics.Count(static diagnostic =>
                diagnostic.Id == "MORPH0056"),
            Is.EqualTo(1));
    }

    [Test]
    public void Detects_a_nested_nullable_annotation_difference()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using System.Collections.Generic;
using Morphant;

namespace TestCase;

public sealed class Source { }

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        builder.Map<
            Source,
            (List<string?> Values, int Count)>();
        builder.Map<
            Source,
            (List<string> Values, int Count)>();
    }
}
""";

        var result = MappingRegistrationGeneratorTest.Run(source);
        var diagnostic = result.Diagnostics.Single(candidate =>
            candidate.Id == "MORPH0056");

        Assert.Multiple(() =>
        {
            Assert.That(
                diagnostic.GetMessage(),
                Does.Contain("List<string> Values"));
            Assert.That(
                diagnostic.GetMessage(),
                Does.Contain("List<string?> Values"));
            Assert.That(
                MappingRegistrationGeneratorTest.SourceText(
                    diagnostic.Location),
                Is.EqualTo("Map"));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Detects_a_dynamic_object_presentation_difference()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase;

public sealed class Source { }

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        builder.Map<Source, (dynamic Value, int Count)>();
        builder.Map<Source, (object Value, int Count)>();
    }
}
""";

        var result = MappingRegistrationGeneratorTest.Run(source);
        var diagnostic = result.Diagnostics.Single(candidate =>
            candidate.Id == "MORPH0056");

        Assert.Multiple(() =>
        {
            Assert.That(
                diagnostic.GetMessage(),
                Does.Contain("(object Value, int Count)"));
            Assert.That(
                diagnostic.GetMessage(),
                Does.Contain("(dynamic Value, int Count)"));
            Assert.That(
                MappingRegistrationGeneratorTest.SourceText(
                    diagnostic.Location),
                Is.EqualTo("Map"));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Treats_oblivious_and_non_nullable_forms_as_one_presentation()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase;

public sealed class Source { }

#nullable disable annotations

[MorphantMapper]
public partial class ObliviousMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, (string Value, int Count)>();
}

#nullable enable annotations

[MorphantMapper]
public partial class NonNullableMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, (string Value, int Count)>();
}
""";

        var result = MappingRegistrationGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(
                result.Diagnostics.Where(static diagnostic =>
                    diagnostic.Id == "MORPH0056"),
                Is.Empty);
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Different_presentations_replace_the_duplicate_diagnostic()
    {
        // lang=c#
        const string source =
"""
using Morphant;

#pragma warning disable CS1591

namespace TestCase;

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        builder.Map<(int X, int Y), int>().Convert(_ => 1);
        builder.Map<(int A, int B), int>().Convert(_ => 2);
    }
}
""";

        var result = MappingRegistrationGeneratorTest.Run(source);

        Assert.That(
            result.Diagnostics
                .Where(static diagnostic => diagnostic.Id is
                    "MORPH0013" or "MORPH0056")
                .Select(static diagnostic => diagnostic.Id),
            Is.EqualTo(new[] { "MORPH0056" }));
    }

    [Test]
    public void MORPH0056_honors_suppression_and_severity_without_changing_authority()
    {
        // lang=c#
        const string source =
"""
using Morphant;

#pragma warning disable CS1591

namespace TestCase;

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        builder.Map<(int X, int Y), int>().Convert(_ => 1);
        builder.Map<(int A, int B), int>().Convert(_ => 2);
    }
}
""";

        var suppressed = MappingRegistrationGeneratorTest.Run(
            source,
            diagnosticOptions: new Dictionary<string, ReportDiagnostic>
            {
                ["MORPH0056"] = ReportDiagnostic.Suppress
            });
        var warning = MappingRegistrationGeneratorTest.Run(
            source,
            diagnosticOptions: new Dictionary<string, ReportDiagnostic>
            {
                ["MORPH0056"] = ReportDiagnostic.Warn
            });

        Assert.Multiple(() =>
        {
            Assert.That(suppressed.EffectiveDiagnostics, Is.Empty);
            Assert.That(suppressed.CompilerWarningsAndErrors, Is.Empty);
            Assert.That(
                warning.EffectiveDiagnostics.Single().Severity,
                Is.EqualTo(DiagnosticSeverity.Warning));
            Assert.That(warning.CompilerWarningsAndErrors, Is.Empty);
            Assert.That(
                warning.GeneratedSources.Select(static generated =>
                    (generated.HintName, generated.SourceText.ToString())),
                Is.EqualTo(
                    suppressed.GeneratedSources.Select(static generated =>
                        (generated.HintName,
                            generated.SourceText.ToString()))));
        });
    }

    [Test]
    public void Actualizes_a_presentation_conflict_on_a_reused_driver()
    {
        var initial = MappingRegistrationGeneratorTest.Run(
            BuildActualizationSource(includeConflict: false));
        var conflicting = MappingRegistrationGeneratorTest.Run(
            BuildActualizationSource(includeConflict: true),
            driver: initial.Driver);
        var restored = MappingRegistrationGeneratorTest.Run(
            BuildActualizationSource(includeConflict: false),
            driver: conflicting.Driver);

        Assert.Multiple(() =>
        {
            Assert.That(
                initial.Diagnostics.Where(static diagnostic =>
                    diagnostic.Id == "MORPH0056"),
                Is.Empty);
            Assert.That(
                conflicting.Diagnostics.Count(static diagnostic =>
                    diagnostic.Id == "MORPH0056"),
                Is.EqualTo(1));
            Assert.That(
                restored.Diagnostics.Where(static diagnostic =>
                    diagnostic.Id == "MORPH0056"),
                Is.Empty);
            Assert.That(initial.CompilerWarningsAndErrors, Is.Empty);
            Assert.That(conflicting.CompilerWarningsAndErrors, Is.Empty);
            Assert.That(restored.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Keeps_multifile_authority_stable_when_all_trees_are_recreated()
    {
        var firstFiles = new[]
        {
            new RegistrationSourceFile("Z.Mapper.cs", ConflictMapperSource),
            new RegistrationSourceFile(
                "A.Mapper.cs",
                AuthoritativeMapperSource)
        };
        var reorderedFiles = new[]
        {
            new RegistrationSourceFile(
                "A.Mapper.cs",
                AuthoritativeMapperSource),
            new RegistrationSourceFile("Z.Mapper.cs", ConflictMapperSource)
        };
        var initial = MappingRegistrationGeneratorTest.Run(firstFiles);
        var recreated = MappingRegistrationGeneratorTest.Run(
            reorderedFiles,
            driver: initial.Driver);

        Assert.Multiple(() =>
        {
            AssertAuthority(initial);
            AssertAuthority(recreated);
            Assert.That(initial.CompilerWarningsAndErrors, Is.Empty);
            Assert.That(recreated.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Preserves_a_named_tuple_when_closing_a_mapper_family()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase;

public sealed class Source<T>
{
    public T Value { get; init; } = default!;
    public int Count { get; init; }
}

public abstract class Family<TMapper, T> : TypeMapper
    where TMapper : Family<TMapper, T>
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source<T>, (T Value, int Count)>();
}

[MorphantMapper]
public partial class StringMapper : Family<StringMapper, string>
{
    protected override void Configure(MapperBuilder builder)
    {
        base.Configure(builder);
        builder.Map<Source<string>, (string Value, int Count)>()
            .IncludeBase<Source<string>, (string Value, int Count)>();
    }
}
""";

        var result = MappingRegistrationGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(result.Diagnostics, Is.Empty);
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Preserves_nested_nullable_and_long_tuple_presentation()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase;

public sealed class Source<T>
{
    public T Value { get; init; } = default!;
}

public abstract class Family<TMapper, T> : TypeMapper
    where TMapper : Family<TMapper, T>
    where T : class
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<
                Source<T>,
                (
                    T? Maybe,
                    (T Item, string? Label) Nested,
                    int A,
                    int B,
                    int C,
                    int D,
                    int E,
                    int F,
                    dynamic Payload)>()
            .Convert(source =>
                (
                    source!.Value,
                    (source!.Value, null),
                    1,
                    2,
                    3,
                    4,
                    5,
                    6,
                    source!.Value));
}

[MorphantMapper]
public partial class StringMapper : Family<StringMapper, string>
{
    protected override void Configure(MapperBuilder builder)
    {
        base.Configure(builder);
        builder.Map<
                Source<string>,
                (
                    string? Maybe,
                    (string Item, string? Label) Nested,
                    int A,
                    int B,
                    int C,
                    int D,
                    int E,
                    int F,
                    dynamic Payload)>()
            .IncludeBase<
                Source<string>,
                (
                    string? Maybe,
                    (string Item, string? Label) Nested,
                    int A,
                    int B,
                    int C,
                    int D,
                    int E,
                    int F,
                    dynamic Payload)>();
    }
}
""";

        var result = MappingRegistrationGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(result.Diagnostics, Is.Empty);
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Reports_a_real_name_conflict_after_family_substitution()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase;

public sealed class Source<T>
{
    public T Value { get; init; } = default!;
    public int Count { get; init; }
}

public abstract class Family<TMapper, T> : TypeMapper
    where TMapper : Family<TMapper, T>
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source<T>, (T Value, int Count)>()
            .Convert(source => (source!.Value, source.Count));
}

[MorphantMapper]
public partial class StringMapper : Family<StringMapper, string>
{
    protected override void Configure(MapperBuilder builder)
    {
        base.Configure(builder);
        builder.Map<Source<string>, (string Text, int Count)>()
            .Convert(source => (source!.Value, source.Count));
    }
}
""";

        var result = MappingRegistrationGeneratorTest.Run(source);
        Assert.That(result.Diagnostics.Select(d => d.Id), Is.EquivalentTo(new[] { "MORPH0056", "MORPH0068" }));
        var diagnostic = result.Diagnostics.Single(d => d.Id == "MORPH0056");

        Assert.Multiple(() =>
        {
            Assert.That(diagnostic.Id, Is.EqualTo("MORPH0056"));
            Assert.That(
                diagnostic.GetMessage(),
                Is.EqualTo(
                    "Mapping 'TestCase.Source<string> -> " +
                    "System.ValueTuple<string, int>' uses " +
                    "presentation 'global::TestCase.Source<string> -> " +
                    "(string Text, int Count)', which conflicts with " +
                    "'global::TestCase.Source<string> -> " +
                    "(string Value, int Count)' for the same mapping pair. " +
                    "Use matching type annotations and tuple names or a separate DTO."));
            Assert.That(
                MappingRegistrationGeneratorTest.SourceText(
                    diagnostic.Location),
                Is.EqualTo("Map"));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Actualizes_a_substituted_family_tuple_presentation()
    {
        var valid = MappingRegistrationGeneratorTest.Run(
            FamilyActualizationSource.Replace("__NAME__", "Value"));
        var conflicting = MappingRegistrationGeneratorTest.Run(
            FamilyActualizationSource.Replace("__NAME__", "Text"),
            driver: valid.Driver);
        var restored = MappingRegistrationGeneratorTest.Run(
            FamilyActualizationSource.Replace("__NAME__", "Value"),
            driver: conflicting.Driver);

        Assert.Multiple(() =>
        {
            Assert.That(valid.Diagnostics.Single().Id, Is.EqualTo("MORPH0068"));
            Assert.That(
                conflicting.Diagnostics.Select(static diagnostic =>
                    diagnostic.Id),
                Is.EquivalentTo(new[] { "MORPH0056", "MORPH0068" }));
            Assert.That(restored.Diagnostics.Single().Id, Is.EqualTo("MORPH0068"));
            Assert.That(
                restored.GeneratedSources.Select(static generated =>
                    (generated.HintName, generated.SourceText.ToString())),
                Is.EqualTo(valid.GeneratedSources.Select(static generated =>
                    (generated.HintName,
                        generated.SourceText.ToString()))));
            Assert.That(valid.CompilerWarningsAndErrors, Is.Empty);
            Assert.That(conflicting.CompilerWarningsAndErrors, Is.Empty);
            Assert.That(restored.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    private static void AssertAuthority(
        MappingRegistrationGeneratorResult result)
    {
        var diagnostic = result.Diagnostics.Single(candidate =>
            candidate.Id == "MORPH0056");

        Assert.That(
            diagnostic.Location.SourceTree?.FilePath,
            Is.EqualTo("Z.Mapper.cs"));
        Assert.That(
            diagnostic.AdditionalLocations.Single().SourceTree?.FilePath,
            Is.EqualTo("A.Mapper.cs"));
        Assert.That(
            diagnostic.GetMessage(),
            Does.Contain("'(int X, int Y) -> (int Left, int Top)'"));
    }

    private static string BuildActualizationSource(bool includeConflict) =>
        ActualizationSource.Replace(
            "__SECOND_REGISTRATION__",
            includeConflict
                ? "builder.Map<(int A, int B), " +
                  "(int Width, int Height)>();"
                : string.Empty);

    // lang=c#
    private const string ActualizationSource =
"""
using Morphant;

#pragma warning disable CS1591

namespace TestCase;

[MorphantMapper]
public partial class FirstMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        builder.Map<(int X, int Y), (int Left, int Top)>();
        __SECOND_REGISTRATION__
    }
}
""";

    // lang=c#
    private const string AuthoritativeMapperSource =
"""
using Morphant;

#pragma warning disable CS1591

namespace TestCase;

public abstract class AuthoritativeMapper<TMapper> : TypeMapper
    where TMapper : AuthoritativeMapper<TMapper>
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<(int X, int Y), (int Left, int Top)>();
}
""";

    // lang=c#
    private const string ConflictMapperSource =
"""
using Morphant;

#pragma warning disable CS1591

namespace TestCase;

[MorphantMapper]
public partial class ConflictMapper :
    AuthoritativeMapper<ConflictMapper>
{
    protected override void Configure(MapperBuilder builder)
    {
        base.Configure(builder);
        builder.Map<(int A, int B), (int Width, int Height)>();
    }
}
""";

    // lang=c#
    private const string FamilyActualizationSource =
"""
#nullable enable
#pragma warning disable CS1591

using Morphant;

namespace TestCase;

public sealed class Source<T>
{
    public T Value { get; init; } = default!;
    public int Count { get; init; }
}

public abstract class Family<TMapper, T> : TypeMapper
    where TMapper : Family<TMapper, T>
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source<T>, (T __NAME__, int Count)>()
            .Convert(source => (source!.Value, source.Count));
}

[MorphantMapper]
public partial class StringMapper : Family<StringMapper, string>
{
    protected override void Configure(MapperBuilder builder)
    {
        base.Configure(builder);
        builder.Map<Source<string>, (string Value, int Count)>()
            .Convert(source => (source!.Value, source.Count));
    }
}
""";
}
