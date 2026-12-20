namespace Morphant.Generator.UnitTests.CallbackDiagnosticsTests;

[TestFixture]
internal sealed class TransferFailureTests
{
    [TestCase("Auto(), Ignore()")]
    [TestCase("ByConvention()")]
    public void Ignoring_an_automatic_tuple_element_preserves_nullability_checks(
        string arguments)
    {
        // lang=c#
        var source =
$$"""
#nullable enable
#pragma warning disable CS1591
using Morphant;

public sealed class Source
{
    public int Id => 1;
    public string Name => "value";
}

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Source, (int Id, string Name)>()
            .Construct(_ => new({{arguments}}))
            .Members(_ => new() { Name = Ignore() });
}
""";
        var result = CallbackDiagnosticsGeneratorTest.Run(source);
        var diagnostic = result.EffectiveDiagnostics.Single();
        Assert.That(diagnostic.Id, Is.EqualTo("MORPH0030"));
        Assert.That(CallbackDiagnosticsGeneratorTest.SourceText(diagnostic.Location),
            Is.EqualTo($"_ => new({arguments})"));
        Assert.That(diagnostic.GetMessage(), Does.EndWith(
            "the generated mapping reports compiler diagnostic 'CS8619'."));
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
    }

    [Test]
    public void Does_not_treat_named_argument_labels_as_captured_parameters()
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

    public sealed class Destination
    {
        public Destination(int seed) => Seed = seed;

        public int Seed { get; }
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .Construct(source => new(seed: source.Value));
    }
}
""";

        var result = CallbackDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(result.EffectiveDiagnostics, Is.Empty);
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Does_not_capture_the_runtime_value_named_by_nameof()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using System;
using Morphant;

namespace TestCase
{
    public sealed class Source { }

    public sealed class Destination
    {
        public Destination(string value) { }
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            var runtime = Environment.TickCount;

            builder.Map<Source, Destination>()
                .Construct(source => new(nameof(runtime)));
        }
    }
}
""";

        var result = CallbackDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(result.EffectiveDiagnostics, Is.Empty);
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Reports_configuration_time_values_in_every_callback_family()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using System;
using Morphant;

namespace TestCase
{
    public sealed class Source { }

    public sealed class AConstruct
    {
        public AConstruct(int value) { }
    }

    public sealed class BConstructUsing
    {
        public BConstructUsing(int value) { }
    }

    public sealed class CConvert
    {
        public CConvert(int value) { }
    }

    public sealed class DMembers
    {
        public int Value { get; set; }
    }

    public sealed class EResolve
    {
        public EResolve(int value) { }
    }

    public sealed class FResolveUsing
    {
        public FResolveUsing(int value) { }
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            var runtime = Environment.TickCount;

            builder.Map<Source, AConstruct>()
                .Construct(source => new(runtime));
            builder.Map<Source, BConstructUsing>()
                .ConstructUsing(source => new(runtime));
            builder.Map<Source, CConvert>()
                .Convert(source => new(runtime));
            builder.Map<Source, DMembers>()
                .Members(source => new() { Value = runtime });
            builder.Map<Source, EResolve>()
                .Resolve((source, previous) => new(runtime));
            builder.Map<Source, FResolveUsing>()
                .ResolveUsing((source, previous) => new(runtime));
        }
    }
}
""";

        var result = CallbackDiagnosticsGeneratorTest.Run(source);
        var diagnostics = result.EffectiveDiagnostics;

        Assert.Multiple(() =>
        {
            Assert.That(
                diagnostics.Select(static diagnostic => diagnostic.Id),
                Is.EqualTo(Enumerable.Repeat("MORPH0030", 6)));
            Assert.That(
                diagnostics.Select(diagnostic =>
                    CallbackDiagnosticsGeneratorTest.SourceText(
                        diagnostic.Location)),
                Is.All.EqualTo("runtime"));
            Assert.That(
                diagnostics.Select(static diagnostic =>
                    diagnostic.GetMessage().Split(' ')[0]),
                Is.EqualTo(new[]
                {
                    "Construct",
                    "ConstructUsing",
                    "Convert",
                    "Members",
                    "Resolve",
                    "ResolveUsing"
                }));
            Assert.That(
                diagnostics.Select(static diagnostic =>
                    diagnostic.GetMessage()),
                Is.All.Contains(
                    "value 'runtime' is only available while Configure runs"));
            Assert.That(
                diagnostics.Select(static diagnostic =>
                    diagnostic.AdditionalLocations.Count),
                Is.All.EqualTo(1));
            Assert.That(
                diagnostics.Select(diagnostic =>
                    CallbackDiagnosticsGeneratorTest.SourceText(
                        diagnostic.AdditionalLocations[0])),
                Is.All.EqualTo("runtime"));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Transfers_qualified_types_as_complete_names()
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
        public bool Reuse => true;
        public string Name => "from convention";
        public string FromConstruct() => "from constructor";
        public string FromMembers() => "from members";
    }
    public sealed class Destination
    {
        public Destination(string name) => Name = name;
        public string Name { get; set; }
    }
    [MorphantMapper]
    public partial class Mapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .Construct(source => new((System.String)source.Name))
                .Members(source => new()
                {
                    Name = typeof(global::System.Collections.Generic.List<System.Int32>).Name
                });
    }
}
""";

        var result = CallbackDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(result.EffectiveDiagnostics, Is.Empty);
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Checks_implicit_query_lambdas_but_allows_the_eager_source_and_saved_values()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using System.Linq;
using Morphant;

