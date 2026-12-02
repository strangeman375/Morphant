using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Morphant.Generator.TypeMapperGeneration;

internal static class ConditionEvaluation
{
    private const string MarkerSuffix = "BooleanDiscard*/";

    public static TypeMapperControlFlowNode Preserve(
        ExpressionSyntax condition, TypeMapperRewrittenDependencyExpression rewritten,
        TypeMapperControlFlowNode continuation, SemanticModel semantic, CancellationToken cancellationToken)
    {
        var isBoolean = condition.SyntaxTree == semantic.SyntaxTree &&
            semantic.GetTypeInfo(condition, cancellationToken).Type?.SpecialType == SpecialType.System_Boolean;
        var standaloneCall = isBoolean && condition is InvocationExpressionSyntax &&
            SyntaxFactory.ParseExpression(rewritten.Expression) is InvocationExpressionSyntax;
        return new TypeMapperControlFlowNode(
            ImmutableArray<TypeMapperLocalValueModel>.Empty, Condition: null, WhenTrue: null, WhenFalse: null,
            Leaf: null, ThrowExpression: null, EvaluationExpression: rewritten.Expression,
            EvaluationContinuation: continuation, EvaluationDependency: rewritten.DependencyExpression,
            EvaluationKind: standaloneCall ? EvaluationKind.Statement : EvaluationKind.Condition,
            BooleanDiscardMarker: isBoolean && !standaloneCall ? Marker(semantic.Compilation) : null);
    }

    public static GeneratedMapperSyntax RestoreDiscards(GeneratedMapperSyntax source)
    {
        if (!source.Contains(MarkerSuffix)) return source;
        var marker = Marker(source.Compilation);
        var changes = new List<TextChange>();
        foreach (var statement in source.Root.DescendantNodes().OfType<IfStatementSyntax>())
        {
            if (statement.Statement is not BlockSyntax block) continue;
            var origin = block.OpenBraceToken.TrailingTrivia.FirstOrDefault(trivia =>
                trivia.IsKind(SyntaxKind.MultiLineCommentTrivia) && trivia.ToString() == marker);
            if (origin == default) continue;

            // An inaccessible member still binds the name and prevents a discard.
            var binding = source.SemanticModel.GetSpeculativeSymbolInfo(statement.SpanStart,
                SyntaxFactory.IdentifierName("_"), SpeculativeBindingOption.BindAsExpression);
            if (binding.Symbol is null && binding.CandidateSymbols.IsEmpty)
            {
                changes.Add(new TextChange(TextSpan.FromBounds(statement.SpanStart, statement.OpenParenToken.Span.End), "_ = "));
                changes.Add(new TextChange(TextSpan.FromBounds(statement.CloseParenToken.SpanStart, block.Span.End), ";"));
            }
            else
            {
                changes.Add(new TextChange(origin.Span, string.Empty));
            }
        }
        return source.WithChanges(changes);
    }

    private static string Marker(Compilation compilation) =>
        ExtensionInvocationSimplifier.MarkerScopePrefix(compilation) + MarkerSuffix;
}
