using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Morphant.Generator.TypeMapperGeneration;

internal static class DeclarativeControlFlowLowerer
{
    public static TypeMapperControlFlowNode PreserveLocalNames(
        TypeMapperControlFlowNode node)
    {
        var locals = node.Locals.Select(local =>
                local with { IsSynthetic = true })
            .ToImmutableArray();

        if (node.EvaluationContinuation is { } evaluationContinuation)
        {
            return node with
            {
                Locals = locals,
                EvaluationContinuation = PreserveLocalNames(
                    evaluationContinuation)
            };
        }

        if (node.SwitchExpression is not null)
        {
            return node with
            {
                Locals = locals,
                SwitchSections = node.SwitchSections.Select(section =>
                        section with
                        {
                            Branch = PreserveLocalNames(section.Branch)
                        })
                    .ToImmutableArray(),
                SwitchContinuation = node.SwitchContinuation is
                    { } continuation
                    ? PreserveLocalNames(continuation)
                    : null
            };
        }

        if (node.Condition is not null)
        {
            return node with
            {
                Locals = locals,
                WhenTrue = PreserveLocalNames(node.WhenTrue!),
                WhenFalse = PreserveLocalNames(node.WhenFalse!)
            };
        }

        return node with { Locals = locals };
    }

    public static bool TryBuildMemberControlFlow(
        DeclarativeControlFlowProgram program,
        SemanticModel semanticModel,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType,
        IParameterSymbol sourceParameter,
        string sourceName,
        IParameterSymbol? previousParameter,
        PreviousExpressionSubstitution? previousSubstitution,
        IParameterSymbol? resultParameter,
        string? resultName,
        IParameterSymbol? contextParameter,
        string? contextName,
        SyntaxNode transferScope,
        TypeMapperMappingModel mapping,
        MemberPlanningObservation? throwObservation,
        Func<DeclarativeLeafSyntaxNode,
            TypeMapperMemberControlFlowLeafModel> buildLeaf,
        MappingExecutionPathSet paths,
        CancellationToken cancellationToken,
        out TypeMapperMemberControlFlowNode root)
    {
        TypeMapperControlFlowNode BuildLeaf(
            DeclarativeLeafSyntaxNode leaf)
        {
            var memberLeaf = buildLeaf(leaf);
            var leafMapping = mapping with
            {
                CreateDirectExpression = null,
                UpdateDirectExpression = null,
                CreateFactory = null,
                CreateConstructor = null,
                CreateTupleReconstruction = null,
                CreateMemberMappings = ImmutableArray<TypeMapperMemberMappingModel>.Empty,
                CreatePostMemberMappings = ImmutableArray<TypeMapperMemberMappingModel>.Empty,
                UpdateMemberMappings = memberLeaf.MemberMappings,
                ControlFlow = null,
                CreateFailure = null,
                UpdateFailure = null,
                Failure = memberLeaf.Failure,
                MemberObservation = memberLeaf.MemberObservation,
                PostMemberControlFlow = null
            };

            return new TypeMapperControlFlowNode(
                Locals: ImmutableArray<TypeMapperLocalValueModel>.Empty,
                Condition: null,
                WhenTrue: null,
                WhenFalse: null,
                leafMapping,
                ThrowExpression: null);
        }

        if (!TryBuild(
                program,
                semanticModel,
                compilation,
                mapperType,
                sourceParameter,
                sourceName,
                previousParameter,
                previousSubstitution,
                resultParameter,
                resultName,
                contextParameter,
                contextName,
                transferScope,
                mapping,
                BuildLeaf,
                buildCondition: null,
                paths,
                cancellationToken,
                out var lowered,
                throwMemberObservation: throwObservation))
        {
            root = null!;
            return false;
        }

        root = ConvertMemberControlFlow(lowered);
        return true;
    }

    public static bool TryBuild(
        DeclarativeControlFlowProgram program,
        SemanticModel semanticModel,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType,
        IParameterSymbol sourceParameter,
        string sourceName,
        IParameterSymbol? previousParameter,
        PreviousExpressionSubstitution? previousSubstitution,
        IParameterSymbol? resultParameter,
        string? resultName,
        IParameterSymbol? contextParameter,
        string? contextName,
        SyntaxNode transferScope,
        TypeMapperMappingModel mapping,
        Func<DeclarativeLeafSyntaxNode, TypeMapperControlFlowNode?>
            buildLeaf,
        MappingExecutionPathSet paths,
        CancellationToken cancellationToken,
        out TypeMapperControlFlowNode root)
    {
        return TryBuild(
            program,
            semanticModel,
            compilation,
            mapperType,
            sourceParameter,
            sourceName,
            previousParameter,
            previousSubstitution,
            resultParameter,
            resultName,
            contextParameter,
            contextName,
            transferScope,
            mapping,
            buildLeaf,
            buildCondition: null,
            paths,
            cancellationToken,
            out root);
    }

