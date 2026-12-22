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

        var paths = MappingExecutionPathSet.None;
        if ((mode & MappingModeValue.Create) != 0)
            paths |= MappingExecutionPathSet.Create;
        if ((mode & MappingModeValue.Update) != 0)
        {
            paths |= MappingExecutionPathSet.UpdateWithPrevious;
            if (CanBeNull(pair.Pair.DestinationType) && nullDestination == NullDestinationHandlingValue.Create)
                paths |= MappingExecutionPathSet.UpdateWithoutPrevious;
        }

        var policy = pair.Declarative.ResultPolicies.FirstOrDefault();
        if (policy == default)
            return (paths & MappingExecutionPathSet.NoPrevious) != 0;
        if (policy.Kind is ResultPolicyKind.ConstructUsing or ResultPolicyKind.ResolveUsing)
            return false;
        if (policy.Kind == ResultPolicyKind.Construct)
            paths &= MappingExecutionPathSet.NoPrevious;

        return paths != MappingExecutionPathSet.None && HasReachableMarker(policy, paths, cancellationToken);
    }

    private static bool HasReachableMarker(
        ResultPolicyConfigurationModel policy,
        MappingExecutionPathSet paths,
        CancellationToken cancellationToken)
    {
        var model = policy.Expression.SemanticModel;
        DeclarativeControlFlowCoverage? coverage = null;
        foreach (var invocation in policy.Expression.Syntax.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!StructuredConstructMappingPlanner.IsConventionMarker(invocation, model, cancellationToken))
                continue;

            if (coverage is null)
            {
                // A direct construction is unconditional. Leave unsupported callbacks
                // to the structured construction diagnostic.
                if (policy.Expression.Syntax is not LambdaExpressionSyntax lambda ||
                    lambda.ExpressionBody is BaseObjectCreationExpressionSyntax ||
                    !StructuredConstructMappingPlanner.TryGetLambdaParameters(lambda, model, policy.Form,
                        cancellationToken, out _, out var previous, out var context) ||
                    DeclarativeControlFlowPlanner.Build(lambda, previous, resultParameter: null, model,
                        cancellationToken) is not DeclarativeControlFlowProgram program)
                    return true;

                coverage = DeclarativeControlFlowCoverage.Analyze(program, model, previous, context,
                    program.GetRuntimeLocalInitializers(), cancellationToken);
            }

            // Coverage records the argument expression, including transparent wrappers.
            var reachable = MappingExecutionPathSet.All;
            foreach (var expression in invocation.AncestorsAndSelf().OfType<ExpressionSyntax>())
            {
                if (coverage.Expressions.TryGetValue(expression, out var branch))
                {
                    reachable = branch;
                    break;
                }
            }
            if ((paths & reachable) != 0)
                return true;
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
