using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Morphant.Generator.MappingPair;
using Morphant.Generator.PairConfiguration;

namespace Morphant.Generator.TypeMapperGeneration;

internal static class MembersControlFlowMappingPlanner
{
    private const string UnsupportedMembersMessage =
        "This Members expression is not supported.";

    public static TypeMapperMappingModel Build(
        MembersDeclarativeControlFlowPlan members,
        TypeMapperMappingModel mapping,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType,
        bool reuseFlatMapping,
        ResultPolicyKind? resultPolicy,
        Func<ConventionMemberMappingPlan, bool, TypeMapperMappingModel>
            buildFlatMapping,
        CancellationToken cancellationToken)
    {
        var hasStandaloneUpdates = EnumerateEvaluations(members.Program.Root).Any(expression =>
            DeclarativeNestedMapExpression.IsNestedUpdateStatement(
                expression, members.SemanticModel, cancellationToken));

        var readsResultBeforeUpdate =
            members.ResultParameter is { } resultParameter &&
            ReferencesResultInControlFlow(
                members.Program.Root,
                resultParameter,
                members.SemanticModel,
                members.LocalInitializers,
                members.Program.RuntimeLocalPlaceholders,
                cancellationToken,
                new DeclarativeExecutionFacts(members.SemanticModel, members.PreviousParameter,
                    mapping.KnownExecutionPath is { } knownPath
                        ? knownPath == MappingExecutionPathSet.UpdateWithPrevious : null,
                    members.ContextParameter, mapping.KnownExecutionPath, members.LocalInitializers, cancellationToken));
        var hasResultDependentControlFlow = hasStandaloneUpdates || readsResultBeforeUpdate;

        var flatMappings =
            new Dictionary<
                DeclarativeLeafSyntaxNode,
                TypeMapperMappingModel>();
        var helperDeclarations =
            ImmutableArray.CreateBuilder<string>();
        var seenHelpers = new HashSet<string>(StringComparer.Ordinal);
        TypeMapperMappingModel? sharedMapping = null;

        foreach (var leaf in members.Leaves)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var memberPlan = hasResultDependentControlFlow && !reuseFlatMapping
                ? DeferMembersUntilResult(leaf.Value, members, cancellationToken)
                : leaf.Value;

            var flat = sharedMapping is { } reusableMapping
                ? ApplyMemberPlan(
                    reusableMapping,
                    leaf.Value,
                    mapperType)
                : buildFlatMapping(
                    memberPlan,
                    !reuseFlatMapping);

            if (reuseFlatMapping)
            {
                sharedMapping ??= flat;
                flat = MemberRecoveryPlanner.Apply(
                    flat,
                    leaf.Value,
                    resultPolicy,
                    mapperType);
            }

            if (flat.Failure is { } unsupported)
            {
                return mapping with
                {
                    Failure = unsupported
                };
            }

            flatMappings.Add(leaf.Key, flat);

            foreach (var declaration in
                     flat.HelperMethodDeclarations.IsDefault
                         ? ImmutableArray<string>.Empty
                         : flat.HelperMethodDeclarations)
            {
                if (seenHelpers.Add(declaration))
                {
                    helperDeclarations.Add(declaration);
                }
            }
        }

        if (hasResultDependentControlFlow ||
            CanConstructBeforeMembers(flatMappings.Values, members.Leaves.Values))
        {
            if (TryBuildResultDependentControlFlow(
                    members,
                    mapping,
                    flatMappings,
                    compilation,
                    mapperType,
                    resultPolicy,
                    readsResultBeforeUpdate,
                    cancellationToken,
                    out var resultDependentControlFlow))
            {
                return flatMappings.Values.First() with
                {
                    ControlFlow = resultDependentControlFlow,
                    HelperMethodDeclarations = helperDeclarations.ToImmutable(),
                    Failure = null
                };
            }

            // An implicit argument may be omitted on only one branch. In that case
            // the guard must run before construction, unless it needs the result.
            if (readsResultBeforeUpdate)
            {
                return mapping with
                {
                    Failure = BuildUnsupportedMembersFailure(
                        mapping,
                        members)
                };
            }
        }

        var constructionProgram = hasStandaloneUpdates
            ? members.Program with { Root = SelectStoredGuards(members.Program.Root, members, cancellationToken) }
            : members.Program;

        TypeMapperControlFlowNode? BuildFromUpdate(
            DeclarativeEvaluationSyntaxNode update,
            bool create)
        {
            // The destination is needed here. Only the returns reachable from
            // this call must now agree on how to construct it.
            var leaves = BasicMembersMappingPlanner.EnumerateLeaves(update).Distinct().ToArray();
            if (leaves.Length == 0) return null;
            var suffix = members with
            {
                Program = members.Program with { Root = update },
                Leaves = leaves.ToDictionary(leaf => leaf, leaf => members.Leaves[leaf])
            };
            if (!TryBuildResultDependentControlFlow(
                    suffix, mapping, leaves.ToDictionary(leaf => leaf, leaf => flatMappings[leaf]),
                    compilation, mapperType, resultPolicy, requiresResult: true,
                    cancellationToken, out var flow, update.Expression))
                return null;

            return create ? flow.CreateRoot : flow.UpdateRoot;
        }