    public static bool TryBuild(
        DeclarativeControlFlowProgram program,
        SemanticModel semanticModel,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType,
        IParameterSymbol sourceParameter,
        string sourceName,
        IParameterSymbol? previousParameter,
        PreviousExpressionSubstitution? previousSubstitution,
        IParameterSymbol? resultParameter,
        string? resultName,
        IParameterSymbol? contextParameter,
        string? contextName,
        SyntaxNode transferScope,
        TypeMapperMappingModel mapping,
        Func<DeclarativeLeafSyntaxNode, TypeMapperControlFlowNode?>
            buildLeaf,
        Func<
            ExpressionSyntax,
            TypeMapperControlFlowNode,
            TypeMapperControlFlowNode,
            TypeMapperControlFlowNode?>? buildCondition,
        MappingExecutionPathSet paths,
        CancellationToken cancellationToken,
        out TypeMapperControlFlowNode root,
        Func<ExpressionSyntax, TypeMapperControlFlowNode?>?
            buildExpressionFailure = null,
        bool preserveRuntimeLocals = true,
        Func<ExpressionSyntax, bool?>? evaluateStoredCondition = null,
        Func<DeclarativeControlFlowSyntaxNode, (bool Handled, TypeMapperControlFlowNode? Root)>?
            tryBuildSubtree = null,
        MemberPlanningObservation? throwMemberObservation = null,
        Func<DeclarativeSwitchLabelSyntax, bool>? skipSwitchLabel = null)
    {
        var nestedMapUsages =
            new DeclarativeNestedMapUsageRegistry(paths);

        // Members can share a plan across operations even when availability
        // is known for this particular construction or update path.
        DeclarativeExecutionFacts? memberFacts = null;
        if (buildCondition is null && previousParameter is not null &&
            bool.TryParse(previousSubstitution?.HasValueExpression, out var hasPrevious))
        {
            memberFacts = new DeclarativeExecutionFacts(
                semanticModel, previousParameter, hasPrevious, contextParameter,
                mapping.KnownExecutionPath, cancellationToken: cancellationToken);
        }

        TypeMapperRewrittenDependencyExpression?
            RewriteDependency(ExpressionSyntax expression, bool preserveAvailabilityCheck = false)
        {
            if (expression is IdentifierNameSyntax identifier &&
                program.RuntimeLocalPlaceholders.Values.Contains(
                    identifier.Identifier.ValueText,
                    StringComparer.Ordinal))
            {
                var symbol = program.RuntimeLocalPlaceholders.First(
                    pair => StringComparer.Ordinal.Equals(
                        pair.Value,
                        identifier.Identifier.ValueText)).Key;
                var type = symbol switch
                {
                    ILocalSymbol local => local.Type,
                    IParameterSymbol parameter => parameter.Type,
                    _ => null
                };

                if (DeclarativeNestedMapExpression
                    .TryGetMarkerDestinationType(
                        type,
                        out var nestedDestinationType))
                {
                    type = nestedDestinationType;
                }
                else if (DeclarativeIntrinsic.TryGetValueType(
                             type,
                             out var declaredValueType))
                {
                    type = declaredValueType;
                }
                else if (DeclarativeNestedMapExpression
                         .IsMapMarkerType(type))
                {
                    type = null;
                }

                return type is null
                    ? null
                    : new TypeMapperRewrittenDependencyExpression(
                        identifier.Identifier.Text,
                        new TypeMapperDependencyExpressionModel(
                            new TypeMapperDependencyExpressionNodeModel(
                                DeclarativeDependencyExpressionBuilder
                                    .BuildDeclaredValueKey(
                                        symbol,
                                        sourceParameter,
                                        previousParameter,
                                        resultParameter),
                                TypeMapperMappingTypePolicy
                                    .GetGeneratedTypeName(type),
                                CanMaterialize: false,
                                identifier.Identifier.Text,
                                ImmutableArray<TypeMapperDependencyExpressionChildModel>.Empty)));
            }

            return DeclarativeDependencyExpressionBuilder
                .TryRewriteWithContext(
                    expression,
                    semanticModel,
                    mapperType,
                    sourceParameter,
                    sourceName,
                    previousParameter,
                    preserveAvailabilityCheck && previousSubstitution is { } previous
                        ? previous with
                        {
                            HasValueExpression = previous.OptionExpression + ".HasValue"
                        }
                        : previousSubstitution,
                    resultParameter,
                    resultName,
                    contextParameter,
                    contextName,
                    transferScope,
                    program.RuntimeLocalPlaceholders,
                    fallbackType: null,
                    nestedMapTarget: null,
                    nestedMapUsageRegistry: nestedMapUsages,
                    cancellationToken,
                    out var rewritten,
                    out var dependency, mapping.KnownExecutionPath ?? paths)
                ? new TypeMapperRewrittenDependencyExpression(
                    rewritten,
                    dependency)
                : null;
        }

        string? Rewrite(ExpressionSyntax expression) =>
            RewriteDependency(expression)?.Expression;

        string? RewritePattern(PatternSyntax pattern)
        {
            if (!ConstructExpressionRewriter
                .TryRewriteSyntaxWithContext(
                    pattern,
                    semanticModel,
                    mapperType,
                    sourceParameter,
                    sourceName,
                    previousParameter,
                    previousSubstitution,
                    resultParameter,
                    resultName,
                    contextParameter,
                    contextName,
                    transferScope,
                    program.RuntimeLocalPlaceholders,
                    cancellationToken,
                    out PatternSyntax rewritten))
            {
                return null;
            }

            return TransferredCodeWarnings.Serialize(UserExpressionLayout.Normalize(rewritten, pattern));
        }

        string? RewriteLabel(DeclarativeSwitchLabelSyntax label)
        {
            switch (label.Kind)
            {
                case DeclarativeSwitchLabelKind.Default:
                    return "default:";

                case DeclarativeSwitchLabelKind.Value
                    when label.Value is { } value:
                {
                    var rewrittenValue = Rewrite(value);
                    return rewrittenValue is null
                        ? null
                        : "case " + rewrittenValue + ":";
                }

                case DeclarativeSwitchLabelKind.Pattern
                    when label.Pattern is { } pattern:
                {
                    var rewrittenPattern = RewritePattern(pattern);
                    var rewrittenCondition =
                        label.WhenCondition is { } condition
                            ? RewriteDependency(condition, preserveAvailabilityCheck: true)?.Expression
                            : null;

                    if (rewrittenPattern is null ||
                        label.WhenCondition is not null &&
                        rewrittenCondition is null)
                    {
                        return null;
                    }

                    return "case " + rewrittenPattern +
                           (rewrittenCondition is null
                               ? string.Empty
                               : " when " + rewrittenCondition) +
                           ":";
                }

                default:
                    return null;
            }
        }

        TypeMapperControlFlowNode? CheckExpression(ExpressionSyntax? expression) =>
            expression is not null && expression.SyntaxTree == semanticModel.SyntaxTree
                ? buildExpressionFailure?.Invoke(expression) : null;

        bool? EvaluateSelection(ExpressionSyntax expression)
        {
            if (expression is IdentifierNameSyntax identifier &&
                program.RuntimeLocals.FirstOrDefault(local =>
                    local.PlaceholderName == identifier.Identifier.ValueText)
                    is { Initializer: { } initializer })
            {
                return evaluateStoredCondition?.Invoke(initializer);
            }
            return expression.SyntaxTree == semanticModel.SyntaxTree
                ? evaluateStoredCondition?.Invoke(expression) : null;
        }

        DeclarativeControlFlowSyntaxNode? SelectKnownSwitch(DeclarativeSwitchSyntaxNode node)
        {
            if (EvaluateSelection(node.GoverningExpression) is not { } input)
                return null;

            var fallback = node.Continuation;
            foreach (var section in node.Sections)
            {
                foreach (var label in section.Labels)
                {
                    if (label.Kind == DeclarativeSwitchLabelKind.Default)
                    {
                        fallback = section.Branch;
                        continue;
                    }
                    var matches = label.Pattern is { } pattern
                        ? DeclarativeExecutionFacts.MatchConstantPattern(
                            input, pattern, semanticModel, cancellationToken)
                        : label.Value is { } value &&
                          semanticModel.GetConstantValue(value, cancellationToken)
                              is { HasValue: true, Value: bool expected }
                            ? input == expected : (bool?)null;
                    if (matches is null) return null;
                    if (matches == false) continue;
                    if (label.WhenCondition is { } guard)
                    {
                        // A guard may have side effects. Leave it in the switch.
                        if (semanticModel.GetConstantValue(guard, cancellationToken)
                            is not { HasValue: true, Value: bool enabled }) return null;
                        if (!enabled) continue;
                    }
                    return section.Branch;
                }
            }
            return fallback;
        }

        TypeMapperControlFlowNode? BuildNode(
            DeclarativeControlFlowSyntaxNode node)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (tryBuildSubtree?.Invoke(node) is { Handled: true } subtree)
                return subtree.Root;

            if (node is DeclarativeLeafSyntaxNode leaf)
            {
                return CheckExpression(leaf.DirectExpression ?? leaf.ObjectCreation) ??
                    buildLeaf(leaf);
            }

            if (node is DeclarativeThrowSyntaxNode throwNode)
            {
                if (CheckExpression(throwNode.Expression) is { } failure) return failure;
                var throwExpression =
                    RewriteDependency(throwNode.Expression);

                return throwExpression is null
                    ? null
                    : new TypeMapperControlFlowNode(
                        Locals: ImmutableArray<TypeMapperLocalValueModel>.Empty,
                        Condition: null,
                        WhenTrue: null,
                        WhenFalse: null,
                        Leaf: null,
                        throwExpression.Value.Expression,
                        ThrowDependency:
                            throwExpression.Value.DependencyExpression,
                        ThrowMemberObservation: throwMemberObservation);
            }

            if (node is DeclarativeLocalDeclarationsSyntaxNode locals)
            {
                if (!locals.Initializers.IsDefault)
                {
                    foreach (var expression in locals.Initializers)
                        if (CheckExpression(expression) is { } failure) return failure;
                }
                var next = BuildNode(locals.Next);

                if (next is null)
                {
                    return null;
                }

                var runtimeLocals =
                    ImmutableArray.CreateBuilder<
                        TypeMapperLocalValueModel>();

                foreach (var placeholder in
                         locals.RuntimeLocalPlaceholders)
                {
                    var local = program.RuntimeLocals.FirstOrDefault(
                        candidate => StringComparer.Ordinal.Equals(
                            candidate.PlaceholderName,
                            placeholder));

                    if (local.PlaceholderName is null)
                    {
                        return null;
                    }

                    var initializer =
                        RewriteDependency(local.Initializer,
                            preserveAvailabilityCheck: preserveRuntimeLocals && !local.IsDslSelector &&
                                semanticModel.GetTypeInfo(local.Initializer, cancellationToken)
                                    .Type?.SpecialType == SpecialType.System_Boolean);

                    if (initializer is null)
                    {
                        return null;
                    }

                    var declaredSymbol =
                        program.RuntimeLocalPlaceholders
                            .First(pair =>
                                StringComparer.Ordinal.Equals(
                                    pair.Value,
                                    placeholder))
                            .Key;
                    var declaredType = declaredSymbol switch
                    {
                        ILocalSymbol declaredLocal => declaredLocal.Type,
                        IParameterSymbol declaredParameter =>
                            declaredParameter.Type,
                        _ => null
                    };

                    if (declaredType is null)
                    {
                        return null;
                    }

                    ITypeSymbol storedType = declaredType;
                    var declarationType = local.DeclarationType;

                    if (DeclarativeNestedMapExpression
                        .TryGetMarkerDestinationType(
                            declaredType,
                            out var nestedDestinationType))
                    {
                        if (local.DeclarationType != "var")
                        {
                            return null;
                        }

                        storedType = nestedDestinationType;
                    }
                    else if (DeclarativeIntrinsic.TryGetValueType(
                                 declaredType,
                                 out var declaredValueType))
                    {
                        if (local.DeclarationType != "var")
                        {
                            return null;
                        }

                        storedType = declaredValueType;
                        declarationType =
                            TypeMapperMappingTypePolicy
                                .GetGeneratedTypeName(
                                    declaredValueType);
                    }
                    else if (DeclarativeNestedMapExpression
                             .IsMapMarkerType(declaredType))
                    {
                        return null;
                    }

                    runtimeLocals.Add(
                        new TypeMapperLocalValueModel(
                            declarationType,
                            placeholder,
                            initializer.Value.Expression,
                            local.IsConst,
                            DependencyExpression:
                                initializer.Value.DependencyExpression,
                            DeclaredValueKey:
                                DeclarativeDependencyExpressionBuilder
                                    .BuildDeclaredValueKey(
                                        declaredSymbol,
                                        sourceParameter,
                                        previousParameter,
                                        resultParameter),
                            StoredValueTypeName:
                                TypeMapperMappingTypePolicy
                                    .GetGeneratedTypeName(storedType),
                            WarningOrigin:
                                declaredSymbol.DeclaringSyntaxReferences.FirstOrDefault()
                                    ?.GetSyntax(cancellationToken) is { } declaration
                                    ? TransferredCodeWarnings.GetAnnotation(declaration, semanticModel)
                                    : null));
                }

                return next with
                {
                    Locals = runtimeLocals.ToImmutable()
                        .AddRange(next.Locals)
                };
            }

            if (node is DeclarativeEvaluationSyntaxNode evaluation)
            {
                if (CheckExpression(evaluation.Expression) is { } failure) return failure;
                if (!DeclarativeNestedMapExpression
                        .IsNestedUpdateStatement(
                            evaluation.Expression,
                            semanticModel,
                            cancellationToken))
                {
                    return null;
                }

                var expression = RewriteDependency(
                    evaluation.Expression);
                var evaluationContinuation = BuildNode(evaluation.Next);
                var observations = nestedMapUsages.Observations
                    .Where(observation => evaluation.Expression.Span.Contains(observation.Producer.Span))
                    .ToImmutableArray();

                if (evaluationContinuation is not null && !observations.IsEmpty)
                {
                    if (program.StandaloneUpdatePaths is { } updatePaths)
                    {
                        updatePaths.TryGetValue(evaluation.Expression, out var reachable);
                        observations = observations.Select(observation => observation is
                            {
                                DestinationOrigin: NestedDestinationOrigin.ReadOnlyProxy,
                                FailureKind: NestedMappingFailureKind.None
                            }
                                ? observation with { Paths = observation.Paths & reachable }
                                : observation).ToImmutableArray();
                    }

                    evaluationContinuation = AttachNestedObservations(evaluationContinuation, observations);
                }

                if (expression is null && observations.Any(observation =>
                        observation.FailureKind != NestedMappingFailureKind.None))
                {
                    return evaluationContinuation;
                }

                var isReadOnlyUpdate = observations.Any(observation =>
                    observation.Producer.Span == evaluation.Expression.Span &&
                    observation.DestinationOrigin == NestedDestinationOrigin.ReadOnlyProxy);
                return expression is null || evaluationContinuation is null
                    ? null
                    : new TypeMapperControlFlowNode(
                        Locals: ImmutableArray<TypeMapperLocalValueModel>.Empty,
                        Condition: null,
                        WhenTrue: null,
                        WhenFalse: null,
                        Leaf: null,
                        ThrowExpression: null,
                        EvaluationExpression:
                            expression.Value.Expression,
                        EvaluationContinuation: evaluationContinuation,
                        // The source of a read-only update is evaluated inside its destination guard.
                        EvaluationDependency: isReadOnlyUpdate ? null : expression.Value.DependencyExpression,
                        EvaluationKind: isReadOnlyUpdate ? EvaluationKind.ReadOnlyUpdate : EvaluationKind.Statement);
            }

            if (node is DeclarativeConditionalSyntaxNode conditional)
            {
                if (CheckExpression(conditional.Condition) is { } failure) return failure;
                var whenTrue = BuildNode(conditional.WhenTrue);
                var whenFalse = BuildNode(conditional.WhenFalse);

                if (whenTrue is null ||
                    whenFalse is null)
                {
                    return null;
                }

                if (conditional.Condition is IdentifierNameSyntax identifier &&
                    program.RuntimeLocals.FirstOrDefault(local =>
                        local.IsDslSelector &&
                        local.PlaceholderName == identifier.Identifier.ValueText)
                        is { Initializer: { } selector } &&
                    evaluateStoredCondition?.Invoke(selector) is { } knownSelection)
                {
                    return knownSelection ? whenTrue : whenFalse;
                }

                if (buildCondition is not null &&
                    conditional.Condition.SyntaxTree == semanticModel.SyntaxTree)
                {
                    return buildCondition(
                        conditional.Condition,
                        whenTrue,
                        whenFalse);
                }

                if (previousParameter is not null && previousSubstitution is { } previous &&
                    bool.TryParse(previous.HasValueExpression, out var available) &&
                    conditional.Condition.SyntaxTree == semanticModel.SyntaxTree &&
                    KnownPreviousGuard.TryLower(conditional.Condition, whenTrue, whenFalse,
                        previousParameter, available, previous.ValueExpression, semanticModel,
                        expression => RewriteDependency(expression),
                        (expression, yes, no) => RewriteDependency(expression) is { } rewritten
                            ? new TypeMapperControlFlowNode(
                                ImmutableArray<TypeMapperLocalValueModel>.Empty,
                                rewritten.Expression, yes, no, Leaf: null, ThrowExpression: null,
                                ConditionDependency: rewritten.DependencyExpression)
                            : null,
                        cancellationToken) is { } simplified)
                    return simplified;

                // A surviving source or result read already keeps the guard
                // nonconstant. Allow normal short-circuit simplification there.
                var preserveAvailabilityCheck = memberFacts is not null &&
                    !memberFacts.References(conditional.Condition, sourceParameter) &&
                    (resultParameter is null || !memberFacts.References(conditional.Condition, resultParameter));
                var condition = RewriteDependency(conditional.Condition, preserveAvailabilityCheck);

                if (condition is null)
                {
                    return null;
                }

                if (StringComparer.Ordinal.Equals(
                        condition.Value.Expression,
                        "true"))
                {
                    return whenTrue;
                }

                if (StringComparer.Ordinal.Equals(
                        condition.Value.Expression,
                        "false"))
                {
                    return whenFalse;
                }

                return TypeMapperRuntimeEquality.AreEquivalent(
                    whenTrue,
                    whenFalse)
                    ? ConditionEvaluation.Preserve(conditional.Condition, condition.Value, whenTrue,
                        semanticModel, cancellationToken)
                    : new TypeMapperControlFlowNode(
                        Locals: ImmutableArray<TypeMapperLocalValueModel>.Empty,
                        condition.Value.Expression,
                        whenTrue,
                        whenFalse,
                        Leaf: null,
                        ThrowExpression: null,
                        ConditionDependency:
                            condition.Value.DependencyExpression);
            }

            var switchNode = (DeclarativeSwitchSyntaxNode)node;
            if (CheckExpression(switchNode.GoverningExpression) is { } switchFailure)
                return switchFailure;
            if (SelectKnownSwitch(switchNode) is { } selectedSyntax)
            {
                var selected = BuildNode(selectedSyntax);
                return selected is not null && buildCondition is not null &&
                    switchNode.GoverningExpression.SyntaxTree == semanticModel.SyntaxTree
                    ? buildCondition(switchNode.GoverningExpression, selected, selected)
                    : selected;
            }
            // A runtime guard or pattern can prevent selection even with a
            // known input. A literal here would make other sections unreachable.
            var governingExpression = RewriteDependency(
                switchNode.GoverningExpression, preserveAvailabilityCheck: true);

            if (governingExpression is null)
            {
                return null;
            }

            var sections =
                ImmutableArray.CreateBuilder<TypeMapperSwitchSectionModel>();

            foreach (var section in switchNode.Sections)
            {
                var labels =
                    ImmutableArray.CreateBuilder<string>();

                foreach (var label in section.Labels)
                {
                    if (skipSwitchLabel?.Invoke(label) == true) continue;
                    var rewrittenLabel = RewriteLabel(label);

                    if (rewrittenLabel is null)
                    {
                        return null;
                    }

                    labels.Add(rewrittenLabel);
                }

                if (labels.Count == 0) continue;
                var branch = BuildNode(section.Branch);

                if (branch is null)
                {
                    return null;
                }

                sections.Add(
                    new TypeMapperSwitchSectionModel(
                        labels.ToImmutable(),
                        branch));
            }

            TypeMapperControlFlowNode? continuation = null;

            if (switchNode.Continuation is { } continuationSyntax)
            {
                continuation = BuildNode(continuationSyntax);

                if (continuation is null)
                {
                    return null;
                }
            }

            var result = new TypeMapperControlFlowNode(
                Locals: ImmutableArray<TypeMapperLocalValueModel>.Empty,
                Condition: null,
                WhenTrue: null,
                WhenFalse: null,
                Leaf: null,
                ThrowExpression: null,
                governingExpression.Value.Expression,
                sections.ToImmutable(),
                continuation,
                switchNode.RequiresFallback,
                switchNode.CanPassUnmatchedValue,
                SwitchDependency:
                    governingExpression.Value.DependencyExpression);

            result = switchNode.RequiresFallback
                ? MaterializeSwitchFallback(
                    result,
                    mapperType,
                    mapping,
                    reuseGoverningLocal: program.RuntimeLocals.Any(local =>
                        local.CanReuseForSwitchFallback &&
                        local.PlaceholderName == result.SwitchExpression))
                : result;

            // Even when every case is excluded, the switch input still runs.
            if (result.SwitchSections.IsEmpty && result.SwitchContinuation is { } fallback)
            {
                return result with
                {
                    SwitchSections = ImmutableArray.Create(new TypeMapperSwitchSectionModel(
                        ImmutableArray.Create("default:"), fallback)),
                    SwitchContinuation = null
                };
            }
            return result;
        }

