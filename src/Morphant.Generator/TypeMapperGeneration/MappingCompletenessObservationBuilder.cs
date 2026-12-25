using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Morphant.Generator.MappingPair;
using Morphant.Generator.MapperDeclaration;
using Morphant.Generator.PairConfiguration;
using Morphant.Generator.Settings;

namespace Morphant.Generator.TypeMapperGeneration;

internal static class MappingCompletenessObservationBuilder
{
    public static TypeMapperMappingModel Attach(
        TypeMapperMappingModel mapping,
        PairConfigurationModel configuration,
        EffectiveMappingSettings effectiveSettings,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType,
        CancellationToken cancellationToken)
    {
        if (!configuration.Manual.Conversions.IsEmpty)
        {
            return mapping with
            {
                CompletenessObservation = null
            };
        }

        var reachablePaths = GetReachablePaths(mapping, effectiveSettings);
        var slices = EnumerateMappingSlices(mapping, reachablePaths).ToImmutableArray();
        var mappingSlices = slices.Select(static slice => slice.Mapping).ToImmutableArray();
        var constructions = slices
            .Where(static slice => slice.Constructs && slice.Mapping.CreateFailure is null)
            .Select(static slice => slice.Mapping)
            .ToImmutableArray();
        var memberSlices = slices.SelectMany(EnumerateMemberSlices).Distinct().ToImmutableArray();
        var memberObservations = memberSlices.Select(static slice => slice.Members).ToImmutableArray();
        var memberRules = memberSlices.SelectMany(slice => slice.Members.Rules.Select(rule =>
            (Rule: rule, Reachable: IsRuleReachable(rule, slice)))).ToImmutableArray();
        var declarativeSourceType =
            MappingTypeNormalization.NormalizeDeclarativeSource(
                configuration.Pair.SourceType,
                compilation);
        var tupleSource = BclTupleShapePolicy.TryCreate(
            declarativeSourceType);
        var supportedSourceMembers = tupleSource is not null
            ? tupleSource.Elements.Select(static element => element.Symbol)
                .ToImmutableArray()
            : DestinationCapabilityPolicy.IsOpaque(
                declarativeSourceType,
                compilation)
                ? ImmutableArray<ISymbol>.Empty
                : mapping.SourceMembers.IsDefault
                    ? ConventionMemberMappingPlanner.BuildReadableMembers(
                            declarativeSourceType,
                            compilation,
                            mapperType,
                            cancellationToken)
                        .Select(static member => member.Symbol)
                        .ToImmutableArray()
                    : mapping.SourceMembers
                        .Select(static member => member.Symbol)
                        .ToImmutableArray();

        if (tupleSource is not null && !mapping.SourceMembers.IsDefault)
        {
            foreach (var sourceMember in mapping.SourceMembers)
            {
                if (!supportedSourceMembers.Any(candidate =>
                        BclTupleShapePolicy.AreSameLogicalElement(
                            candidate,
                            sourceMember.Symbol) ||
                        SymbolEqualityComparer.Default.Equals(
                            candidate,
                            sourceMember.Symbol)))
                {
                    supportedSourceMembers = supportedSourceMembers.Add(
                        sourceMember.Symbol);
                }
            }
        }
        var destination = DestinationCapabilityPolicy.GetNormalizedDestinationType(
            configuration.Pair.DestinationType, compilation);
        var writableDestinationMembers =
            ConventionMemberMappingPlanner.BuildWritableMembers(
                    destination,
                    configuration.Pair.Capabilities,
                    compilation,
                    cancellationToken)
                .Select(static member => member.Symbol)
                .ToImmutableArray();
        var supportedDestinationMembers = writableDestinationMembers;

        void AddSupportedDestinationMember(ISymbol member)
        {
            if (!supportedDestinationMembers.Any(candidate =>
                    SymbolEqualityComparer.Default.Equals(
                        candidate,
                        member)))
            {
                supportedDestinationMembers =
                    supportedDestinationMembers.Add(member);
            }
        }
        var sourceUses =
            ImmutableArray.CreateBuilder<SourceUseObservation>();
        var sourceDiscards =
            ImmutableArray.CreateBuilder<SourceDiscardObservation>();
        var occupancy =
            ImmutableArray.CreateBuilder<
                DestinationOccupancyObservation>();

        foreach (var pathMember in mapping.IncludedSourcePathMembers.IsDefault
                     ? ImmutableArray<ISymbol>.Empty
                     : mapping.IncludedSourcePathMembers)
        {
            AddSourceUse(
                sourceUses,
                pathMember,
                SourceUseKind.Semantic,
                mapping.AnalysisContext.Registration.Syntax);
        }

        var reachableRuleOrigins = memberRules
            .Where(static item => item.Reachable)
            .Select(static item => item.Rule.OriginNode)
            .OfType<SyntaxNode>()
            .ToImmutableArray();
        var unreachableRuleOrigins = new HashSet<SyntaxNode>();
        var expressions = memberObservations.Select(static plan => plan.Coverage?.Expressions)
            .Append(mapping.MemberObservation?.Coverage?.Expressions)
            .Concat(mappingSlices.Select(static slice => slice.ConstructionCoverage?.Expressions));
        foreach (var paths in expressions.Distinct())
        {
            if (paths is null) continue;
            foreach (var expression in paths)
            {
                if ((expression.Value & reachablePaths) == MappingExecutionPathSet.None)
                    unreachableRuleOrigins.Add(expression.Key);
            }
        }

        foreach (var (rule, reachable) in memberRules)
        {
            if (!reachable && rule.InvalidReason == MemberRuleInvalidReason.None &&
                rule.OriginNode is { } origin &&
                !reachableRuleOrigins.Any(candidate => IsSameSyntax(candidate, origin)))
            {
                unreachableRuleOrigins.Add(origin);
            }
        }

        var survivingConstructorOrigins = mappingSlices
            .SelectMany(static slice => SelectedParameterRules(slice))
            .Where(static rule => rule.IsApplicable)
            .Select(static rule => rule.OriginNode)
            .OfType<SyntaxNode>()
            .ToImmutableArray();

        foreach (var origin in mappingSlices
                     .SelectMany(static slice => SelectedParameterRules(slice))
                     .Where(static rule => !rule.IsApplicable)
                     .Select(static rule => rule.OriginNode)
                     .OfType<SyntaxNode>())
        {
            if (!survivingConstructorOrigins.Any(candidate =>
                    IsSameSyntax(candidate, origin)))
            {
                unreachableRuleOrigins.Add(origin);
            }
        }

        foreach (var (rule, reachable) in memberRules)
        {
            if (!reachable)
            {
                continue;
            }

            AddOccupancy(
                occupancy,
                rule.DestinationMember,
                rule.Origin,
                rule.OriginNode);

            if (rule.SourceMember is { } sourceMember)
            {
                foreach (var usedMember in
                         SourcePathOrMember(
                             rule.SourcePathMembers,
                             sourceMember))
                {
                    AddSourceUse(
                        sourceUses,
                        usedMember,
                        SourceUseKind.Semantic,
                        rule.OriginNode ??
                        mapping.AnalysisContext.Registration.Syntax);
                }
            }
        }

        foreach (var slice in constructions)
        {
            if (slice.ConstructorObservation?.SelectedConstructor is null)
            {
                continue;
            }

            var selectedCandidate = slice.ConstructorObservation.Candidates
                .FirstOrDefault(candidate =>
                    SymbolEqualityComparer.Default.Equals(
                        candidate.Constructor,
                        slice.ConstructorObservation
                            .SelectedConstructor));

            if (selectedCandidate is not null)
            {
                foreach (var rule in selectedCandidate.ParameterRules)
                {
                    if (rule.DestinationMember is { } associatedMember)
                    {
                        AddSupportedDestinationMember(associatedMember);
                        if (rule is { IsApplicable: true, Origin: ConstructorParameterRuleOrigin.Ignore } &&
                            !writableDestinationMembers.Any(member => AreSameMember(member, associatedMember)))
                        {
                            AddOccupancy(occupancy, associatedMember, MemberRuleOrigin.Ignore, rule.OriginNode);
                        }
                    }

                    if (rule.IsApplicable && SuppliesValue(rule.Origin))
                    {
                        if (rule.DestinationMember is { } destinationMember)
                        {
                            AddOccupancy(
                                occupancy,
                                destinationMember,
                                MemberRuleOrigin.ConstructorArgument,
                                rule.OriginNode);
                        }

                        if (rule.SourceMember is { } sourceMember)
                        {
                            foreach (var usedMember in
                                     SourcePathOrMember(
                                         rule.SourcePathMembers,
                                         sourceMember))
                            {
                                AddSourceUse(
                                    sourceUses,
                                    usedMember,
                                    SourceUseKind.Semantic,
                                    rule.OriginNode ??
                                    slice.AnalysisContext.Registration.Syntax);
                            }
                        }
                    }
                }
            }
        }

        var tupleDestination = BclTupleShapePolicy.TryCreate(destination);
        if (destination is INamedTypeSymbol namedDestination &&
            effectiveSettings.UnmappedMemberValidation is
                UnmappedMemberValidationValue.Destination or UnmappedMemberValidationValue.Strict)
        {
            foreach (var slice in slices)
            {
                foreach (var (update, _) in EnumeratePostCalls(slice.Mapping.PostMemberControlFlow))
                {
                    if (update is not
                        {
                            FailureKind: NestedMappingFailureKind.None,
                            DestinationOrigin: NestedDestinationOrigin.ReadOnlyProxy,
                            ReadOnlyProxy: { } proxy
                        } || (update.Paths & slice.Paths) == MappingExecutionPathSet.None)
                    {
                        continue;
                    }

                    var name = GeneratedMemberNaming.GetDestinationName(namedDestination, proxy.Name);
                    var member = tupleDestination is null
                        ? supportedDestinationMembers.FirstOrDefault(candidate => candidate.Name == name)
                        : tupleDestination.Elements.FirstOrDefault(element => element.Name == name)?.Symbol;
                    if (member is not null)
                        AddOccupancy(occupancy, member, MemberRuleOrigin.NestedMapping, update.Producer);
                }
            }
        }

        if (tupleDestination is not null)
        {
            foreach (var slice in constructions)
            {
                if (slice.CreateConstructor is not { TupleConstruction: not null } constructor)
                {
                    continue;
                }

                foreach (var argument in constructor.Arguments)
                {
                    if (argument.RuleOrigin == ConstructorParameterRuleOrigin.Ignore)
                    {
                        continue;
                    }

                    var element = tupleDestination.Elements.FirstOrDefault(
                        candidate => StringComparer.Ordinal.Equals(
                            candidate.Name,
                            argument.ParameterName));

                    if (element is null)
                    {
                        continue;
                    }

                    AddOccupancy(
                        occupancy,
                        element.Symbol,
                        MemberRuleOrigin.ConstructorArgument,
                        argument.RuleOriginNode);

                    if (argument.SourceMemberSymbol is
                        { } sourceMember)
                    {
                        foreach (var usedMember in SourcePathOrMember(
                                     argument.SourcePathMembers,
                                     sourceMember))
                        {
                            AddSourceUse(
                                sourceUses,
                                usedMember,
                                SourceUseKind.Semantic,
                                argument.RuleOriginNode ??
                                slice.AnalysisContext.Registration.Syntax);
                        }
                    }
                }
            }
        }

        var callbacks = configuration.Declarative.ResultPolicies
            .Where(policy =>
                policy.Kind is
                    ResultPolicyKind.Resolve or
                    ResultPolicyKind.ResolveUsing ||
                (reachablePaths & MappingExecutionPathSet.NoPrevious) !=
                    MappingExecutionPathSet.None)
            .Select(policy =>
                (
                    policy.Expression,
                    AllowsCompileTimeDiscard: policy.Kind is
                        ResultPolicyKind.Construct or
                        ResultPolicyKind.Resolve
                ))
            .Concat(configuration.Declarative.Members.Select(members =>
                (
                    members.Expression,
                    AllowsCompileTimeDiscard: true
                )))
            .ToImmutableArray();

        foreach (var callback in callbacks)
        {
            ObserveCallback(
                callback.Expression,
                callback.AllowsCompileTimeDiscard,
                supportedSourceMembers,
                mapping.SourceMembers.IsDefault
                    ? ImmutableArray<ConventionReadableMember>.Empty
                    : mapping.SourceMembers,
                sourceUses,
                sourceDiscards,
                unreachableRuleOrigins,
                cancellationToken);
        }

        var errorDerivedUncertainty =
            ImmutableArray.CreateBuilder<ISymbol>();

        if (configuration.UnboundResult is { } unbound)
        {
            ObserveUnboundResult(unbound, configuration.Pair.Registration.Syntax,
                destination, supportedSourceMembers, supportedDestinationMembers, AddUncertain, cancellationToken);
        }

        foreach (var slice in mappingSlices)
        {
            AddFailureUncertainty(
                slice.Failure,
                slice.ConstructorObservation);
            AddFailureUncertainty(
                slice.CreateFailure,
                slice.ConstructorObservation);
            AddFailureUncertainty(
                slice.UpdateFailure,
                slice.ConstructorObservation);
            AddFlatteningUncertainty(
                slice.MemberObservation?.FlatteningIssues ?? default);
            AddFlatteningUncertainty(
                slice.ConstructorObservation?.FlatteningIssues ?? default);
        }

        void AddFlatteningUncertainty(
            ImmutableArray<FlatteningIssueObservation> issues)
        {
            if (issues.IsDefaultOrEmpty)
            {
                return;
            }

            foreach (var issue in issues)
            {
                AddUncertain(issue.TargetSymbol);

                foreach (var candidateMember in issue.CandidateMembers)
                {
                    AddUncertain(candidateMember);
                }
            }
        }

        void AddFailureUncertainty(
            MappingFailureObservation? failure,
            ConstructorPlanningObservation? constructorObservation)
        {
            if (failure is null)
            {
                return;
            }

            if ((failure.AffectedPath.Paths & reachablePaths) ==
                MappingExecutionPathSet.None)
            {
                return;
            }

            var supportedMembers = supportedSourceMembers
                .AddRange(supportedDestinationMembers);

            if (failure.OffendingSymbol is { } offendingSymbol &&
                supportedMembers.Any(member =>
                    SymbolEqualityComparer.Default.Equals(
                        member,
                        offendingSymbol)))
            {
                AddUncertain(offendingSymbol);
            }

            foreach (var nested in failure.NestedObservations)
            {
                if (nested.TargetSymbol is { } targetSymbol)
                {
                    AddUncertain(targetSymbol);
                }

                if (nested.CurrentDestinationSymbol is
                    { } currentDestinationSymbol)
                {
                    AddUncertain(currentDestinationSymbol);
                }
            }

            if (failure.AffectedPath.Phase == MappingPlanPhase.Members)
            {
                foreach (var rule in memberObservations
                             .SelectMany(static observation =>
                                 observation.Rules)
                             .Where(rule => IsFailureRule(
                                 failure,
                                 rule)))
                {
                    AddUncertain(rule.DestinationMember);

                    if (rule.SourceMember is { } sourceMember)
                    {
                        foreach (var usedMember in
                                 SourcePathOrMember(
                                     rule.SourcePathMembers,
                                     sourceMember))
                        {
                            AddUncertain(usedMember);
                        }
                    }
                }
            }

            if (failure.AffectedPath.Phase is
                MappingPlanPhase.Configuration or
                MappingPlanPhase.Transfer or
                MappingPlanPhase.ResultSelection ||
                failure.OriginKind is
                    MappingObservationOriginKind.Callback or
                    MappingObservationOriginKind.CompilerPreflight)
            {
                foreach (var member in supportedMembers)
                {
                    AddUncertain(member);
                }
            }

            if (failure.AffectedPath.Phase ==
                MappingPlanPhase.Construction &&
                constructorObservation is { } constructor)
            {
                var candidates = constructor.SelectedConstructor is null
                    ? constructor.Candidates
                    : constructor.Candidates.Where(candidate =>
                            SymbolEqualityComparer.Default.Equals(
                                candidate.Constructor,
                                constructor.SelectedConstructor))
                        .ToImmutableArray();

                foreach (var rule in candidates.SelectMany(candidate =>
                             candidate.ParameterRules))
                {
                    if (rule.SourceMember is { } sourceMember)
                    {
                        foreach (var usedMember in
                                 SourcePathOrMember(
                                     rule.SourcePathMembers,
                                     sourceMember))
                        {
                            AddUncertain(usedMember);
                        }
                    }

                    if (rule.DestinationMember is { } destinationMember)
                    {
                        AddUncertain(destinationMember);
                    }
                }

                if (failure.Reason ==
                        MappingFailureReason.ConstructorSelectionFailed &&
                    candidates.Any(static candidate =>
                        candidate.RejectionReason ==
                            ConstructorCandidateRejectionReason
                                .RequiredMember))
                {
                    foreach (var required in memberObservations
                                 .SelectMany(static observation =>
                                     observation.RequiredObligations))
                    {
                        AddUncertain(required);
                    }
                }
            }
        }

        void AddUncertain(ISymbol member)
        {
            if (!errorDerivedUncertainty.Any(candidate =>
                    SymbolEqualityComparer.Default.Equals(
                        candidate,
                        member)))
            {
                errorDerivedUncertainty.Add(member);
            }
        }

        var mismatches = ImmutableArray.CreateBuilder<ConventionMismatch>();
        if (mapping.Failure is null &&
            effectiveSettings.MemberSelection == MemberSelectionValue.Auto &&
            effectiveSettings.UnmappedMemberValidation is
                UnmappedMemberValidationValue.None or UnmappedMemberValidationValue.Source)
        {
            var executable = reachablePaths;
            if (mapping.CreateFailure is not null)
                executable &= ~MappingExecutionPathSet.NoPrevious;
            if (mapping.UpdateFailure is not null)
                executable &= ~MappingExecutionPathSet.UpdateWithPrevious;
            foreach (var slice in memberSlices)
            {
                if ((slice.Paths & executable) == MappingExecutionPathSet.None || slice.Members.IsThrowOnly ||
                    slice.Members.ConventionMismatches.IsDefaultOrEmpty)
                    continue;

                foreach (var mismatch in slice.Members.ConventionMismatches)
                {
                    if ((!mismatch.CanAssign && !slice.CanInitialize) ||
                        slice.ConstructorMembers.Contains(mismatch.Destination.Name) ||
                        slice.Members.Rules.Any(rule => SymbolEqualityComparer.Default.Equals(
                            rule.DestinationMember, mismatch.Destination)))
                        continue;
                    mismatches.Add(mismatch);
                }
            }
        }

        var nestedCalls = ReachableNestedCalls(slices, unreachableRuleOrigins, cancellationToken);
        foreach (var call in nestedCalls)
        {
            // Map() reads a source member without a member access in the callback.
            if (call.InferredSourceMember is { } member)
                AddSourceUse(sourceUses, member, SourceUseKind.Semantic, call.Producer);
        }

        return mapping with
        {
            CompletenessObservation = new CompletenessPlanningObservation(
                supportedSourceMembers,
                supportedDestinationMembers,
                sourceUses.ToImmutable(),
                sourceDiscards.ToImmutable(),
                occupancy.ToImmutable(),
                errorDerivedUncertainty.ToImmutable(),
                mismatches.ToImmutable(),
                nestedCalls,
                HasOnlyCreationValues())
        };

        bool HasOnlyCreationValues()
        {
            if (!effectiveSettings.SupportsUpdate || mapping.UpdateOperationFailure is not null ||
                !mapping.DerivedMappings.IsDefaultOrEmpty ||
                configuration.Declarative.ResultPolicies.Any(static policy =>
                    policy.Kind is ResultPolicyKind.ResolveUsing or ResultPolicyKind.ConstructUsing) ||
                supportedDestinationMembers.Any(static member => member is
                    IPropertySymbol { SetMethod.IsInitOnly: false } or IFieldSymbol { IsReadOnly: false }))
                return false;

            var reusesPrevious = false;
            foreach (var slice in slices)
            {
                if ((slice.Paths & MappingExecutionPathSet.UpdateWithPrevious) == 0)
                    continue;
                if (slice.Replacement || slice.Mapping.UpdateFailure is not null ||
                    !slice.Mapping.UpdateMemberMappings.IsDefaultOrEmpty ||
                    slice.Mapping.PostMemberControlFlow is not null)
                    return false;
                reusesPrevious = true;
            }

            return reusesPrevious && constructions.Any(static creation =>
                !creation.CreateMemberMappings.IsDefaultOrEmpty ||
                creation.CreateConstructor is { } constructor && constructor.Arguments.Any(static argument =>
                    !argument.IsEvaluationOnly && SuppliesValue(argument.RuleOrigin)));
        }
    }

