using System.Collections.Immutable;
using Morphant.Generator.ConstructionSurface.ConstructionPlan;

namespace Morphant.Generator.ConstructionSurface.PairConfiguration;

internal sealed record PairConfigurationModel(
    string BuilderTypeName,
    string ReceiverParameter,
    bool HasIncludeMembers,
    string DeclarativeSourceTypeName,
    string ManualSourceTypeName,
    string DestinationTypeName,
    bool DestinationCanBeNull,
    string PreviousDestinationTypeName,
    bool HasStructuredConstruction,
    string ConstructionResultTypeName,
    string? MembersPlanTypeName,
    ImmutableArray<ConstructionTypeParameterModel> TypeParameters)
{
    public ImmutableArray<ObsoleteTypeWarning> ObsoleteWarnings { get; init; } =
        ImmutableArray<ObsoleteTypeWarning>.Empty;
}