        var lowered = BuildNode(memberFacts?.Prune(program.Root) ?? program.Root);

        if (lowered is null)
        {
            root = null!;
            return false;
        }

        DataFlowAnalysis? callbackFlow = null;
        bool CanOmitUnusedLocal(DeclarativeRuntimeLocalSyntax local)
        {
            var foldedBoolean = lowered.DescendantLocal(local.PlaceholderName)?.ValueExpression is "true" or "false";
            // A structured selection stores its condition in a generated local.
            if (local.IsDslSelector) return foldedBoolean;

            if (local.Initializer.Parent?.Parent is not VariableDeclaratorSyntax declaration ||
                semanticModel.GetOperation(declaration, cancellationToken) is not
                    IVariableDeclaratorOperation { Initializer: { } initializer } variable ||
                declaration.FirstAncestorOrSelf<LambdaExpressionSyntax>()?.Body is not BlockSyntax block)
                return false;

            if (!initializer.Value.ConstantValue.HasValue)
                return foldedBoolean && variable.Symbol.Type.SpecialType == SpecialType.System_Boolean;

            // Keep source constants that were already unused and their original diagnostics.
            callbackFlow ??= semanticModel.AnalyzeDataFlow(block);
            return callbackFlow is { Succeeded: true } &&
                (callbackFlow.ReadInside.Contains(variable.Symbol, SymbolEqualityComparer.Default) ||
                 block.DescendantNodes().OfType<ArgumentSyntax>().Any(argument =>
                     argument.RefKindKeyword.IsKind(SyntaxKind.OutKeyword) &&
                     SymbolEqualityComparer.Default.Equals(
                         semanticModel.GetSymbolInfo(argument.Expression, cancellationToken).Symbol,
                         variable.Symbol)));
        }