    private static ImmutableArray<NestedMappingObservation> ReachableNestedCalls(
        ImmutableArray<MappingSlice> slices, HashSet<SyntaxNode> unreachableRuleOrigins,
        CancellationToken cancellationToken)
    {
        ImmutableArray<NestedMappingObservation>.Builder? result = null;
        foreach (var slice in slices)
        {
            var mapping = slice.Mapping;
            if (slice.Paths == MappingExecutionPathSet.None || mapping.Failure is not null)
                continue;

            if (!mapping.NestedObservations.IsDefaultOrEmpty)
            {
                foreach (var call in mapping.NestedObservations)
                    Add(call);
            }
            if (mapping.PostMemberControlFlow is not null)
            {
                foreach (var (call, branch) in EnumeratePostCalls(mapping.PostMemberControlFlow))
                    Add(call, branch);
            }

            void Add(NestedMappingObservation call, TypeMapperMemberControlFlowNode? branch = null)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (call.FailureKind != NestedMappingFailureKind.None ||
                    unreachableRuleOrigins.Count != 0 &&
                    call.Producer.AncestorsAndSelf().Any(unreachableRuleOrigins.Contains))
                    return;

                var paths = slice.Paths & call.Paths;
                if (mapping.CreateFailure is not null)
                    paths &= ~MappingExecutionPathSet.NoPrevious;
                if (mapping.UpdateFailure is not null)
                    paths &= ~MappingExecutionPathSet.UpdateWithPrevious;
                if (mapping.MemberObservation?.Coverage?.Expressions.TryGetValue(
                        call.Producer, out var memberPaths) == true)
                    paths &= memberPaths;
                if (mapping.ConstructionCoverage?.Expressions.TryGetValue(
                        call.Producer, out var constructionPaths) == true)
                    paths &= constructionPaths;
                if (paths == MappingExecutionPathSet.None)
                    return;

                if (call.TargetSymbol is not IParameterSymbol && call.TargetName is { } name &&
                    call.DestinationOrigin != NestedDestinationOrigin.ReadOnlyProxy)
                {
                    var reuse = !slice.Replacement && (paths & MappingExecutionPathSet.UpdateWithPrevious) != 0;
                    // A merged construction leaf retains a sample branch's observations.
                    // Read assignments after construction from their own branches.
                    if (mapping.PostMemberControlFlow is not null && branch is null &&
                        !mapping.CreateMemberMappings.Any(m => m.DestinationMemberName == name))
                        return;
                    var assignments = branch?.MemberMappings ??
                        (reuse ? mapping.UpdateMemberMappings : mapping.CreatePostMemberMappings);
                    if ((reuse || branch is not null) &&
                        !assignments.Any(m => m.DestinationMemberName == name))
                        return;

                    // An adaptive rule has speculative initializer and prepared-value
                    // forms. Only the form selected for this path can call the child.
                    if (call.ProducerSymbol.Name == "Map")
                    {
                        var update = reuse || assignments.Any(m =>
                            m.DestinationMemberName == name && m.UsesPreparedDestination);
                        if (update != (call.Operation == DeclarativeNestedMapOperation.Update))
                            return;
                    }
                }

                (result ??= ImmutableArray.CreateBuilder<NestedMappingObservation>()).Add(
                    paths == call.Paths ? call : call with { Paths = paths });
            }
        }

