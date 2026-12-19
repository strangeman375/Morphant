using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Morphant.Generator.MappingPair;
using Morphant.Generator.PairConfiguration;
using Morphant.Generator.Settings;

namespace Morphant.Generator.TypeMapperGeneration;

internal readonly record struct TypeMapperModel
(
    string Namespace,
    ImmutableArray<TypeMapperContainingTypeModel> ContainingTypes,
    string Accessibility,
    string TypeName,
    string TypeParameterList,
    ImmutableArray<TypeMapperMappingModel> Mappings,
    bool RequiresSystemLinq
)
{
    public bool FileScopedNamespace { get; init; }

    public ImmutableArray<ObsoleteTypeWarning> ObsoleteWarnings { get; init; } =
        ImmutableArray<ObsoleteTypeWarning>.Empty;
}

internal readonly record struct TypeMapperContainingTypeModel
(
    string DeclarationKind,
    string TypeName,
    string TypeParameterList
);

internal readonly record struct TypeMapperMappingModel
(
    string SourceTypeName,
    string SourceRuntimeTypeName,
    string SourceMatchTypeName,
    string MaybeNullSourceTypeName,
    string NonNullSourceTypeName,
    string NonNullSourceName,
    string DestinationTypeName,
    string DestinationRuntimeTypeName,
    string MaybeNullDestinationTypeName,
    string NonNullDestinationTypeName,
    string ResultLocalName,
    MappingAnalysisContext AnalysisContext,
    bool SourceCanBeNull,
    bool SourceIsNullableValue,
    bool DestinationCanBeNull,
    string? CreateDirectExpression,
    string? UpdateDirectExpression,
    TypeMapperFactoryMappingModel? CreateFactory,
    TypeMapperConstructorMappingModel? CreateConstructor,
    TypeMapperUpdateKind UpdateKind,
    ImmutableArray<TypeMapperMemberMappingModel> CreateMemberMappings,
    ImmutableArray<TypeMapperMemberMappingModel> CreatePostMemberMappings,
    ImmutableArray<TypeMapperMemberMappingModel> UpdateMemberMappings,
    TypeMapperControlFlowMappingModel? ControlFlow = null,
    TypeMapperManualMappingModel? ManualMapping = null,
    MappingFailureObservation? CreateFailure = null,
    MappingFailureObservation? UpdateFailure = null,
    MappingFailureObservation? CreateOperationFailure = null,
    MappingFailureObservation? UpdateOperationFailure = null,
    MappingFailureObservation? Failure = null,
    TypeMapperMemberControlFlowNode? PostMemberControlFlow = null,
    ConstructorPlanningObservation? ConstructorObservation = null,
    DeclarativeBranchCoverage? ConstructionCoverage = null,
    MemberPlanningObservation? MemberObservation = null,
    ImmutableArray<ConventionReadableMember> SourceMembers = default,
    ImmutableArray<IncludedSourceScope> IncludedSourceScopes = default,
    ImmutableArray<ISymbol> IncludedSourcePathMembers = default,
    ImmutableArray<IncludeMembersIssueObservation> IncludeMembersIssues =
        default,
    ImmutableArray<NestedMappingObservation> NestedObservations = default,
    CompletenessPlanningObservation? CompletenessObservation = null,
    ImmutableArray<StructuredTerminalObservation> StructuredTerminals =
        default,
    ImmutableArray<TypeMapperDerivedMappingModel> DerivedMappings = default,
    EffectiveMappingSettings EffectiveSettings = default,
    string? TryCreatePolymorphicMethodName = null,
    string? TryUpdatePolymorphicMethodName = null,
    string? CreateImplMethodName = null,
    string? UpdateImplMethodName = null,
    bool CreateImplUsesOperation = false,
    ImmutableArray<string> HelperMethodDeclarations = default,
    ImmutableArray<TransferredWarningSuppression> TransferredWarningSuppressions = default,
    bool RequiresUnsafeContext = false,
    TypeMapperTupleReconstructionModel? CreateTupleReconstruction = null,
    MappingExecutionPathSet? KnownExecutionPath = null,
    ImmutableArray<string> SharedConstructionMethodDeclarations = default
)
{
    public string InterfaceTypeName =>
        $"global::Morphant.ITypeMapper<{SourceTypeName}, {DestinationTypeName}>";
}

