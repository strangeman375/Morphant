using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Morphant.Generator.TypeMapperGeneration;

internal static class StructuredPreviousValuePolicy
{
    public static ExpressionSyntax? FindUnavailableRead(
        ExpressionSyntax expression,
        IParameterSymbol previous,
        SemanticModel semanticModel,
        Func<ExpressionSyntax, bool?> evaluateCondition,
        CancellationToken cancellationToken)
    {
        ExpressionSyntax? Find(ExpressionSyntax value) => FindUnavailableRead(
            value, previous, semanticModel, evaluateCondition, cancellationToken);

        expression = Unwrap(expression);
        if (expression is AnonymousFunctionExpressionSyntax)
        {
            return null;
        }

        if (expression is InvocationExpressionSyntax
            { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" } } &&
            semanticModel.GetConstantValue(expression, cancellationToken).HasValue)
        {
            return null;
        }

        if (expression is MemberAccessExpressionSyntax access &&
            semanticModel.GetSymbolInfo(access, cancellationToken).Symbol is
                IPropertySymbol { Name: "Value" } property &&
            SymbolEqualityComparer.Default.Equals(property.ContainingType, previous.Type) &&
            IsOption(access.Expression, previous, semanticModel, cancellationToken))
        {
            return access;
        }

        if (expression is ConditionalExpressionSyntax conditional)
        {
            return Find(conditional.Condition) ??
                (evaluateCondition(conditional.Condition) switch
                {
                    true => Find(conditional.WhenTrue),
                    false => Find(conditional.WhenFalse),
                    _ => Find(conditional.WhenTrue) ?? Find(conditional.WhenFalse)
                });
        }

        if (expression is BinaryExpressionSyntax binary &&
            (binary.IsKind(SyntaxKind.LogicalAndExpression) ||
             binary.IsKind(SyntaxKind.LogicalOrExpression)) &&
            KnownPreviousGuard.IsBuiltInLogic(binary, semanticModel, cancellationToken))
        {
            return Find(binary.Left) ??
                (evaluateCondition(binary.Left) ==
                    binary.IsKind(SyntaxKind.LogicalOrExpression)
                    ? null : Find(binary.Right));
        }

        if (expression is SwitchExpressionSyntax selection)
        {
            if (Find(selection.GoverningExpression) is { } inputRead)
                return inputRead;

            var input = evaluateCondition(selection.GoverningExpression);
            foreach (var arm in selection.Arms)
            {
                var matches = input is { } value
                    ? DeclarativeExecutionFacts.MatchConstantPattern(
                        value, arm.Pattern, semanticModel, cancellationToken)
                    : null;
                if (matches == false) continue;
                if (arm.WhenClause is { } guard)
                {
                    if (Find(guard.Condition) is { } guardRead) return guardRead;
                    var enabled = evaluateCondition(guard.Condition);
                    if (enabled == false) continue;
                    if (enabled is null) matches = null;
                }
                if (Find(arm.Expression) is { } read) return read;
                if (matches == true) break;
            }
            return null;
        }

        foreach (var child in expression.DescendantNodes(
                     node => node == expression || node is not ExpressionSyntax)
                     .OfType<ExpressionSyntax>())
        {
            if (Find(child) is { } read)
            {
                return read;
            }
        }

        return null;
    }

    public static bool TryGetBooleanInitializer(
        ExpressionSyntax expression, SemanticModel semanticModel,
        CancellationToken cancellationToken, out ExpressionSyntax initializer)
    {
        if (semanticModel.GetSymbolInfo(expression, cancellationToken).Symbol is
                ILocalSymbol { Type.SpecialType: SpecialType.System_Boolean } local &&
            local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken)
                is VariableDeclaratorSyntax { Initializer.Value: { } value } &&
            value.Span.End < expression.SpanStart &&
            IsUnchanged(local, expression, semanticModel, cancellationToken))
        {
            initializer = value;
            return true;
        }
        initializer = null!;
        return false;
    }

