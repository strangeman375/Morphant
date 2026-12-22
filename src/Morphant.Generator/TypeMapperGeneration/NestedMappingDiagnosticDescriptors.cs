using Microsoft.CodeAnalysis;
using Morphant.Generator.Diagnostics;

#pragma warning disable RS1032 // Messages are fixed by the public diagnostics catalog.

namespace Morphant.Generator.TypeMapperGeneration;

internal static class NestedMappingDiagnosticDescriptors
{
    private const string Category = "Morphant.NestedMapping";

    public static readonly DiagnosticDescriptor PairUnknown = Create(
        "MORPH0044",
        "Nested mapping types cannot be determined",
        "Cannot determine source or destination type for '{0}' in mapping " +
        "'{1}': {2}. Affected cases: {3}.");

    public static readonly DiagnosticDescriptor ResultIncompatible = Create(
        "MORPH0045",
        "Nested mapping result is incompatible",
        "Nested mapping result type '{0}' cannot be assigned to '{2}' in " +
        "mapping '{1}'. Affected cases: {3}.");

    public static readonly DiagnosticDescriptor UpdateDestinationInvalid =
        Create(
            "MORPH0046",
            "Nested Update destination is invalid",
            "Destination for nested '{0}' is invalid in mapping '{1}': " +
            "{2}. Affected cases: {3}.");

    public static readonly DiagnosticDescriptor TemplateOnly = new(
        "MORPH0069", "Nested mapping refers to a base template",
        "Mapping '{0}' is only a base template. Implement the pair with IncludeBase or provide an external mapper.",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true,
        helpLinkUri: DiagnosticHelpLink.For("MORPH0069"));

    public static readonly DiagnosticDescriptor OperationDisabled = Create(
        "MORPH0070", "Nested mapping operation is disabled",
        "Nested {0} of '{1}' is disabled by MappingMode.{2}. Enable {0} or call the supported operation explicitly.");

    public static readonly DiagnosticDescriptor NullableResult = new(
        "MORPH0071", "Nested mapping may assign null",
        "Nested {0} of '{1}' can assign null to a non-nullable target when the source is null " +
        "under NullSourceHandling.{2}. Guard the source or allow null on the target.",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true,
        helpLinkUri: DiagnosticHelpLink.For("MORPH0071"));

    public static readonly DiagnosticDescriptor CreationOnly = new(
        "MORPH0072", "Nested Update cannot apply creation values",
        "During Create, Map can reuse a prepared value for '{0}'. Update applies no mapped values " +
        "to that instance. Use Create to replace it or Update to keep it explicitly.",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true,
        helpLinkUri: DiagnosticHelpLink.For("MORPH0072"));

    private static DiagnosticDescriptor Create(
        string id,
        string title,
        string messageFormat)
    {
        return new DiagnosticDescriptor(
            id,
            title,
            messageFormat,
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: null,
            helpLinkUri: DiagnosticHelpLink.For(id),
            customTags: []);
    }
}
