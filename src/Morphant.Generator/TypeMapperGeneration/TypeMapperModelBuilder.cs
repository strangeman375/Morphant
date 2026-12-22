using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Morphant.Generator.MappingPair;
using Morphant.Generator.MapperDeclaration;
using Morphant.Generator.PairConfiguration;
using Morphant.Generator.Settings;

namespace Morphant.Generator.TypeMapperGeneration;

internal static class TypeMapperModelBuilder
{
    private const string InvalidBaseConfigurationMessage =
        "A base mapper configuration is invalid.";

    private const string UnsupportedMapperBuilderFlowMessage =
        "Morphant cannot analyze this Configure method.";

    private const string UnsupportedMappingBuilderFlowMessage =
        "Morphant cannot analyze this mapping configuration.";

    private const string ConventionConstructionUnavailableMessage =
        "Morphant cannot select a constructor for this destination.";

    private const string MissingConstructionPolicyMessage =
        "No destination construction is configured.";

    private const string InvalidConstructorSelectionMessage =
        "ConstructorSelection has an invalid value.";

    private const string DirectConstructorSelectionConflictMessage =
        "ConstructorSelection does not apply to this destination type.";

    private const string InvalidMemberSelectionMessage =
        "MemberSelection has an invalid value.";

    private const string InvalidFlatteningMessage =
        "Flattening has an invalid value.";

    public static TypeMapperGenerationInput? TryBuild(
        (
            MapperContractAnalysis Analysis,
            MappingSettings AssemblySettings
        ) source,
        CancellationToken cancellationToken,
        bool fileScopedNamespace)
    {
        var (analysis, assemblySettings) = source;
        var configuration = analysis.Configuration;
        var configureSyntax = configuration.MappingPairs.ConfigureSyntax;
        var mapperDeclaration =
            configuration.Declaration.AttributedDeclaration;
        var mapperType = configuration.Declaration.MapperType;
        var compilation = configuration.Declaration.Compilation;

        if (!configuration.Declaration.CanGenerateExecutableArtifact ||
            !IsSupportedAccessibility(mapperType.DeclaredAccessibility))
        {
            return null;
        }

        var localNames = new TransferredLocalNames(mapperType, cancellationToken);
        var mappings = BuildMappings(
            analysis,
            assemblySettings,
            compilation,
            mapperType,
            localNames,
            cancellationToken);

        if (mappings.Models.IsDefaultOrEmpty)
        {
            return null;
        }

        var mapperNamespace =
            mapperType.ContainingNamespace.IsGlobalNamespace
                ? string.Empty
                : mapperType.ContainingNamespace.ToDisplayString();
        var model = new TypeMapperModel(
            mapperNamespace,
            BuildContainingTypes(mapperDeclaration),
            GetAccessibility(mapperType.DeclaredAccessibility),
            mapperDeclaration.Identifier.Text,
            BuildTypeParameterList(mapperDeclaration.TypeParameterList),
            mappings.Models,
            configureSyntax.DescendantNodes()
                .OfType<QueryExpressionSyntax>()
                .Any())
        {
            FileScopedNamespace = fileScopedNamespace,
            ObsoleteWarnings = ObsoleteTypeWarnings.CollectDeclarations(
                mappings.Models.SelectMany(mapping => new[]
                {
                    mapping.AnalysisContext.SourceType, mapping.AnalysisContext.DestinationType
                }).Prepend(mapperType).ToArray())
        };
        model = GeneratedCodeReadabilityLowerer.Lower(model);
        var probe = new TypeMapperProbe(
            model,
            compilation,
            configureSyntax.SyntaxTree.Options as CSharpParseOptions,
            cancellationToken);
        probe = SupportingLocalLowerer.Lower(probe, cancellationToken);
        probe = SharedConstructionLowerer.Lower(probe, cancellationToken);
        var validation = TypeMapperTransferValidator.Validate(
            probe,
            mappings.Policies,
            cancellationToken);
        model = validation.Model;
        var callbackDiagnostics = CallbackDiagnosticAnalyzer.Build(
            analysis,
            model,
            validation.Failures,
            cancellationToken);
        var includeMembersDiagnostics =
            IncludeMembersDiagnosticAnalyzer.Build(
                model,
                cancellationToken);
        var flatteningDiagnostics = FlatteningDiagnosticAnalyzer.Build(
            model,
            cancellationToken);
        var constructionDiagnostics = ConstructionDiagnosticAnalyzer.Build(
            analysis,
            model,
            callbackDiagnostics,
            cancellationToken);
        var memberDiagnostics = MemberDiagnosticAnalyzer.Build(
            analysis,
            model,
            callbackDiagnostics,
            cancellationToken);
        var nestedMappingDiagnostics = NestedMappingDiagnosticAnalyzer.Build(
            model,
            cancellationToken);
        var mappingCompletenessDiagnostics =
            MappingCompletenessDiagnosticAnalyzer.Build(
                model,
                cancellationToken);
        return new TypeMapperGenerationInput(
            GeneratedSourceHintName.Create(
                "TypeMapper",
                HintNameHelper.ToHintNamePart(mapperType.Name),
                GeneratedEntityIdentity.ForTypeDefinition(mapperType, compilation)),
            TypeMapperEmitter.Emit(model, FinalizeSource).ToString(),
            NestedMappingContracts.Build(model, configuration, cancellationToken),
            callbackDiagnostics,
            constructionDiagnostics,
            memberDiagnostics,
            nestedMappingDiagnostics,
            mappingCompletenessDiagnostics,
            includeMembersDiagnostics,
            flatteningDiagnostics);

        string FinalizeSource(string generatedSource)
        {
            var syntax = GeneratedMapperSyntax.Parse(generatedSource, compilation,
                configureSyntax.SyntaxTree.Options as CSharpParseOptions, cancellationToken);
            syntax = PrivateHelperParameters.RemoveUnused(syntax);
            syntax = localNames.Restore(syntax);
            syntax = TransferredProjectionNames.Restore(syntax);
            syntax = ExtensionInvocationSimplifier.Simplify(syntax);
            return ConditionEvaluation.RestoreDiscards(syntax).ToString();
        }
    }

