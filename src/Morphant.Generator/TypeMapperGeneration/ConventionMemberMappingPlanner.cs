using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Morphant.Generator.MappingPair;
using Morphant.Generator.Settings;

namespace Morphant.Generator.TypeMapperGeneration;

internal static class ConventionMemberMappingPlanner
{
    private const string AllowNullAttributeMetadataName =
        "System.Diagnostics.CodeAnalysis.AllowNullAttribute";

    private const string DisallowNullAttributeMetadataName =
        "System.Diagnostics.CodeAnalysis.DisallowNullAttribute";

    private const string MaybeNullAttributeMetadataName =
        "System.Diagnostics.CodeAnalysis.MaybeNullAttribute";

    private const string NotNullAttributeMetadataName =
        "System.Diagnostics.CodeAnalysis.NotNullAttribute";

    public static ConventionMemberMappingPlan Build(
        ITypeSymbol sourceType,
        ITypeSymbol? destination,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType,
        CancellationToken cancellationToken)
    {
        return Build(
            sourceType,
            destination,
            compilation,
            mapperType,
            mapperType,
            includeInitOnlyProperties: true,
            hasMemberCapability: true,
            sourceContext: null,
            sourceValueName: "source",
            cancellationToken);
    }

    public static ConventionMemberMappingPlan Build(
        ITypeSymbol sourceType,
        ITypeSymbol? destination,
        MappingPairCapabilities capabilities,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType,
        CancellationToken cancellationToken)
    {
        return Build(
            sourceType,
            destination,
            compilation,
            mapperType,
            compilation.Assembly,
            capabilities.StructuredConstruction,
            capabilities.Members,
            sourceContext: null,
            sourceValueName: "source",
            cancellationToken);
    }

    public static ConventionMemberMappingPlan Build(
        ITypeSymbol sourceType,
        ITypeSymbol? destination,
        MappingPairCapabilities capabilities,
        ConventionSourceMemberContext sourceContext,
        string sourceValueName,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType,
        CancellationToken cancellationToken)
    {
        return Build(
            sourceType,
            destination,
            compilation,
            mapperType,
            compilation.Assembly,
            capabilities.StructuredConstruction,
            capabilities.Members,
            sourceContext,
            sourceValueName,
            cancellationToken);
    }

