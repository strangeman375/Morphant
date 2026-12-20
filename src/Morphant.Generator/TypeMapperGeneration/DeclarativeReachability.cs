using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Morphant.Generator.TypeMapperGeneration;

internal static class DeclarativeReachability
{
    public static bool IsStaticallyReachable(
        SyntaxNode node,
        SyntaxNode root,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        for (var current = node;
             current.Parent is { } parent &&
             !ReferenceEquals(current, root);
             current = parent)
        {
            cancellationToken.ThrowIfCancellationRequested();

            switch (parent)
            {
                case IfStatementSyntax ifStatement:
                    var ifCondition = GetBooleanConstant(
                        ifStatement.Condition,
                        semanticModel,
                        cancellationToken);

                    if ((ifCondition == false &&
                         ReferenceEquals(current, ifStatement.Statement)) ||
                        (ifCondition == true &&
                         ReferenceEquals(current, ifStatement.Else)))
                    {
                        return false;
                    }

                    break;

                case ConditionalExpressionSyntax conditional:
                    var conditionalCondition = GetBooleanConstant(
                        conditional.Condition,
                        semanticModel,
                        cancellationToken);

                    if ((conditionalCondition == false &&
                         ReferenceEquals(current, conditional.WhenTrue)) ||
                        (conditionalCondition == true &&
                         ReferenceEquals(current, conditional.WhenFalse)))
                    {
                        return false;
                    }

                    break;

                case BinaryExpressionSyntax binary
                    when ReferenceEquals(current, binary.Right):
                    var left = GetBooleanConstant(
                        binary.Left,
                        semanticModel,
                        cancellationToken);

                    if ((binary.IsKind(
                             SyntaxKind.LogicalAndExpression) &&
                         left == false) ||
                        (binary.IsKind(
                             SyntaxKind.LogicalOrExpression) &&
                         left == true))
                    {
                        return false;
                    }

                    break;
            }
        }

        return true;
    }

    public static bool? GetBooleanConstant(
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var value = semanticModel.GetConstantValue(
            expression,
            cancellationToken);

        return value.HasValue && value.Value is bool boolean
            ? boolean
            : null;
    }
}