    private static TypeMapperMappingsBuildResult BuildMappings(
        MapperContractAnalysis analysis,
        MappingSettings assemblySettings,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType,
        TransferredLocalNames localNames,
        CancellationToken cancellationToken)
    {
        var configuration = analysis.Configuration;
        var usedGeneratedMethodNames = BuildUsedGeneratedMethodNames(
            mapperType);
        var mappings = ImmutableArray.CreateBuilder<OrderedMapping>(
            configuration.Pairs.Length +
            configuration.MappingPairs.UnsupportedPairs.Length);
        var configuredPairKeys = new HashSet<MappingIdentityKey>();

        foreach (var pairConfiguration in configuration.Pairs)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (analysis.Excludes(pairConfiguration.Pair.Identity))
            {
                continue;
            }

            configuredPairKeys.Add(MappingIdentityKey.Create(
                pairConfiguration.Pair));

            var friend = pairConfiguration.Pair.FriendAssembly;
            if (friend is not null || analysis.HasConflictingSurface(pairConfiguration.Pair.SourceType, pairConfiguration.Pair.DestinationType))
            {
                var pair = pairConfiguration.Pair;
                mappings.Add(new OrderedMapping(pair.Registration.Syntax.SpanStart,
                    BuildFailedMapping(pair.Registration, pair.Identity, compilation, mapperType,
                        MappingFailureReason.UnsupportedMappingContract,
                        friend is null
                            ? "The mapping configuration conflicts with another registration."
                            : $"Assembly '{friend}' already exposes configuration methods for this mapping.",
                        MappingObservationOriginKind.Registration), TransferredCodePolicy.Empty));
                continue;
            }

            if (TryGetConfigurationFlowFailure(
                    configuration,
                    pairConfiguration.Pair.Identity,
                    out var flowFailure))
            {
                mappings.Add(new OrderedMapping(
                    pairConfiguration.Pair.Registration.Syntax.SpanStart,
                    BuildFailedMapping(
                        pairConfiguration.Pair.Registration,
                        pairConfiguration.Pair.Identity,
                        compilation,
                        mapperType,
                        flowFailure.Reason,
                        flowFailure.Message,
                        flowFailure.OriginKind),
                    TransferredCodePolicy.Empty));
                continue;
            }

            var effectiveSettings = EffectiveMappingSettings.Resolve(
                assemblySettings,
                new[]
                {
                    ToMappingSettings(pairConfiguration.Settings)
                }.Concat(
                    pairConfiguration.Composition.IncludedBaseSettings
                        .Select(ToMappingSettings)),
                new[]
                {
                    ToMappingSettings(configuration.RootSettings)
                }.Concat(
                    configuration.BaseRootSettings
                        .Select(ToMappingSettings)));
            var mapping = BuildMapping(
                pairConfiguration,
                effectiveSettings,
                compilation,
                mapperType,
                usedGeneratedMethodNames,
                localNames,
                cancellationToken);

            mapping = NestedMappingRecoveryPlanner.Apply(
                mapping,
                mapperType);

            mapping = MappingCompletenessObservationBuilder.Attach(
                mapping,
                pairConfiguration,
                effectiveSettings,
                compilation,
                mapperType,
                cancellationToken);

            var tryCreatePolymorphicMethodName =
                RequiresCreatePolymorphicMethod(
                    mapping,
                    effectiveSettings)
                    ? AllocateName(
                        "__TryCreatePolymorphic",
                        usedGeneratedMethodNames)
                    : null;
            var tryUpdatePolymorphicMethodName =
                RequiresUpdatePolymorphicMethod(
                    mapping,
                    effectiveSettings)
                    ? AllocateName(
                        "__TryUpdatePolymorphic",
                        usedGeneratedMethodNames)
                    : null;
            var createMethodName = RequiresCreateMethod(
                    mapping,
                    effectiveSettings)
                ? AllocateName("__Create", usedGeneratedMethodNames)
                : null;
            var updateMethodName = RequiresUpdateMethod(
                    mapping,
                    effectiveSettings)
                ? AllocateName("__Update", usedGeneratedMethodNames)
                : null;
            var createImplUsesOperation =
                createMethodName is not null &&
                CreatePathNeedsOperationParameter(mapping);

            var transferPolicy =
                TransferredCodePolicy.Build(pairConfiguration);

            mappings.Add(new OrderedMapping(
                pairConfiguration.Pair.Registration.Syntax.SpanStart,
                mapping with
                {
                    EffectiveSettings = effectiveSettings,
                    TryCreatePolymorphicMethodName =
                        tryCreatePolymorphicMethodName,
                    TryUpdatePolymorphicMethodName =
                        tryUpdatePolymorphicMethodName,
                    CreateImplMethodName = createMethodName,
                    UpdateImplMethodName = updateMethodName,
                    CreateImplUsesOperation = createImplUsesOperation,
                    RequiresUnsafeContext =
                        transferPolicy.RequiresUnsafeContext
                },
                transferPolicy));
        }

        foreach (var pair in configuration.MappingPairs.Pairs)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (configuredPairKeys.Contains(
                    MappingIdentityKey.Create(pair)) ||
                analysis.Excludes(pair.Identity) ||
                !TryGetConfigurationFlowFailure(
                    configuration,
                    pair.Identity,
                    out var flowFailure))
            {
                continue;
            }