    private static ConventionMemberMappingPlan Build(
        ITypeSymbol sourceType,
        ITypeSymbol? destination,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType,
        ISymbol destinationAccessWithin,
        bool includeInitOnlyProperties,
        bool hasMemberCapability,
        ConventionSourceMemberContext? sourceContext,
        string sourceValueName,
        CancellationToken cancellationToken)
    {
        if (destination is null)
        {
            return new ConventionMemberMappingPlan(
                ImmutableArray<TypeMapperMemberMappingModel>.Empty,
                ImmutableArray<TypeMapperMemberMappingModel>.Empty,
                ImmutableArray<TypeMapperMemberMappingModel>.Empty,
                ImmutableArray<TypeMapperMemberMappingModel>.Empty,
                ImmutableArray<TypeMapperMemberMappingModel>.Empty,
                new MemberPlanningObservation(
                    ImmutableArray<ISymbol>.Empty,
                    ImmutableArray<ISymbol>.Empty,
                    ImmutableArray<MemberRuleObservation>.Empty,
                    ImmutableArray<ISymbol>.Empty,
                    ImmutableArray<StructuredTerminalObservation>.Empty));
        }

        if (BclTupleShapePolicy.TryCreate(destination) is
                { } tupleDestination)
        {
            return BuildTuple(
                sourceType,
                tupleDestination,
                compilation,
                mapperType,
                hasMemberCapability,
                sourceContext,
                sourceValueName,
                cancellationToken);
        }

        var readableMembers = sourceContext?.DirectMembers ?? default;

        if (readableMembers.IsDefault)
        {
            readableMembers = BuildReadableMembers(
                sourceType,
                compilation,
                mapperType,
                cancellationToken);
        }
        var resolvedSourceContext = sourceContext ??
            new ConventionSourceMemberContext(
                sourceType,
                readableMembers,
                ImmutableArray<IncludedSourceScope>.Empty,
                FlatteningValue.None);

        var create =
            ImmutableArray.CreateBuilder<
                TypeMapperMemberMappingModel>();
        var update =
            ImmutableArray.CreateBuilder<
                TypeMapperMemberMappingModel>();
        var candidates =
            ImmutableArray.CreateBuilder<
                MemberTypeCompatibilityCandidate>();
        var candidateMembers =
            ImmutableArray.CreateBuilder<ConventionReadableMember>();
        var candidateGroups =
            ImmutableArray.CreateBuilder<MemberCandidateGroup>();
        var candidateValueExpressions =
            ImmutableArray.CreateBuilder<
                ConventionSourceValueExpressionModel?>();
        var supportedDestinationMembers =
            ImmutableArray.CreateBuilder<ISymbol>();
        var requiredObligations =
            ImmutableArray.CreateBuilder<ISymbol>();
        var rules =
            ImmutableArray.CreateBuilder<MemberRuleObservation>();
        var mismatches = ImmutableArray.CreateBuilder<ConventionMismatch>();
        var flatteningIssues =
            ImmutableArray.CreateBuilder<FlatteningIssueObservation>();

        foreach (var memberGroup in BuildEffectiveMemberGroups(
                     destination,
                     cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var isRequired = IsRequiredInstanceMember(
                memberGroup);
            var requiredMember = isRequired
                ? FindRequiredMember(memberGroup)
                : null;

            var writableMember = hasMemberCapability
                    ? TryBuildWritableMember(
                        memberGroup,
                        destination,
                        compilation,
                        destinationAccessWithin,
                        includeInitOnlyProperties)
                    : null;

            if (writableMember is { } supportedWritable)
            {
                supportedDestinationMembers.Add(
                    supportedWritable.Symbol);
            }

            if (writableMember is not { } selectedWritable)
            {
                if (requiredMember is not null)
                {
                    requiredObligations.Add(requiredMember);
                }

                continue;
            }

            var resolution = ConventionSourceMemberResolver.ResolveExact(
                resolvedSourceContext,
                selectedWritable.Name,
                compilation,
                mapperType,
                cancellationToken);

            if (resolution.Candidates.IsEmpty)
            {
                RecordCaseMismatch(mismatches, resolvedSourceContext.DirectMembers,
                    selectedWritable.Symbol, selectedWritable.Name, selectedWritable.Type,
                    selectedWritable.CanAssign);
                if (requiredMember is not null)
                {
                    requiredObligations.Add(requiredMember);
                }

                continue;
            }

            var firstCandidate = candidates.Count;

            foreach (var sourceMember in resolution.Candidates)
            {
                var candidateIndex = candidates.Count;
                candidates.Add(
                    new MemberTypeCompatibilityCandidate(
                        sourceMember.Name,
                        selectedWritable.Name,
                        sourceMember.Type,
                        selectedWritable.Type,
                        selectedWritable.CanAssign,
                        sourceMember.BuildConventionValueExpression(
                            "source!")));
                candidateMembers.Add(sourceMember);
                candidateValueExpressions.Add(
                    sourceMember.BuildConventionValueExpression(
                        sourceValueName));
            }

            var firstFallbackCandidate = candidates.Count;

            foreach (var sourceMember in resolution.FallbackCandidates)
            {
                var candidateIndex = candidates.Count;
                candidates.Add(
                    new MemberTypeCompatibilityCandidate(
                        sourceMember.Name,
                        selectedWritable.Name,
                        sourceMember.Type,
                        selectedWritable.Type,
                        selectedWritable.CanAssign,
                        sourceMember.BuildConventionValueExpression(
                            "source!")));
                candidateMembers.Add(sourceMember);
                candidateValueExpressions.Add(
                    sourceMember.BuildConventionValueExpression(
                        sourceValueName));
            }

            candidateGroups.Add(new MemberCandidateGroup(
                selectedWritable,
                isRequired,
                requiredMember,
                resolution.HasDirectClaim,
                firstCandidate,
                resolution.Candidates.Length,
                firstFallbackCandidate,
                resolution.FallbackCandidates.Length));
        }

        var compatibleCandidates =
            MemberTypeCompatibility.FindCompatibleCandidates(
                sourceType,
                destination,
                candidates.ToImmutable(),
                compilation,
                mapperType,
                cancellationToken);

        foreach (var group in candidateGroups)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var compatible = Enumerable.Range(
                    group.FirstCandidate,
                    group.CandidateCount)
                .Where(index => compatibleCandidates[index] == ConventionConversion.Compatible)
                .ToImmutableArray();

            if (!group.HasDirectClaim &&
                compatible.IsEmpty &&
                group.FallbackCandidateCount > 0)
            {
                compatible = Enumerable.Range(
                        group.FirstFallbackCandidate,
                        group.FallbackCandidateCount)
                    .Where(index => compatibleCandidates[index] == ConventionConversion.Compatible)
                    .ToImmutableArray();
            }

            if (compatible.Length == 0 ||
                group.HasDirectClaim && compatible.Length != 1)
            {
                if (compatible.IsEmpty)
                {
                    var first = group.FirstCandidate;
                    mismatches.Add(new ConventionMismatch(
                        group.Destination.Symbol, candidates[first].CanAssign, candidateMembers[first],
                        candidates[first].DestinationType, CaseMismatch: false,
                        NullableWarning: compatibleCandidates[first] == ConventionConversion.NullableWarning));
                }

                if (group.RequiredMember is { } requiredMember)
                {
                    requiredObligations.Add(requiredMember);
                }

                continue;
            }

            if (compatible.Length > 1)
            {
                var ambiguousMembers = compatible
                    .Select(index => candidateMembers[index])
                    .ToImmutableArray();
                flatteningIssues.Add(BuildFlatteningIssue(
                    group.Destination.Symbol,
                    group.Destination.Name,
                    ambiguousMembers));

                if (group.RequiredMember is { } requiredMember)
                {
                    requiredObligations.Add(requiredMember);
                }

                continue;
            }

            var selectedIndex = compatible[0];
            var candidate = candidates[selectedIndex];
            var sourceMember = candidateMembers[selectedIndex];

            var mapping = new TypeMapperMemberMappingModel(
                candidate.SourceMemberName,
                candidate.DestinationMemberName,
                group.IsRequired,
                SourceValueLocalName: null,
                ExplicitValueTypeName: TypeMapperMappingTypePolicy.GetGeneratedTypeName(group.Destination.Type),
                ConventionValueExpression:
                    candidateValueExpressions[selectedIndex]);

            create.Add(mapping);

            rules.Add(
                new MemberRuleObservation(
                    group.Destination.Symbol,
                    sourceMember.Symbol,
                    MemberRuleOrigin.Convention,
                    OriginNode: null,
                    group.IsRequired,
                    MemberLifecycleDependency.Creation |
                    (candidate.CanAssign
                        ? MemberLifecycleDependency.ExistingDestination
                        : MemberLifecycleDependency.InitOnly),
                    HiddenImportedSlot: null,
                    SourcePathMembers:
                        sourceMember.GetSourcePathMembers()));

            if (candidate.CanAssign)
            {
                update.Add(mapping);
            }
        }

        var immutableUpdate = update.ToImmutable();

        var immutableCreate = create.ToImmutable();

        return new ConventionMemberMappingPlan(
            immutableCreate,
            immutableUpdate,
            immutableCreate,
            immutableUpdate,
            immutableUpdate,
            new MemberPlanningObservation(
                readableMembers.Select(static member => member.Symbol)
                    .ToImmutableArray(),
                supportedDestinationMembers.ToImmutable(),
                rules.ToImmutable(),
                requiredObligations.ToImmutable(),
                Terminals: ImmutableArray<StructuredTerminalObservation>.Empty,
                FlatteningIssues: flatteningIssues.ToImmutable(),
                ConventionMismatches: mismatches.ToImmutable()));
    }

    private static void RecordCaseMismatch(
        ImmutableArray<ConventionMismatch>.Builder mismatches,
        ImmutableArray<ConventionReadableMember> members,
        ISymbol destination, string name, ITypeSymbol type, bool canAssign)
    {
        foreach (var member in members)
        {
            if (StringComparer.OrdinalIgnoreCase.Equals(member.Name, name))
            {
                mismatches.Add(new ConventionMismatch(destination, canAssign, member,
                    type, CaseMismatch: true, NullableWarning: false));
                return;
            }
        }
    }