    public static bool TryGetOrigin(
        ExpressionSyntax expression,
        IParameterSymbol previous,
        SemanticModel semanticModel,
        CancellationToken cancellationToken,
        out ExpressionSyntax origin,
        out ImmutableArray<DeclarativeTerminalAliasSyntax> aliases)
    {
        var resolvedAliases =
            ImmutableArray.CreateBuilder<DeclarativeTerminalAliasSyntax>();
        var visited = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var current = Unwrap(expression);

        while (semanticModel.GetSymbolInfo(current, cancellationToken).Symbol
                   is ILocalSymbol local &&
               visited.Add(local))
        {
            if (!IsUnchanged(local, current, semanticModel, cancellationToken))
            {
                if (!HasPreviousBinding(local, current, previous, semanticModel, cancellationToken))
                    break;

                origin = current;
                aliases = resolvedAliases.ToImmutable().Reverse().ToImmutableArray();
                return true;
            }

            var declaration = local.DeclaringSyntaxReferences
                .FirstOrDefault()?.GetSyntax(cancellationToken);

            if (declaration is SingleVariableDesignationSyntax
                {
                    Parent: DeclarationExpressionSyntax
                    {
                        Parent: ArgumentSyntax
                        {
                            Parent.Parent: InvocationExpressionSyntax invocation
                        }
                    }
                } &&
                IsTryGetValue(invocation, previous, semanticModel,
                    cancellationToken))
            {
                origin = current;
                aliases = resolvedAliases.ToImmutable().Reverse().ToImmutableArray();
                return true;
            }

            if (declaration is not VariableDeclaratorSyntax
                {
                    Initializer.Value: { } initializer
                } ||
                !SymbolEqualityComparer.Default.Equals(
                    local.Type,
                    semanticModel.GetTypeInfo(initializer, cancellationToken).Type))
            {
                break;
            }

            resolvedAliases.Add(new DeclarativeTerminalAliasSyntax(
                current, initializer));
            current = Unwrap(initializer);
        }

        origin = current;
        aliases = resolvedAliases.ToImmutable().Reverse().ToImmutableArray();
        return current is MemberAccessExpressionSyntax access &&
               semanticModel.GetSymbolInfo(access, cancellationToken).Symbol is
                   IPropertySymbol { Name: "Value" } property &&
               SymbolEqualityComparer.Default.Equals(
                   property.ContainingType, previous.Type) &&
               IsOption(access.Expression, previous, semanticModel,
                   cancellationToken);
    }

    public static bool IsOption(
        ExpressionSyntax expression,
        IParameterSymbol previous,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var visited = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        expression = Unwrap(expression);

        while (semanticModel.GetSymbolInfo(expression, cancellationToken).Symbol
                   is ILocalSymbol local &&
               visited.Add(local) &&
               IsUnchanged(local, expression, semanticModel, cancellationToken) &&
               local.DeclaringSyntaxReferences.FirstOrDefault()
                   ?.GetSyntax(cancellationToken) is VariableDeclaratorSyntax
                   {
                       Initializer.Value: { } initializer
                   } &&
               SymbolEqualityComparer.Default.Equals(local.Type, previous.Type))
        {
            expression = Unwrap(initializer);
        }

        return SymbolEqualityComparer.Default.Equals(
            semanticModel.GetSymbolInfo(expression, cancellationToken).Symbol,
            previous);
    }

    public static bool IsTryGetValue(
        InvocationExpressionSyntax invocation,
        IParameterSymbol previous,
        SemanticModel semanticModel,
        CancellationToken cancellationToken) =>
        invocation.Expression is MemberAccessExpressionSyntax access &&
        semanticModel.GetSymbolInfo(invocation, cancellationToken).Symbol is
            IMethodSymbol { Name: "TryGetValue", Parameters.Length: 1 } method &&
        method.Parameters[0].RefKind == RefKind.Out &&
        SymbolEqualityComparer.Default.Equals(method.ContainingType, previous.Type) &&
        IsOption(access.Expression, previous, semanticModel, cancellationToken);

