// Compiled integration scenario: CallbackDiagnosticsTests::Suppressed_transfer_failures_keep_atomic_and_independent_paths
#nullable enable
#pragma warning disable CS1591
#pragma warning disable MORPH0030

using System;
using System.Linq;
using Morphant;
using Morphant.Context;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.CallbackDiagnosticsDeferredContext_9d7a0202
{
    public sealed class Source
    {
    }

    public sealed class InvalidQuery
    {
        public int Value { get; set; }
    }

    public sealed class ValidQuery
    {
        public int Value { get; set; } = 3;
    }

    public sealed class InvalidConstructDestination
    {
        public InvalidConstructDestination(
            Func<MappingOperation> callback) =>
            Callback = callback;

        public Func<MappingOperation> Callback { get; }
    }

    public sealed class InvalidResolveDestination
    {
        public InvalidResolveDestination(
            Func<MappingOperation> callback) =>
            Callback = callback;

        public Func<MappingOperation> Callback { get; }
    }

    public sealed class InvalidMembersDestination
    {
        public Func<MappingOperation> Callback { get; set; } =
            () => MappingOperation.Create;
    }

    public sealed class ValidConstructDestination
    {
        public ValidConstructDestination(
            Func<MappingOperation> callback) =>
            Callback = callback;

        public Func<MappingOperation> Callback { get; }
    }

    public sealed class ValidResolveDestination
    {
        public ValidResolveDestination(
            Func<MappingOperation> callback) =>
            Callback = callback;

        public Func<MappingOperation> Callback { get; }
    }

    public sealed class ValidMembersDestination
    {
        public Func<MappingOperation> Callback { get; set; } =
            () => MappingOperation.Create;
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<Source, InvalidQuery>()
                .Members((source, previous, result) => new()
                {
                    Value = (from i in new[] { 1, 2 } select i + result.Value).Sum()
                });

            builder.Map<Source, ValidQuery>()
                .Members((source, previous, result) =>
                {
                    var saved = result.Value;
                    return new()
                    {
                        Value = (from i in new[] { result.Value } select i + saved).Sum()
                    };
                });

            builder.Map<Source, InvalidConstructDestination>()
                .Construct((_, context) => new(
                    Value<Func<MappingOperation>>(
                        () => context.Operation)));

            builder.Map<Source, InvalidResolveDestination>()
                .Resolve((_, _, context) => new(
                    Value<Func<MappingOperation>>(
                        () => context.Operation)));

            builder.Map<Source, InvalidMembersDestination>()
                .Members((_, _, _, context) => new()
                {
                    Callback = Value<Func<MappingOperation>>(
                        () => context.Operation)
                });

            builder.Map<Source, ValidConstructDestination>()
                .Construct((_, context) =>
                {
                    var operation = context.Operation;
                    return new(Value<Func<MappingOperation>>(
                        () => operation));
                });

            builder.Map<Source, ValidResolveDestination>()
                .Resolve((_, _, context) =>
                {
                    var operation = context.Operation;
                    return new(Value<Func<MappingOperation>>(
                        () => operation));
                });

            builder.Map<Source, ValidMembersDestination>()
                .Members((_, _, _, context) =>
                {
                    var operation = context.Operation;
                    return new()
                    {
                        Callback = Value<Func<MappingOperation>>(
                            () => operation)
                    };
                });
        }
    }

    public static class Scenario
    {
        public static void Verify()
        {
            var mapper = new TestMapper();
            var source = new Source();

            ExpectUnsupported<InvalidConstructDestination>(mapper, source);
            ExpectUnsupported<InvalidResolveDestination>(mapper, source);
            ExpectUnsupported<InvalidMembersDestination>(mapper, source);
            ExpectUnsupported<InvalidQuery>(mapper, source);

            if (((ITypeMapper<Source, ValidQuery>)mapper).Create(source).Value != 6)
                throw new InvalidOperationException("The query lost its source or saved value.");

            AssertCreateOperation<ValidConstructDestination>(
                mapper,
                source,
                destination => destination.Callback());
            AssertCreateOperation<ValidResolveDestination>(
                mapper,
                source,
                destination => destination.Callback());
            AssertCreateOperation<ValidMembersDestination>(
                mapper,
                source,
                destination => destination.Callback());
        }

        private static void ExpectUnsupported<TDestination>(
            TestMapper mapper,
            Source source)
        {
            try
            {
                ((ITypeMapper<Source, TDestination>)mapper).Create(
                    source,
                    default(MappingContext));
            }
            catch (global::Morphant.Exceptions.MappingConfigurationException)
            {
                return;
            }

            throw new InvalidOperationException(
                "MappingContextMarker was captured by a runtime callback.");
        }

        private static void AssertCreateOperation<TDestination>(
            TestMapper mapper,
            Source source,
            Func<TDestination, MappingOperation> read)
        {
            var destination =
                ((ITypeMapper<Source, TDestination>)mapper).Create(source);

            if (read(destination) != MappingOperation.Create)
            {
                throw new InvalidOperationException(
                    "An extracted context operation was not transferred.");
            }
        }
    }
}
