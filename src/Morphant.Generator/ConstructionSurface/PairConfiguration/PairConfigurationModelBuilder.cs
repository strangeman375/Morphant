using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Morphant.Generator.MappingPair;

namespace Morphant.Generator.ConstructionSurface.PairConfiguration;

internal static class PairConfigurationModelBuilder
{
    public static PairConfigurationModel Build(
        MappingPairModel pair,
        Compilation compilation)
    {
        var typeParameters = GeneratedTypeNameBuilder.CollectTypeParameters(
            pair.SourceType, pair.DestinationType);
        var typeParameterNames =
            GeneratedTypeNameBuilder.AllocateTypeParameterNames(
                typeParameters);
        var sourceType = pair.SourceType;
        var destinationType = pair.DestinationType;
        var declarativeSourceType =
            MappingTypeNormalization.NormalizeDeclarativeSource(
                sourceType,
                compilation,
                normalizeDynamic: false);
        var manualSourceType =
            MappingTypeNormalization.NormalizeManualSource(
                sourceType,
                compilation,
                normalizeDynamic: false);
        var previousDestinationType =
            MappingTypeNormalization.NormalizePreviousDestination(
                destinationType,
                compilation,
                normalizeDynamic: false);
        var sourceTypeName = GeneratedTypeNameBuilder.Build(
            sourceType,
            typeParameterNames,
            normalizeDynamic: false);
        var destinationTypeName = GeneratedTypeNameBuilder.Build(
            destinationType,
            typeParameterNames,
            normalizeDynamic: false);
        var builderTypeName =
            $"global::Morphant.MappingBuilder<{sourceTypeName}, {destinationTypeName}>";
        var tupleShape = BclTupleShapePolicy.TryCreate(
            previousDestinationType);
        var typeParameterModels = PairTypeParameterModelBuilder.Build(
            sourceType,
            destinationType,
            typeParameters,
            typeParameterNames,
            compilation);

        return new PairConfigurationModel(
            builderTypeName,
            BuildReceiverParameter(sourceType, sourceTypeName, destinationType, destinationTypeName),
            HasIncludeMembers(pair.Capabilities, declarativeSourceType),
            GeneratedTypeNameBuilder.Build(
                declarativeSourceType,
                typeParameterNames,
                normalizeDynamic: false),
            GeneratedTypeNameBuilder.Build(
                manualSourceType,
                typeParameterNames,
                normalizeDynamic: false),
            GeneratedTypeNameBuilder.Build(
                MappingTypeNormalization.NormalizeManualSource(destinationType, compilation, normalizeDynamic: false),
                typeParameterNames,
                normalizeDynamic: false),
            !destinationType.IsValueType || MappingTypeNormalization.IsNullableValue(destinationType),
            GeneratedTypeNameBuilder.Build(
                previousDestinationType,
                typeParameterNames,
                normalizeDynamic: false),
            pair.Capabilities.StructuredConstruction,
            pair.Capabilities.StructuredConstruction
                ? tupleShape is { } constructionTuple
                    ? BclTuplePlanNaming.BuildPlanTypeReference(
                        constructionTuple,
                        BclTuplePlanNaming.BuildConstructionTypeName(
                            constructionTuple),
                        compilation,
                        typeParameterNames)
                    : BuildPlanTypeName(
                        (INamedTypeSymbol)previousDestinationType,
                        typeParameterNames,
                        GeneratedPlanNaming.BuildConstructionTypeName,
                        compilation)
                : destinationTypeName,
            pair.Capabilities.Members
                ? tupleShape is { } membersTuple
                    ? BclTuplePlanNaming.BuildPlanTypeReference(
                        membersTuple,
                        BclTuplePlanNaming.BuildMembersTypeName(
                            membersTuple),
                        compilation,
                        typeParameterNames)
                    : BuildPlanTypeName(
                        (INamedTypeSymbol)previousDestinationType,
                        typeParameterNames,
                        GeneratedPlanNaming.BuildMembersTypeName,
                        compilation)
                : null,
            typeParameterModels)
        {
            ObsoleteWarnings = ObsoleteTypeWarnings.Collect(
                sourceType, destinationType)
        };
    }