        bool TryBuildBranch(bool create, out TypeMapperControlFlowNode root) =>
            DeclarativeControlFlowLowerer.TryBuild(
                create || resultPolicy == ResultPolicyKind.Resolve ? constructionProgram : members.Program,
                members.SemanticModel,
                compilation,
                mapperType,
                members.SourceParameter,
                mapping.NonNullSourceName,
                members.PreviousParameter,
                BuildPreviousSubstitution(mapping, hasPrevious: !create),
                members.ResultParameter,
                create ? mapping.ResultLocalName : "destination",
                members.ContextParameter,
                contextName: "context",
                members.TransferScope,
                mapping,
                leaf => SelectRoot(flatMappings[leaf], create),
                buildCondition: null,
                create ? MappingExecutionPathSet.NoPrevious : MappingExecutionPathSet.UpdateWithPrevious,
                cancellationToken,
                out root,
                buildEvaluation: hasStandaloneUpdates ? update => BuildFromUpdate(update, create) : null);

        if (!TryBuildBranch(create: true, out var createRoot) ||
            !TryBuildBranch(create: false, out var updateRoot))
        {
            return mapping with
            {
                Failure = BuildUnsupportedMembersFailure(
                    mapping,
                    members)
            };
        }

        var representative = flatMappings.Values.First();