        return result?.ToImmutable() ?? ImmutableArray<NestedMappingObservation>.Empty;
    }

    private static IEnumerable<ConstructorParameterRuleObservation>
        SelectedParameterRules(TypeMapperMappingModel mapping)
    {
        if (mapping.ConstructorObservation is not
            {
                SelectedConstructor: { } selected
            } observation)
        {
            return Enumerable.Empty<ConstructorParameterRuleObservation>();
        }

        return observation.Candidates.FirstOrDefault(candidate =>
                ConventionConstructorMappingPlanner.AreSameConstructor(
                    candidate.Constructor,
                    selected))
            ?.ParameterRules ??
            ImmutableArray<ConstructorParameterRuleObservation>.Empty;
    }

    private static bool IsFailureRule(
        MappingFailureObservation failure,
        MemberRuleObservation rule)
    {
        return IsSameSyntax(failure.OriginNode, rule.OriginNode) ||
               IsSameSyntax(
                   failure.AffectedPath.BranchOrigin,
                   rule.OriginNode) ||
               IsSameSyntax(failure.OriginNode, rule.DesignatorNode) ||
               IsSameSyntax(
                   failure.AffectedPath.BranchOrigin,
                   rule.DesignatorNode) ||
               IsSameSyntax(
                   failure.OriginNode,
                   rule.ResultDependencyOrigin);
    }

    private static bool SuppliesValue(ConstructorParameterRuleOrigin? origin) =>
        origin is ConstructorParameterRuleOrigin.Value or ConstructorParameterRuleOrigin.Auto or
            ConstructorParameterRuleOrigin.Convention;

    private static bool IsRuleReachable(MemberRuleObservation rule, MemberSlice slice)
    {
        if (rule.InvalidReason != MemberRuleInvalidReason.None || slice.Paths == MappingExecutionPathSet.None)
            return false;

        if (rule.Lifecycle == MemberLifecycleDependency.None ||
            !slice.Replacement && slice.Paths.HasFlag(MappingExecutionPathSet.UpdateWithPrevious) &&
                rule.Lifecycle.HasFlag(MemberLifecycleDependency.ExistingDestination))
            return true;

        // A constructor argument can replace an implicit setter. Its own
        // source reads are recorded separately and can use a different name.
        return (slice.Replacement || (slice.Paths & MappingExecutionPathSet.NoPrevious) != 0) &&
               rule.Lifecycle.HasFlag(MemberLifecycleDependency.Creation) &&
               (rule.Origin != MemberRuleOrigin.Convention ||
                   !slice.ConstructorMembers.Contains(rule.DestinationMember.Name));
    }

    private static bool IsSameSyntax(SyntaxNode? left, SyntaxNode? right)
    {
        return left is not null &&
               right is not null &&
               ReferenceEquals(left.SyntaxTree, right.SyntaxTree) &&
               left.Span == right.Span;
    }

    private static MappingExecutionPathSet GetReachablePaths(
        TypeMapperMappingModel mapping,
        EffectiveMappingSettings settings)
    {
        if (!PolymorphicBasePlanReachability.IsReachable(mapping))
        {
            return MappingExecutionPathSet.None;
        }

        var result = MappingExecutionPathSet.None;

        if (settings.SupportsCreate &&
            mapping.CreateOperationFailure is null)
        {
            result |= MappingExecutionPathSet.Create;
        }

        if (settings.SupportsUpdate &&
            mapping.UpdateOperationFailure is null)
        {
            result |= MappingExecutionPathSet.UpdateWithPrevious;

            if (mapping.DestinationCanBeNull &&
                settings.NullDestinationHandling ==
                    NullDestinationHandlingValue.Create)
            {
                result |= MappingExecutionPathSet.UpdateWithoutPrevious;
            }
        }

        return result;
    }

    private readonly record struct MappingSlice(
        TypeMapperMappingModel Mapping, MappingExecutionPathSet Paths, bool Replacement)
    {
        public bool Constructs => Mapping.CreateConstructor is not null &&
            (Replacement || (Paths & MappingExecutionPathSet.NoPrevious) != 0) &&
            (Mapping.PostMemberControlFlow is not null || Mapping.MemberObservation?.Coverage is not { } coverage ||
                (Paths & coverage.Paths) != 0);
    }

    private readonly record struct MemberSlice(
        MemberPlanningObservation Members, MappingExecutionPathSet Paths, bool Replacement,
        bool CanInitialize, ImmutableArray<string> ConstructorMembers);

    private static IEnumerable<MappingSlice> EnumerateMappingSlices(
        TypeMapperMappingModel mapping, MappingExecutionPathSet reachable)
    {
        // The outer mapping is a template copied from one branch. Only leaves
        // describe which constructor and member rules actually run.
        if (mapping.ControlFlow is not { } flow)
        {
            yield return new MappingSlice(mapping, reachable, Replacement: false);
            yield break;
        }

        foreach (var slice in Visit(flow.CreateRoot, reachable & MappingExecutionPathSet.NoPrevious, false))
            yield return slice;
        foreach (var slice in Visit(flow.UpdateRoot, reachable & MappingExecutionPathSet.UpdateWithPrevious, true))
            yield return slice;

        static IEnumerable<MappingSlice> Visit(
            TypeMapperControlFlowNode? node, MappingExecutionPathSet paths, bool update)
        {
            if (node is null) yield break;
            if (node.Leaf is { } leaf)
            {
                paths &= leaf.KnownExecutionPath ?? MappingExecutionPathSet.All;
                paths &= leaf.ConstructionCoverage?.Paths ?? MappingExecutionPathSet.All;
                var replacement = update && paths != MappingExecutionPathSet.None &&
                    (leaf.CreateConstructor is not null || leaf.CreateFactory is not null);
                yield return new MappingSlice(leaf, paths, replacement);
                yield break;
            }

            foreach (var slice in Visit(node.EvaluationContinuation, paths, update)) yield return slice;
            if (!node.SwitchSections.IsDefault)
                foreach (var section in node.SwitchSections)
                    foreach (var slice in Visit(section.Branch, paths, update)) yield return slice;
            foreach (var slice in Visit(node.SwitchContinuation, paths, update)) yield return slice;
            var yes = node.IsOperationDispatch ? paths & MappingExecutionPathSet.Create : paths;
            var no = node.IsOperationDispatch ? paths & MappingExecutionPathSet.UpdateWithoutPrevious : paths;
            foreach (var slice in Visit(node.WhenTrue, yes, update)) yield return slice;
            foreach (var slice in Visit(node.WhenFalse, no, update)) yield return slice;
        }
    }

    private static IEnumerable<MemberSlice> EnumerateMemberSlices(MappingSlice slice)
    {
        if (slice.Mapping.MemberObservation is not { } members) yield break;
        var constructorMembers = ImmutableArray<string>.Empty;
        if (slice.Constructs && slice.Mapping.CreateFailure is null &&
            slice.Mapping.CreateConstructor is { } constructor)
        {
            // An ignored tuple argument keeps its slot at default. It prevents
            // convention mapping on construction without supplying a value.
            constructorMembers = constructor.TupleConstruction is not null
                ? constructor.Arguments.Where(static argument =>
                        SuppliesValue(argument.RuleOrigin) || argument.RuleOrigin == ConstructorParameterRuleOrigin.Ignore)
                    .Select(static argument => argument.ParameterName)
                    .ToImmutableArray()
                : SelectedParameterRules(slice.Mapping)
                    .Where(static rule => rule.IsApplicable && rule.DestinationMember is not null &&
                        SuppliesValue(rule.Origin))
                    .Select(static rule => rule.DestinationMember!.Name)
                    .Where(name => !slice.Mapping.CreateMemberMappings.Any(member =>
                        member.DestinationMemberName == name))
                    .ToImmutableArray();
        }

        if (members.CoverageBranches.IsDefaultOrEmpty)
        {
            yield return ForBranch(members);
            yield break;
        }

        foreach (var branch in members.CoverageBranches)
            yield return ForBranch(branch);

        MemberSlice ForBranch(MemberPlanningObservation branch)
        {
            var paths = slice.Paths & (branch.Coverage?.Paths ?? MappingExecutionPathSet.All);
            var canInitialize = slice.Constructs && slice.Mapping.CreateFailure is null &&
                (slice.Replacement || (paths & MappingExecutionPathSet.NoPrevious) != 0);
            return new MemberSlice(branch, paths, slice.Replacement, canInitialize, constructorMembers);
        }
    }

    private static IEnumerable<(NestedMappingObservation Call, TypeMapperMemberControlFlowNode Branch)>
        EnumeratePostCalls(TypeMapperMemberControlFlowNode? node)
    {
        if (node is null) yield break;
        if (node.MemberObservation is { NestedMappings.IsDefaultOrEmpty: false } members)
            foreach (var item in members.NestedMappings) yield return (item, node);
        foreach (var item in EnumeratePostCalls(node.EvaluationContinuation)) yield return item;
        foreach (var item in EnumeratePostCalls(node.WhenTrue)) yield return item;
        foreach (var item in EnumeratePostCalls(node.WhenFalse)) yield return item;
        if (!node.SwitchSections.IsDefault)
            foreach (var section in node.SwitchSections)
                foreach (var item in EnumeratePostCalls(section.Branch)) yield return item;
        foreach (var item in EnumeratePostCalls(node.SwitchContinuation)) yield return item;
    }

    private static void AddOccupancy(
        ImmutableArray<DestinationOccupancyObservation>.Builder observations,
        ISymbol member,
        MemberRuleOrigin origin,
        SyntaxNode? originNode)
    {
        if (observations.Any(observation =>
                observation.Origin == origin &&
                SymbolEqualityComparer.Default.Equals(
                    observation.Member,
                    member) &&
                ReferenceEquals(observation.OriginNode, originNode)))
        {
            return;
        }

        observations.Add(
            new DestinationOccupancyObservation(
                member,
                origin,
                originNode));
    }

    private static void ObserveUnboundResult(
        UnboundResultPolicy unbound,
        InvocationExpressionSyntax registration,
        ITypeSymbol destination,
        ImmutableArray<ISymbol> sourceMembers,
        ImmutableArray<ISymbol> destinationMembers,
        Action<ISymbol> addUncertain,
        CancellationToken cancellationToken)
    {
        var model = unbound.SemanticModel;
        var arguments = unbound.Invocation.ArgumentList.Arguments;
        if (arguments.Count == 1 && arguments[0].Expression is LambdaExpressionSyntax lambda &&
            model.GetOperation(lambda, cancellationToken) is IAnonymousFunctionOperation result)
            ObserveReads(result, model);

        // A broken result callback can leave the entire tail of the chain unbound.
        // Rebind just Members on the registered pair, for diagnostics only.
        if (unbound.FollowingMembers is not { Expression: MemberAccessExpressionSyntax access } members ||
            destination is not INamedTypeSymbol namedDestination)
            return;

        var statement = SyntaxFactory.ExpressionStatement(
            members.WithExpression(access.WithExpression(registration)));
        if (!model.TryGetSpeculativeSemanticModel(members.SpanStart, statement, out var binding) ||
            binding.GetOperation(statement, cancellationToken) is not
                IExpressionStatementOperation { Operation: IInvocationOperation call } ||
            !GeneratedMappingExtensionBinding.IsAssignedMethod(
                call.TargetMethod, registration, model, cancellationToken) ||
            call.Arguments.LastOrDefault()?.Value is not
                IDelegateCreationOperation { Target: IAnonymousFunctionOperation callback })
            return;

        ObserveReads(callback, binding);
        foreach (var assignment in callback.Descendants().OfType<ISimpleAssignmentOperation>())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (assignment.Target is not IPropertyReferenceOperation target ||
                !SymbolEqualityComparer.Default.Equals(target.Property.ContainingType, callback.Symbol.ReturnType))
                continue;

            var name = GeneratedMemberNaming.GetDestinationName(namedDestination, target.Property.Name);
            if (destinationMembers.FirstOrDefault(member => member.Name == name) is { } member)
                addUncertain(member);

            if (assignment.Value.DescendantsAndSelf().OfType<IInvocationOperation>().Any(static nested =>
                    nested.TargetMethod.Name == "Map" && nested.Arguments.IsEmpty &&
                    DeclarativeNestedMapExpression.IsMapMarkerType(nested.Type)) &&
                sourceMembers.FirstOrDefault(source => source.Name == name) is { } inferred)
                addUncertain(inferred);
        }

        void ObserveReads(IAnonymousFunctionOperation function, SemanticModel semanticModel)
        {
            if (function.Symbol.Parameters.IsEmpty || function.Syntax is not LambdaExpressionSyntax syntax)
                return;

            // Apply the same rules for whole-source arguments, aliases and nameof
            // as in a valid callback. No recovered expression is used for generation.
            var reads = ImmutableArray.CreateBuilder<SourceUseObservation>();
            ObserveSourceReferences(syntax, function.Symbol.Parameters[0], semanticModel,
                sourceMembers, reads, cancellationToken);
            foreach (var read in reads)
                addUncertain(read.Member);
        }
    }

    private static void ObserveCallback(
        BoundConfigurationExpression callback,
        bool allowsCompileTimeDiscard,
        ImmutableArray<ISymbol> supportedSourceMembers,
        ImmutableArray<ConventionReadableMember> sourceMembers,
        ImmutableArray<SourceUseObservation>.Builder sourceUses,
        ImmutableArray<SourceDiscardObservation>.Builder sourceDiscards,
        HashSet<SyntaxNode> unreachableRuleOrigins,
        CancellationToken cancellationToken)
    {
        if (callback.Syntax is not LambdaExpressionSyntax lambda)
        {
            foreach (var member in supportedSourceMembers)
            {
                AddSourceUse(
                    sourceUses,
                    member,
                    SourceUseKind.Potential,
                    callback.Syntax);
            }

            return;
        }

        var sourceParameterSyntax = lambda switch
        {
            SimpleLambdaExpressionSyntax simple => simple.Parameter,
            ParenthesizedLambdaExpressionSyntax parenthesized
                when parenthesized.ParameterList.Parameters.Count > 0 =>
                parenthesized.ParameterList.Parameters[0],
            _ => null
        };

        if (sourceParameterSyntax is null ||
            callback.SemanticModel.GetDeclaredSymbol(
                    sourceParameterSyntax,
                    cancellationToken) is not IParameterSymbol
                sourceParameter)
        {
            return;
        }

        var discardedStatements = new HashSet<SyntaxNode>();
        if (allowsCompileTimeDiscard && lambda.Block is not null)
        {
            foreach (var statement in lambda.Block.Statements
                         .OfType<ExpressionStatementSyntax>())
            {
                if (!DeclarativeControlFlowPlanner
                        .TryBuildCompileTimeSourceDiscard(
                            statement,
                            callback.SemanticModel,
                            cancellationToken,
                            out var discard))
                {
                    continue;
                }

                discardedStatements.Add(statement);
                AddSourceDiscard(discard.Member);

                foreach (var sourceMember in sourceMembers)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (sourceMember.SourceAccess is not { } access ||
                        !access.Path.Any(segment =>
                            AreSameMember(
                                segment.Symbol,
                                discard.Member)))
                    {
                        continue;
                    }

                    AddSourceDiscard(sourceMember.Symbol);
                }

                void AddSourceDiscard(ISymbol member)
                {
                    if (sourceDiscards.Any(candidate =>
                            ReferenceEquals(
                                candidate.Statement,
                                discard.Statement) &&
                            AreSameMember(
                                candidate.Member,
                                member)))
                    {
                        return;
                    }

                    sourceDiscards.Add(
                        new SourceDiscardObservation(
                            member,
                            discard.Statement,
                            callback));
                }
            }
        }

        ObserveSourceReferences(lambda, sourceParameter, callback.SemanticModel,
            supportedSourceMembers, sourceUses, cancellationToken, discardedStatements, unreachableRuleOrigins);
    }

    private static void ObserveSourceReferences(
        LambdaExpressionSyntax lambda,
        IParameterSymbol sourceParameter,
        SemanticModel semanticModel,
        ImmutableArray<ISymbol> supportedSourceMembers,
        ImmutableArray<SourceUseObservation>.Builder sourceUses,
        CancellationToken cancellationToken,
        HashSet<SyntaxNode>? discardedStatements = null,
        HashSet<SyntaxNode>? unreachableRuleOrigins = null)
    {
        var tupleSource = BclTupleShapePolicy.TryCreate(sourceParameter.Type);
        foreach (var identifier in lambda.DescendantNodes(
                     descendIntoChildren: node =>
                         node is not LocalFunctionStatementSyntax)
                     .OfType<IdentifierNameSyntax>())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!SymbolEqualityComparer.Default.Equals(
                    semanticModel.GetSymbolInfo(
                            identifier,
                            cancellationToken)
                        .Symbol,
                    sourceParameter) ||
                discardedStatements is not null && identifier.Ancestors().Any(discardedStatements.Contains))
            {
                continue;
            }

            if (unreachableRuleOrigins is not null && identifier.AncestorsAndSelf().Any(node =>
                    unreachableRuleOrigins.Any(origin =>
                        IsSameSyntax(node, origin))))
            {
                continue;
            }

            if (identifier.Ancestors().Any(ancestor =>
                    semanticModel.GetOperation(
                        ancestor,
                        cancellationToken) is INameOfOperation))
            {
                continue;
            }

            if (identifier.Parent is MemberAccessExpressionSyntax
                {
                    Expression: var receiver
                } memberAccess &&
                ReferenceEquals(receiver, identifier))
            {
                if (tupleSource is not null && ObserveTupleSourceAccess(
                        memberAccess,
                        tupleSource,
                        semanticModel,
                        sourceUses,
                        cancellationToken))
                {
                    continue;
                }

                var sourceMember = semanticModel.GetSymbolInfo(
                        memberAccess,
                        cancellationToken)
                    .Symbol;

                if (sourceMember is IPropertySymbol or IFieldSymbol)
                {
                    AddSourceUse(
                        sourceUses,
                        sourceMember,
                        SourceUseKind.Semantic,
                        memberAccess);
                    continue;
                }
            }

            else if (identifier.Parent is IsPatternExpressionSyntax
                     {
                         Expression: var typeTestExpression
                     } isPattern &&
                     ReferenceEquals(typeTestExpression, identifier))
            {
                ObservePatternSourceUses(
                    isPattern,
                    semanticModel,
                    supportedSourceMembers,
                    sourceUses,
                    cancellationToken);
                continue;
            }

            else if (identifier.Parent is BinaryExpressionSyntax
                      {
                          RawKind: (int)SyntaxKind.IsExpression,
                          Left: var legacyTypeTestExpression
                      } &&
                      ReferenceEquals(
                          legacyTypeTestExpression,
                          identifier))
            {
                continue;
            }

            foreach (var member in supportedSourceMembers)
            {
                AddSourceUse(
                    sourceUses,
                    member,
                    SourceUseKind.Potential,
                    identifier);
            }
        }
    }

    private static bool ObserveTupleSourceAccess(
        MemberAccessExpressionSyntax access,
        BclTupleShape tuple,
        SemanticModel semanticModel,
        ImmutableArray<SourceUseObservation>.Builder sourceUses,
        CancellationToken cancellationToken)
    {
        var path = string.Empty;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var member = semanticModel.GetSymbolInfo(access, cancellationToken).Symbol;
            if (member is not (IPropertySymbol or IFieldSymbol))
            {
                return false;
            }

            path += member.Name;
            var element = tuple.Elements.FirstOrDefault(candidate =>
                StringComparer.Ordinal.Equals(candidate.AccessPath, path) ||
                BclTupleShapePolicy.AreSameLogicalElement(candidate.Symbol, member));
            if (element is not null)
            {
                AddSourceUse(sourceUses, element.Symbol, SourceUseKind.Semantic, access);
                return true;
            }

            path += ".";
            var tail = tuple.Elements.Where(candidate =>
                candidate.AccessPath.StartsWith(path, StringComparison.Ordinal)).ToImmutableArray();
            if (tail.IsEmpty)
            {
                return false;
            }

            if (access.Parent is MemberAccessExpressionSyntax next &&
                ReferenceEquals(next.Expression, access) &&
                semanticModel.GetSymbolInfo(next, cancellationToken).Symbol is IPropertySymbol or IFieldSymbol)
            {
                access = next;
                continue;
            }

            // Passing Rest as a whole may consume every logical element in that tail.
            foreach (var candidate in tail)
            {
                AddSourceUse(sourceUses, candidate.Symbol, SourceUseKind.Potential, access);
            }

            return true;
        }
    }

    private static bool AreSameMember(ISymbol left, ISymbol right)
    {
        if (BclTupleShapePolicy.AreSameLogicalElement(left, right))
        {
            return true;
        }

        var leftContainingType = left.ContainingType is { } leftType
            ? MapperContractDisplay.CreateType(leftType)
            : string.Empty;
        var rightContainingType = right.ContainingType is { } rightType
            ? MapperContractDisplay.CreateType(rightType)
            : string.Empty;

        return StringComparer.Ordinal.Equals(
                   leftContainingType,
                   rightContainingType) &&
               StringComparer.Ordinal.Equals(left.Name, right.Name);
    }

    private static void ObservePatternSourceUses(
        IsPatternExpressionSyntax isPattern,
        SemanticModel semanticModel,
        ImmutableArray<ISymbol> supportedSourceMembers,
        ImmutableArray<SourceUseObservation>.Builder sourceUses,
        CancellationToken cancellationToken)
    {
        if (isPattern.Pattern.DescendantNodesAndSelf()
            .OfType<RecursivePatternSyntax>()
            .Any(static pattern =>
                pattern.PositionalPatternClause is not null))
        {
            foreach (var member in supportedSourceMembers)
            {
                AddSourceUse(
                    sourceUses,
                    member,
                    SourceUseKind.Potential,
                    isPattern);
            }

            return;
        }

        var operation = semanticModel.GetOperation(
            isPattern,
            cancellationToken);

        if (operation is null)
        {
            return;
        }

        foreach (var reference in operation.DescendantsAndSelf()
                     .OfType<IMemberReferenceOperation>())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (reference.Member is IPropertySymbol or IFieldSymbol)
            {
                AddSourceUse(
                    sourceUses,
                    reference.Member,
                    SourceUseKind.Semantic,
                    isPattern);
            }
        }
    }

    private static void AddSourceUse(
        ImmutableArray<SourceUseObservation>.Builder observations,
        ISymbol member,
        SourceUseKind kind,
        SyntaxNode origin)
    {
        if (observations.Any(observation =>
                observation.Kind == kind &&
                SymbolEqualityComparer.Default.Equals(
                    observation.Member,
                    member) &&
                ReferenceEquals(observation.OriginNode, origin)))
        {
            return;
        }

        observations.Add(new SourceUseObservation(member, kind, origin));
    }

    private static IEnumerable<ISymbol> SourcePathOrMember(
        ImmutableArray<ISymbol> path,
        ISymbol member) =>
        path.IsDefaultOrEmpty
            ? new[] { member }
            : path;
}