    private static ConventionMemberMappingPlan BuildTuple(
        ITypeSymbol sourceType,
        BclTupleShape destination,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType,
        bool hasMemberCapability,
        ConventionSourceMemberContext? sourceContext,
        string sourceValueName,
        CancellationToken cancellationToken)
    {
        var readableMembers = sourceContext?.DirectMembers ?? default;

        if (readableMembers.IsDefault)
        {
            readableMembers = BuildReadableMembers(
                sourceType,
                compilation,
                mapperType,
                cancellationToken);
        }

        var resolvedSourceContext = sourceContext ??
            new ConventionSourceMemberContext(
                sourceType,
                readableMembers,
                ImmutableArray<IncludedSourceScope>.Empty,
                FlatteningValue.None);
        var create =
            ImmutableArray.CreateBuilder<TypeMapperMemberMappingModel>();
        var update =
            ImmutableArray.CreateBuilder<TypeMapperMemberMappingModel>();
        var candidates =
            ImmutableArray.CreateBuilder<MemberTypeCompatibilityCandidate>();
        var candidateMembers =
            ImmutableArray.CreateBuilder<ConventionReadableMember>();
        var candidateValueExpressions =
            ImmutableArray.CreateBuilder<
                ConventionSourceValueExpressionModel?>();
        var candidateGroups =
            ImmutableArray.CreateBuilder<TupleMemberCandidateGroup>();
        var rules = ImmutableArray.CreateBuilder<MemberRuleObservation>();
        var mismatches = ImmutableArray.CreateBuilder<ConventionMismatch>();
        var flatteningIssues =
            ImmutableArray.CreateBuilder<FlatteningIssueObservation>();

        if (hasMemberCapability)
        {
            foreach (var element in destination.Elements.Where(
                         static element => element.HasSemanticName))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var resolution = ConventionSourceMemberResolver.ResolveExact(
                    resolvedSourceContext,
                    element.Name,
                    compilation,
                    mapperType,
                    cancellationToken);

                if (resolution.Candidates.IsEmpty)
                {
                    RecordCaseMismatch(mismatches, resolvedSourceContext.DirectMembers,
                        element.Symbol, element.Name, element.Type, destination.IsValueTuple);
                    continue;
                }

                var firstCandidate = candidates.Count;

                foreach (var sourceMember in resolution.Candidates)
                {
                    candidates.Add(new MemberTypeCompatibilityCandidate(
                        sourceMember.Name,
                        element.Name,
                        sourceMember.Type,
                        element.Type,
                        destination.IsValueTuple,
                        sourceMember.BuildConventionValueExpression(
                            "source!"),
                        UseValueProbe: true));
                    candidateMembers.Add(sourceMember);
                    candidateValueExpressions.Add(
                        sourceMember.BuildConventionValueExpression(
                            sourceValueName));
                }

                var firstFallbackCandidate = candidates.Count;

                foreach (var sourceMember in resolution.FallbackCandidates)
                {
                    candidates.Add(new MemberTypeCompatibilityCandidate(
                        sourceMember.Name,
                        element.Name,
                        sourceMember.Type,
                        element.Type,
                        destination.IsValueTuple,
                        sourceMember.BuildConventionValueExpression(
                            "source!"),
                        UseValueProbe: true));
                    candidateMembers.Add(sourceMember);
                    candidateValueExpressions.Add(
                        sourceMember.BuildConventionValueExpression(
                            sourceValueName));
                }

                candidateGroups.Add(new TupleMemberCandidateGroup(
                    element,
                    resolution.HasDirectClaim,
                    firstCandidate,
                    resolution.Candidates.Length,
                    firstFallbackCandidate,
                    resolution.FallbackCandidates.Length));
            }
        }

        var compatibleCandidates =
            MemberTypeCompatibility.FindCompatibleCandidates(
                sourceType,
                destination.Type,
                candidates.ToImmutable(),
                compilation,
                mapperType,
                cancellationToken);

        foreach (var group in candidateGroups)
        {
            var compatible = Enumerable.Range(
                    group.FirstCandidate,
                    group.CandidateCount)
                .Where(index => compatibleCandidates[index] == ConventionConversion.Compatible)
                .ToImmutableArray();

            if (!group.HasDirectClaim &&
                compatible.IsEmpty &&
                group.FallbackCandidateCount > 0)
            {
                compatible = Enumerable.Range(
                        group.FirstFallbackCandidate,
                        group.FallbackCandidateCount)
                    .Where(index => compatibleCandidates[index] == ConventionConversion.Compatible)
                    .ToImmutableArray();
            }

            if (compatible.Length == 0 ||
                group.HasDirectClaim && compatible.Length != 1)
            {
                if (compatible.IsEmpty)
                {
                    var first = group.FirstCandidate;
                    mismatches.Add(new ConventionMismatch(
                        group.Destination.Symbol, candidates[first].CanAssign, candidateMembers[first],
                        candidates[first].DestinationType, CaseMismatch: false,
                        NullableWarning: compatibleCandidates[first] == ConventionConversion.NullableWarning));
                }

                continue;
            }

            if (compatible.Length > 1)
            {
                flatteningIssues.Add(BuildFlatteningIssue(
                    group.Destination.Symbol,
                    group.Destination.Name,
                    compatible.Select(index => candidateMembers[index])
                        .ToImmutableArray()));
                continue;
            }

            var selectedIndex = compatible[0];
            var candidate = candidates[selectedIndex];
            var sourceMember = candidateMembers[selectedIndex];
            var mapping = new TypeMapperMemberMappingModel(
                candidate.SourceMemberName,
                candidate.DestinationMemberName,
                IsRequired: false,
                SourceValueLocalName: null,
                ExplicitValueTypeName: TypeMapperMappingTypePolicy.GetGeneratedTypeName(group.Destination.Type),
                ConventionValueExpression:
                    candidateValueExpressions[selectedIndex],
                DestinationAccessPath: BuildTupleDestinationAccessPath(
                    destination,
                    group.Destination));

            create.Add(mapping);
            rules.Add(new MemberRuleObservation(
                group.Destination.Symbol,
                sourceMember.Symbol,
                MemberRuleOrigin.Convention,
                OriginNode: null,
                IsRequired: false,
                MemberLifecycleDependency.Creation |
                (destination.IsValueTuple
                    ? MemberLifecycleDependency.ExistingDestination
                    : MemberLifecycleDependency.InitOnly),
                HiddenImportedSlot: null,
                SourcePathMembers: sourceMember.GetSourcePathMembers()));

            if (destination.IsValueTuple)
            {
                update.Add(mapping);
            }
        }

