using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Morphant.Generator.PairConfiguration;
using Morphant.Generator.TypeMapperGeneration;

namespace Morphant.Generator.Settings;

internal static class MappingSettingApplicability
{
    public static bool HasConventionPath(
        PairConfigurationModel pair,
        MappingModeValue mode,
        NullDestinationHandlingValue? nullDestination,
        CancellationToken cancellationToken)
    {
        if (!pair.Pair.Capabilities.StructuredConstruction)
        {
            return false;
        }

        var canCreate = (mode & MappingModeValue.Create) != 0;
        var canUpdate = (mode & MappingModeValue.Update) != 0;
        var canUpdateWithoutPrevious =
            canUpdate &&
            CanBeNull(pair.Pair.DestinationType) &&
            nullDestination == NullDestinationHandlingValue.Create;
        var resultPolicy = pair.Declarative.ResultPolicies.FirstOrDefault();

        if (resultPolicy == default)
        {
            return canCreate || canUpdateWithoutPrevious;
        }

        if (resultPolicy.Kind is
            ResultPolicyKind.ConstructUsing or
            ResultPolicyKind.ResolveUsing ||
            !ContainsByConvention(resultPolicy, cancellationToken))
        {
            return false;
        }

        return resultPolicy.Kind == ResultPolicyKind.Construct
            ? canCreate || canUpdateWithoutPrevious
            : canCreate || canUpdate;
    }

    private static bool ContainsByConvention(
        ResultPolicyConfigurationModel resultPolicy,
        CancellationToken cancellationToken)
    {
        foreach (var invocation in resultPolicy.Expression.Syntax
                     .DescendantNodesAndSelf()
                     .OfType<InvocationExpressionSyntax>())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (DeclarativeIntrinsic.TryGetKind(
                    invocation,
                    resultPolicy.Expression.SemanticModel,
                    cancellationToken,
                    out var kind,
                    out _) &&
                kind == DeclarativeIntrinsicKind.ByConvention)
            {
                return true;
            }
        }

        return false;
    }

    private static bool CanBeNull(ITypeSymbol type)
    {
        return type.IsReferenceType ||
               type is INamedTypeSymbol named &&
               named.OriginalDefinition.SpecialType ==
                   SpecialType.System_Nullable_T;
    }
}
