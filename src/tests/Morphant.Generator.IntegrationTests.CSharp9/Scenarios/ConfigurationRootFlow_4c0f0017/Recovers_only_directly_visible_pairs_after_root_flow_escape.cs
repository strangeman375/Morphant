// Compiled integration scenario: ConfigurationDiagnosticsTests::Recovers_only_directly_visible_pairs_after_root_flow_escape
#nullable enable
#pragma warning disable CS1591
#pragma warning disable MORPH0017

using System;
using System.Linq;
using Morphant;
using Morphant.Context;
using Morphant.Exceptions;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.ConfigurationRootFlow_4c0f0017
{
    public sealed class VisibleSource { }
    public sealed class VisibleDestination { public int Value { get; set; } }
    public sealed class HiddenSource { }
    public sealed class HiddenDestination { }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            RegisterHidden(builder);
            builder.Map<VisibleSource, VisibleDestination>();
        }

        private static void RegisterHidden(MapperBuilder builder)
        {
#pragma warning disable MORPH0074 // Exercise generator recovery for a builder escaping Configure.
            builder.Map<HiddenSource, HiddenDestination>();
#pragma warning restore MORPH0074
        }
    }

    [MorphantMapper]
    public partial class ConditionalMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            if (Environment.TickCount > 0)
                builder.Map<VisibleSource, VisibleDestination>().Members(s => new() { Value = 10 });
        }
    }

    public static class Scenario
    {
        public static void VerifyConditionalRegistration()
        {
            ITypeMapper<VisibleSource, VisibleDestination> mapper = new ConditionalMapper();
            ExpectConfigurationFailure(() => mapper.Create(new VisibleSource(), default));
            ExpectConfigurationFailure(() => mapper.Update(new VisibleSource(), new VisibleDestination(), default));
        }

        public static void Verify()
        {
            var mapper = new TestMapper();
            var contract =
                (ITypeMapper<VisibleSource, VisibleDestination>)mapper;

            ExpectConfigurationFailure(() => contract.Create(
                new VisibleSource(),
                default(MappingContext)));
            ExpectConfigurationFailure(() => contract.Update(
                new VisibleSource(),
                new VisibleDestination(),
                default(MappingContext)));

            if (typeof(TestMapper).GetInterfaces().Any(type =>
                    type == typeof(ITypeMapper<HiddenSource, HiddenDestination>)))
            {
                throw new InvalidOperationException(
                    "A registration hidden behind a helper was guessed.");
            }
        }

        private static void ExpectConfigurationFailure(Action action)
        {
            try
            {
                action();
            }
            catch (MappingConfigurationException exception)
            {
                if (!exception.Reason.Contains(
                        "cannot analyze this Configure method",
                        StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "The root-flow recovery reason was lost.");
                }

                return;
            }

            throw new InvalidOperationException(
                "An unsupported root-builder flow was executed.");
        }
    }
}