        var immutableCreate = create.ToImmutable();
        var immutableUpdate = update.ToImmutable();

        return new ConventionMemberMappingPlan(
            immutableCreate,
            immutableUpdate,
            immutableCreate,
            immutableUpdate,
            immutableUpdate,
            new MemberPlanningObservation(
                readableMembers.Select(static member => member.Symbol)
                    .ToImmutableArray(),
                hasMemberCapability
                    ? destination.Elements.Select(static element =>
                            element.Symbol)
                        .ToImmutableArray()
                    : ImmutableArray<ISymbol>.Empty,
                rules.ToImmutable(),
                RequiredObligations: ImmutableArray<ISymbol>.Empty,
                Terminals: ImmutableArray<StructuredTerminalObservation>.Empty,
                FlatteningIssues: flatteningIssues.ToImmutable(),
                ConventionMismatches: mismatches.ToImmutable()));
    }

    internal static ImmutableArray<ConventionReadableMember>
        BuildReadableMembers(
            ITypeSymbol sourceType,
            CSharpCompilation compilation,
            INamedTypeSymbol mapperType,
            CancellationToken cancellationToken)
    {
        if (BclTupleShapePolicy.TryCreate(sourceType) is
                { } tupleSource)
        {
            return tupleSource.Elements
                .Where(static element => element.HasSemanticName)
                .Select(element => new ConventionReadableMember(
                    element.Name,
                    element.Type,
                    element.Symbol))
                .ToImmutableArray();
        }

        var result =
            ImmutableArray.CreateBuilder<
                ConventionReadableMember>();

        foreach (var memberGroup in BuildEffectiveMemberGroups(
                     sourceType,
                     cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (TryBuildReadableMember(
                    memberGroup,
                    sourceType,
                    compilation,
                    mapperType) is { } readableMember)
            {
                result.Add(readableMember);
            }
        }

        return result.ToImmutable();
    }

    internal static ImmutableArray<ConventionWritableMember>
        BuildWritableMembers(
            ITypeSymbol destination,
            MappingPairCapabilities capabilities,
            CSharpCompilation compilation,
            CancellationToken cancellationToken)
    {
        if (!capabilities.Members)
        {
            return ImmutableArray<ConventionWritableMember>.Empty;
        }

        if (BclTupleShapePolicy.TryCreate(destination) is
                { } tupleDestination)
        {
            return tupleDestination.Elements.Select(element =>
                    new ConventionWritableMember(
                        element.Name,
                        element.Type,
                        tupleDestination.IsValueTuple,
                        IsRequired: false,
                        element.Symbol,
                        BuildTupleDestinationAccessPath(
                            tupleDestination,
                            element),
                        CanReconstruct: !tupleDestination.IsValueTuple))
                .ToImmutableArray();
        }

        var result =
            ImmutableArray.CreateBuilder<ConventionWritableMember>();

        foreach (var memberGroup in BuildEffectiveMemberGroups(
                     destination,
                     cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (TryBuildWritableMember(
                    memberGroup,
                    destination,
                    compilation,
                    compilation.Assembly,
                    capabilities.StructuredConstruction) is not
                    { } writableMember)
            {
                continue;
            }

            result.Add(
                new ConventionWritableMember(
                    writableMember.Name,
                    writableMember.Type,
                    writableMember.CanAssign,
                    IsRequiredInstanceMember(memberGroup),
                    writableMember.Symbol,
                    AccessPath: null,
                    CanReconstruct: false));
        }

        return result.ToImmutable();
    }

    private static string? BuildTupleDestinationAccessPath(
        BclTupleShape tuple,
        BclTupleElement element)
    {
        return tuple.IsValueTuple &&
               tuple.Type.IsTupleType &&
               element.HasSemanticName
            ? null
            : element.AccessPath;
    }

    internal static ISymbol? FindEffectiveInstanceMember(
        ITypeSymbol type,
        string memberName,
        CancellationToken cancellationToken)
    {
        var group = BuildEffectiveMemberGroups(type, cancellationToken)
            .FirstOrDefault(candidate => StringComparer.Ordinal.Equals(
                candidate.Name,
                memberName));

        if (group.Members.IsDefaultOrEmpty)
        {
            return null;
        }

        return group.Members.FirstOrDefault(static member =>
            !member.IsStatic &&
            member is IPropertySymbol or IFieldSymbol) ??
               group.Members.FirstOrDefault(static member =>
                   !member.IsStatic);
    }

    internal static ImmutableArray<ISymbol> FindUnmappedRequiredMembers(
        ITypeSymbol destination,
        ImmutableArray<TypeMapperMemberMappingModel> mappings,
        CancellationToken cancellationToken)
    {
        var result = ImmutableArray.CreateBuilder<ISymbol>();
        var mappedNames = new HashSet<string>(
            mappings.Select(
                static mapping => mapping.DestinationMemberName),
            StringComparer.Ordinal);

        foreach (var memberGroup in BuildEffectiveMemberGroups(
                     destination,
                     cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (IsRequiredInstanceMember(memberGroup) &&
                !mappedNames.Contains(memberGroup.Name))
            {
                result.Add(FindRequiredMember(memberGroup)!);
            }
        }

        return result.ToImmutable();
    }

    private static ImmutableArray<EffectiveMemberGroup>
        BuildEffectiveMemberGroups(
            ITypeSymbol type,
            CancellationToken cancellationToken)
    {
        if (type is ITypeParameterSymbol typeParameter)
        {
            return BuildTypeParameterMemberGroups(
                typeParameter,
                cancellationToken);
        }

        if (type is not INamedTypeSymbol namedType)
        {
            return ImmutableArray<EffectiveMemberGroup>.Empty;
        }

        return namedType.TypeKind == TypeKind.Interface
            ? BuildInterfaceMemberGroups(
                namedType,
                cancellationToken)
            : BuildClassMemberGroups(
                namedType,
                cancellationToken);
    }

    private static ImmutableArray<EffectiveMemberGroup>
        BuildClassMemberGroups(
            INamedTypeSymbol type,
            CancellationToken cancellationToken)
    {
        var hiddenMemberNames =
            new HashSet<string>(StringComparer.Ordinal);
        var groupsByType =
            new List<ImmutableArray<EffectiveMemberGroup>>();

        for (var current = type;
             current is not null;
             current = current.BaseType)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var declaredMembers = current.GetMembers();
            var declaredNames =
                new HashSet<string>(StringComparer.Ordinal);
            var groups =
                ImmutableArray.CreateBuilder<
                    EffectiveMemberGroup>();

            foreach (var member in declaredMembers)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!declaredNames.Add(member.Name) ||
                    hiddenMemberNames.Contains(member.Name))
                {
                    continue;
                }

                groups.Add(
                    new EffectiveMemberGroup(
                        member.Name,
                        current.GetMembers(member.Name)));
            }

            foreach (var member in declaredMembers)
            {
                hiddenMemberNames.Add(member.Name);
            }

            groupsByType.Add(groups.ToImmutable());
        }

        var result =
            ImmutableArray.CreateBuilder<EffectiveMemberGroup>();

        for (var index = groupsByType.Count - 1;
             index >= 0;
             index--)
        {
            result.AddRange(groupsByType[index]);
        }

        return result.ToImmutable();
    }

    private static ImmutableArray<EffectiveMemberGroup>
        BuildInterfaceMemberGroups(
            INamedTypeSymbol type,
            CancellationToken cancellationToken)
    {
        var interfaces = BuildBaseFirstInterfaceOrder(
            type,
            cancellationToken);

        return BuildInterfaceMemberGroups(
            interfaces,
            cancellationToken);
    }

    private static ImmutableArray<EffectiveMemberGroup>
        BuildInterfaceMemberGroups(
            ImmutableArray<INamedTypeSymbol> interfaces,
            CancellationToken cancellationToken)
    {
        var winningDeclarations =
            BuildWinningInterfaceDeclarations(
                interfaces,
                cancellationToken);
        var emittedNames =
            new HashSet<string>(StringComparer.Ordinal);
        var result =
            ImmutableArray.CreateBuilder<EffectiveMemberGroup>();

        foreach (var currentInterface in interfaces)
        {
            foreach (var member in currentInterface.GetMembers())
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!winningDeclarations.TryGetValue(
                        member.Name,
                        out var winningInterface) ||
                    !SymbolEqualityComparer.Default.Equals(
                        currentInterface,
                        winningInterface) ||
                    !emittedNames.Add(member.Name))
                {
                    continue;
                }

                result.Add(
                    new EffectiveMemberGroup(
                        member.Name,
                        currentInterface.GetMembers(member.Name)));
            }
        }

        return result.ToImmutable();
    }

    private static ImmutableArray<EffectiveMemberGroup>
        BuildTypeParameterMemberGroups(
            ITypeParameterSymbol typeParameter,
            CancellationToken cancellationToken)
    {
        var result =
            ImmutableArray.CreateBuilder<EffectiveMemberGroup>();
        var emittedNames =
            new HashSet<string>(StringComparer.Ordinal);

        var constraintTypes = BuildConstraintTypes(
            typeParameter,
            cancellationToken);

        var classConstraint = constraintTypes
            .FirstOrDefault(
                static constraint =>
                    constraint.TypeKind == TypeKind.Class);

        if (classConstraint is not null)
        {
            foreach (var memberGroup in BuildClassMemberGroups(
                         classConstraint,
                         cancellationToken))
            {
                if (emittedNames.Add(memberGroup.Name))
                {
                    result.Add(memberGroup);
                }
            }
        }

        var interfaceRoots = constraintTypes
            .Where(
                static constraint =>
                    constraint.TypeKind ==
                    TypeKind.Interface)
            .ToImmutableArray();

        if (!interfaceRoots.IsEmpty)
        {
            var interfaces = BuildBaseFirstInterfaceOrder(
                interfaceRoots,
                cancellationToken);

            foreach (var memberGroup in BuildInterfaceMemberGroups(
                         interfaces,
                         cancellationToken))
            {
                if (emittedNames.Add(memberGroup.Name))
                {
                    result.Add(memberGroup);
                }
            }
        }

        return result.ToImmutable();
    }

    private static ImmutableArray<INamedTypeSymbol>
        BuildConstraintTypes(
            ITypeParameterSymbol typeParameter,
            CancellationToken cancellationToken)
    {
        var result =
            ImmutableArray.CreateBuilder<INamedTypeSymbol>();
        var visitedTypeParameters =
            new HashSet<ISymbol>(
                SymbolEqualityComparer.Default);
        var visitedTypes =
            new HashSet<ISymbol>(
                SymbolEqualityComparer.Default);

        AddConstraintTypes(
            typeParameter,
            visitedTypeParameters,
            visitedTypes,
            result,
            cancellationToken);

        return result.ToImmutable();
    }

    private static void AddConstraintTypes(
        ITypeParameterSymbol typeParameter,
        HashSet<ISymbol> visitedTypeParameters,
        HashSet<ISymbol> visitedTypes,
        ImmutableArray<INamedTypeSymbol>.Builder result,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!visitedTypeParameters.Add(typeParameter))
        {
            return;
        }

        foreach (var constraint in typeParameter.ConstraintTypes)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (constraint is ITypeParameterSymbol nestedTypeParameter)
            {
                AddConstraintTypes(
                    nestedTypeParameter,
                    visitedTypeParameters,
                    visitedTypes,
                    result,
                    cancellationToken);
            }
            else if (constraint is INamedTypeSymbol namedType &&
                     visitedTypes.Add(namedType))
            {
                result.Add(namedType);
            }
        }
    }

    private static ImmutableArray<INamedTypeSymbol>
        BuildBaseFirstInterfaceOrder(
            INamedTypeSymbol type,
            CancellationToken cancellationToken)
    {
        return BuildBaseFirstInterfaceOrder(
            ImmutableArray.Create(type),
            cancellationToken);
    }

    private static ImmutableArray<INamedTypeSymbol>
        BuildBaseFirstInterfaceOrder(
            ImmutableArray<INamedTypeSymbol> types,
            CancellationToken cancellationToken)
    {
        var result =
            ImmutableArray.CreateBuilder<INamedTypeSymbol>();
        var visited =
            new HashSet<ISymbol>(
                SymbolEqualityComparer.Default);

        foreach (var type in types)
        {
            AddInterfaceBaseFirst(
                type,
                visited,
                result,
                cancellationToken);
        }

        return result.ToImmutable();
    }

    private static void AddInterfaceBaseFirst(
        INamedTypeSymbol type,
        HashSet<ISymbol> visited,
        ImmutableArray<INamedTypeSymbol>.Builder result,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!visited.Add(type))
        {
            return;
        }

        foreach (var baseInterface in type.Interfaces)
        {
            AddInterfaceBaseFirst(
                baseInterface,
                visited,
                result,
                cancellationToken);
        }

        result.Add(type);
    }

    private static Dictionary<string, INamedTypeSymbol>
        BuildWinningInterfaceDeclarations(
            ImmutableArray<INamedTypeSymbol> interfaces,
            CancellationToken cancellationToken)
    {
        var declarations =
            new Dictionary<string, List<INamedTypeSymbol>>(
                StringComparer.Ordinal);

        foreach (var currentInterface in interfaces)
        {
            foreach (var member in currentInterface.GetMembers())
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!declarations.TryGetValue(
                        member.Name,
                        out var declaringInterfaces))
                {
                    declaringInterfaces =
                        new List<INamedTypeSymbol>();
                    declarations.Add(
                        member.Name,
                        declaringInterfaces);
                }

                if (!declaringInterfaces.Any(
                        candidate =>
                            SymbolEqualityComparer.Default.Equals(
                                candidate,
                                currentInterface)))
                {
                    declaringInterfaces.Add(currentInterface);
                }
            }
        }

        var result =
            new Dictionary<string, INamedTypeSymbol>(
                StringComparer.Ordinal);

        foreach (var declaration in declarations)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (FindUniqueMostDerivedInterface(
                    declaration.Value,
                    cancellationToken) is { } winningInterface)
            {
                result.Add(
                    declaration.Key,
                    winningInterface);
            }
        }

        return result;
    }

    private static INamedTypeSymbol?
        FindUniqueMostDerivedInterface(
            List<INamedTypeSymbol> declaringInterfaces,
            CancellationToken cancellationToken)
    {
        INamedTypeSymbol? result = null;

        foreach (var candidate in declaringInterfaces)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (declaringInterfaces.Any(
                    other =>
                        !SymbolEqualityComparer.Default.Equals(
                            candidate,
                            other) &&
                        InheritsFromInterface(
                            other,
                            candidate)))
            {
                continue;
            }

            if (result is not null)
            {
                return null;
            }

            result = candidate;
        }

        return result;
    }

    private static bool InheritsFromInterface(
        INamedTypeSymbol derived,
        INamedTypeSymbol baseInterface)
    {
        return derived.AllInterfaces.Any(
            candidate =>
                SymbolEqualityComparer.Default.Equals(
                    candidate,
                    baseInterface));
    }

    private static ConventionReadableMember?
        TryBuildReadableMember(
        EffectiveMemberGroup memberGroup,
        ITypeSymbol source,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType)
    {
        foreach (var member in memberGroup.Members)
        {
            if (member is IPropertySymbol property)
            {
                if (property.IsStatic ||
                    property.IsIndexer ||
                    property.ReturnsByRef ||
                    property.ReturnsByRefReadonly ||
                    !property.ExplicitInterfaceImplementations.IsEmpty ||
                    property.GetMethod is not { } getter ||
                    !IsAccessible(
                        property,
                        source,
                        compilation,
                        mapperType) ||
                    !IsAccessible(
                        getter,
                        source,
                        compilation,
                        mapperType))
                {
                    continue;
                }

                return new ConventionReadableMember(
                    property.Name,
                    property.Type,
                    property,
                    ReadNullability: GetReadNullability(property));
            }

            if (member is IFieldSymbol field &&
                !field.IsStatic &&
                !field.IsConst &&
                !field.IsImplicitlyDeclared &&
                !field.IsFixedSizeBuffer &&
                IsAccessible(
                    field,
                    source,
                    compilation,
                    mapperType))
            {
                return new ConventionReadableMember(
                    field.Name,
                    field.Type,
                    field,
                    ReadNullability: GetReadNullability(field));
            }
        }

        return null;
    }

    private static WritableMember? TryBuildWritableMember(
        EffectiveMemberGroup memberGroup,
        ITypeSymbol destination,
        CSharpCompilation compilation,
        ISymbol destinationAccessWithin,
        bool includeInitOnlyProperties)
    {
        foreach (var member in memberGroup.Members)
        {
            if (member is IPropertySymbol property)
            {
                if (property.IsStatic ||
                    property.IsIndexer ||
                    property.ReturnsByRef ||
                    property.ReturnsByRefReadonly ||
                    !property.ExplicitInterfaceImplementations.IsEmpty ||
                    property.SetMethod is not { } setter ||
                    !includeInitOnlyProperties && setter.IsInitOnly ||
                    !IsAccessible(
                        property,
                        destination,
                        compilation,
                        destinationAccessWithin) ||
                    !IsAccessible(
                        setter,
                        destination,
                        compilation,
                        destinationAccessWithin))
                {
                    continue;
                }

                return new WritableMember(
                    property.Name,
                    GetInputType(
                        property.Type,
                        setter.Parameters[setter.Parameters.Length - 1]
                            .NullableAnnotation,
                        property,
                        setter.Parameters[setter.Parameters.Length - 1]),
                    CanAssign: !setter.IsInitOnly,
                    property);
            }

            if (member is IFieldSymbol field &&
                !field.IsStatic &&
                !field.IsConst &&
                !field.IsReadOnly &&
                !field.IsImplicitlyDeclared &&
                !field.IsFixedSizeBuffer &&
                IsAccessible(
                    field,
                    destination,
                    compilation,
                    destinationAccessWithin))
            {
                return new WritableMember(
                    field.Name,
                    GetInputType(
                        field.Type,
                        field.NullableAnnotation,
                        field,
                        inputSymbol: null),
                    CanAssign: true,
                    field);
            }
        }

        return null;
    }

    private static ITypeSymbol GetInputType(
        ITypeSymbol type,
        NullableAnnotation nullableAnnotation,
        ISymbol member,
        ISymbol? inputSymbol)
    {
        if (type.IsReferenceType ||
            type.TypeKind == TypeKind.TypeParameter)
        {
            if (HasAttribute(
                    member,
                    DisallowNullAttributeMetadataName) ||
                HasAttribute(
                    inputSymbol,
                    DisallowNullAttributeMetadataName))
            {
                nullableAnnotation = NullableAnnotation.NotAnnotated;
            }
            else if (HasAttribute(
                         member,
                         AllowNullAttributeMetadataName) ||
                     HasAttribute(
                         inputSymbol,
                         AllowNullAttributeMetadataName))
            {
                nullableAnnotation = NullableAnnotation.Annotated;
            }
        }

        return type.WithNullableAnnotation(nullableAnnotation);
    }

    private static bool HasAttribute(
        ISymbol? symbol,
        string metadataName)
    {
        return symbol is not null &&
               HasAttribute(symbol.GetAttributes(), metadataName);
    }

    private static bool HasAttribute(
        ImmutableArray<AttributeData> attributes,
        string metadataName) =>
        attributes.Any(attribute =>
            attribute.AttributeClass is { } attributeType &&
            StringComparer.Ordinal.Equals(
                SymbolNameHelper.GetFullMetadataName(attributeType),
                metadataName));

    internal static ConventionReadNullability GetReadNullability(
        IPropertySymbol property)
    {
        var returnAttributes = property.GetMethod is { } getter
            ? getter.GetReturnTypeAttributes()
            : ImmutableArray<AttributeData>.Empty;

        return GetReadNullability(
            property.GetAttributes(),
            returnAttributes);
    }

    internal static ConventionReadNullability GetReadNullability(
        IFieldSymbol field) =>
        GetReadNullability(
            field.GetAttributes(),
            ImmutableArray<AttributeData>.Empty);

    private static ConventionReadNullability GetReadNullability(
        ImmutableArray<AttributeData> memberAttributes,
        ImmutableArray<AttributeData> returnAttributes)
    {
        if (HasAttribute(memberAttributes, NotNullAttributeMetadataName) ||
            HasAttribute(returnAttributes, NotNullAttributeMetadataName))
        {
            return ConventionReadNullability.NotNull;
        }

        return HasAttribute(memberAttributes, MaybeNullAttributeMetadataName) ||
               HasAttribute(returnAttributes, MaybeNullAttributeMetadataName)
            ? ConventionReadNullability.MaybeNull
            : ConventionReadNullability.Declared;
    }

    private static bool IsAccessible(
        ISymbol symbol,
        ITypeSymbol throughType,
        CSharpCompilation compilation,
        ISymbol within)
    {
        return compilation.IsSymbolAccessibleWithin(
            symbol,
            within,
            throughType);
    }

    private static ISymbol? FindRequiredMember(
        EffectiveMemberGroup memberGroup)
    {
        return memberGroup.Members.FirstOrDefault(
            static member =>
                !member.IsStatic &&
                member is IPropertySymbol
                {
                    IsRequired: true
                } or IFieldSymbol
                {
                    IsRequired: true
                });
    }

    private static bool IsRequiredInstanceMember(
        EffectiveMemberGroup memberGroup)
    {
        return FindRequiredMember(memberGroup) is not null;
    }

    internal static FlatteningIssueObservation BuildFlatteningIssue(
        ISymbol targetSymbol,
        string targetName,
        ImmutableArray<ConventionReadableMember> candidates,
        SyntaxNode? originNode = null)
    {
        var locations = candidates
            .SelectMany(static candidate =>
                candidate.GetSourcePathMembers())
            .SelectMany(static member => member.Locations)
            .Where(static location => location.IsInSource)
            .GroupBy(static location =>
                (location.SourceTree?.FilePath ?? string.Empty) + "|" +
                location.SourceSpan.Start + "|" +
                location.SourceSpan.Length,
                StringComparer.Ordinal)
            .Select(static group => group.First())
            .ToImmutableArray();
        var candidateMembers = candidates
            .SelectMany(static candidate =>
                candidate.GetSourcePathMembers())
            .Distinct(SymbolEqualityComparer.Default)
            .ToImmutableArray();

        return new FlatteningIssueObservation(
            targetName,
            targetSymbol,
            originNode,
            candidates.Select(static candidate =>
                    candidate.GetPathDisplay())
                .OrderBy(static path => path, StringComparer.Ordinal)
                .ToImmutableArray(),
            candidateMembers,
            locations);
    }

    private readonly record struct EffectiveMemberGroup(
        string Name,
        ImmutableArray<ISymbol> Members);

    private readonly record struct WritableMember(
        string Name,
        ITypeSymbol Type,
        bool CanAssign,
        ISymbol Symbol);

    private readonly record struct MemberCandidateGroup(
        WritableMember Destination,
        bool IsRequired,
        ISymbol? RequiredMember,
        bool HasDirectClaim,
        int FirstCandidate,
        int CandidateCount,
        int FirstFallbackCandidate,
        int FallbackCandidateCount);

    private readonly record struct TupleMemberCandidateGroup(
        BclTupleElement Destination,
        bool HasDirectClaim,
        int FirstCandidate,
        int CandidateCount,
        int FirstFallbackCandidate,
        int FallbackCandidateCount);
}

