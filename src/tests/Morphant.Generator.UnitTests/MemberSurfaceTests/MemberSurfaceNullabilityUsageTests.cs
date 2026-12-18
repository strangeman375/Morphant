using Microsoft.CodeAnalysis.CSharp;
using Morphant.Generator.UnitTests.TestUtils;

namespace Morphant.Generator.UnitTests.MemberSurfaceTests;

[TestFixture]
internal sealed class MemberSurfaceNullabilityUsageTests
{
    [Test]
    public async Task Checks_null_literals_typed_values_and_nullable_member_reads()
    {
        // lang=c#
        const string source =
"""
#nullable enable
#pragma warning disable CS1591

using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;
using Morphant;
using Morphant.Context;
using D = Morphant.Delegates;
using Members = Morphant.Generated.N_5e01468111660761710199b9666fe80e.DestinationMembers;

namespace TestCase
{
    public sealed class Source { }

    public sealed class Destination
    {
        public string NonNullable { get; set; } = string.Empty;

        public string? Nullable { get; set; }

        [AllowNull]
        public string AllowsNull { get; set; } = string.Empty;

        [DisallowNull]
        public string? DisallowsNull { get; set; }

        public int? NullableValue { get; set; }

        public List<string?> NestedNullable { get; set; } = new();

        public dynamic DynamicValue { get; set; } = null!;

#nullable disable annotations
        public string LegacyValue { get; set; }
#nullable enable annotations
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source?, Destination?>()
                .Members(source => new()
                {
                    NonNullable = "name",
                    Nullable = null,
                    AllowsNull = null,
                    DisallowsNull = "name",
                    NullableValue = null,
                    NestedNullable = new List<string?> { null },
                    LegacyValue = null
                })
                .Members(source => new()
                {
                    NonNullable = {|CS8625:null|},
                    DisallowsNull = {|CS8625:null|}
                })
                .Members(source =>
                {
                    string? value = ReadNullable();
                    return new()
                    {
                        NonNullable = {|CS8604:value|},
                        Nullable = value,
                        AllowsNull = value,
                        DisallowsNull = {|CS8604:value|},
                        NullableValue = (int?)null
                    };
                })
                .Members((source, previous) =>
                {
                    _ = source.GetType();
                    Option<Destination> supplied = previous;
                    if (supplied.TryGetValue(out var existing))
                    {
                        _ = existing.GetType();
                        return new() { Nullable = existing.Nullable };
                    }

                    return new();
                })
                .Members((source, previous, result, context) =>
                {
                    _ = source.GetType();
                    _ = result.GetType();
                    _ = context.Operation;
                    Option<Destination> supplied = previous;
                    return supplied.TryGetValue(out var existing)
                        ? new() { Nullable = existing.Nullable }
                        : new() { Nullable = result.Nullable };
                })
                .Members((source, previous, result) =>
                {
                    _ = source.GetType();
                    _ = result.GetType();
                    _ = result.Nullable?.Length;
                    _ = {|CS8602:result.Nullable|}.Length;
                    _ = result.NestedNullable[0]?.Length;
                    _ = {|CS8602:result.NestedNullable[0]|}.Length;
                    return new() { Nullable = result.Nullable };
                });

        private static void CheckExtensionParameters(
            MappingBuilder<Source?, Destination?> builder)
        {
            builder.Members({|CS8604:Missing<D.Members<Source, Members>>()|});
            {|CS8604:Missing<MappingBuilder<Source?, Destination?>>()|}
                .Members(Present<D.Members<Source, Members>>());
            builder.Members({|CS8604:Missing<D.Members<Source, Destination, Members>>()|});
            {|CS8604:Missing<MappingBuilder<Source?, Destination?>>()|}
                .Members(Present<D.Members<Source, Destination, Members>>());
            builder.Members({|CS8604:Missing<D.Members<Source, Destination, Destination, Members>>()|});
            {|CS8604:Missing<MappingBuilder<Source?, Destination?>>()|}
                .Members(Present<D.Members<Source, Destination, Destination, Members>>());
            builder.Members({|CS8604:Missing<D.Members<Source, Destination, Destination, MappingContextMarker, Members>>()|});
            {|CS8604:Missing<MappingBuilder<Source?, Destination?>>()|}
                .Members(Present<D.Members<Source, Destination, Destination, MappingContextMarker, Members>>());
        }

        private static TValue? Missing<TValue>() where TValue : class => null;

        private static TValue Present<TValue>() where TValue : class =>
            throw new System.NotSupportedException();

        private static string? ReadNullable() => null;
    }
}
""";

        // lang=c#
        const string members =
"""
// <auto-generated />
#nullable enable

namespace Morphant.Generated.N_5e01468111660761710199b9666fe80e
{
    /// <summary>
    /// Maps members of <see cref="global::TestCase.Destination"/>.
    /// </summary>
    internal sealed record DestinationMembers
    {
        /// <summary>
        /// Maps <see cref="global::TestCase.Destination.NonNullable"/>.
        /// The matching implicit argument follows this rule. An explicit <c>Auto()</c> still requires a value even with <c>Ignore()</c>.
        /// </summary>
        public global::Morphant.Members.Member<string> NonNullable
        {
            get => null!;
            set { }
        }

        /// <summary>
        /// Maps <see cref="global::TestCase.Destination.Nullable"/>.
        /// The matching implicit argument follows this rule. An explicit <c>Auto()</c> still requires a value even with <c>Ignore()</c>.
        /// </summary>
        public global::Morphant.Members.Member<string?>? Nullable
        {
            get => null!;
            set { }
        }

        /// <summary>
        /// Maps <see cref="global::TestCase.Destination.AllowsNull"/>.
        /// The matching implicit argument follows this rule. An explicit <c>Auto()</c> still requires a value even with <c>Ignore()</c>.
        /// </summary>
        public global::Morphant.Members.Member<string?>? AllowsNull
        {
            get => null!;
            set { }
        }

        /// <summary>
        /// Maps <see cref="global::TestCase.Destination.DisallowsNull"/>.
        /// The matching implicit argument follows this rule. An explicit <c>Auto()</c> still requires a value even with <c>Ignore()</c>.
        /// </summary>
        public global::Morphant.Members.Member<string> DisallowsNull
        {
            get => null!;
            set { }
        }

        /// <summary>
        /// Maps <see cref="global::TestCase.Destination.NullableValue"/>.
        /// The matching implicit argument follows this rule. An explicit <c>Auto()</c> still requires a value even with <c>Ignore()</c>.
        /// </summary>
        public global::Morphant.Members.Member<int?>? NullableValue
        {
            get => null!;
            set { }
        }

        /// <summary>
        /// Maps <see cref="global::TestCase.Destination.NestedNullable"/>.
        /// The matching implicit argument follows this rule. An explicit <c>Auto()</c> still requires a value even with <c>Ignore()</c>.
        /// </summary>
        public global::Morphant.Members.Member<global::System.Collections.Generic.List<string?>> NestedNullable
        {
            get => null!;
            set { }
        }

        /// <summary>
        /// Maps <see cref="global::TestCase.Destination.DynamicValue"/>.
        /// The matching implicit argument follows this rule. An explicit <c>Auto()</c> still requires a value even with <c>Ignore()</c>.
        /// </summary>
        public global::Morphant.Members.Member<dynamic> DynamicValue
        {
            get => null!;
            set { }
        }

        #nullable disable annotations
        /// <summary>
        /// Maps <see cref="global::TestCase.Destination.LegacyValue"/>.
        /// The matching implicit argument follows this rule. An explicit <c>Auto()</c> still requires a value even with <c>Ignore()</c>.
        /// </summary>
        public global::Morphant.Members.Member<string> LegacyValue
        {
            get => null!;
            set { }
        }
        #nullable enable annotations
    }
}
""";

        // lang=c#
        const string extension =
"""
// <auto-generated />
#nullable enable

namespace Morphant
{
    internal static partial class MorphantGeneratedMappingExtensions
    {
        /// <summary>
        /// Configures destination members and matching automatic constructor arguments.
        /// </summary>
        /// <param name="builder">The mapping to configure.</param>
        /// <param name="members">Inline lambda. Unspecified members follow MemberSelection.</param>
        /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/api/members.md"/>
        public static global::Morphant.MappingBuilder<global::TestCase.Source, global::TestCase.Destination> Members(
        #nullable disable annotations
            this global::Morphant.MappingBuilder<global::TestCase.Source, global::TestCase.Destination
        #nullable enable annotations
                > builder,
            global::Morphant.Delegates.Members<global::TestCase.Source, global::Morphant.Generated.N_5e01468111660761710199b9666fe80e.DestinationMembers> members)
            => throw new global::Morphant.Exceptions.RuntimeInvocationNotSupportedException();

        /// <summary>
        /// Configures destination members and matching automatic constructor arguments.
        /// </summary>
        /// <param name="builder">The mapping to configure.</param>
        /// <param name="members">Inline lambda. Unspecified members follow MemberSelection.</param>
        /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/api/members.md"/>
        public static global::Morphant.MappingBuilder<global::TestCase.Source, global::TestCase.Destination> Members(
        #nullable disable annotations
            this global::Morphant.MappingBuilder<global::TestCase.Source, global::TestCase.Destination
        #nullable enable annotations
                > builder,
            global::Morphant.Delegates.Members<global::TestCase.Source, global::TestCase.Destination, global::Morphant.Generated.N_5e01468111660761710199b9666fe80e.DestinationMembers> members)
            => throw new global::Morphant.Exceptions.RuntimeInvocationNotSupportedException();

        /// <summary>
        /// Configures destination members and matching automatic constructor arguments.
        /// </summary>
        /// <param name="builder">The mapping to configure.</param>
        /// <param name="members">Inline lambda. Unspecified members follow MemberSelection.</param>
        /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/api/members.md"/>
        public static global::Morphant.MappingBuilder<global::TestCase.Source, global::TestCase.Destination> Members(
        #nullable disable annotations
            this global::Morphant.MappingBuilder<global::TestCase.Source, global::TestCase.Destination
        #nullable enable annotations
                > builder,
            global::Morphant.Delegates.Members<global::TestCase.Source, global::TestCase.Destination, global::TestCase.Destination, global::Morphant.Generated.N_5e01468111660761710199b9666fe80e.DestinationMembers> members)
            => throw new global::Morphant.Exceptions.RuntimeInvocationNotSupportedException();

        /// <summary>
        /// Configures destination members and matching automatic constructor arguments.
        /// </summary>
        /// <param name="builder">The mapping to configure.</param>
        /// <param name="members">Inline lambda. Unspecified members follow MemberSelection.</param>
        /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/api/members.md"/>
        public static global::Morphant.MappingBuilder<global::TestCase.Source, global::TestCase.Destination> Members(
        #nullable disable annotations
            this global::Morphant.MappingBuilder<global::TestCase.Source, global::TestCase.Destination
        #nullable enable annotations
                > builder,
            global::Morphant.Delegates.Members<global::TestCase.Source, global::TestCase.Destination, global::TestCase.Destination, global::Morphant.Context.MappingContextMarker, global::Morphant.Generated.N_5e01468111660761710199b9666fe80e.DestinationMembers> members)
            => throw new global::Morphant.Exceptions.RuntimeInvocationNotSupportedException();
    }
}
""";

        await MemberSurfaceGeneratorTest.RunAndAssert(
            LanguageVersion.CSharp9,
            source,
            (
                "Morphant.Generated.Member.Destination__5e01468111660761710199b9666fe80e.g.cs",
                members
            ),
            (
                "Morphant.Generated.MemberExtension.SourceToDestination__60d25ab29367c84e1ef867db66bdda1e.g.cs",
                extension
            ));
    }

}