    // IncludeMembers adds source members to destination conventions, so it
    // needs a source with nested objects and a destination with conventions.
    private static bool HasIncludeMembers(
        MappingPairCapabilities capabilities,
        ITypeSymbol declarativeSource)
    {
        return (capabilities.Members || capabilities.StructuredConstruction) &&
               declarativeSource.TypeKind is not (
                   TypeKind.Enum or
                   TypeKind.Array or
                   TypeKind.Delegate or
                   TypeKind.Pointer or
                   TypeKind.FunctionPointer or
                   TypeKind.Dynamic or
                   TypeKind.TypeParameter or
                   TypeKind.Error) &&
               declarativeSource.SpecialType is not (
                   SpecialType.System_Object or
                   SpecialType.System_Boolean or
                   SpecialType.System_Char or
                   SpecialType.System_SByte or
                   SpecialType.System_Byte or
                   SpecialType.System_Int16 or
                   SpecialType.System_UInt16 or
                   SpecialType.System_Int32 or
                   SpecialType.System_UInt32 or
                   SpecialType.System_Int64 or
                   SpecialType.System_UInt64 or
                   SpecialType.System_Decimal or
                   SpecialType.System_Single or
                   SpecialType.System_Double or
                   SpecialType.System_String or
                   SpecialType.System_IntPtr or
                   SpecialType.System_UIntPtr);
    }

    private static string BuildReceiverParameter(
        ITypeSymbol source, string sourceName,
        ITypeSymbol destination, string destinationName)
    {
        const string prefix = "    this global::Morphant.MappingBuilder<";
        const string suffix = "> builder,";
        if (!source.IsReferenceType && !destination.IsReferenceType)
        {
            return prefix + sourceName + ", " + destinationName + suffix;
        }

        // Nullable context is read at a named type's last token or an
        // array's outer rank. Only the outer source and destination are
        // oblivious, so both registration spellings bind without CS8620.
        // Nested arguments stay annotated for type inference, and the final
        // '>' keeps the builder itself non-null for null-receiver warnings.
        var lines = new List<string>();
        var line = prefix;
        bool? enabled = null;

        AppendType(source, sourceName);
        line += ", ";
        AppendType(destination, destinationName);
        SetContext(true);
        lines.Add(line + suffix);
        return string.Join("\n", lines);

        void SetContext(bool next)
        {
            if (enabled == next) return;
            if (enabled.HasValue)
            {
                lines.Add(line.TrimEnd());
                line = "        ";
            }

            if (enabled.HasValue || !next)
            {
                lines.Add(next ? "#nullable enable annotations" : "#nullable disable annotations");
            }

            enabled = next;
        }

        void AppendType(ITypeSymbol type, string name)
        {
            if (type is INamedTypeSymbol { IsGenericType: false } && !type.IsReferenceType)
            {
                line += name;
                return;
            }

            if (type.IsReferenceType && (type is IArrayTypeSymbol || name.Contains('<')))
            {
                var syntax = SyntaxFactory.ParseTypeName(name);
                var token = syntax is ArrayTypeSyntax array
                    ? array.RankSpecifiers[0].CloseBracketToken
                    : syntax.GetLastToken();
                SetContext(true);
                line += name.Substring(0, token.SpanStart);
                SetContext(false);
                line += token.Text;
                if (token.Span.End < name.Length) SetContext(true);
                line += name.Substring(token.Span.End);
                return;
            }

            SetContext(!type.IsReferenceType);
            line += name;
        }
    }

    private static string BuildPlanTypeName(
        INamedTypeSymbol destinationType,
        IReadOnlyDictionary<ITypeParameterSymbol, string> typeParameterNames,
        Func<INamedTypeSymbol, string> buildTypeName,
        Compilation compilation)
    {
        var definition = destinationType.OriginalDefinition;
        var planNamespace =
            GeneratedPlanNaming.BuildNamespace(definition, compilation);
        var planTypeName = buildTypeName(definition);
        var arguments = CollectTypeArguments(destinationType);

        return "global::" +
               planNamespace +
               "." +
               planTypeName +
               (arguments.IsEmpty
                   ? string.Empty
                   : "<" +
                     string.Join(
                         ", ",
                         arguments.Select(argument =>
                            GeneratedTypeNameBuilder.Build(
                                argument,
                                typeParameterNames,
                                normalizeDynamic: false))) +
                     ">");
    }

    private static ImmutableArray<ITypeSymbol> CollectTypeArguments(
        INamedTypeSymbol destinationType)
    {
        var containingTypes = new Stack<INamedTypeSymbol>();

        for (var current = destinationType;
             current is not null;
             current = current.ContainingType)
        {
            containingTypes.Push(current);
        }

        var result = ImmutableArray.CreateBuilder<ITypeSymbol>();

        while (containingTypes.Count > 0)
        {
            result.AddRange(containingTypes.Pop().TypeArguments);
        }

        return result.ToImmutable();
    }
}