internal readonly record struct TypeMapperDerivedMappingModel
(
    string SourceTypeName,
    string SourceRuntimeTypeName,
    string SourceMatchTypeName,
    string DestinationTypeName,
    string MaybeNullDestinationTypeName,
    string DestinationRuntimeTypeName,
    string DestinationMatchTypeName,
    bool? DestinationCanBeNull,
    bool DestinationMatchesBase,
    ImmutableArray<int> MoreSpecificMappingIndexes,
    string? AmbiguityMatchName
);

internal readonly record struct TypeMapperManualMappingModel
(
    string? HelperMethodName,
    ConvertConfigurationForm Form
);

internal readonly record struct TypeMapperFactoryMappingModel
(
    string ValueExpression,
    string DestinationLocalName,
    string? NullableValueLocalName,
    bool DestinationRequiresNullForgivingOperator,
    bool RequiresNullGuard = false
);

internal readonly record struct TypeMapperConstructorMappingModel
(
    string ConstructedTypeName,
    ImmutableArray<TypeMapperConstructorArgumentMappingModel> Arguments,
    ImmutableArray<TypeMapperLocalValueModel> ValueLocals = default,
    TypeMapperTupleConstructionModel? TupleConstruction = null,
    bool DeferTupleConstruction = false,
    string ConstructionKeyword = "new ",
    bool EmitTupleAsStatement = false
);

internal readonly record struct TypeMapperTupleConstructionModel
(
    BclTupleKind Kind,
    ImmutableArray<string> ElementTypeNames,
    ImmutableArray<string?> ElementNames
);

internal readonly record struct TypeMapperTupleReconstructionModel
(
    TypeMapperTupleConstructionModel Construction,
    ImmutableArray<TypeMapperTupleElementModel> Elements
);

internal readonly record struct TypeMapperTupleElementModel
(
    string Name,
    string AccessPath,
    string? InitialValueExpression = null
);

internal enum TypeMapperUpdateKind
{
    Unsupported,
    Reference,
    Value,
    NullableValue
}

internal readonly record struct TypeMapperConstructorArgumentMappingModel
(
    string ParameterName,
    string SourceMemberName,
    string? ValueLocalName,
    string? ExplicitValueExpression = null,
    ConventionSourceValueExpressionModel? ConventionValueExpression = null,
    ConventionSourceValueExpressionModel? ConventionProbeValueExpression =
        null,
    string? ValueLocalTypeName = null,
    string? TargetTypeName = null,
    TypeMapperDependencyExpressionModel? DependencyExpression = null,
    ImmutableArray<TypeMapperLocalValueModel> EvaluationLocals = default,
    IParameterSymbol? ParameterSymbol = null,
    ISymbol? SourceMemberSymbol = null,
    SyntaxNode? RuleOriginNode = null,
    ConstructorParameterRuleOrigin? RuleOrigin = null,
    int TupleElementOrdinal = 0,
    int DeclarativeOrder = 0,
    ImmutableArray<ISymbol> SourcePathMembers = default,
    string? MemberValueTypeName = null,
    string? ArgumentCastTypeName = null,
    bool IsEvaluationOnly = false,
    bool HasGeneratedDestination = false
);

internal readonly record struct TypeMapperMemberMappingModel
(
    string SourceMemberName,
    string DestinationMemberName,
    bool IsRequired,
    string? SourceValueLocalName,
    string? ExplicitValueExpression = null,
    string? ExplicitValueTypeName = null,
    string? ValueLocalName = null,
    bool RequiresPreviousDestinationValueLocal = false,
    bool IsResultDependent = false,
    ConventionSourceValueExpressionModel? ConventionValueExpression = null,
    TypeMapperDependencyExpressionModel? DependencyExpression = null,
    ImmutableArray<TypeMapperLocalValueModel> EvaluationLocals = default,
    ImmutableArray<TypeMapperLocalValueModel> InvocationArgumentLocals =
        default,
    string? DestinationAccessPath = null,
    bool HasGeneratedDestination = false,
    bool UsesPreparedDestination = false,
    string? WarningOrigin = null
);

internal sealed record TypeMapperControlFlowMappingModel
(
    TypeMapperControlFlowNode CreateRoot,
    TypeMapperControlFlowNode UpdateRoot
);

internal readonly record struct TypeMapperLocalValueModel
(
    string DeclarationType,
    string Name,
    string ValueExpression,
    bool IsConst,
    bool IsSynthetic = false,
    TypeMapperDependencyExpressionModel? DependencyExpression = null,
    string? DeclaredValueKey = null,
    string? StoredValueTypeName = null,
    string? WarningOrigin = null
);