    private static bool HasPreviousBinding(
        ILocalSymbol local,
        ExpressionSyntax use,
        IParameterSymbol previous,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        // A predeclared variable may still contain its initial value. Only a
        // check that must have executed before this use establishes its origin.
        foreach (var ancestor in use.Ancestors())
        {
            if (ancestor is ConditionalExpressionSyntax choice &&
                choice.Condition.Span.End <= use.SpanStart &&
                Binds(choice.Condition, choice.WhenTrue.Span.Contains(use.Span)))
                return true;

            if (ancestor is SwitchExpressionSyntax selection &&
                selection.GoverningExpression.Span.End <= use.SpanStart && Binds(selection.GoverningExpression))
                return true;

            if (ancestor is not StatementSyntax statement)
                continue;

            if (statement is IfStatementSyntax guard &&
                guard.Condition.Span.End <= use.SpanStart &&
                Binds(guard.Condition, guard.Statement.Span.Contains(use.Span)))
                return true;

            if (statement is SwitchStatementSyntax @switch &&
                @switch.Expression.Span.End <= use.SpanStart && Binds(@switch.Expression))
                return true;

            if (statement.Parent is not BlockSyntax block)
                continue;

            foreach (var earlier in block.Statements)
            {
                if (earlier == statement) break;
                if (earlier is IfStatementSyntax branch && Binds(branch.Condition, ContinuingOutcome(branch)) ||
                    earlier is LocalDeclarationStatementSyntax declaration &&
                    declaration.Declaration.Variables.Any(variable =>
                        variable.Initializer is { } initializer && Binds(initializer.Value)))
                    return true;
            }
        }

        return false;

        bool? ContinuingOutcome(IfStatementSyntax branch)
        {
            if (Ends(branch.Statement)) return false;
            if (branch.Else is { } alternative && Ends(alternative.Statement)) return true;
            return null;
        }

        bool Ends(StatementSyntax branch) =>
            semanticModel.AnalyzeControlFlow(branch) is { Succeeded: true, EndPointIsReachable: false };

        bool Binds(ExpressionSyntax expression, bool? outcome = null)
        {
            expression = Unwrap(expression);
            if (expression is IdentifierNameSyntax && outcome is not null &&
                TryGetBooleanInitializer(expression, semanticModel, cancellationToken, out var initializer))
                return Binds(initializer, outcome);

            if (expression is PrefixUnaryExpressionSyntax prefix &&
                prefix.IsKind(SyntaxKind.LogicalNotExpression) &&
                KnownPreviousGuard.IsBuiltInLogic(prefix, semanticModel, cancellationToken))
                return Binds(prefix.Operand, !outcome);
            if (expression is BinaryExpressionSyntax binary &&
                (binary.IsKind(SyntaxKind.LogicalAndExpression) ||
                 binary.IsKind(SyntaxKind.LogicalOrExpression)) &&
                KnownPreviousGuard.IsBuiltInLogic(binary, semanticModel, cancellationToken))
            {
                // Both operands ran for a true && or a false ||. Otherwise
                // only the left operand is certain to have been evaluated.
                return outcome == binary.IsKind(SyntaxKind.LogicalAndExpression)
                    ? Binds(binary.Left, outcome) || Binds(binary.Right, outcome)
                    : Binds(binary.Left);
            }

            if (expression is not InvocationExpressionSyntax invocation ||
                !IsTryGetValue(invocation, previous, semanticModel, cancellationToken))
                return false;

            var argument = invocation.ArgumentList.Arguments[0];
            return SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetSymbolInfo(argument.Expression, cancellationToken).Symbol, local) &&
                IsUnchanged(local, use, semanticModel, cancellationToken, argument);
        }
    }

    public static bool IsUnchanged(
        ILocalSymbol local,
        ExpressionSyntax use,
        SemanticModel semanticModel,
        CancellationToken cancellationToken,
        ArgumentSyntax? binding = null)
    {
        var lambda = use.Ancestors().OfType<LambdaExpressionSyntax>().FirstOrDefault();
        if (lambda is null)
        {
            return false;
        }

        foreach (var identifier in lambda.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol,
                    local))
            {
                continue;
            }

            foreach (var ancestor in identifier.Ancestors().TakeWhile(node => node != lambda))
            {
                if (ancestor is AssignmentExpressionSyntax assignment &&
                        assignment.Left.Span.Contains(identifier.Span) ||
                    ancestor is ArgumentSyntax argument && argument != binding &&
                        (argument.RefKindKeyword.IsKind(SyntaxKind.RefKeyword) ||
                         argument.RefKindKeyword.IsKind(SyntaxKind.OutKeyword)) ||
                    ancestor is RefExpressionSyntax ||
                    ancestor is PrefixUnaryExpressionSyntax prefix &&
                        (prefix.IsKind(SyntaxKind.PreIncrementExpression) ||
                         prefix.IsKind(SyntaxKind.PreDecrementExpression)) ||
                    ancestor is PostfixUnaryExpressionSyntax postfix &&
                        (postfix.IsKind(SyntaxKind.PostIncrementExpression) ||
                         postfix.IsKind(SyntaxKind.PostDecrementExpression)) ||
                    local.Type.IsValueType &&
                    ancestor is InvocationExpressionSyntax invocation &&
                    invocation.Expression is MemberAccessExpressionSyntax access &&
                    IsWritableReceiver(access.Expression, local, semanticModel, cancellationToken) &&
                    MayMutateReceiver(semanticModel.GetSymbolInfo(invocation, cancellationToken)
                        .Symbol as IMethodSymbol) ||
                    local.Type.IsValueType &&
                    ancestor is MemberAccessExpressionSyntax propertyAccess &&
                    IsWritableReceiver(propertyAccess.Expression, local, semanticModel, cancellationToken) &&
                    semanticModel.GetSymbolInfo(propertyAccess, cancellationToken).Symbol is
                        IPropertySymbol { GetMethod.IsReadOnly: false })
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool MayMutateReceiver(IMethodSymbol? method) =>
        method?.ReducedFrom is { } extension
            ? extension.Parameters[0].RefKind == RefKind.Ref
            : method is not { IsReadOnly: true };

    private static bool IsWritableReceiver(
        ExpressionSyntax receiver, ILocalSymbol local, SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        receiver = Unwrap(receiver);
        var symbol = semanticModel.GetSymbolInfo(receiver, cancellationToken).Symbol;
        if (SymbolEqualityComparer.Default.Equals(symbol, local)) return true;

        // A field can be part of the same struct storage. Ordinary properties
        // return copies, and reference-type members refer to separate objects.
        return receiver is MemberAccessExpressionSyntax access &&
            (symbol is IFieldSymbol { IsReadOnly: false, Type.IsValueType: true } ||
             symbol is IPropertySymbol { ReturnsByRef: true, Type.IsValueType: true }) &&
            IsWritableReceiver(access.Expression, local, semanticModel, cancellationToken);
    }

    private static ExpressionSyntax Unwrap(ExpressionSyntax expression)
    {
        while (true)
        {
            switch (expression)
            {
                case ParenthesizedExpressionSyntax parenthesized:
                    expression = parenthesized.Expression;
                    break;
                case PostfixUnaryExpressionSyntax postfix
                    when postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression):
                    expression = postfix.Operand;
                    break;
                default:
                    return expression;
            }
        }
    }
}