internal readonly record struct ConventionMemberMappingPlan(
    ImmutableArray<TypeMapperMemberMappingModel> Create,
    ImmutableArray<TypeMapperMemberMappingModel> CreatePost,
    ImmutableArray<TypeMapperMemberMappingModel> MapReplacement,
    ImmutableArray<TypeMapperMemberMappingModel> MapReplacementPost,
    ImmutableArray<TypeMapperMemberMappingModel> Update,
    MemberPlanningObservation Observation,
    ImmutableArray<string> ConfiguredMemberNames = default,
    MappingFailureObservation? Failure = null)
{
    public ConstructorInitializationMappingPlan BuildConstructorInitializationPlan(
        bool replacement)
    {
        var initializerMappings = replacement
            ? MapReplacement
            : Create;
        var postMappings = (replacement
                ? MapReplacementPost
                : CreatePost)
            .Where(static mapping => mapping.IsResultDependent)
            .ToImmutableArray();

        return new ConstructorInitializationMappingPlan(
            initializerMappings,
            postMappings,
            Observation.RequiredObligations,
            Observation.Rules.Where(static rule =>
                    rule.InvalidReason == MemberRuleInvalidReason.None &&
                    rule.Lifecycle.HasFlag(
                        MemberLifecycleDependency.Creation) &&
                    rule.Lifecycle.HasFlag(
                        MemberLifecycleDependency.Result) &&
                    !rule.Lifecycle.HasFlag(
                        MemberLifecycleDependency.ExistingDestination))
                .ToImmutableArray(),
            Observation,
            replacement ? MapReplacementPost : CreatePost);
    }
}