            mappings.Add(new OrderedMapping(
                pair.Registration.Syntax.SpanStart,
                BuildFailedMapping(
                    pair.Registration,
                    pair.Identity,
                    compilation,
                    mapperType,
                    flowFailure.Reason,
                    flowFailure.Message,
                    flowFailure.OriginKind),
                TransferredCodePolicy.Empty));
        }

        foreach (var unsupportedPair in
                 configuration.MappingPairs.UnsupportedPairs)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (analysis.Excludes(unsupportedPair.Identity))
            {
                continue;
            }

            mappings.Add(new OrderedMapping(
                unsupportedPair.Registration.Syntax.SpanStart,
                BuildUnsupportedMapping(
                    unsupportedPair,
                    compilation,
                    mapperType),
                TransferredCodePolicy.Empty));
        }

        var orderedMappings = mappings
            .OrderBy(static mapping => mapping.Position)
            .ToImmutableArray();

        return new TypeMapperMappingsBuildResult(
            orderedMappings
                .Select(static mapping => mapping.Mapping)
                .ToImmutableArray(),
            orderedMappings
                .Select(static mapping => mapping.Policy)
                .ToImmutableArray());
    }

    private static TypeMapperMappingModel BuildUnsupportedMapping(
        UnsupportedMappingPairModel pair,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType)
    {
        return BuildFailedMapping(
            pair.Registration,
            pair.Identity,
            compilation,
            mapperType,
            MappingFailureReason.UnsupportedMappingContract,
            BuildUnsupportedMappingReason(pair),
            MappingObservationOriginKind.Registration);
    }

    private static TypeMapperMappingModel BuildFailedMapping(
        MappingPairRegistrationModel registration,
        MappingPairIdentity identity,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType,
        MappingFailureReason failureReason,
        string failureMessage,
        MappingObservationOriginKind originKind)
    {
        var declarativeSourceType =
            MappingTypeNormalization.NormalizeDeclarativeSource(
                registration.SourceType,
                compilation);
        var previousDestinationType =
            MappingTypeNormalization.NormalizePreviousDestination(
                registration.DestinationType,
                compilation);
        var nonNullSourceName = BuildNonNullSourceName(
            registration.SourceType,
            mapperType);
        var usedLocalNames =
            UserResultMappingPlanner.BuildUsedLocalNames(mapperType);
        usedLocalNames.Add(nonNullSourceName);

        return new TypeMapperMappingModel(
            SourceTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedTypeName(
                    MappingTypeNormalization.WithoutOuterAnnotation(registration.SourceType)),
            SourceRuntimeTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedRuntimeTypeName(
                    registration.SourceType),
            SourceMatchTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedRuntimeTypeName(
                    GetRuntimeMatchType(registration.SourceType)),
            MaybeNullSourceTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedMaybeNullTypeName(
                    registration.SourceType),
            NonNullSourceTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedTypeName(
                    declarativeSourceType),
            NonNullSourceName: nonNullSourceName,
            DestinationTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedTypeName(
                    MappingTypeNormalization.WithoutOuterAnnotation(registration.DestinationType)),
            DestinationRuntimeTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedRuntimeTypeName(
                    registration.DestinationType),
            MaybeNullDestinationTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedMaybeNullTypeName(
                    registration.DestinationType),
            NonNullDestinationTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedTypeName(
                    previousDestinationType),
            ResultLocalName: AllocateName("result", usedLocalNames),
            AnalysisContext: new MappingAnalysisContext(
                registration,
                identity,
                mapperType),
            SourceCanBeNull: CanBeNull(registration.SourceType),
            SourceIsNullableValue:
                MappingTypeNormalization.IsNullableValue(
                    registration.SourceType),
            DestinationCanBeNull: CanBeNull(registration.DestinationType),
            CreateDirectExpression: null,
            UpdateDirectExpression: null,
            CreateFactory: null,
            CreateConstructor: null,
            UpdateKind: TypeMapperUpdateKind.Unsupported,
            CreateMemberMappings: ImmutableArray<TypeMapperMemberMappingModel>.Empty,
            CreatePostMemberMappings: ImmutableArray<TypeMapperMemberMappingModel>.Empty,
            UpdateMemberMappings: ImmutableArray<TypeMapperMemberMappingModel>.Empty,
            Failure: MappingFailureObservation.Create(
                new MappingAnalysisContext(
                    registration,
                    identity,
                    mapperType),
                failureReason,
                failureMessage,
                originKind,
                MappingAffectedPath.All(
                    MappingPlanPhase.Configuration)));
    }

    private static bool TryGetConfigurationFlowFailure(
        MapperPairConfigurationModel configuration,
        MappingPairIdentity identity,
        out ConfigurationFlowFailure failure)
    {
        if (configuration.HasInvalidBaseConfiguration)
        {
            failure = new ConfigurationFlowFailure(
                MappingFailureReason.InvalidBaseConfiguration,
                InvalidBaseConfigurationMessage,
                MappingObservationOriginKind.MapperConfiguration);
            return true;
        }

        if (configuration.FlowBreaks.Any(static flowBreak =>
                flowBreak.Kind == BuilderFlowBreakKind.Mapper))
        {
            failure = new ConfigurationFlowFailure(
                MappingFailureReason.UnsupportedMapperBuilderFlow,
                UnsupportedMapperBuilderFlowMessage,
                MappingObservationOriginKind.MapperConfiguration);
            return true;
        }

        if (configuration.FlowBreaks.Any(flowBreak =>
                flowBreak.Kind == BuilderFlowBreakKind.Mapping &&
                flowBreak.Registration is { } registration &&
                IsIdentity(registration, identity) &&
                !IsDiscardedDuplicate(configuration, registration)))
        {
            failure = new ConfigurationFlowFailure(
                MappingFailureReason.UnsupportedMappingBuilderFlow,
                UnsupportedMappingBuilderFlowMessage,
                MappingObservationOriginKind.Registration);
            return true;
        }

        failure = default;
        return false;
    }

    private static bool IsIdentity(
        MappingPairRegistrationModel registration,
        MappingPairIdentity identity)
    {
        var registrationIdentity = new MappingPairIdentity(
            MappingTypeIdentityPolicy.Create(registration.SourceType),
            MappingTypeIdentityPolicy.Create(registration.DestinationType));

        return StringComparer.Ordinal.Equals(
                   registrationIdentity.Source.Key,
                   identity.Source.Key) &&
               StringComparer.Ordinal.Equals(
                   registrationIdentity.Destination.Key,
                   identity.Destination.Key);
    }

    private static bool IsDiscardedDuplicate(
        MapperPairConfigurationModel configuration,
        MappingPairRegistrationModel registration)
    {
        return configuration.SurfaceMappingPairs.Any(model =>
            model.DuplicateRegistrations.Any(duplicate =>
                duplicate.Registration.Syntax.SyntaxTree ==
                    registration.Syntax.SyntaxTree &&
                duplicate.Registration.Syntax.Span ==
                    registration.Syntax.Span));
    }

    private static string BuildUnsupportedMappingReason(
        UnsupportedMappingPairModel pair)
    {
        return string.Join(
            " ",
            pair.UnsupportedRoots.Select(static root =>
                $"The {GetRoleName(root.Role)} type " +
                $"'{MapperContractDisplay.CreateType(root.Type)}' is not " +
                $"supported as a mapping root because it is {root.Reason}."));
    }

    private static string GetRoleName(MappingTypeRole role)
    {
        return role == MappingTypeRole.Source
            ? "source"
            : "destination";
    }

    private static TypeMapperMappingModel BuildMapping(
        PairConfigurationModel configuration,
        EffectiveMappingSettings effectiveSettings,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType,
        HashSet<string> usedGeneratedMethodNames,
        TransferredLocalNames localNames,
        CancellationToken cancellationToken)
    {
        var pair = configuration.Pair;
        var declarativeSourceType =
            MappingTypeNormalization.NormalizeDeclarativeSource(
                pair.SourceType,
                compilation);
        var nonNullSourceName = BuildNonNullSourceName(
            pair.SourceType,
            mapperType);
        var destinationPlan = BuildDestinationPlan(
            pair.DestinationType,
            compilation,
            cancellationToken);
        var mapping = BuildEmptyMapping(
            pair,
            destinationPlan,
            declarativeSourceType,
            nonNullSourceName,
            mapperType) with
        {
            EffectiveSettings = effectiveSettings,
            DerivedMappings = BuildDerivedMappings(
                configuration,
                compilation)
        };
        mapping = mapping with
        {
            AnalysisContext = mapping.AnalysisContext with { LocalNames = localNames }
        };

        if (configuration.Conflicts == PairConfigurationConflict.None &&
            configuration.Manual.Conversions.IsEmpty &&
            effectiveSettings.MappingMode is { } mode)
        {
            var settings = configuration.Settings;
            if (!effectiveSettings.SupportsUpdate &&
                settings.NullDestinationHandling.Syntax is { } handling)
            {
                return Inapplicable(handling, "NullDestinationHandling requires Update.");
            }

            if (pair.Capabilities.StructuredConstruction &&
                settings.ConstructorSelection.Syntax is { } selection &&
                (!effectiveSettings.SupportsUpdate || effectiveSettings.IsNullDestinationHandlingValid) &&
                !MappingSettingApplicability.HasConventionPath(
                    configuration, mode, effectiveSettings.NullDestinationHandling, cancellationToken))
            {
                return Inapplicable(selection, "This mapping never selects a constructor automatically.");
            }
        }

        TypeMapperMappingModel Inapplicable(SyntaxNode syntax, string message) =>
            mapping with
            {
                Failure = MappingFailureObservation.Create(
                    mapping.AnalysisContext, MappingFailureReason.InapplicableSetting,
                    message, MappingObservationOriginKind.Setting,
                    MappingAffectedPath.All(MappingPlanPhase.Configuration), syntax)
            };

        // The variants share only semantic preparation. Their lowering, helper
        // allocation and path-specific diagnostics still run in the original order.
        var included = new Lazy<IncludedSourceMemberSetResult>(() => IncludedSourceMemberSet.Build(
            declarativeSourceType, configuration.Declarative.IncludeMembers,
            compilation, mapperType, cancellationToken));
        var convention = new Lazy<ConventionMemberMappingPlan>(() =>
        {
            var members = included.Value;
            return ConventionMemberMappingPlanner.Build(
                declarativeSourceType, destinationPlan.MemberType, pair.Capabilities,
                new ConventionSourceMemberContext(declarativeSourceType, members.Members,
                    members.Scopes, effectiveSettings.Flattening!.Value),
                nonNullSourceName, compilation, mapperType, cancellationToken);
        });
        var preparation = new MappingPreparation(
            mapping, declarativeSourceType, destinationPlan, included, convention);

        if (BasicMembersMappingPlanner.RequiresExecutionSpecialization(
                configuration.Declarative.Members, cancellationToken, out var usesOperation))
        {
            var create = BuildMappingPath(configuration, effectiveSettings, preparation, compilation, mapperType,
                usedGeneratedMethodNames, cancellationToken,
                usesOperation ? MappingExecutionPathSet.Create : MappingExecutionPathSet.NoPrevious);
            var existing = BuildMappingPath(configuration, effectiveSettings, preparation, compilation, mapperType,
                usedGeneratedMethodNames, cancellationToken, MappingExecutionPathSet.UpdateWithPrevious);
            var variants = new List<TypeMapperMappingModel> { create, existing };
            var createRoot = MembersControlFlowMappingPlanner.SelectRoot(create, create: true);
            if (usesOperation && effectiveSettings.NullDestinationHandling == NullDestinationHandlingValue.Create)
            {
                var missing = BuildMappingPath(configuration, effectiveSettings, preparation, compilation, mapperType,
                    usedGeneratedMethodNames, cancellationToken, MappingExecutionPathSet.UpdateWithoutPrevious);
                variants.Add(missing);
                createRoot = new TypeMapperControlFlowNode(
                    ImmutableArray<TypeMapperLocalValueModel>.Empty,
                    "context.Operation == global::Morphant.Context.MappingOperation.Create",
                    createRoot,
                    MembersControlFlowMappingPlanner.SelectRoot(missing, create: true),
                    Leaf: null, ThrowExpression: null,
                    IsOperationDispatch: true);
            }
            return create with
            {
                KnownExecutionPath = null,
                ControlFlow = new TypeMapperControlFlowMappingModel(
                    createRoot,
                    MembersControlFlowMappingPlanner.SelectRoot(existing, create: false)),
                HelperMethodDeclarations = variants
                    .SelectMany(candidate => candidate.HelperMethodDeclarations.IsDefault
                        ? ImmutableArray<string>.Empty : candidate.HelperMethodDeclarations)
                    .Distinct(StringComparer.Ordinal).ToImmutableArray()
            };
        }
        return BuildMappingPath(configuration, effectiveSettings, preparation, compilation, mapperType,
            usedGeneratedMethodNames, cancellationToken, executionPath: null);
    }

    private static TypeMapperMappingModel BuildMappingPath(
        PairConfigurationModel configuration,
        EffectiveMappingSettings effectiveSettings,
        MappingPreparation preparation,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType,
        HashSet<string> usedGeneratedMethodNames,
        CancellationToken cancellationToken,
        MappingExecutionPathSet? executionPath)
    {
        var pair = configuration.Pair;
        var mapping = preparation.Mapping with { KnownExecutionPath = executionPath };
        var declarativeSourceType = preparation.SourceType;
        var destinationPlan = preparation.Destination;
        var nonNullSourceName = mapping.NonNullSourceName;

        if (configuration.Conflicts != PairConfigurationConflict.None)
        {
            return mapping with
            {
                ManualMapping = configuration.Manual.Conversions.IsEmpty
                    ? null
                    : new TypeMapperManualMappingModel(
                        null,
                        configuration.Manual.Conversions[0].Form),
                Failure = MappingFailureObservation.Create(
                    mapping.AnalysisContext,
                    MappingFailureReason.InvalidPairConfiguration,
                    BuildConfiguredPlanConflictMessage(
                        configuration.Conflicts),
                    MappingObservationOriginKind.Registration,
                    MappingAffectedPath.All(
                        MappingPlanPhase.Configuration))
            };
        }

        if (!configuration.Manual.Conversions.IsEmpty)
        {
            if (HasExplicitManualSettingConflict(configuration.Settings))
            {
                return mapping with
                {
                    ManualMapping = new TypeMapperManualMappingModel(
                        null,
                        configuration.Manual.Conversions[0].Form),
                    Failure = MappingFailureObservation.Create(
                        mapping.AnalysisContext,
                        MappingFailureReason.InvalidManualSetting,
                        BuildManualSettingConflictMessage(
                            configuration.Settings),
                        MappingObservationOriginKind.Setting,
                        MappingAffectedPath.All(
                            MappingPlanPhase.Configuration),
                        FindFirstExplicitManualSettingSyntax(
                            configuration.Settings))
                };
            }

            var manual = ManualConvertMappingPlanner.Build(
                configuration.Manual.Conversions[0],
                mapping.AnalysisContext,
                mapperType,
                usedGeneratedMethodNames,
                cancellationToken);

            return mapping with
            {
                ManualMapping = new TypeMapperManualMappingModel(
                    manual.HelperMethodName,
                    manual.Form),
                HelperMethodDeclarations = manual.HelperMethodDeclaration is
                    { } helperMethodDeclaration
                    ? ImmutableArray.Create<string>(helperMethodDeclaration)
                    : ImmutableArray<string>.Empty,
                Failure = manual.Failure
            };
        }

        if (!effectiveSettings.IsMemberSelectionValid)
        {
            var failure = MappingFailureObservation.Create(
                mapping.AnalysisContext,
                MappingFailureReason.InvalidSetting,
                InvalidMemberSelectionMessage,
                MappingObservationOriginKind.Setting,
                MappingAffectedPath.All(
                    MappingPlanPhase.Configuration),
                configuration.Settings.MemberSelection.Syntax);

            return mapping with
            {
                CreateOperationFailure = failure,
                UpdateOperationFailure = failure
            };
        }

        if (!effectiveSettings.IsFlatteningValid)
        {
            var failure = MappingFailureObservation.Create(
                mapping.AnalysisContext,
                MappingFailureReason.InvalidSetting,
                InvalidFlatteningMessage,
                MappingObservationOriginKind.Setting,
                MappingAffectedPath.All(
                    MappingPlanPhase.Configuration),
                configuration.Settings.Flattening.Syntax);

            return mapping with
            {
                CreateOperationFailure = failure,
                UpdateOperationFailure = failure
            };
        }

        if ((pair.Capabilities.DirectConstruction ||
             pair.Capabilities.IntrinsicConstruction) &&
            configuration.Settings.ConstructorSelection.Origin ==
                PairConfigurationSettingOrigin.Explicit)
        {
            return mapping with
            {
                Failure = MappingFailureObservation.Create(
                    mapping.AnalysisContext,
                    MappingFailureReason.InapplicableSetting,
                    DirectConstructorSelectionConflictMessage,
                    MappingObservationOriginKind.Setting,
                    MappingAffectedPath.All(
                        MappingPlanPhase.Configuration),
                    configuration.Settings.ConstructorSelection.Syntax)
            };
        }

        var includedSourceMembers = preparation.IncludedMembers.Value;
        mapping = mapping with
        {
            SourceMembers = includedSourceMembers.Members,
            IncludedSourceScopes = includedSourceMembers.Scopes,
            IncludedSourcePathMembers = includedSourceMembers.PathMembers,
            IncludeMembersIssues = includedSourceMembers.Issues
        };

        if (!includedSourceMembers.Issues.IsEmpty)
        {
            var firstIssue = includedSourceMembers.Issues[0];

            return mapping with
            {
                Failure = MappingFailureObservation.Create(
                    mapping.AnalysisContext,
                    MappingFailureReason.InvalidPairConfiguration,
                    "IncludeMembers configuration is invalid.",
                    MappingObservationOriginKind.Callback,
                    MappingAffectedPath.All(
                        MappingPlanPhase.Configuration),
                    firstIssue.Invocation,
                    configuration.Origin.DeclaringMapperType)
            };
        }

        var conventionSourceContext = new ConventionSourceMemberContext(
            declarativeSourceType,
            includedSourceMembers.Members,
            includedSourceMembers.Scopes,
            effectiveSettings.Flattening!.Value);

        var conventionMemberMappings = preparation.ConventionMembers.Value;
        var members = BasicMembersMappingPlanner.Build(
            configuration.Declarative.Members,
            effectiveSettings.MemberSelection!.Value,
            mapping,
            conventionMemberMappings,
            destinationPlan.MemberType,
            pair.Capabilities,
            compilation,
            mapperType,
            cancellationToken);

        if (members.Failure is { } membersFailure)
        {
            return mapping with
            {
                Failure = membersFailure
            };
        }

        var constructorSelection =
            effectiveSettings.ConstructorSelection;
        var resultPolicy = configuration.Declarative.ResultPolicies.IsEmpty
            ? (ResultPolicyConfigurationModel?)null
            : configuration.Declarative.ResultPolicies[0];

        TypeMapperMappingModel BuildFlatMapping(
            ConventionMemberMappingPlan memberMappings,
            bool applyMemberRecovery = true)
        {
            var observedMapping = mapping with
            {
                MemberObservation = memberMappings.Observation,
                NestedObservations = memberMappings.Observation
                    .NestedMappings.IsDefault
                        ? ImmutableArray<NestedMappingObservation>.Empty
                        : memberMappings.Observation.NestedMappings
            };

            TypeMapperMappingModel Finish(
                TypeMapperMappingModel candidate) =>
                applyMemberRecovery
                    ? MemberRecoveryPlanner.Apply(
                        candidate,
                        memberMappings,
                        resultPolicy?.Kind,
                        mapperType)
                    : candidate;

            if (resultPolicy is { } configuredResultPolicy)
            {
                if (configuredResultPolicy.Kind is
                    ResultPolicyKind.ConstructUsing or
                    ResultPolicyKind.ResolveUsing)
                {
                    var runtimeResult = RuntimeResultMappingPlanner.Build(
                        configuredResultPolicy,
                        observedMapping,
                        memberMappings,
                        mapperType,
                        usedGeneratedMethodNames,
                        cancellationToken);

                    var runtimeMapping = observedMapping with
                    {
                        ControlFlow = runtimeResult.ControlFlow,
                        HelperMethodDeclarations =
                            runtimeResult.HelperMethodDeclarations
                    };

                    return Finish(
                        ApplyResultPolicyFailure(
                            runtimeMapping,
                            memberMappings,
                            configuredResultPolicy.Kind,
                            runtimeResult.Failure));
                }

                if (!pair.Capabilities.StructuredConstruction ||
                    destinationPlan.MemberType is not
                    INamedTypeSymbol structuredDestination)
                {
                    return Finish(
                        ApplyResultPolicyFailure(
                            observedMapping,
                            memberMappings,
                            configuredResultPolicy.Kind,
                            MappingFailureObservation.Create(
                            observedMapping.AnalysisContext,
                            MappingFailureReason
                                .StructuredResultRequiresDestination,
                            "Construct or Resolve does not support this " +
                            "destination type.",
                            MappingObservationOriginKind.Callback,
                            new MappingAffectedPath(
                                configuredResultPolicy.Kind ==
                                    ResultPolicyKind.Construct
                                        ? MappingExecutionPathSet.NoPrevious
                                        : MappingExecutionPathSet.All,
                                MappingPlanPhase.ResultSelection),
                            configuredResultPolicy.Invocation,
                            configuredResultPolicy.Expression
                                .DeclaringMapperType)));
                }

                var structuredConstruct =
                    StructuredConstructMappingPlanner.Build(
                        configuredResultPolicy,
                        observedMapping,
                        declarativeSourceType,
                        structuredDestination,
                        pair.Capabilities,
                        memberMappings,
                        constructorSelection,
                        compilation,
                        mapperType,
                        usedGeneratedMethodNames,
                        cancellationToken);

                var structuredMapping = observedMapping with
                {
                    ControlFlow = structuredConstruct.ControlFlow,
                    HelperMethodDeclarations =
                        structuredConstruct.HelperMethodDeclarations
                };

                return Finish(
                    ApplyResultPolicyFailure(
                        structuredMapping,
                        memberMappings,
                        configuredResultPolicy.Kind,
                        structuredConstruct.Failure));
            }

            ConventionConstructorMappingPlan? constructorMapping = null;
            MappingFailureObservation? createFailure = null;

            var constructorMembers =
                memberMappings.BuildConstructorInitializationPlan(
                    replacement: false);
            var tupleDestination = BclTupleShapePolicy.TryCreate(
                destinationPlan.MemberType);
            var constructorPlanning =
                tupleDestination is { }
                    ? BclTupleMappingPlanner.BuildConvention(
                        tupleDestination,
                        declarativeSourceType,
                        conventionSourceContext,
                        constructorMembers,
                        compilation,
                        mapperType,
                        nonNullSourceName,
                        effectiveSettings.MemberSelection ==
                            MemberSelectionValue.Auto,
                        cancellationToken)
                    : ConventionConstructorMappingPlanner.Build(
                        declarativeSourceType,
                        destinationPlan.MemberType,
                        constructorMembers,
                        pair.Capabilities,
                        constructorSelection,
                        conventionSourceContext,
                        compilation,
                        mapperType,
                        nonNullSourceName,
                        cancellationToken);
            constructorMapping = constructorPlanning.Plan;
            var constructorObservation =
                constructorPlanning.Observation with
                {
                    StrategyOrigin = configuration.Settings
                        .ConstructorSelection.Syntax
                };

            if (constructorMapping is null)
            {
                var missingConstructionPolicy =
                    tupleDestination is not null ||
                    constructorSelection is not null &&
                    !pair.Capabilities.StructuredConstruction;
                createFailure = MappingFailureObservation.Create(
                    observedMapping.AnalysisContext,
                    constructorSelection is null
                        ? MappingFailureReason.InvalidSetting
                        : missingConstructionPolicy
                            ? MappingFailureReason.MissingConstructionPolicy
                            : MappingFailureReason.ConstructorSelectionFailed,
                    constructorSelection is null
                        ? InvalidConstructorSelectionMessage
                        : missingConstructionPolicy
                            ? MissingConstructionPolicyMessage
                            : ConventionConstructionUnavailableMessage,
                    constructorSelection is null
                        ? MappingObservationOriginKind.Setting
                        : missingConstructionPolicy
                            ? MappingObservationOriginKind.Registration
                            : MappingObservationOriginKind.Convention,
                    MappingAffectedPath.NoPrevious(
                        MappingPlanPhase.Construction),
                    configuration.Settings.ConstructorSelection.Syntax);
            }

            return Finish(
                observedMapping with
                {
                    CreateConstructor = constructorMapping?.Constructor,
                    CreateMemberMappings =
                        constructorMapping?.CreateMemberMappings ??
                        memberMappings.Create,
                    CreatePostMemberMappings =
                        constructorMapping?.CreatePostMemberMappings ??
                        ImmutableArray<TypeMapperMemberMappingModel>.Empty,
                    CreateTupleReconstruction =
                        constructorMapping?.TupleReconstruction,
                    UpdateMemberMappings = memberMappings.Update,
                    CreateFailure = createFailure,
                    ConstructorObservation = constructorObservation
                });
        }

        if (members.ControlFlow is not { } membersControlFlow)
        {
            return DeclarativeDependencyGraphOptimizer.Optimize(
                BuildFlatMapping(members.Plan),
                mapperType);
        }

        return DeclarativeDependencyGraphOptimizer.Optimize(
            MembersControlFlowMappingPlanner.Build(
                membersControlFlow,
                mapping,
                compilation,
                mapperType,
                resultPolicy?.Kind is
                    ResultPolicyKind.ConstructUsing or
                    ResultPolicyKind.ResolveUsing,
                resultPolicy?.Kind,
                (plan, recovery) => BuildFlatMapping(plan, recovery),
                cancellationToken),
            mapperType);
    }

    private static TypeMapperMappingModel ApplyResultPolicyFailure(
        TypeMapperMappingModel mapping,
        ConventionMemberMappingPlan memberMappings,
        ResultPolicyKind kind,
        MappingFailureObservation? failure)
    {
        if (failure is null)
        {
            return mapping;
        }

        if (kind is not
            (ResultPolicyKind.Construct or
             ResultPolicyKind.ConstructUsing))
        {
            return mapping with
            {
                Failure = failure
            };
        }

        return mapping with
        {
            UpdateMemberMappings = memberMappings.Update,
            CreateFailure = failure,
            Failure = null
        };
    }

    private static TypeMapperMappingModel BuildEmptyMapping(
        MappingPairModel pair,
        DestinationPlan destinationPlan,
        ITypeSymbol declarativeSourceType,
        string nonNullSourceName,
        INamedTypeSymbol mapperType)
    {
        var usedLocalNames =
            UserResultMappingPlanner.BuildUsedLocalNames(mapperType);
        usedLocalNames.Add(nonNullSourceName);
        var resultLocalName =
            UserResultMappingPlanner.AllocateName(
                "result",
                usedLocalNames);

        return new TypeMapperMappingModel(
            SourceTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedTypeName(
                    pair.SourceType),
            SourceRuntimeTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedRuntimeTypeName(
                    pair.SourceType),
            SourceMatchTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedRuntimeTypeName(
                    GetRuntimeMatchType(pair.SourceType)),
            MaybeNullSourceTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedMaybeNullTypeName(
                    pair.SourceType),
            NonNullSourceTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedTypeName(
                    declarativeSourceType),
            NonNullSourceName: nonNullSourceName,
            DestinationTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedTypeName(
                    pair.DestinationType),
            DestinationRuntimeTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedRuntimeTypeName(
                    pair.DestinationType),
            MaybeNullDestinationTypeName:
                TypeMapperMappingTypePolicy
                    .GetGeneratedMaybeNullTypeName(
                        pair.DestinationType),
            NonNullDestinationTypeName:
                TypeMapperMappingTypePolicy.GetGeneratedTypeName(
                    destinationPlan.MemberType),
            ResultLocalName: resultLocalName,
            AnalysisContext: new MappingAnalysisContext(
                pair.Registration,
                pair.Identity,
                mapperType),
            SourceCanBeNull: CanBeNull(pair.SourceType),
            SourceIsNullableValue:
                MappingTypeNormalization.IsNullableValue(
                    pair.SourceType),
            DestinationCanBeNull: CanBeNull(pair.DestinationType),
            CreateDirectExpression: null,
            UpdateDirectExpression: null,
            CreateFactory: null,
            CreateConstructor: null,
            UpdateKind: destinationPlan.UpdateKind,
            CreateMemberMappings: ImmutableArray<TypeMapperMemberMappingModel>.Empty,
            CreatePostMemberMappings: ImmutableArray<TypeMapperMemberMappingModel>.Empty,
            UpdateMemberMappings: ImmutableArray<TypeMapperMemberMappingModel>.Empty);
    }

    private static DestinationPlan BuildDestinationPlan(
        ITypeSymbol destinationType,
        CSharpCompilation compilation,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var isNullableValue = destinationType is INamedTypeSymbol named &&
            named.OriginalDefinition.SpecialType ==
                SpecialType.System_Nullable_T;
        var memberType = DestinationCapabilityPolicy
            .GetNormalizedDestinationType(
                destinationType,
                compilation)
            .WithNullableAnnotation(NullableAnnotation.NotAnnotated);
        var updateKind = memberType.IsReferenceType
            ? TypeMapperUpdateKind.Reference
            : memberType.TypeKind switch
        {
            TypeKind.Struct or TypeKind.Enum =>
                isNullableValue
                    ? TypeMapperUpdateKind.NullableValue
                    : TypeMapperUpdateKind.Value,
            _ => TypeMapperUpdateKind.Unsupported
        };

        return new DestinationPlan(memberType, updateKind);
    }

    private static ImmutableArray<TypeMapperDerivedMappingModel>
        BuildDerivedMappings(
        PairConfigurationModel configuration,
        CSharpCompilation compilation)
    {
        var configured = configuration.Polymorphism.DerivedMappings;

        if (configured.IsEmpty)
        {
            return ImmutableArray<TypeMapperDerivedMappingModel>.Empty;
        }

        var result = ImmutableArray.CreateBuilder<
            TypeMapperDerivedMappingModel>(configured.Length);

        for (var index = 0; index < configured.Length; index++)
        {
            var mapping = configured[index];
            var moreSpecific = ImmutableArray.CreateBuilder<int>();
            var canBeAmbiguous = false;

            for (var candidateIndex = 0;
                 candidateIndex < configured.Length;
                 candidateIndex++)
            {
                if (candidateIndex == index)
                {
                    continue;
                }

                var candidate = configured[candidateIndex];
                var candidateIsAssignableToMapping = IsAssignable(
                    candidate.SourceType,
                    mapping.SourceType,
                    compilation);
                var mappingIsAssignableToCandidate = IsAssignable(
                    mapping.SourceType,
                    candidate.SourceType,
                    compilation);

                if (candidateIsAssignableToMapping &&
                    !mappingIsAssignableToCandidate)
                {
                    moreSpecific.Add(candidateIndex);
                }

                canBeAmbiguous |= !mappingIsAssignableToCandidate && !candidateIsAssignableToMapping &&
                    CanHaveCommonRuntimeSubtype(mapping.SourceType, candidate.SourceType);
            }

            var destinationMatchType = GetRuntimeMatchType(
                mapping.DestinationType);

            result.Add(new TypeMapperDerivedMappingModel(
                TypeMapperMappingTypePolicy.GetGeneratedTypeName(
                    mapping.SourceType),
                TypeMapperMappingTypePolicy.GetGeneratedRuntimeTypeName(
                    mapping.SourceType),
                TypeMapperMappingTypePolicy.GetGeneratedTypePatternName(
                    GetRuntimeMatchType(mapping.SourceType)),
                TypeMapperMappingTypePolicy.GetGeneratedTypeName(
                    mapping.DestinationType),
                TypeMapperMappingTypePolicy.GetGeneratedMaybeNullTypeName(
                    mapping.DestinationType),
                TypeMapperMappingTypePolicy.GetGeneratedRuntimeTypeName(
                    mapping.DestinationType),
                TypeMapperMappingTypePolicy.GetGeneratedTypePatternName(
                    destinationMatchType),
                mapping.DestinationType is { IsReferenceType: false, IsValueType: false }
                    ? null
                    : CanBeNull(mapping.DestinationType),
                MappingTypeIdentityPolicy.Create(
                    mapping.DestinationType) ==
                    configuration.Pair.Identity.Destination,
                moreSpecific.ToImmutable(),
                canBeAmbiguous ? "matches" + mapping.SourceType.Name : null));
        }

        return result.ToImmutable();
    }

    private static ITypeSymbol GetRuntimeMatchType(ITypeSymbol type)
    {
        return type is INamedTypeSymbol namedType &&
               namedType.OriginalDefinition.SpecialType ==
                   SpecialType.System_Nullable_T
            ? namedType.TypeArguments[0]
            : type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
    }

    private static bool IsAssignable(
        ITypeSymbol source,
        ITypeSymbol destination,
        CSharpCompilation compilation)
    {
        var conversion = compilation.ClassifyConversion(source, destination);

        return conversion.IsIdentity ||
               conversion.IsImplicit &&
               (conversion.IsReference || conversion.IsBoxing ||
                conversion.IsNullable);
    }

    private static bool CanHaveCommonRuntimeSubtype(
        ITypeSymbol left,
        ITypeSymbol right)
    {
        left = GetRuntimeMatchType(left);
        right = GetRuntimeMatchType(right);

        if (left.TypeKind == TypeKind.TypeParameter ||
            right.TypeKind == TypeKind.TypeParameter)
        {
            return true;
        }

        if (left.TypeKind == TypeKind.Interface)
        {
            return right.TypeKind == TypeKind.Interface ||
                   CanMatchAdditionalInterfaceAtRuntime(right);
        }

        if (right.TypeKind == TypeKind.Interface)
        {
            return CanMatchAdditionalInterfaceAtRuntime(left);
        }

        return (left.TypeKind == TypeKind.Array &&
                right.TypeKind == TypeKind.Array) ||
               (left.TypeKind == TypeKind.Delegate &&
                right.TypeKind == TypeKind.Delegate);
    }

    private static bool CanMatchAdditionalInterfaceAtRuntime(
        ITypeSymbol type) =>
        type.TypeKind == TypeKind.Array ||
        type is INamedTypeSymbol
        {
            TypeKind: TypeKind.Class,
            IsSealed: false
        };

    private static string BuildNonNullSourceName(
        ITypeSymbol sourceType,
        INamedTypeSymbol mapperType)
    {
        if (!MappingTypeNormalization.IsNullableValue(sourceType))
        {
            return "source";
        }

        var usedNames =
            ConventionConstructorMappingPlanner.BuildUsedValueLocalNames(
                mapperType);
        usedNames.Add("destination");

        return AllocateName("sourceValue", usedNames);
    }

    private static MappingSettings ToMappingSettings(
        PairConfigurationSettings settings)
    {
        return new MappingSettings(
            GetSettingOrDefault(
                settings.MappingMode,
                MappingModeValue.Default),
            GetSettingOrDefault(
                settings.NullSourceHandling,
                NullSourceHandlingValue.Default),
            GetSettingOrDefault(
                settings.NullDestinationHandling,
                NullDestinationHandlingValue.Default),
            GetSettingOrDefault(
                settings.UnknownDerivedTypeHandling,
                UnknownDerivedTypeHandlingValue.Default),
            GetSettingOrDefault(
                settings.ConstructorSelection,
                ConstructorSelectionValue.Default),
            GetSettingOrDefault(
                settings.MemberSelection,
                MemberSelectionValue.Default),
            GetSettingOrDefault(
                settings.Flattening,
                FlatteningValue.Default),
            GetSettingOrDefault(
                settings.UnmappedMemberValidation,
                UnmappedMemberValidationValue.Default));
    }

    private static TValue? GetSettingOrDefault<TValue>(
        PairConfigurationSetting<TValue> setting,
        TValue defaultValue)
        where TValue : struct, Enum
    {
        return setting.Origin == PairConfigurationSettingOrigin.Unset
            ? defaultValue
            : setting.Value;
    }

    private static bool RequiresCreateMethod(
        TypeMapperMappingModel mapping,
        EffectiveMappingSettings settings)
    {
        if (mapping.Failure is not null ||
            mapping.ManualMapping is not null ||
            !settings.IsMappingModeValid ||
            !settings.IsNullSourceHandlingValid)
        {
            return false;
        }

        var createRequiresImplementation =
            settings.SupportsCreate &&
            mapping.CreateOperationFailure is null;
        var updateWithoutPreviousRequiresImplementation =
            mapping.DestinationCanBeNull &&
            settings.SupportsUpdate &&
            mapping.UpdateOperationFailure is null &&
            settings.IsNullDestinationHandlingValid &&
            settings.NullDestinationHandling ==
                NullDestinationHandlingValue.Create;

        return createRequiresImplementation ||
               updateWithoutPreviousRequiresImplementation;
    }

    private static bool RequiresCreatePolymorphicMethod(
        TypeMapperMappingModel mapping,
        EffectiveMappingSettings settings)
    {
        return mapping.Failure is null &&
               PolymorphicBasePlanReachability.RequiresDispatch(mapping) &&
               settings.IsMappingModeValid &&
               settings.SupportsCreate &&
               settings.IsUnknownDerivedTypeHandlingValid &&
               (mapping.ManualMapping is not null ||
                settings.IsNullSourceHandlingValid);
    }

    private static bool RequiresUpdatePolymorphicMethod(
        TypeMapperMappingModel mapping,
        EffectiveMappingSettings settings)
    {
        return mapping.Failure is null &&
               PolymorphicBasePlanReachability.RequiresDispatch(mapping) &&
               settings.IsMappingModeValid &&
               settings.SupportsUpdate &&
               settings.IsUnknownDerivedTypeHandlingValid &&
               (mapping.ManualMapping is not null ||
                settings.IsNullSourceHandlingValid &&
                settings.IsNullDestinationHandlingValid);
    }

    private static bool CreatePathNeedsOperationParameter(
        TypeMapperMappingModel mapping)
    {
        return mapping.CreateFailure is not null ||
               mapping.ControlFlow is { } controlFlow &&
               ContainsGeneratedCreateFailure(controlFlow.CreateRoot) ||
               mapping.PostMemberControlFlow is { } postControlFlow &&
               ContainsGeneratedPostFailure(postControlFlow);
    }

    private static bool ContainsGeneratedCreateFailure(
        TypeMapperControlFlowNode node)
    {
        if (node.ThrowUsesCurrentMappingOperation)
        {
            return true;
        }

        if (node.Leaf is { } leaf)
        {
            return leaf.Failure is not null ||
                   leaf.CreateFailure is not null ||
                   leaf.PostMemberControlFlow is { } post && ContainsGeneratedPostFailure(post) ||
                   leaf.CreateDirectExpression is null &&
                   leaf.CreateFactory is null &&
                   leaf.CreateConstructor is null;
        }

        if (node.EvaluationContinuation is { } evaluationContinuation)
        {
            return ContainsGeneratedCreateFailure(evaluationContinuation);
        }

        if (node.SwitchExpression is not null)
        {
            return node.SwitchSections.Any(static section =>
                       ContainsGeneratedCreateFailure(section.Branch)) ||
                   node.SwitchContinuation is { } continuation &&
                   ContainsGeneratedCreateFailure(continuation);
        }

        if (node.Condition is not null)
        {
            return ContainsGeneratedCreateFailure(node.WhenTrue!) ||
                   ContainsGeneratedCreateFailure(node.WhenFalse!);
        }

        return false;
    }

    private static bool ContainsGeneratedPostFailure(
        TypeMapperMemberControlFlowNode node)
    {
        if (node.ThrowUsesCurrentMappingOperation ||
            node.Failure is not null)
        {
            return true;
        }

        if (node.EvaluationContinuation is { } evaluationContinuation)
        {
            return ContainsGeneratedPostFailure(evaluationContinuation);
        }

        if (node.SwitchExpression is not null)
        {
            return node.SwitchSections.Any(static section =>
                       ContainsGeneratedPostFailure(section.Branch)) ||
                   node.SwitchContinuation is { } continuation &&
                   ContainsGeneratedPostFailure(continuation);
        }

        if (node.Condition is not null)
        {
            return ContainsGeneratedPostFailure(node.WhenTrue!) ||
                   ContainsGeneratedPostFailure(node.WhenFalse!);
        }

        return false;
    }

    private static bool RequiresUpdateMethod(
        TypeMapperMappingModel mapping,
        EffectiveMappingSettings settings)
    {
        return mapping.Failure is null &&
               mapping.ManualMapping is null &&
               mapping.UpdateOperationFailure is null &&
               settings.IsMappingModeValid &&
               settings.SupportsUpdate &&
               settings.IsNullSourceHandlingValid &&
               settings.IsNullDestinationHandlingValid;
    }

    private static bool HasExplicitManualSettingConflict(
        PairConfigurationSettings settings)
    {
        return settings.NullSourceHandling.Origin ==
                   PairConfigurationSettingOrigin.Explicit ||
               settings.NullDestinationHandling.Origin ==
                   PairConfigurationSettingOrigin.Explicit ||
               settings.ConstructorSelection.Origin ==
                   PairConfigurationSettingOrigin.Explicit ||
               settings.MemberSelection.Origin ==
                   PairConfigurationSettingOrigin.Explicit ||
               settings.Flattening.Origin == PairConfigurationSettingOrigin.Explicit ||
               settings.UnmappedMemberValidation.Origin ==
                   PairConfigurationSettingOrigin.Explicit;
    }

    private static SyntaxNode? FindFirstExplicitManualSettingSyntax(
        PairConfigurationSettings settings)
    {
        if (settings.NullSourceHandling.Origin ==
            PairConfigurationSettingOrigin.Explicit)
        {
            return settings.NullSourceHandling.Syntax;
        }

        if (settings.NullDestinationHandling.Origin ==
            PairConfigurationSettingOrigin.Explicit)
        {
            return settings.NullDestinationHandling.Syntax;
        }

        if (settings.ConstructorSelection.Origin ==
            PairConfigurationSettingOrigin.Explicit)
        {
            return settings.ConstructorSelection.Syntax;
        }

        if (settings.MemberSelection.Origin ==
            PairConfigurationSettingOrigin.Explicit)
        {
            return settings.MemberSelection.Syntax;
        }

        return settings.Flattening.Syntax ?? settings.UnmappedMemberValidation.Syntax;
    }

    private static string BuildManualSettingConflictMessage(
        PairConfigurationSettings settings)
    {
        var names = ImmutableArray.CreateBuilder<string>();

        AddExplicitSetting(
            names,
            settings.NullSourceHandling,
            nameof(settings.NullSourceHandling));
        AddExplicitSetting(
            names,
            settings.NullDestinationHandling,
            nameof(settings.NullDestinationHandling));
        AddExplicitSetting(
            names,
            settings.ConstructorSelection,
            nameof(settings.ConstructorSelection));
        AddExplicitSetting(
            names,
            settings.MemberSelection,
            nameof(settings.MemberSelection));
        AddExplicitSetting(names, settings.Flattening, nameof(settings.Flattening));
        AddExplicitSetting(
            names,
            settings.UnmappedMemberValidation,
            nameof(settings.UnmappedMemberValidation));

        return "These settings do not apply to Convert: " +
               string.Join(", ", names) + ".";
    }

    private static void AddExplicitSetting<TValue>(
        ImmutableArray<string>.Builder names,
        PairConfigurationSetting<TValue> setting,
        string name)
        where TValue : struct, Enum
    {
        if (setting.Origin == PairConfigurationSettingOrigin.Explicit)
        {
            names.Add(name);
        }
    }

    private static string BuildConfiguredPlanConflictMessage(
        PairConfigurationConflict conflicts)
    {
        var reasons = ImmutableArray.CreateBuilder<string>();

        AddConflictReason(
            reasons,
            conflicts,
            PairConfigurationConflict.DuplicateResultPolicy,
            "Construct or Resolve is configured more than once");
        AddConflictReason(
            reasons,
            conflicts,
            PairConfigurationConflict.DuplicateMembers,
            "Members is configured more than once");
        AddConflictReason(
            reasons,
            conflicts,
            PairConfigurationConflict.DuplicateConvert,
            "Convert is configured more than once");
        AddConflictReason(
            reasons,
            conflicts,
            PairConfigurationConflict.MixedManualAndDeclarative,
            "Convert is combined with Construct, Resolve, Members, or " +
            "IncludeMembers");
        AddConflictReason(
            reasons,
            conflicts,
            PairConfigurationConflict.DuplicateIncludeBase,
            "more than one IncludeBase call is configured");
        AddConflictReason(
            reasons,
            conflicts,
            PairConfigurationConflict.MissingBaseConfiguration,
            "the selected base mapper configuration is unavailable");
        AddConflictReason(
            reasons,
            conflicts,
            PairConfigurationConflict.MissingBasePair,
            "the base mapper does not configure this mapping");
        AddConflictReason(
            reasons,
            conflicts,
            PairConfigurationConflict.IncompatibleBasePair,
            "the IncludeBase mapping is incompatible with this mapping");
        AddConflictReason(
            reasons,
            conflicts,
            PairConfigurationConflict.InvalidBasePair,
            "the included mapping is invalid");
        AddConflictReason(
            reasons,
            conflicts,
            PairConfigurationConflict.InaccessibleInheritedPlan,
            "an inherited mapping expression is inaccessible");
        AddConflictReason(
            reasons,
            conflicts,
            PairConfigurationConflict.DuplicateDerivedMapping,
            "a ForDerived source type is configured more than once");
        AddConflictReason(
            reasons,
            conflicts,
            PairConfigurationConflict.InvalidDerivedMapping,
            "a ForDerived link is invalid");

        return "The mapping configuration is invalid: " +
               string.Join("; ", reasons) + ".";
    }

    private static void AddConflictReason(
        ImmutableArray<string>.Builder reasons,
        PairConfigurationConflict conflicts,
        PairConfigurationConflict conflict,
        string reason)
    {
        if ((conflicts & conflict) != 0)
        {
            reasons.Add(reason);
        }
    }

    private static bool CanBeNull(ITypeSymbol type)
    {
        if (type.IsReferenceType)
        {
            return true;
        }

        if (type is INamedTypeSymbol namedType &&
            namedType.OriginalDefinition.SpecialType ==
                SpecialType.System_Nullable_T)
        {
            return true;
        }

        return type is ITypeParameterSymbol typeParameter &&
               !typeParameter.HasValueTypeConstraint &&
               !typeParameter.HasUnmanagedTypeConstraint;
    }

    private static HashSet<string> BuildUsedGeneratedMethodNames(
        INamedTypeSymbol mapperType)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);

        for (var type = mapperType;
             type is not null;
             type = type.ContainingType)
        {
            result.Add(type.Name);

            foreach (var typeParameter in type.TypeParameters)
            {
                result.Add(typeParameter.Name);
            }
        }

        for (var type = mapperType;
             type is not null;
             type = type.BaseType)
        {
            foreach (var member in type.GetMembers())
            {
                result.Add(member.Name);
            }
        }

        return result;
    }

    private static string AllocateName(
        string preferredName,
        HashSet<string> usedNames)
    {
        if (usedNames.Add(preferredName))
        {
            return preferredName;
        }

        for (var suffix = 1;; suffix++)
        {
            var candidate = preferredName + suffix;

            if (usedNames.Add(candidate))
            {
                return candidate;
            }
        }
    }

    private static bool IsSupportedAccessibility(
        Accessibility accessibility)
    {
        return accessibility is
            Accessibility.Public or
            Accessibility.Internal or
            Accessibility.Private or
            Accessibility.Protected or
            Accessibility.ProtectedAndInternal or
            Accessibility.ProtectedOrInternal;
    }

    private static string GetAccessibility(
        Accessibility accessibility)
    {
        return accessibility switch
        {
            Accessibility.Public => "public",
            Accessibility.Internal => "internal",
            Accessibility.Private => "private",
            Accessibility.Protected => "protected",
            Accessibility.ProtectedAndInternal =>
                "private protected",
            Accessibility.ProtectedOrInternal =>
                "protected internal",
            _ => throw new InvalidOperationException(
                $"Unsupported mapper accessibility: {accessibility}.")
        };
    }

    private static ImmutableArray<TypeMapperContainingTypeModel>
        BuildContainingTypes(ClassDeclarationSyntax mapperDeclaration)
    {
        return mapperDeclaration
            .Ancestors()
            .OfType<TypeDeclarationSyntax>()
            .Reverse()
            .Select(static declaration =>
                new TypeMapperContainingTypeModel(
                    GetDeclarationKind(declaration),
                    declaration.Identifier.Text,
                    BuildTypeParameterList(
                        declaration.TypeParameterList)))
            .ToImmutableArray();
    }

    private static string GetDeclarationKind(
        TypeDeclarationSyntax declaration)
    {
        if (declaration is RecordDeclarationSyntax recordDeclaration)
        {
            return recordDeclaration.ClassOrStructKeyword.IsKind(
                SyntaxKind.StructKeyword)
                    ? "record struct"
                    : "record";
        }

        return declaration switch
        {
            ClassDeclarationSyntax => "class",
            StructDeclarationSyntax => "struct",
            InterfaceDeclarationSyntax => "interface",
            _ => throw new InvalidOperationException(
                $"Unsupported containing type declaration: {declaration.Kind()}.")
        };
    }

    private static string BuildTypeParameterList(
        TypeParameterListSyntax? typeParameterList)
    {
        return typeParameterList is null
            ? string.Empty
            : "<" +
              string.Join(
                  ", ",
                  typeParameterList.Parameters.Select(
                      static parameter => parameter.Identifier.Text)) +
              ">";
    }

    private readonly record struct MappingPreparation(
        TypeMapperMappingModel Mapping,
        ITypeSymbol SourceType,
        DestinationPlan Destination,
        Lazy<IncludedSourceMemberSetResult> IncludedMembers,
        Lazy<ConventionMemberMappingPlan> ConventionMembers);

    private readonly record struct DestinationPlan(
        ITypeSymbol MemberType,
        TypeMapperUpdateKind UpdateKind);

    private readonly record struct OrderedMapping(
        int Position,
        TypeMapperMappingModel Mapping,
        TransferredCodePolicy Policy);

    private readonly record struct TypeMapperMappingsBuildResult(
        ImmutableArray<TypeMapperMappingModel> Models,
        ImmutableArray<TransferredCodePolicy> Policies);

    private readonly record struct ConfigurationFlowFailure(
        MappingFailureReason Reason,
        string Message,
        MappingObservationOriginKind OriginKind);

    private readonly record struct MappingIdentityKey(
        string Source,
        string Destination)
    {
        public static MappingIdentityKey Create(MappingPairModel pair) =>
            new(pair.Identity.Source.Key, pair.Identity.Destination.Key);
    }
}
