using System.Text;
using Microsoft.CodeAnalysis;

namespace Morphant.Generator.TypeMapperGeneration;

internal static class TypeMapperMappingTypePolicy
{
    private static readonly SymbolDisplayFormat FullyQualifiedRuntime = new(
        globalNamespaceStyle:
            SymbolDisplayGlobalNamespaceStyle.Included,
        typeQualificationStyle:
            SymbolDisplayTypeQualificationStyle
                .NameAndContainingTypesAndNamespaces,
        genericsOptions:
            SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions:
            SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers |
            SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

    public static string GetGeneratedTypeName(
        ITypeSymbol type)
    {
        var builder = new StringBuilder();

        foreach (var part in type.ToDisplayParts(
                     SymbolDisplayFormats.FullyQualifiedNullable))
        {
            builder.Append(
                part.Symbol is IDynamicTypeSymbol ||
                part.Kind == SymbolDisplayPartKind.Keyword &&
                part.ToString() == "dynamic"
                    ? "object"
                    : part.ToString());
        }

        return builder.ToString();
    }

    public static string GetGeneratedMaybeNullTypeName(
        ITypeSymbol type)
    {
        if (!type.IsValueType)
        {
            type = type.WithNullableAnnotation(
                NullableAnnotation.Annotated);
        }

        return GetGeneratedTypeName(type);
    }

    public static string GetGeneratedRuntimeTypeName(ITypeSymbol type)
    {
        var builder = new StringBuilder();

        foreach (var part in type.ToDisplayParts(FullyQualifiedRuntime))
        {
            builder.Append(
                part.Symbol is IDynamicTypeSymbol ||
                part.Kind == SymbolDisplayPartKind.Keyword &&
                part.ToString() == "dynamic"
                    ? "object"
                    : part.ToString());
        }

        return builder.ToString();
    }

    public static string GetGeneratedTypePatternName(ITypeSymbol type)
    {
        // Tuple syntax in a pattern deconstructs the input.
        if (type is INamedTypeSymbol { IsTupleType: true, Arity: > 1 } tuple)
        {
            var arguments = tuple.TypeArguments.Select(GetGeneratedTypeName);
            return "global::System.ValueTuple<" + string.Join(", ", arguments) + ">";
        }

        // A type pattern cannot include the outer annotation of an open T?.
        return GetGeneratedTypeName(type.WithNullableAnnotation(NullableAnnotation.NotAnnotated));
    }
}