internal readonly record struct ConstructorInitializationMappingPlan(
    ImmutableArray<TypeMapperMemberMappingModel> InitializerMappings,
    ImmutableArray<TypeMapperMemberMappingModel> PostMappings,
    ImmutableArray<ISymbol> RequiredObligations,
    ImmutableArray<MemberRuleObservation>
        ResultDependentCreationOnlyRules,
    MemberPlanningObservation Observation,
    ImmutableArray<TypeMapperMemberMappingModel> PreparedMappings = default)
{
    public TypeMapperMemberMappingModel Prepare(TypeMapperMemberMappingModel member)
    {
        if (!PreparedMappings.IsDefaultOrEmpty)
        {
            foreach (var prepared in PreparedMappings)
            {
                if (prepared.UsesPreparedDestination &&
                    StringComparer.Ordinal.Equals(prepared.DestinationMemberName, member.DestinationMemberName))
                    return prepared;
            }
        }
        return member;
    }

    public ConventionConstructorMappingPlan Prepare(ConventionConstructorMappingPlan plan)
    {
        var rules = Observation.Rules;
        int Order(TypeMapperMemberMappingModel member) => rules.TakeWhile(rule =>
            !StringComparer.Ordinal.Equals(rule.DestinationMember.Name, member.DestinationMemberName)).Count();
        bool RequiresInitializer(TypeMapperMemberMappingModel member) => member.IsRequired ||
            rules.Any(rule => rule.DestinationMember.Name == member.DestinationMemberName &&
                !rule.Lifecycle.HasFlag(MemberLifecycleDependency.ExistingDestination));
        var lastInitializer = plan.CreateMemberMappings.Where(RequiresInitializer)
            .Select(Order).DefaultIfEmpty(-1).Max();
        var firstPrepared = int.MaxValue;
        foreach (var member in plan.CreateMemberMappings)
        {
            if (Order(member) > lastInitializer && member.SourceValueLocalName is null &&
                Prepare(member).UsesPreparedDestination)
                firstPrepared = Math.Min(firstPrepared, Order(member));
        }
        var initializers = ImmutableArray.CreateBuilder<TypeMapperMemberMappingModel>();
        var post = plan.CreatePostMemberMappings.ToBuilder();
        foreach (var member in plan.CreateMemberMappings)
        {
            if (Order(member) >= firstPrepared)
                post.Add(Prepare(member));
            else
                initializers.Add(member);
        }
        return plan with
        {
            CreateMemberMappings = initializers.ToImmutable(),
            CreatePostMemberMappings = post.OrderBy(Order).ToImmutableArray()
        };
    }

    public bool HasResultDependency(IMethodSymbol constructor) =>
        !ResultDependentCreationOnlyRules.IsEmpty;

    internal static IParameterSymbol? FindCorrespondingParameter(
        MemberRuleObservation rule,
        MemberPlanningObservation observation,
        IMethodSymbol? constructor)
    {
        // Tuple composition has a separate materialization/reconstruction
        // contract; these constraints apply to ordinary destination objects.
        if (constructor is null ||
            BclTupleShapePolicy.TryCreate(rule.DestinationMember.ContainingType) is not null)
            return null;
        foreach (var parameter in constructor.Parameters)
        {
            var exact = observation.Rules.FirstOrDefault(candidate =>
                StringComparer.Ordinal.Equals(candidate.DestinationMember.Name, parameter.Name));
            if (exact is not null)
            {
                if (SymbolEqualityComparer.Default.Equals(exact.DestinationMember, rule.DestinationMember))
                    return parameter;
                continue;
            }
            var matches = observation.Rules.Where(candidate =>
                StringComparer.OrdinalIgnoreCase.Equals(candidate.DestinationMember.Name, parameter.Name))
                .Select(candidate => candidate.DestinationMember)
                .Distinct(SymbolEqualityComparer.Default).ToArray();
            if (matches.Length == 1 && SymbolEqualityComparer.Default.Equals(matches[0], rule.DestinationMember))
                return parameter;
        }
        return null;
    }
}

internal readonly record struct ConventionReadableMember(
    string Name,
    ITypeSymbol Type,
    ISymbol Symbol,
    ConventionSourceAccessModel? SourceAccess = null,
    string? PathDisplay = null,
    string? PathIdentity = null,
    ImmutableArray<ISymbol> SourcePathMembers = default,
    ConventionReadNullability ReadNullability =
        ConventionReadNullability.Declared)
{
    public ConventionSourceValueExpressionModel?
        BuildConventionValueExpression(string sourceName) =>
        SourceAccess?.BuildValueExpression(
            sourceName,
            Symbol,
            Type);

    public ImmutableArray<ISymbol> GetSourcePathMembers() =>
        SourcePathMembers.IsDefaultOrEmpty
            ? ImmutableArray.Create(Symbol)
            : SourcePathMembers;

    public string GetPathDisplay() => PathDisplay ?? Name;
}

internal enum ConventionReadNullability
{
    Declared,
    MaybeNull,
    NotNull
}

internal readonly record struct ConventionWritableMember(
    string Name,
    ITypeSymbol Type,
    bool CanAssign,
    bool IsRequired,
    ISymbol Symbol,
    string? AccessPath,
    bool CanReconstruct);