        var requiredLocals = CollectRequiredLocals(
            lowered,
            program.RuntimeLocals,
            preserveRuntimeLocals,
            CanOmitUnusedLocal);
        requiredLocals.UnionWith(program.BoundLocals.Select(local => local.PlaceholderName));

        var pruned = PruneLocals(lowered, requiredLocals);
        var names = AllocateLocalNames(
            program,
            requiredLocals,
            mapping.AnalysisContext.LocalNames!);

        root = RenameControlFlow(pruned, names);
        return true;
    }

    private static TypeMapperControlFlowNode AttachNestedObservations(
        TypeMapperControlFlowNode node,
        ImmutableArray<NestedMappingObservation> observations)
    {
        MemberPlanningObservation Attach(MemberPlanningObservation member)
        {
            var nested = member.NestedMappings.IsDefault
                ? ImmutableArray<NestedMappingObservation>.Empty
                : member.NestedMappings;
            return member with { NestedMappings = nested.AddRange(observations) };
        }

        // A standalone Update is evaluated even if the continuation never
        // returns a member plan. Keep its diagnostics and destination coverage.
        if (node.ThrowMemberObservation is { } thrown)
            return node with { ThrowMemberObservation = Attach(thrown) };

        if (node.Leaf is { } leaf)
        {
            var retained = leaf.NestedObservations.IsDefault
                ? ImmutableArray<NestedMappingObservation>.Empty
                : leaf.NestedObservations;

            return node with
            {
                Leaf = leaf with
                {
                    NestedObservations = retained.AddRange(observations),
                    MemberObservation = leaf.MemberObservation is { } member ? Attach(member) : null
                }
            };
        }

        if (node.EvaluationContinuation is { } evaluationContinuation)
        {
            return node with
            {
                EvaluationContinuation = AttachNestedObservations(
                    evaluationContinuation,
                    observations)
            };
        }

        if (node.SwitchExpression is not null)
        {
            return node with
            {
                SwitchSections = node.SwitchSections.Select(section =>
                        section with
                        {
                            Branch = AttachNestedObservations(
                                section.Branch,
                                observations)
                        })
                    .ToImmutableArray(),
                SwitchContinuation = node.SwitchContinuation is
                    { } continuation
                        ? AttachNestedObservations(
                            continuation,
                            observations)
                        : null
            };
        }

        return node.Condition is null
            ? node
            : node with
            {
                WhenTrue = AttachNestedObservations(
                    node.WhenTrue!,
                    observations),
                WhenFalse = AttachNestedObservations(
                    node.WhenFalse!,
                    observations)
            };
    }

    private static TypeMapperControlFlowNode MaterializeSwitchFallback(
        TypeMapperControlFlowNode node,
        INamedTypeSymbol mapperType,
        TypeMapperMappingModel mapping,
        bool reuseGoverningLocal)
    {
        var usedNames = UserResultMappingPlanner.BuildUsedLocalNames(
            mapperType);
        CollectDeclaredNames(node, usedNames);
        var switchValueName = UserResultMappingPlanner.AllocateName(
            "switchValue",
            usedNames);
        var fallback = new TypeMapperControlFlowNode(
            Locals: ImmutableArray<TypeMapperLocalValueModel>.Empty,
            Condition: null,
            WhenTrue: null,
            WhenFalse: null,
            Leaf: null,
            ThrowExpression: BuildUnmatchedSwitchException(mapping),
            ThrowUsesCurrentMappingOperation: true);

        if (reuseGoverningLocal)
        {
            return node with
            {
                SwitchContinuation = fallback,
                SwitchRequiresFallback = false
            };
        }

        return node with
        {
            Locals = node.Locals.Add(
                new TypeMapperLocalValueModel(
                    "var",
                    switchValueName,
                    node.SwitchExpression!,
                    IsConst: false,
                    IsSynthetic: true,
                    DependencyExpression:
                        node.SwitchDependency,
                    StoredValueTypeName:
                        node.SwitchDependency?.Root.ValueTypeName)),
            SwitchExpression = switchValueName,
            SwitchContinuation = fallback,
            SwitchRequiresFallback = false
        };
    }

    private static TypeMapperMemberControlFlowNode
        ConvertMemberControlFlow(TypeMapperControlFlowNode node)
    {
        return new TypeMapperMemberControlFlowNode(
            node.Locals,
            node.Condition,
            node.WhenTrue is { } whenTrue
                ? ConvertMemberControlFlow(whenTrue)
                : null,
            node.WhenFalse is { } whenFalse
                ? ConvertMemberControlFlow(whenFalse)
                : null,
            node.Leaf?.UpdateMemberMappings ?? ImmutableArray<TypeMapperMemberMappingModel>.Empty,
            node.ThrowExpression,
            node.Leaf?.Failure,
            node.SwitchExpression,
            node.SwitchSections.IsDefault
                ? default
                : node.SwitchSections.Select(section =>
                        new TypeMapperMemberSwitchSectionModel(
                            section.Labels,
                            ConvertMemberControlFlow(
                                section.Branch)))
                    .ToImmutableArray(),
            node.SwitchContinuation is { } continuation
                ? ConvertMemberControlFlow(continuation)
                : null,
            node.SwitchRequiresFallback,
            node.SwitchCanPassUnmatchedValue,
            node.EvaluationExpression,
            node.EvaluationContinuation is { } evaluationContinuation
                ? ConvertMemberControlFlow(evaluationContinuation)
                : null,
            node.ConditionDependency,
            node.ThrowDependency,
            node.SwitchDependency,
            node.EvaluationDependency,
            node.ThrowUsesCurrentMappingOperation,
            node.Leaf?.MemberObservation ?? node.ThrowMemberObservation,
            node.EvaluationKind,
            node.BooleanDiscardMarker);
    }

    private static string BuildUnmatchedSwitchException(
        TypeMapperMappingModel mapping)
    {
        return "new global::Morphant.Exceptions." +
               "UnmatchedMappingSwitchException(" +
               "context.Operation, " +
               "typeof(" + mapping.SourceRuntimeTypeName + "), " +
               "typeof(" + mapping.DestinationRuntimeTypeName + "))";
    }

    private static HashSet<string> CollectRequiredLocals(
        TypeMapperControlFlowNode root,
        ImmutableArray<DeclarativeRuntimeLocalSyntax> locals,
        bool preserveRuntimeLocals,
        Func<DeclarativeRuntimeLocalSyntax, bool> canOmitUnusedLocal)
    {
        var expressions = EnumerateExpressions(
                root,
                includeLocalInitializers: preserveRuntimeLocals)
            .ToArray();
        var required = new HashSet<string>(StringComparer.Ordinal);

        foreach (var local in locals)
        {
            if (expressions.Any(expression => ReferencesIdentifier(expression, local.PlaceholderName)) ||
                preserveRuntimeLocals && !canOmitUnusedLocal(local))
            {
                required.Add(local.PlaceholderName);
            }
        }

        var changed = true;

        while (changed)
        {
            changed = false;

            foreach (var local in locals)
            {
                if (!required.Contains(local.PlaceholderName))
                {
                    continue;
                }

                var initializer = root
                    .DescendantLocal(local.PlaceholderName)
                    ?.ValueExpression;

                if (initializer is null)
                {
                    continue;
                }

                foreach (var dependency in locals)
                {
                    if (!required.Contains(dependency.PlaceholderName) &&
                        ReferencesIdentifier(
                            initializer,
                            dependency.PlaceholderName))
                    {
                        required.Add(dependency.PlaceholderName);
                        changed = true;
                    }
                }
            }
        }

        return required;
    }

    private static TypeMapperLocalValueModel? DescendantLocal(
        this TypeMapperControlFlowNode node,
        string name)
    {
        foreach (var local in node.Locals)
        {
            if (StringComparer.Ordinal.Equals(local.Name, name))
            {
                return local;
            }
        }

        if (node.EvaluationContinuation is { } evaluationContinuation &&
            evaluationContinuation.DescendantLocal(name) is { } evaluation)
        {
            return evaluation;
        }

        if (node.SwitchExpression is not null)
        {
            foreach (var section in node.SwitchSections)
            {
                if (section.Branch.DescendantLocal(name) is { } local)
                {
                    return local;
                }
            }

            return node.SwitchContinuation?.DescendantLocal(name);
        }

        return node.Condition is null
            ? null
            : node.WhenTrue?.DescendantLocal(name) ??
              node.WhenFalse?.DescendantLocal(name);
    }

    private static TypeMapperControlFlowNode PruneLocals(
        TypeMapperControlFlowNode node,
        HashSet<string> required)
    {
        var locals = node.Locals
            .Where(local =>
                local.IsSynthetic || required.Contains(local.Name))
            .ToImmutableArray();

        if (node.EvaluationContinuation is { } evaluationContinuation)
        {
            return node with
            {
                Locals = locals,
                EvaluationContinuation = PruneLocals(
                    evaluationContinuation,
                    required)
            };
        }

        if (node.SwitchExpression is not null)
        {
            return node with
            {
                Locals = locals,
                SwitchSections = node.SwitchSections.Select(section =>
                        section with
                        {
                            Branch = PruneLocals(
                                section.Branch,
                                required)
                        })
                    .ToImmutableArray(),
                SwitchContinuation = node.SwitchContinuation is
                    { } continuation
                    ? PruneLocals(continuation, required)
                    : null
            };
        }

        return node.Condition is null
            ? node with { Locals = locals }
            : node with
            {
                Locals = locals,
                WhenTrue = PruneLocals(node.WhenTrue!, required),
                WhenFalse = PruneLocals(node.WhenFalse!, required)
            };
    }

    private static IReadOnlyDictionary<string, string> AllocateLocalNames(
        DeclarativeControlFlowProgram program,
        HashSet<string> requiredLocals,
        TransferredLocalNames localNames)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var local in program.RuntimeLocals)
            if (requiredLocals.Contains(local.PlaceholderName))
                names.Add(local.PlaceholderName, localNames.Allocate(local.Initializer, local.PreferredName));
        foreach (var local in program.BoundLocals)
            names.Add(local.PlaceholderName, localNames.Allocate(
                program.RuntimeLocalPlaceholders.First(pair => pair.Value == local.PlaceholderName).Key,
                local.PreferredName));
        return names;
    }

    private static void CollectDeclaredNames(
        TypeMapperControlFlowNode node,
        HashSet<string> names)
    {
        foreach (var local in node.Locals)
        {
            if (local.IsSynthetic)
            {
                names.Add(local.Name);
            }
        }

        if (node.Leaf is { } leaf)
        {
            names.Add(leaf.NonNullSourceName);
            names.Add(leaf.ResultLocalName);

            if (leaf.CreateFactory is { } factory)
            {
                names.Add(factory.DestinationLocalName);

                if (factory.NullableValueLocalName is { } valueLocal)
                {
                    names.Add(valueLocal);
                }
            }

            if (leaf.CreateConstructor is { } constructor)
            {
                foreach (var argument in constructor.Arguments)
                {
                    if (argument.ValueLocalName is { } valueLocal)
                    {
                        names.Add(valueLocal);
                    }
                }
            }

            foreach (var member in leaf.CreateMemberMappings
                         .AddRange(leaf.CreatePostMemberMappings)
                         .AddRange(leaf.UpdateMemberMappings))
            {
                if (member.SourceValueLocalName is { } sourceLocal)
                {
                    names.Add(sourceLocal);
                }

                if (member.ValueLocalName is { } valueLocal)
                {
                    names.Add(valueLocal);
                }
            }

            return;
        }

        if (node.EvaluationContinuation is { } evaluationContinuation)
        {
            CollectDeclaredNames(evaluationContinuation, names);
            return;
        }

        if (node.SwitchExpression is not null)
        {
            foreach (var section in node.SwitchSections)
            {
                CollectDeclaredNames(section.Branch, names);
            }

            if (node.SwitchContinuation is { } continuation)
            {
                CollectDeclaredNames(continuation, names);
            }

            return;
        }

        if (node.Condition is not null)
        {
            CollectDeclaredNames(node.WhenTrue!, names);
            CollectDeclaredNames(node.WhenFalse!, names);
        }
    }

    private static TypeMapperControlFlowNode RenameControlFlow(
        TypeMapperControlFlowNode node,
        IReadOnlyDictionary<string, string> names)
    {
        var locals = node.Locals.Select(local =>
                local with
                {
                    Name = local.IsSynthetic
                        ? local.Name
                        : names[local.Name],
                    ValueExpression = RenameTokens(
                        local.ValueExpression,
                        names),
                    DependencyExpression = RenameDependencyExpression(
                        local.DependencyExpression,
                        names)
                })
            .ToImmutableArray();

        if (node.EvaluationContinuation is { } evaluationContinuation)
        {
            return node with
            {
                Locals = locals,
                EvaluationExpression = RenameTokens(
                    node.EvaluationExpression!,
                    names),
                EvaluationDependency = RenameDependencyExpression(
                    node.EvaluationDependency,
                    names),
                EvaluationContinuation = RenameControlFlow(
                    evaluationContinuation,
                    names)
            };
        }

        if (node.SwitchExpression is not null)
        {
            return node with
            {
                Locals = locals,
                SwitchExpression = RenameTokens(
                    node.SwitchExpression,
                    names),
                SwitchDependency = RenameDependencyExpression(
                    node.SwitchDependency,
                    names),
                SwitchSections = node.SwitchSections.Select(section =>
                        section with
                        {
                            Labels = section.Labels.Select(label =>
                                    RenameTokens(label, names))
                                .ToImmutableArray(),
                            Branch = RenameControlFlow(
                                section.Branch,
                                names)
                        })
                    .ToImmutableArray(),
                SwitchContinuation = node.SwitchContinuation is
                    { } continuation
                    ? RenameControlFlow(continuation, names)
                    : null
            };
        }

        if (node.Condition is not null)
        {
            return node with
            {
                Locals = locals,
                Condition = RenameTokens(node.Condition, names),
                ConditionDependency = RenameDependencyExpression(
                    node.ConditionDependency,
                    names),
                WhenTrue = RenameControlFlow(node.WhenTrue!, names),
                WhenFalse = RenameControlFlow(node.WhenFalse!, names)
            };
        }

        return node with
        {
            Locals = locals,
            ThrowExpression = node.ThrowExpression is { } throwExpression
                ? RenameTokens(throwExpression, names)
                : null,
            ThrowDependency = RenameDependencyExpression(
                node.ThrowDependency,
                names),
            Leaf = node.Leaf is { } leaf
                ? RenameMapping(leaf, names)
                : null
        };
    }

    private static TypeMapperMappingModel RenameMapping(
        TypeMapperMappingModel mapping,
        IReadOnlyDictionary<string, string> names)
    {
        TypeMapperMemberMappingModel RenameMember(
            TypeMapperMemberMappingModel member) =>
            member with
            {
                DependencyExpression = RenameDependencyExpression(
                    member.DependencyExpression,
                    names),
                ExplicitValueExpression =
                    member.DependencyExpression is { } dependency
                        ? RenameDependencyExpression(
                                dependency,
                                names)!
                            .Render()
                        : member.ExplicitValueExpression is
                            { } expression
                            ? RenameTokens(expression, names)
                            : null
            };

        return mapping with
        {
            CreateDirectExpression = mapping.CreateDirectExpression is
                { } createDirect
                ? RenameTokens(createDirect, names)
                : null,
            UpdateDirectExpression =
                mapping.UpdateDirectExpression is
                    { } updateDirect
                    ? RenameTokens(updateDirect, names)
                    : null,
            CreateFactory = mapping.CreateFactory is { } factory
                ? factory with
                {
                    ValueExpression = RenameTokens(
                        factory.ValueExpression,
                        names)
                }
                : null,
            CreateConstructor = mapping.CreateConstructor is
                { } constructor
                ? constructor with
                {
                    Arguments = constructor.Arguments.Select(argument =>
                            argument with
                            {
                                DependencyExpression =
                                    RenameDependencyExpression(
                                        argument.DependencyExpression,
                                        names),
                                ExplicitValueExpression =
                                    argument.DependencyExpression is
                                        { } dependency
                                        ? RenameDependencyExpression(
                                                dependency,
                                                names)!
                                            .Render()
                                        : argument.ExplicitValueExpression is
                                            { } expression
                                            ? RenameTokens(expression, names)
                                            : null
                            })
                        .ToImmutableArray()
                }
                : null,
            CreateMemberMappings = mapping.CreateMemberMappings
                .Select(RenameMember)
                .ToImmutableArray(),
            CreatePostMemberMappings = mapping.CreatePostMemberMappings
                .Select(RenameMember)
                .ToImmutableArray(),
            UpdateMemberMappings = mapping.UpdateMemberMappings
                .Select(RenameMember)
                .ToImmutableArray()
        };
    }

    private static TypeMapperDependencyExpressionModel?
        RenameDependencyExpression(
            TypeMapperDependencyExpressionModel? expression,
            IReadOnlyDictionary<string, string> names)
    {
        if (expression is null)
        {
            return null;
        }

        TypeMapperDependencyExpressionNodeModel RenameNode(
            TypeMapperDependencyExpressionNodeModel node) =>
            node with
            {
                ExpressionTemplate = RenameTokens(node.ExpressionTemplate, names),
                Children = node.Children.Select(child =>
                        child with
                        {
                            Node = RenameNode(child.Node)
                        })
                    .ToImmutableArray()
            };

        return new TypeMapperDependencyExpressionModel(
            RenameNode(expression.Root));
    }

    private static IEnumerable<string> EnumerateExpressions(
        TypeMapperControlFlowNode node,
        bool includeLocalInitializers)
    {
        if (includeLocalInitializers)
        {
            foreach (var local in node.Locals)
            {
                yield return local.ValueExpression;
            }
        }

        if (node.EvaluationExpression is { } evaluationExpression)
        {
            yield return evaluationExpression;

            foreach (var expression in EnumerateExpressions(
                         node.EvaluationContinuation!,
                         includeLocalInitializers))
            {
                yield return expression;
            }

            yield break;
        }

        if (node.SwitchExpression is { } switchExpression)
        {
            yield return switchExpression;

            foreach (var section in node.SwitchSections)
            {
                foreach (var label in section.Labels)
                {
                    yield return label;
                }

                foreach (var expression in EnumerateExpressions(
                             section.Branch,
                             includeLocalInitializers))
                {
                    yield return expression;
                }
            }

            if (node.SwitchContinuation is { } continuation)
            {
                foreach (var expression in EnumerateExpressions(
                             continuation,
                             includeLocalInitializers))
                {
                    yield return expression;
                }
            }

            yield break;
        }

        if (node.Condition is { } condition)
        {
            yield return condition;

            foreach (var expression in EnumerateExpressions(
                         node.WhenTrue!,
                         includeLocalInitializers))
            {
                yield return expression;
            }

            foreach (var expression in EnumerateExpressions(
                         node.WhenFalse!,
                         includeLocalInitializers))
            {
                yield return expression;
            }

            yield break;
        }

        if (node.ThrowExpression is { } throwExpression)
        {
            yield return throwExpression;
            yield break;
        }

        if (node.Leaf is not { } leaf)
        {
            yield break;
        }

        // A failed construction still carries its arguments for diagnostics.
        // None of those expressions consumes a local in the throwing branch.
        if (leaf.CreateFailure is { Reason: MappingFailureReason.MemberLifecycleInvalid } ||
            leaf.UpdateFailure is { Reason: MappingFailureReason.MemberLifecycleInvalid })
            yield break;

        if (leaf.CreateDirectExpression is { } createDirect)
        {
            yield return createDirect;
        }

        if (leaf.UpdateDirectExpression is { } updateDirect)
        {
            yield return updateDirect;
        }

        if (leaf.CreateFactory is { } factory)
        {
            yield return factory.ValueExpression;
        }

        if (leaf.CreateConstructor is { } constructor)
        {
            if (!constructor.ValueLocals.IsDefault)
                foreach (var local in constructor.ValueLocals)
                    yield return local.ValueExpression;

            foreach (var argument in constructor.Arguments)
            {
                if (argument.ExplicitValueExpression is { } expression)
                {
                    yield return expression;
                }
            }
        }

        foreach (var member in leaf.CreateMemberMappings
                     .AddRange(leaf.CreatePostMemberMappings)
                     .AddRange(leaf.UpdateMemberMappings))
        {
            if (member.ExplicitValueExpression is { } expression)
            {
                yield return expression;
            }
        }
    }

    internal static bool UsesIdentifier(TypeMapperControlFlowNode node, string identifier) =>
        EnumerateExpressions(node, includeLocalInitializers: true)
            .Any(expression => ReferencesIdentifier(expression, identifier));

    private static bool ReferencesIdentifier(
        string expression,
        string identifier)
    {
        return ParseFragment(expression).DescendantTokens()
            .Any(token =>
                token.IsKind(SyntaxKind.IdentifierToken) &&
                StringComparer.Ordinal.Equals(
                    token.ValueText,
                    identifier));
    }

    private static string RenameTokens(
        string syntax,
        IReadOnlyDictionary<string, string> names)
    {
        if (names.Count == 0)
        {
            return syntax;
        }

        var fragment = ParseFragment(syntax);
        return fragment.ReplaceTokens(fragment.DescendantTokens().Where(token =>
                token.IsKind(SyntaxKind.IdentifierToken) && names.ContainsKey(token.ValueText)),
            (token, _) =>
        {
            var replacement = names[token.ValueText];
            var valueText = replacement.StartsWith(
                "@",
                StringComparison.Ordinal)
                ? replacement.Substring(1)
                : replacement;
            if (SyntaxFacts.GetKeywordKind(replacement) != SyntaxKind.None ||
                SyntaxFacts.GetContextualKeywordKind(replacement) != SyntaxKind.None)
            {
                replacement = "@" + replacement;
            }
            return SyntaxFactory.Identifier(
                        token.LeadingTrivia,
                        SyntaxKind.IdentifierToken,
                        replacement,
                        valueText,
                        token.TrailingTrivia);
        }).ToFullString();
    }

    private static SyntaxNode ParseFragment(string syntax)
    {
        // Parsing expressions exposes identifiers inside interpolation holes;
        // lexical tokenization treats an entire interpolated string as one token.
        if (syntax.StartsWith("case ", StringComparison.Ordinal) ||
            syntax.StartsWith("default:", StringComparison.Ordinal))
            return ((SwitchStatementSyntax)SyntaxFactory.ParseStatement(
                "switch (0) {" + syntax + "break;}")).Sections[0].Labels[0];

        return SyntaxFactory.ParseExpression(syntax);
    }
}