        return representative with
        {
            ControlFlow = new TypeMapperControlFlowMappingModel(
                createRoot,
                updateRoot),
            HelperMethodDeclarations = helperDeclarations.ToImmutable(),
            Failure = null
        };
    }

    private static DeclarativeControlFlowSyntaxNode SelectStoredGuards(
        DeclarativeControlFlowSyntaxNode node,
        MembersDeclarativeControlFlowPlan members,
        CancellationToken cancellationToken)
    {
        DeclarativeControlFlowSyntaxNode Visit(DeclarativeControlFlowSyntaxNode child) =>
            SelectStoredGuards(child, members, cancellationToken);

        bool IsStoredBoolean(ExpressionSyntax expression, ExpressionSyntax update)
        {
            while (expression is ParenthesizedExpressionSyntax parenthesized)
                expression = parenthesized.Expression;
            if (expression.IsKind(SyntaxKind.LogicalNotExpression))
                return IsStoredBoolean(((PrefixUnaryExpressionSyntax)expression).Operand, update);

            return expression is IdentifierNameSyntax identifier &&
                identifier.SyntaxTree == members.SemanticModel.SyntaxTree &&
                members.SemanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol is
                    ILocalSymbol { Type.SpecialType: SpecialType.System_Boolean, RefKind: RefKind.None } local &&
                members.Program.RuntimeLocalPlaceholders.ContainsKey(local) &&
                members.SemanticModel.AnalyzeDataFlow(update) is { Succeeded: true } flow &&
                !flow.WrittenInside.Contains(local, SymbolEqualityComparer.Default) &&
                !flow.Captured.Contains(local, SymbolEqualityComparer.Default);
        }

        switch (node)
        {
            case DeclarativeLocalDeclarationsSyntaxNode locals:
                return locals with { Next = Visit(locals.Next) };
            case DeclarativeConditionalSyntaxNode condition:
                return condition with { WhenTrue = Visit(condition.WhenTrue), WhenFalse = Visit(condition.WhenFalse) };
            case DeclarativeSwitchSyntaxNode selection:
                return selection with
                {
                    Sections = selection.Sections.Select(section => section with { Branch = Visit(section.Branch) })
                        .ToImmutableArray(),
                    Continuation = selection.Continuation is { } next ? Visit(next) : null
                };
            case DeclarativeEvaluationSyntaxNode update:
                // A stored Boolean can select the argument list before Update
                // unless the call itself can change it (e.g. through ref).
                DeclarativeControlFlowSyntaxNode Prepend(DeclarativeControlFlowSyntaxNode branch) =>
                    update with { Next = branch };

                var continuation = Visit(update.Next);
                if (continuation is DeclarativeConditionalSyntaxNode guard &&
                    IsStoredBoolean(guard.Condition, update.Expression))
                    return guard with { WhenTrue = Prepend(guard.WhenTrue), WhenFalse = Prepend(guard.WhenFalse) };

                if (continuation is DeclarativeSwitchSyntaxNode choice &&
                    IsStoredBoolean(choice.GoverningExpression, update.Expression) &&
                    choice.Sections.All(section => section.Labels.All(label => label.WhenCondition is null)))
                    return choice with
                    {
                        Sections = choice.Sections.Select(section => section with { Branch = Prepend(section.Branch) })
                            .ToImmutableArray(),
                        Continuation = choice.Continuation is { } fallback ? Prepend(fallback) : null
                    };
                break;
        }
        return node;
    }

    private static ConventionMemberMappingPlan DeferMembersUntilResult(
        ConventionMemberMappingPlan plan,
        MembersDeclarativeControlFlowPlan members,
        CancellationToken cancellationToken)
    {
        var configured = plan.Observation.Rules.Where(rule =>
                rule.Origin is not (MemberRuleOrigin.Convention or MemberRuleOrigin.Ignore))
            .Select(rule => rule.DestinationMember.Name).ToImmutableHashSet(StringComparer.Ordinal);
        var dependencyOrigin = members.TransferScope.DescendantNodes().OfType<IdentifierNameSyntax>()
            .FirstOrDefault(identifier => members.ResultParameter is { } parameter &&
                SymbolEqualityComparer.Default.Equals(
                    members.SemanticModel.GetSymbolInfo(identifier, cancellationToken).Symbol, parameter));
        ImmutableArray<TypeMapperMemberMappingModel> Initializers(ImmutableArray<TypeMapperMemberMappingModel> values) =>
            values.Where(value => !configured.Contains(value.DestinationMemberName)).ToImmutableArray();
        ImmutableArray<TypeMapperMemberMappingModel> Post(ImmutableArray<TypeMapperMemberMappingModel> values) =>
            values.Select(value => configured.Contains(value.DestinationMemberName)
                ? value with { IsResultDependent = true } : value).ToImmutableArray();
        return plan with
        {
            Create = Initializers(plan.Create),
            MapReplacement = Initializers(plan.MapReplacement),
            CreatePost = Post(plan.CreatePost),
            MapReplacementPost = Post(plan.MapReplacementPost),
            Observation = plan.Observation with
            {
                Rules = plan.Observation.Rules.Select(rule => configured.Contains(rule.DestinationMember.Name)
                    ? rule with
                    {
                        Lifecycle = rule.Lifecycle | MemberLifecycleDependency.Result,
                        ResultDependencyOrigin = rule.ResultDependencyOrigin ?? dependencyOrigin
                    } : rule.Origin == MemberRuleOrigin.Ignore
                        ? rule with { ResultDependencyOrigin = rule.ResultDependencyOrigin ?? dependencyOrigin }
                        : rule).ToImmutableArray(),
                RequiredObligations = plan.Observation.RequiredObligations.AddRange(
                    plan.Observation.Rules.Where(rule => rule.IsRequired && configured.Contains(rule.DestinationMember.Name))
                        .Select(rule => rule.DestinationMember)).Distinct(SymbolEqualityComparer.Default).ToImmutableArray()
            }
        };
    }

    private static bool CanConstructBeforeMembers(
        IEnumerable<TypeMapperMappingModel> mappings,
        IEnumerable<ConventionMemberMappingPlan> memberPlans)
    {
        // A member block can follow construction when no selected argument or
        // creation-only initializer depends on that block.
        var tupleDestination = mappings.Any(mapping =>
            BclTupleShapePolicy.TryCreate(mapping.AnalysisContext.DestinationType) is not null);
        if (memberPlans.Any(plan => plan.Failure is not null ||
                !plan.Observation.NestedMappings.IsDefaultOrEmpty && plan.Observation.NestedMappings.Any(nested =>
                    nested.FailureKind != NestedMappingFailureKind.None) || plan.Observation.Rules.Any(rule =>
                rule.InvalidReason != MemberRuleInvalidReason.None ||
                rule.Origin is not (MemberRuleOrigin.Convention or MemberRuleOrigin.Ignore) &&
                rule.Lifecycle.HasFlag(MemberLifecycleDependency.Creation) &&
                !tupleDestination && !rule.Lifecycle.HasFlag(MemberLifecycleDependency.ExistingDestination))))
        {
            return false;
        }

        bool Independent(TypeMapperControlFlowNode node)
        {
            if (node.Leaf is { } leaf)
                return leaf.CreateFailure is null &&
                    (leaf.CreateFactory is not null || leaf.CreateConstructor is { } constructor &&
                        constructor.Arguments.All(argument => argument.MemberValueTypeName is null &&
                            (constructor.TupleConstruction is null || argument.RuleOrigin is not null)));
            if (node.EvaluationContinuation is { } evaluation) return Independent(evaluation);
            if (node.Condition is not null) return Independent(node.WhenTrue!) && Independent(node.WhenFalse!);
            if (node.SwitchExpression is not null)
                return node.SwitchSections.All(section => Independent(section.Branch)) &&
                    (node.SwitchContinuation is null || Independent(node.SwitchContinuation));
            return true;
        }

        return mappings.All(mapping => Independent(SelectRoot(mapping, create: true)));
    }

    private static TypeMapperMappingModel ApplyMemberPlan(
        TypeMapperMappingModel template,
        ConventionMemberMappingPlan memberPlan,
        INamedTypeSymbol mapperType)
    {
        if (template.ControlFlow is not { } controlFlow)
        {
            return template;
        }

        TypeMapperControlFlowNode Apply(
            TypeMapperControlFlowNode node,
            bool create)
        {
            if (node.EvaluationContinuation is
                    { } evaluationContinuation)
            {
                return node with
                {
                    EvaluationContinuation = Apply(
                        evaluationContinuation,
                        create)
                };
            }

            if (node.SwitchExpression is not null)
            {
                return node with
                {
                    SwitchSections = node.SwitchSections.Select(section =>
                            section with
                            {
                                Branch = Apply(
                                    section.Branch,
                                    create)
                            })
                        .ToImmutableArray(),
                    SwitchContinuation = node.SwitchContinuation is
                        { } continuation
                        ? Apply(continuation, create)
                        : null
                };
            }

            if (node.Condition is not null)
            {
                return node with
                {
                    WhenTrue = Apply(node.WhenTrue!, create),
                    WhenFalse = Apply(node.WhenFalse!, create)
                };
            }

            if (node.Leaf is not { } leaf)
            {
                return node;
            }

            var replacement = !create &&
                (leaf.CreateFactory is not null ||
                 leaf.CreateConstructor is not null);
            var postMappings = create
                ? memberPlan.CreatePost
                : replacement
                    ? memberPlan.MapReplacementPost
                    : ImmutableArray<TypeMapperMemberMappingModel>.Empty;
            var factory = leaf.CreateFactory;

            if (factory is { } factoryValue)
            {
                factory = UserResultMappingPlanner.BuildFactoryMapping(
                    leaf,
                    postMappings,
                    mapperType,
                    factoryValue.ValueExpression);
            }

            return node with
            {
                Leaf = leaf with
                {
                    CreateFactory = factory,
                    CreateMemberMappings = ImmutableArray<TypeMapperMemberMappingModel>.Empty,
                    CreatePostMemberMappings = postMappings,
                    UpdateMemberMappings = create || replacement
                        ? ImmutableArray<TypeMapperMemberMappingModel>.Empty
                        : memberPlan.Update,
                    MemberObservation = memberPlan.Observation,
                    NestedObservations = memberPlan.Observation
                        .NestedMappings.IsDefault
                            ? ImmutableArray<NestedMappingObservation>.Empty
                            : memberPlan.Observation.NestedMappings
                }
            };
        }

        return template with
        {
            MemberObservation = memberPlan.Observation,
            NestedObservations = memberPlan.Observation.NestedMappings
                .IsDefault
                    ? ImmutableArray<NestedMappingObservation>.Empty
                    : memberPlan.Observation.NestedMappings,
            ControlFlow = new TypeMapperControlFlowMappingModel(
                Apply(controlFlow.CreateRoot, create: true),
                Apply(controlFlow.UpdateRoot, create: false))
        };
    }

    private static bool TryBuildResultDependentControlFlow(
        MembersDeclarativeControlFlowPlan members,
        TypeMapperMappingModel mapping,
        IReadOnlyDictionary<
            DeclarativeLeafSyntaxNode,
            TypeMapperMappingModel> flatMappings,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType,
        ResultPolicyKind? resultPolicy,
        bool requiresResult,
        CancellationToken cancellationToken,
        out TypeMapperControlFlowMappingModel controlFlow,
        ExpressionSyntax? firstUpdate = null)
    {
        var resultParameter = members.ResultParameter;

        if (!TryBuildPostControlFlow(
                members,
                mapping,
                compilation,
                mapperType,
                BuildPreviousSubstitution(mapping, hasPrevious: false),
                mapping.ResultLocalName,
                static plan => plan.CreatePost,
                MappingExecutionPathSet.NoPrevious,
                existingDestination: false,
                runtimeResult: resultPolicy is
                    ResultPolicyKind.ConstructUsing or
                    ResultPolicyKind.ResolveUsing,
                cancellationToken,
                out var createPost) ||
            !TryBuildPostControlFlow(
                members,
                mapping,
                compilation,
                mapperType,
                BuildPreviousSubstitution(mapping, hasPrevious: true),
                mapping.ResultLocalName,
                static plan => plan.MapReplacementPost,
                MappingExecutionPathSet.UpdateWithPrevious,
                existingDestination: false,
                runtimeResult: resultPolicy ==
                    ResultPolicyKind.ResolveUsing,
                cancellationToken,
                out var replacementPost) ||
            !TryBuildPostControlFlow(
                members,
                mapping,
                compilation,
                mapperType,
                BuildPreviousSubstitution(mapping, hasPrevious: true),
                "destination",
                static plan => plan.Update,
                MappingExecutionPathSet.UpdateWithPrevious,
                existingDestination: true,
                runtimeResult: false,
                cancellationToken,
                out var existingPost))
        {
            controlFlow = null!;
            return false;
        }

        var createAssignableNames = new HashSet<string>(
            members.Leaves.Values
                .SelectMany(static plan => plan.CreatePost)
                .Select(static member =>
                    member.DestinationMemberName),
            StringComparer.Ordinal);
        var replacementAssignableNames = new HashSet<string>(
            members.Leaves.Values
                .SelectMany(static plan => plan.MapReplacementPost)
                .Select(static member =>
                    member.DestinationMemberName),
            StringComparer.Ordinal);
        TypeMapperControlFlowNode? selectedCreate = null;
        TypeMapperControlFlowNode? selectedUpdate = null;
        var preCreationBlocker = resultPolicy is not
                (ResultPolicyKind.ConstructUsing or
                 ResultPolicyKind.ResolveUsing)
            ? members.Leaves.FirstOrDefault(pair =>
                HasPreCreationResultDependency(
                    pair.Value,
                    flatMappings[pair.Key]))
            : default;

        if (preCreationBlocker.Key is not null)
        {
            selectedCreate = PrepareConstructionRoot(
                SelectRoot(
                    flatMappings[preCreationBlocker.Key],
                    create: true),
                create: true,
                createPost,
                replacementPost,
                existingPost,
                createAssignableNames,
                replacementAssignableNames,
                mapperType);
        }

        foreach (var flat in flatMappings.Values)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var preparedCreate = PrepareConstructionRoot(
                SelectRoot(flat, create: true),
                create: true,
                createPost,
                replacementPost,
                existingPost,
                createAssignableNames,
                replacementAssignableNames,
                mapperType);
            var preparedUpdate = PrepareConstructionRoot(
                SelectRoot(flat, create: false),
                create: false,
                createPost,
                replacementPost,
                existingPost,
                createAssignableNames,
                replacementAssignableNames,
                mapperType);

            if (selectedUpdate is null)
            {
                selectedCreate ??= preparedCreate;
                selectedUpdate = preparedUpdate;
                continue;
            }

            if (preCreationBlocker.Key is null)
            {
                selectedCreate = MergeConstruction(selectedCreate!, preparedCreate, requiresResult, create: true, firstUpdate);
            }
            selectedUpdate = MergeConstruction(selectedUpdate, preparedUpdate, requiresResult, create: false, firstUpdate);
            if (selectedCreate is null || selectedUpdate is null)
            {
                controlFlow = null!;
                return false;
            }
        }

        if (selectedCreate is null || selectedUpdate is null)
        {
            controlFlow = null!;
            return false;
        }

        controlFlow = new TypeMapperControlFlowMappingModel(
            selectedCreate,
            selectedUpdate);
        return true;

        bool TryBuildPostControlFlow(
            MembersDeclarativeControlFlowPlan configuredMembers,
            TypeMapperMappingModel baseMapping,
            CSharpCompilation currentCompilation,
            INamedTypeSymbol currentMapperType,
            PreviousExpressionSubstitution previousSubstitution,
            string resultName,
            Func<ConventionMemberMappingPlan,
                ImmutableArray<TypeMapperMemberMappingModel>> selectMembers,
            MappingExecutionPathSet paths,
            bool existingDestination,
            bool runtimeResult,
            CancellationToken currentCancellationToken,
            out TypeMapperMemberControlFlowNode root)
        {
            return DeclarativeControlFlowLowerer
                .TryBuildMemberControlFlow(
                    configuredMembers.Program,
                    configuredMembers.SemanticModel,
                    currentCompilation,
                    currentMapperType,
                    configuredMembers.SourceParameter,
                    baseMapping.NonNullSourceName,
                    configuredMembers.PreviousParameter,
                    previousSubstitution,
                    resultParameter,
                    resultName,
                    configuredMembers.ContextParameter,
                    contextName: "context",
                    configuredMembers.TransferScope,
                    baseMapping,
                    leaf =>
                    {
                        var plan = configuredMembers.Leaves[leaf];
                        var leafMapping = flatMappings[leaf];

                        if (MemberRecoveryPlanner.TryBuildFailure(
                                leafMapping,
                                plan,
                                resultPolicy,
                                paths,
                                existingDestination,
                                runtimeResult,
                                out var failure))
                        {
                            return new TypeMapperMemberControlFlowLeafModel(
                                ImmutableArray<TypeMapperMemberMappingModel>.Empty,
                                failure,
                                plan.Observation);
                        }

                        return new TypeMapperMemberControlFlowLeafModel(
                            selectMembers(plan),
                            Failure: null,
                            MemberObservation: plan.Observation);
                    },
                    paths,
                    currentCancellationToken,
                    out root);
        }
    }

    private static bool HasPreCreationResultDependency(
        ConventionMemberMappingPlan plan,
        TypeMapperMappingModel mapping)
    {
        return plan.Observation.Rules.Any(rule =>
            rule.InvalidReason == MemberRuleInvalidReason.None &&
            rule.Origin is not
                (MemberRuleOrigin.Convention or MemberRuleOrigin.Ignore) &&
            rule.Lifecycle.HasFlag(MemberLifecycleDependency.Creation) &&
            rule.Lifecycle.HasFlag(MemberLifecycleDependency.Result) &&
            (rule.Lifecycle.HasFlag(
                 MemberLifecycleDependency.InitOnly) ||
             rule.IsRequired &&
             mapping.CreateFailure?.Reason is
                 MappingFailureReason.ConstructorSelectionFailed or MappingFailureReason.ConstructorParameterRuleInvalid ||
             mapping.CreateFailure is not null &&
                 ConstructorInitializationMappingPlan.FindCorrespondingParameter(
                 rule, plan.Observation, mapping.ConstructorObservation?.SelectedConstructor) is not null));
    }

    private static TypeMapperControlFlowNode PrepareConstructionRoot(
        TypeMapperControlFlowNode node,
        bool create,
        TypeMapperMemberControlFlowNode createPost,
        TypeMapperMemberControlFlowNode replacementPost,
        TypeMapperMemberControlFlowNode existingPost,
        HashSet<string> createAssignableNames,
        HashSet<string> replacementAssignableNames,
        INamedTypeSymbol mapperType)
    {
        if (node.EvaluationContinuation is { } evaluationContinuation)
        {
            return node with
            {
                EvaluationContinuation = PrepareConstructionRoot(
                    evaluationContinuation,
                    create,
                    createPost,
                    replacementPost,
                    existingPost,
                    createAssignableNames,
                    replacementAssignableNames,
                    mapperType)
            };
        }

        if (node.SwitchExpression is not null)
        {
            return node with
            {
                SwitchSections = node.SwitchSections.Select(section =>
                        section with
                        {
                            Branch = PrepareConstructionRoot(
                                section.Branch,
                                create,
                                createPost,
                                replacementPost,
                                existingPost,
                                createAssignableNames,
                                replacementAssignableNames,
                                mapperType)
                        })
                    .ToImmutableArray(),
                SwitchContinuation = node.SwitchContinuation is
                    { } continuation
                    ? PrepareConstructionRoot(
                        continuation,
                        create,
                        createPost,
                        replacementPost,
                        existingPost,
                        createAssignableNames,
                        replacementAssignableNames,
                        mapperType)
                    : null
            };
        }

        if (node.Condition is not null)
        {
            return node with
            {
                WhenTrue = PrepareConstructionRoot(
                    node.WhenTrue!,
                    create,
                    createPost,
                    replacementPost,
                    existingPost,
                    createAssignableNames,
                    replacementAssignableNames,
                    mapperType),
                WhenFalse = PrepareConstructionRoot(
                    node.WhenFalse!,
                    create,
                    createPost,
                    replacementPost,
                    existingPost,
                    createAssignableNames,
                    replacementAssignableNames,
                    mapperType)
            };
        }

        if (node.Leaf is not { } leaf)
        {
            return node;
        }

        var replacement = !create &&
            (leaf.CreateFactory is not null ||
             leaf.CreateConstructor is not null);
        var post = create
            ? createPost
            : replacement
                ? replacementPost
                : existingPost;
        var assignableNames = replacement
            ? replacementAssignableNames
            : createAssignableNames;
        if ((create || replacement) && leaf.CreateConstructor is { } constructor)
        {
            post = KeepPendingMembers(post, constructor, leaf);
        }
        var factory = leaf.CreateFactory;

        if (factory is { } factoryValue)
        {
            factory = UserResultMappingPlanner.BuildFactoryMapping(
                leaf,
                ImmutableArray.Create<TypeMapperMemberMappingModel>(
                    default(TypeMapperMemberMappingModel)),
                mapperType,
                factoryValue.ValueExpression);
        }

        return node with
        {
            Leaf = leaf with
            {
                CreateFactory = factory,
                CreateMemberMappings = create || replacement
                    ? leaf.CreateMemberMappings.Where(member =>
                            !assignableNames.Contains(
                                member.DestinationMemberName))
                        .ToImmutableArray()
                    : ImmutableArray<TypeMapperMemberMappingModel>.Empty,
                CreatePostMemberMappings = ImmutableArray<TypeMapperMemberMappingModel>.Empty,
                UpdateMemberMappings = ImmutableArray<TypeMapperMemberMappingModel>.Empty,
                PostMemberControlFlow = post
            }
        };
    }

    private static TypeMapperMemberControlFlowNode KeepPendingMembers(
        TypeMapperMemberControlFlowNode root,
        TypeMapperConstructorMappingModel constructor,
        TypeMapperMappingModel construction)
    {
        return Visit(root);

        TypeMapperMemberControlFlowNode Visit(TypeMapperMemberControlFlowNode node) => node with
        {
            MemberMappings = Filter(node),
            WhenTrue = node.WhenTrue is { } whenTrue ? Visit(whenTrue) : null,
            WhenFalse = node.WhenFalse is { } whenFalse ? Visit(whenFalse) : null,
            EvaluationContinuation = node.EvaluationContinuation is { } evaluation ? Visit(evaluation) : null,
            SwitchSections = node.SwitchSections.IsDefault ? default : node.SwitchSections.Select(section =>
                    section with { Branch = Visit(section.Branch) })
                .ToImmutableArray(),
            SwitchContinuation = node.SwitchContinuation is { } continuation ? Visit(continuation) : null
        };

        ImmutableArray<TypeMapperMemberMappingModel> Filter(TypeMapperMemberControlFlowNode node)
        {
            if (node.MemberMappings.IsDefaultOrEmpty || node.MemberObservation is not { } observation)
                return node.MemberMappings;

            // Only the constructor is shared. An Ignore in another branch says
            // nothing about whether this branch still needs its setter.
            var supplied = new HashSet<int>();
            foreach (var argument in constructor.Arguments)
            {
                if (ConventionConstructorMappingPlanner.FindCorrespondingMemberIndex(
                        node.MemberMappings, argument.ParameterName) is { } index)
                    supplied.Add(index);
            }

            return node.MemberMappings.Where((member, index) =>
            {
                var name = member.DestinationMemberName;
                if (observation.Rules.LastOrDefault(rule =>
                        rule.DestinationMember.Name == name)?.Origin != MemberRuleOrigin.Convention)
                    return true;

                if (constructor.TupleConstruction is not null || member.IsRequired)
                    return construction.CreateMemberMappings.Any(value => value.DestinationMemberName == name) ||
                        construction.CreatePostMemberMappings.Any(value => value.DestinationMemberName == name);

                return !supplied.Contains(index);
            }).ToImmutableArray();
        }
    }

    private static TypeMapperControlFlowNode? MergeConstruction(
        TypeMapperControlFlowNode left,
        TypeMapperControlFlowNode right,
        bool requiresResult,
        bool create,
        ExpressionSyntax? firstUpdate)
    {
        TypeMapperControlFlowNode? Merge(TypeMapperControlFlowNode a, TypeMapperControlFlowNode b) =>
            MergeConstruction(a, b, requiresResult, create, firstUpdate);

        if (!left.Locals.SequenceEqual(right.Locals) ||
            !StringComparer.Ordinal.Equals(
                left.Condition,
                right.Condition) ||
            !StringComparer.Ordinal.Equals(
                left.ThrowExpression,
                right.ThrowExpression) ||
            left.ThrowUsesCurrentMappingOperation !=
                right.ThrowUsesCurrentMappingOperation ||
            !StringComparer.Ordinal.Equals(
                left.SwitchExpression,
                right.SwitchExpression) ||
            !StringComparer.Ordinal.Equals(
                left.EvaluationExpression,
                right.EvaluationExpression) ||
            left.SwitchRequiresFallback !=
                right.SwitchRequiresFallback ||
            left.SwitchCanPassUnmatchedValue !=
                right.SwitchCanPassUnmatchedValue)
        {
            return null;
        }

        if (left.Leaf.HasValue || right.Leaf.HasValue)
        {
            if (left.Leaf is not { } a || right.Leaf is not { } b) return null;
            if (AreEquivalentConstructionLeaf(a, b)) return left;
            if (!requiresResult) return null;

            // Resolve can construct on one path and reuse the previous object on
            // another. Only the construction that depends on its own result fails.
            if (a.CreateFailure is { Reason: MappingFailureReason.MemberLifecycleInvalid }) return left;
            var cycle = FindConditionalOmission(a, b, create, firstUpdate) ??
                FindConditionalOmission(b, a, create, firstUpdate);
            return cycle is null ? null : left with { Leaf = cycle };
        }

        if (left.EvaluationContinuation is not null ||
            right.EvaluationContinuation is not null)
        {
            return left.EvaluationContinuation is { } first &&
                   right.EvaluationContinuation is { } second &&
                   Merge(first, second) is { } next
                ? left with { EvaluationContinuation = next }
                : null;
        }

        if (left.SwitchExpression is not null)
        {
            if (right.SwitchExpression is null ||
                left.SwitchSections.Length !=
                    right.SwitchSections.Length)
            {
                return null;
            }

            var sections = left.SwitchSections.ToBuilder();
            for (var index = 0;
                 index < left.SwitchSections.Length;
                 index++)
            {
                var leftSection = left.SwitchSections[index];
                var rightSection = right.SwitchSections[index];

                if (!leftSection.Labels.SequenceEqual(
                        rightSection.Labels,
                        StringComparer.Ordinal) ||
                    Merge(leftSection.Branch, rightSection.Branch) is not { } branch)
                {
                    return null;
                }
                sections[index] = leftSection with { Branch = branch };
            }

            TypeMapperControlFlowNode? continuation = null;
            if (left.SwitchContinuation is not null || right.SwitchContinuation is not null)
            {
                if (left.SwitchContinuation is not { } first ||
                    right.SwitchContinuation is not { } second ||
                    (continuation = Merge(first, second)) is null) return null;
            }
            return left with { SwitchSections = sections.ToImmutable(), SwitchContinuation = continuation };
        }

        if (left.Condition is not null)
        {
            return Merge(left.WhenTrue!, right.WhenTrue!) is { } whenTrue &&
                   Merge(left.WhenFalse!, right.WhenFalse!) is { } whenFalse
                ? left with { WhenTrue = whenTrue, WhenFalse = whenFalse }
                : null;
        }

        return left;
    }

    private static TypeMapperMappingModel? FindConditionalOmission(
        TypeMapperMappingModel omitted,
        TypeMapperMappingModel supplied,
        bool create,
        ExpressionSyntax? firstUpdate)
    {
        if (omitted.MemberObservation is not { } members ||
            supplied.CreateConstructor is not { } constructor) return null;

        foreach (var rule in members.Rules)
        {
            if (rule.Origin != MemberRuleOrigin.Ignore || firstUpdate is null && rule.ResultDependencyOrigin is null)
                continue;

            var name = constructor.TupleConstruction is not null
                ? rule.DestinationMember.Name
                : ConstructorInitializationMappingPlan.FindCorrespondingParameter(
                    rule, members, supplied.ConstructorObservation?.SelectedConstructor)?.Name;
            bool SuppliesArgument(TypeMapperConstructorArgumentMappingModel argument) =>
                argument.ParameterName == name && argument.RuleOrigin != ConstructorParameterRuleOrigin.Ignore;
            if (!constructor.Arguments.Any(SuppliesArgument) ||
                omitted.CreateConstructor is { } other && other.Arguments.Any(SuppliesArgument)) continue;

            var paths = create ? MappingExecutionPathSet.NoPrevious : MappingExecutionPathSet.UpdateWithPrevious;
            var failure = MappingFailureObservation.Create(
                omitted.AnalysisContext,
                MappingFailureReason.MemberLifecycleInvalid,
                MemberRecoveryPlanner.MemberLifecycleMessage,
                MappingObservationOriginKind.Member,
                new MappingAffectedPath(paths, MappingPlanPhase.Members, rule.OriginNode),
                rule.OriginNode,
                rule.SourceMapper,
                offendingNode: firstUpdate,
                offendingSymbol: rule.DestinationMember);
            return supplied with
            {
                MemberObservation = members,
                CreateFailure = failure,
                UpdateFailure = create ? null : failure
            };
        }

        return null;
    }

    private static bool AreEquivalentConstructionLeaf(
        TypeMapperMappingModel left,
        TypeMapperMappingModel right)
    {
        return StringComparer.Ordinal.Equals(
                   left.CreateDirectExpression,
                   right.CreateDirectExpression) &&
               StringComparer.Ordinal.Equals(
                   left.UpdateDirectExpression,
                   right.UpdateDirectExpression) &&
               Nullable.Equals(
                   left.CreateFactory,
                   right.CreateFactory) &&
               AreEquivalentConstructor(
                   left.CreateConstructor,
                   right.CreateConstructor) &&
               TypeMapperRuntimeEquality.AreEquivalent(
                   left.CreateTupleReconstruction,
                   right.CreateTupleReconstruction) &&
               left.CreateMemberMappings.SequenceEqual(
                   right.CreateMemberMappings) &&
               AreEquivalentFailure(
                   left.CreateFailure,
                   right.CreateFailure) &&
               AreEquivalentFailure(
                   left.UpdateFailure,
                   right.UpdateFailure) &&
               AreEquivalentFailure(
                   left.Failure,
                   right.Failure);
    }

    private static bool AreEquivalentFailure(
        MappingFailureObservation? left,
        MappingFailureObservation? right)
    {
        return left is null || right is null
            ? left is null && right is null
            : StringComparer.Ordinal.Equals(
                left.RecoveryMessage,
                right.RecoveryMessage);
    }

    private static MappingFailureObservation BuildUnsupportedMembersFailure(
        TypeMapperMappingModel mapping,
        MembersDeclarativeControlFlowPlan members)
    {
        return MappingFailureObservation.Create(
            mapping.AnalysisContext,
            MappingFailureReason.UnsupportedStructuredSyntax,
            UnsupportedMembersMessage,
            MappingObservationOriginKind.Callback,
            MappingAffectedPath.All(MappingPlanPhase.Members),
            members.TransferScope,
            members.MapperType);
    }

    private static bool AreEquivalentConstructor(
        TypeMapperConstructorMappingModel? left,
        TypeMapperConstructorMappingModel? right)
    {
        if (left is null || right is null)
        {
            return left is null && right is null;
        }

        return TypeMapperRuntimeEquality.AreEquivalent(
            left.Value,
            right.Value);
    }

    internal static TypeMapperControlFlowNode SelectRoot(
        TypeMapperMappingModel mapping,
        bool create)
    {
        if (mapping.ControlFlow is { } controlFlow)
        {
            return create
                ? controlFlow.CreateRoot
                : controlFlow.UpdateRoot;
        }

        var leaf = create
            ? mapping
            : mapping with
            {
                CreateFactory = null,
                CreateConstructor = null,
                CreateTupleReconstruction = null,
                CreateFailure = null
            };

        return new TypeMapperControlFlowNode(
            Locals: ImmutableArray<TypeMapperLocalValueModel>.Empty,
            Condition: null,
            WhenTrue: null,
            WhenFalse: null,
            leaf with { ControlFlow = null },
            ThrowExpression: null);
    }

    private static PreviousExpressionSubstitution
        BuildPreviousSubstitution(
            TypeMapperMappingModel mapping,
            bool hasPrevious)
    {
        var optionTypeName =
            "global::Morphant.Option<" +
            mapping.NonNullDestinationTypeName +
            ">";
        var optionExpression = hasPrevious
            ? optionTypeName + ".Some(destination)"
            : optionTypeName + ".None";

        return hasPrevious
            ? new PreviousExpressionSubstitution(
                optionExpression,
                "destination",
                "true")
            : new PreviousExpressionSubstitution(
                optionExpression,
                optionExpression + ".Value",
                "false");
    }

    private static bool ReferencesResultInControlFlow(
        DeclarativeControlFlowSyntaxNode node,
        IParameterSymbol resultParameter,
        SemanticModel semanticModel,
        IReadOnlyDictionary<ISymbol, ExpressionSyntax> localInitializers,
        IReadOnlyDictionary<ISymbol, string> localPlaceholders,
        CancellationToken cancellationToken,
        DeclarativeExecutionFacts executionFacts)
    {
        bool References(ExpressionSyntax expression) => executionFacts.References(expression, resultParameter);

        switch (node)
        {
            case DeclarativeLeafSyntaxNode:
                return false;

            case DeclarativeThrowSyntaxNode throwNode:
                return References(throwNode.Expression);

            case DeclarativeLocalDeclarationsSyntaxNode locals:
                return locals.RuntimeLocalPlaceholders.Any(placeholder =>
                           localPlaceholders.Any(pair =>
                               StringComparer.Ordinal.Equals(
                                   pair.Value,
                                   placeholder) &&
                               localInitializers.TryGetValue(
                                   pair.Key,
                                   out var initializer) &&
                               References(initializer))) ||
                       ReferencesResultInControlFlow(
                           locals.Next,
                           resultParameter,
                           semanticModel,
                           localInitializers,
                           localPlaceholders,
                           cancellationToken, executionFacts);

            case DeclarativeEvaluationSyntaxNode:
                // The nested Update and everything following it will already
                // run after construction. Only earlier reads block a split.
                return false;

            case DeclarativeConditionalSyntaxNode conditional:
                return References(conditional.Condition) ||
                       ReferencesResultInControlFlow(
                           conditional.WhenTrue,
                           resultParameter,
                           semanticModel,
                           localInitializers,
                           localPlaceholders,
                           cancellationToken, executionFacts) ||
                       ReferencesResultInControlFlow(
                           conditional.WhenFalse,
                           resultParameter,
                           semanticModel,
                           localInitializers,
                           localPlaceholders,
                           cancellationToken, executionFacts);

            case DeclarativeSwitchSyntaxNode switchNode:
                return References(switchNode.GoverningExpression) ||
                       switchNode.Sections.Any(section =>
                           section.Labels.Any(label =>
                               label.Value is { } value &&
                               References(value) ||
                               label.WhenCondition is { } condition &&
                               References(condition)) ||
                           ReferencesResultInControlFlow(
                               section.Branch,
                               resultParameter,
                               semanticModel,
                               localInitializers,
                               localPlaceholders,
                               cancellationToken, executionFacts)) ||
                       switchNode.Continuation is { } continuation &&
                       ReferencesResultInControlFlow(
                           continuation,
                           resultParameter,
                           semanticModel,
                           localInitializers,
                           localPlaceholders,
                           cancellationToken, executionFacts);

            default:
                return false;
        }

    }

    private static IEnumerable<ExpressionSyntax> EnumerateEvaluations(DeclarativeControlFlowSyntaxNode node)
    {
        switch (node)
        {
            case DeclarativeEvaluationSyntaxNode evaluation:
                yield return evaluation.Expression;
                foreach (var expression in EnumerateEvaluations(evaluation.Next)) yield return expression;
                break;
            case DeclarativeLocalDeclarationsSyntaxNode locals:
                foreach (var expression in EnumerateEvaluations(locals.Next)) yield return expression;
                break;
            case DeclarativeConditionalSyntaxNode conditional:
                foreach (var expression in EnumerateEvaluations(conditional.WhenTrue)) yield return expression;
                foreach (var expression in EnumerateEvaluations(conditional.WhenFalse)) yield return expression;
                break;
            case DeclarativeSwitchSyntaxNode switchNode:
                foreach (var section in switchNode.Sections)
                {
                    foreach (var expression in EnumerateEvaluations(section.Branch)) yield return expression;
                }
                if (switchNode.Continuation is { } continuation)
                {
                    foreach (var expression in EnumerateEvaluations(continuation)) yield return expression;
                }
                break;
        }
    }
}
