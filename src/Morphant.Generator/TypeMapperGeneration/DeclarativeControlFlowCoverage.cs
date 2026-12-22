using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Morphant.Generator.TypeMapperGeneration;

// Completeness is a union across enabled paths. Keep the original program so
// that even a guard with a known outcome can account for observable reads.
internal sealed class DeclarativeControlFlowCoverage
{
    private readonly Dictionary<DeclarativeLeafSyntaxNode, MappingExecutionPathSet> _leaves = new();
    private readonly Dictionary<ExpressionSyntax, MappingExecutionPathSet> _expressions = new();

    public IReadOnlyDictionary<ExpressionSyntax, MappingExecutionPathSet> Expressions => _expressions;

    public DeclarativeBranchCoverage ForLeaf(DeclarativeLeafSyntaxNode leaf) => new(_leaves[leaf], Expressions);

    // A name match only enables path analysis. The nested planner binds the actual marker.
    public static bool MayCallNestedMapping(LambdaExpressionSyntax lambda) =>
        lambda.DescendantNodes().OfType<SimpleNameSyntax>().Any(static name =>
            name.Identifier.ValueText is "Map" or "Create" or "Update");

    public static DeclarativeControlFlowCoverage Analyze(
        DeclarativeControlFlowProgram program,
        SemanticModel model,
        IParameterSymbol? previous,
        IParameterSymbol? context,
        IReadOnlyDictionary<ISymbol, ExpressionSyntax> initializers,
        CancellationToken cancellationToken)
    {
        var coverage = new DeclarativeControlFlowCoverage();
        if (context is null)
        {
            Collect(MappingExecutionPathSet.NoPrevious);
        }
        else
        {
            Collect(MappingExecutionPathSet.Create);
            Collect(MappingExecutionPathSet.UpdateWithoutPrevious);
        }
        Collect(MappingExecutionPathSet.UpdateWithPrevious);
        return coverage;

        void Collect(MappingExecutionPathSet path)
        {
            var facts = new DeclarativeExecutionFacts(model, previous,
                path == MappingExecutionPathSet.UpdateWithPrevious, context, path, initializers,
                cancellationToken, forCoverage: true);
            Visit(program.Root, path, facts);
        }

        void Observe(ExpressionSyntax expression, MappingExecutionPathSet paths, DeclarativeExecutionFacts facts)
        {
            coverage._expressions.TryGetValue(expression, out var current);
            coverage._expressions[expression] = current | paths;
            VisitOperands(expression, paths, facts);
        }

        void VisitOperands(SyntaxNode node, MappingExecutionPathSet paths, DeclarativeExecutionFacts facts)
        {
            switch (node)
            {
                case ConditionalExpressionSyntax conditional:
                    Observe(conditional.Condition, paths, facts);
                    var known = facts.TryBoolean(conditional.Condition, out var selected);
                    Observe(conditional.WhenTrue, known && !selected ? MappingExecutionPathSet.None : paths, facts);
                    Observe(conditional.WhenFalse, known && selected ? MappingExecutionPathSet.None : paths, facts);
                    break;
                case BinaryExpressionSyntax binary when
                    binary.Kind() is SyntaxKind.LogicalAndExpression or SyntaxKind.LogicalOrExpression &&
                    binary.SyntaxTree == model.SyntaxTree &&
                    KnownPreviousGuard.IsBuiltInLogic(binary, model, cancellationToken):
                    Observe(binary.Left, paths, facts);
                    var skip = facts.TryBoolean(binary.Left, out var left) &&
                        left == binary.IsKind(SyntaxKind.LogicalOrExpression);
                    Observe(binary.Right, skip ? MappingExecutionPathSet.None : paths, facts);
                    break;
                default:
                    // A conditional may be nested inside a call, a cast or a
                    // throw expression. Only its operands can narrow the paths.
                    foreach (var child in node.ChildNodes()) VisitOperands(child, paths, facts);
                    break;
            }
        }

        void Visit(DeclarativeControlFlowSyntaxNode node, MappingExecutionPathSet paths, DeclarativeExecutionFacts facts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            switch (node)
            {
                case DeclarativeLeafSyntaxNode leaf:
                    coverage._leaves.TryGetValue(leaf, out var current);
                    coverage._leaves[leaf] = current | paths;
                    if (leaf.DirectExpression is { } direct) Observe(direct, paths, facts);
                    foreach (var argument in leaf.Arguments)
                        Observe(argument.Value, paths, facts);
                    foreach (var assignment in leaf.MemberAssignments)
                        Observe(assignment.Value, paths, facts);
                    break;
                case DeclarativeThrowSyntaxNode terminal:
                    Observe(terminal.Expression, paths, facts);
                    break;
                case DeclarativeLocalDeclarationsSyntaxNode locals:
                    if (!locals.Initializers.IsDefault)
                        foreach (var initializer in locals.Initializers) Observe(initializer, paths, facts);
                    Visit(locals.Next, paths, facts);
                    break;
                case DeclarativeEvaluationSyntaxNode evaluation:
                    Observe(evaluation.Expression, paths, facts);
                    Visit(evaluation.Next, paths, facts);
                    break;
                case DeclarativeConditionalSyntaxNode conditional:
                    Observe(conditional.Condition, paths, facts);
                    var known = facts.TryBoolean(conditional.Condition, out var selected);
                    Visit(conditional.WhenTrue, known && !selected ? MappingExecutionPathSet.None : paths, facts);
                    Visit(conditional.WhenFalse, known && selected ? MappingExecutionPathSet.None : paths, facts);
                    break;
                case DeclarativeSwitchSyntaxNode selection:
                    Observe(selection.GoverningExpression, paths, facts);
                    var remaining = paths;
                    DeclarativeControlFlowSyntaxNode? fallback = selection.Continuation;
                    foreach (var section in selection.Sections)
                    {
                        var branch = MappingExecutionPathSet.None;
                        foreach (var label in section.Labels)
                        {
                            if (label.Kind == DeclarativeSwitchLabelKind.Default)
                            {
                                fallback = section.Branch;
                                continue;
                            }

                            var matches = facts.MatchesLabel(selection.GoverningExpression, label);
                            if (label.WhenCondition is { } guard)
                            {
                                Observe(guard, matches == false ? MappingExecutionPathSet.None : remaining, facts);
                                if (!facts.TryBoolean(guard, out var enabled))
                                    matches = matches == false ? false : null;
                                else if (!enabled) matches = false;
                            }
                            if (matches != false) branch |= remaining;
                            if (matches == true) remaining = MappingExecutionPathSet.None;
                        }
                        Visit(section.Branch, branch, facts);
                    }
                    if (fallback is not null) Visit(fallback, remaining, facts);
                    break;
            }
        }
    }
}

internal sealed record DeclarativeBranchCoverage(
    MappingExecutionPathSet Paths,
    IReadOnlyDictionary<ExpressionSyntax, MappingExecutionPathSet> Expressions);