public sealed class Source { public int[] Values => new[] { 1, 2 }; }
public sealed record APrevious(int Value);
public sealed class BResult { public int Value { get; set; } }
public sealed record CContext(int Value);
public sealed class DSnapshot { public int Value { get; set; } }

[MorphantMapper]
public partial class TestMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        builder.Map<Source, APrevious>()
            .Resolve((source, previous) => new(
                (from i in source.Values where previous.HasValue select i).Sum()));
        builder.Map<Source, BResult>()
            .Members((source, previous, result) => new()
            {
                Value = (from i in source.Values select i + result.Value).Sum()
            });
        builder.Map<Source, CContext>()
            .Construct((source, context) => new(
                (from i in source.Values select i + (int)context.Operation).Sum()));
        builder.Map<Source, DSnapshot>()
            .Members((source, previous, result) =>
            {
                var saved = result.Value;
                return new()
                {
                    Value = (from i in new[] { result.Value } select i + saved).Sum()
                };
            });
    }
}
""";

        var result = CallbackDiagnosticsGeneratorTest.Run(source);

        Assert.Multiple(() =>
        {
            Assert.That(result.EffectiveDiagnostics.Select(diagnostic =>
                    diagnostic.Id + ":" +
                    CallbackDiagnosticsGeneratorTest.SourceText(diagnostic.Location)),
                Is.EqualTo(new[] { "MORPH0030:previous", "MORPH0030:result", "MORPH0030:context" }));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }

    [Test]
    public void Distinguishes_deferred_destination_and_context_inputs()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using System;
using Morphant;
using Morphant.Context;

namespace TestCase
{
    public sealed class Source { }

    public sealed class APrevious
    {
        public APrevious(Func<bool> read) => Read = read;

        public Func<bool> Read { get; }
    }

    public sealed class BResult
    {
        public Func<int> Read { get; set; } = () => 0;

        public int Value { get; } = 1;
    }

    public sealed class CContext
    {
        public CContext(Func<MappingOperation> read) => Read = read;

        public Func<MappingOperation> Read { get; }
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<Source, APrevious>()
                .Resolve((source, previous) => new(
                    Value<Func<bool>>(() => previous.HasValue)));
            builder.Map<Source, BResult>()
                .Members((source, previous, result) => new()
                {
                    Read = Value<Func<int>>(() => result.Value)
                });
            builder.Map<Source, CContext>()
                .Construct((source, context) => new(
                    Value<Func<MappingOperation>>(
                        () => context.Operation)));
        }
    }
}
""";

        var result = CallbackDiagnosticsGeneratorTest.Run(source);
        var diagnostics = result.EffectiveDiagnostics;

        Assert.Multiple(() =>
        {
            Assert.That(
                diagnostics.Select(static diagnostic => diagnostic.Id),
                Is.EqualTo(new[]
                {
                    "MORPH0030",
                    "MORPH0030",
                    "MORPH0030"
                }));
            Assert.That(
                diagnostics.Select(diagnostic =>
                    CallbackDiagnosticsGeneratorTest.SourceText(
                        diagnostic.Location)),
                Is.EqualTo(new[]
                {
                    "previous",
                    "result",
                    "context"
                }));
            Assert.That(
                diagnostics.Select(static diagnostic =>
                    diagnostic.GetMessage()),
                Has.Exactly(1).Contains(
                    "'previous' cannot be used inside a nested lambda or " +
                    "local function"));
            Assert.That(
                diagnostics.Select(static diagnostic =>
                    diagnostic.GetMessage()),
                Has.Exactly(1).Contains(
                    "'result' cannot be used inside a nested lambda or " +
                    "local function"));
            Assert.That(
                diagnostics.Select(static diagnostic =>
                    diagnostic.GetMessage()),
                Has.Exactly(1).Contains(
                    "'context.Operation' cannot be used inside a nested " +
                    "lambda or local function"));
            Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        });
    }
}