internal enum EvaluationKind { Statement, Condition, ReadOnlyUpdate }

internal sealed record TypeMapperControlFlowNode
(
    ImmutableArray<TypeMapperLocalValueModel> Locals,
    string? Condition,
    TypeMapperControlFlowNode? WhenTrue,
    TypeMapperControlFlowNode? WhenFalse,
    TypeMapperMappingModel? Leaf,
    string? ThrowExpression,
    string? SwitchExpression = null,
    ImmutableArray<TypeMapperSwitchSectionModel> SwitchSections = default,
    TypeMapperControlFlowNode? SwitchContinuation = null,
    bool SwitchRequiresFallback = false,
    bool SwitchCanPassUnmatchedValue = true,
    string? EvaluationExpression = null,
    TypeMapperControlFlowNode? EvaluationContinuation = null,
    TypeMapperDependencyExpressionModel? ConditionDependency = null,
    TypeMapperDependencyExpressionModel? ThrowDependency = null,
    TypeMapperDependencyExpressionModel? SwitchDependency = null,
    TypeMapperDependencyExpressionModel? EvaluationDependency = null,
    bool ThrowUsesCurrentMappingOperation = false,
    EvaluationKind EvaluationKind = EvaluationKind.Statement,
    string? BooleanDiscardMarker = null,
    bool ConditionIsBoolean = false,
    bool IsOperationDispatch = false,
    MemberPlanningObservation? ThrowMemberObservation = null
);

internal readonly record struct TypeMapperMemberControlFlowLeafModel(
    ImmutableArray<TypeMapperMemberMappingModel> MemberMappings,
    MappingFailureObservation? Failure,
    MemberPlanningObservation? MemberObservation);

internal readonly record struct TypeMapperSwitchSectionModel
(
    ImmutableArray<string> Labels,
    TypeMapperControlFlowNode Branch
);

internal sealed record TypeMapperMemberControlFlowNode
(
    ImmutableArray<TypeMapperLocalValueModel> Locals,
    string? Condition,
    TypeMapperMemberControlFlowNode? WhenTrue,
    TypeMapperMemberControlFlowNode? WhenFalse,
    ImmutableArray<TypeMapperMemberMappingModel> MemberMappings,
    string? ThrowExpression,
    MappingFailureObservation? Failure = null,
    string? SwitchExpression = null,
    ImmutableArray<TypeMapperMemberSwitchSectionModel> SwitchSections =
        default,
    TypeMapperMemberControlFlowNode? SwitchContinuation = null,
    bool SwitchRequiresFallback = false,
    bool SwitchCanPassUnmatchedValue = true,
    string? EvaluationExpression = null,
    TypeMapperMemberControlFlowNode? EvaluationContinuation = null,
    TypeMapperDependencyExpressionModel? ConditionDependency = null,
    TypeMapperDependencyExpressionModel? ThrowDependency = null,
    TypeMapperDependencyExpressionModel? SwitchDependency = null,
    TypeMapperDependencyExpressionModel? EvaluationDependency = null,
    bool ThrowUsesCurrentMappingOperation = false,
    MemberPlanningObservation? MemberObservation = null,
    EvaluationKind EvaluationKind = EvaluationKind.Statement,
    string? BooleanDiscardMarker = null
);

internal readonly record struct TypeMapperMemberSwitchSectionModel
(
    ImmutableArray<string> Labels,
    TypeMapperMemberControlFlowNode Branch
);

internal sealed record TypeMapperDependencyExpressionModel
(
    TypeMapperDependencyExpressionNodeModel Root
)
{
    public string Render() => Root.Render();
}

internal sealed record TypeMapperDependencyExpressionNodeModel
(
    string Key,
    string ValueTypeName,
    bool CanMaterialize,
    string ExpressionTemplate,
    ImmutableArray<TypeMapperDependencyExpressionChildModel> Children,
    bool HasGeneratedDestination = false
)
{
    public string Render()
    {
        var result = ExpressionTemplate;

        foreach (var child in Children)
        {
            result = result.Replace(
                child.Placeholder,
                child.Node.Render());
        }

        return result;
    }
}

internal readonly record struct TypeMapperDependencyExpressionChildModel
(
    string Placeholder,
    TypeMapperDependencyExpressionNodeModel Node
);

internal readonly record struct TypeMapperRewrittenDependencyExpression
(
    string Expression,
    TypeMapperDependencyExpressionModel? DependencyExpression
);
