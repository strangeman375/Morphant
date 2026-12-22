using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Morphant.Generator.MapperDeclaration;
using Morphant.Generator.MappingPair;
using Morphant.Generator.PairConfiguration;
using Morphant.Generator.Settings;

namespace Morphant.Generator.TypeMapperGeneration;

// Keep symbols and semantic queries inside the owning mapper's compilation.
// The existing diagnostic aggregation joins exact pairs by CLR identity.
internal sealed record NestedMappingContracts(
    string Mapper,
    ImmutableArray<NestedMapperBase> Bases,
    ImmutableArray<NestedPairContract> Pairs,
    ImmutableArray<NestedCall> Calls)
{
    public bool Equals(NestedMappingContracts? other) =>
        other is not null && Mapper == other.Mapper &&
        Pairs.SequenceEqual(other.Pairs) && Calls.SequenceEqual(other.Calls) &&
        Bases.SequenceEqual(other.Bases);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Mapper);

    public static NestedMappingContracts Build(
        TypeMapperModel model,
        MapperPairConfigurationModel configuration,
        CancellationToken cancellationToken)
    {
        var mapper = configuration.Declaration.MapperType;
        var pairs = ImmutableArray.CreateBuilder<NestedPairContract>();
        var calls = ImmutableArray.CreateBuilder<NestedCall>();
        foreach (var mapping in model.Mappings)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var identity = mapping.AnalysisContext.Identity;
            var key = new MappingPairKey(identity.Source.Key, identity.Destination.Key);
            pairs.Add(new NestedPairContract(key, mapping.EffectiveSettings,
                NameLocation(mapping.AnalysisContext.Registration.Syntax), mapping.Failure is null,
                mapping.ManualMapping is not null, mapping.CompletenessObservation?.OnlyCreationValues == true));

            if (mapping.CompletenessObservation is not { NestedCalls.IsDefaultOrEmpty: false } observation ||
                mapping.Failure is not null)
                continue;

            foreach (var call in observation.NestedCalls)
            {
                if (call.InferredSourceType is not { } source ||
                    call.InferredDestinationType is not { } destination ||
                    call.Operation is not { } operation)
                    continue;

                var target = MappingPairKey.Create(source, destination);
                NestedTemplate? template = null;
                if (configuration.ConnectedTemplates?.TryGetValue(target, out var origin) == true)
                {
                    template = new NestedTemplate(
                        SymbolNameHelper.GetFullMetadataName(origin.DeclaringMapperType.OriginalDefinition),
                        NameLocation(origin.DeclaredRegistration.Syntax));
                }

                calls.Add(new NestedCall(key, target, MapperContractDisplay.Create(source, destination),
                    operation, NameLocation(call.Producer), template,
                    call.SourceMayBeNull && call.DestinationOrigin != NestedDestinationOrigin.ReadOnlyProxy &&
                    call.TargetType is { IsReferenceType: true, NullableAnnotation: NullableAnnotation.NotAnnotated },
                    call.DestinationMayBeNull,
                    (call.Paths & MappingExecutionPathSet.Create) != 0 &&
                    call.DestinationOrigin == NestedDestinationOrigin.GeneratedCurrent &&
                    call.TargetSymbol is IPropertySymbol or IFieldSymbol));
            }
        }

        var hierarchy = ImmutableArray.CreateBuilder<NestedMapperBase>();
        for (var parent = mapper.BaseType; parent is not null &&
             SymbolEqualityComparer.Default.Equals(parent.ContainingAssembly, mapper.ContainingAssembly);
             parent = parent.BaseType)
        {
            hierarchy.Add(NestedMapperBase.Create(parent));
        }

        return new NestedMappingContracts(SymbolNameHelper.GetFullMetadataName(mapper.OriginalDefinition),
            hierarchy.ToImmutable(), pairs.ToImmutable(), calls.ToImmutable());
    }

    private static NestedSite NameLocation(InvocationExpressionSyntax invocation) =>
        new(invocation.Expression switch
        {
            SimpleNameSyntax name => name.Identifier.GetLocation(),
            MemberAccessExpressionSyntax access => access.Name.Identifier.GetLocation(),
            _ => invocation.GetLocation()
        });

    public static IEnumerable<Diagnostic> Diagnose(
        ImmutableArray<TypeMapperGenerationInput> inputs, CancellationToken cancellationToken)
    {
        if (!inputs.Any(static input => !input.Contracts.Calls.IsEmpty))
            yield break;

        var byMapper = new Dictionary<string, NestedMappingContracts>(StringComparer.Ordinal);
        foreach (var input in inputs)
            byMapper[input.Contracts.Mapper] = input.Contracts;

        var seen = new HashSet<(NestedSite, NestedSite, string, string)>();
        foreach (var input in inputs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var mapper = input.Contracts;
            if (mapper.Calls.IsEmpty && mapper.Bases.IsEmpty)
                continue;

            var visible = new Dictionary<MappingPairKey, NestedPairContract>();
            foreach (var pair in mapper.Pairs)
                visible[pair.Key] = pair;
            var local = mapper.Bases.IsEmpty ? null : new HashSet<MappingPairKey>(visible.Keys);
            // Visit nearest bases first. The first implementation wins even
            // when base.Configure was omitted. A hidden caller cannot execute.
            foreach (var parent in mapper.Bases)
            {
                if (!byMapper.TryGetValue(parent.Mapper, out var inherited))
                    continue;

                foreach (var call in inherited.Calls)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var target = parent.Bind(call.Target);
                    if (local!.Contains(target) && !visible.ContainsKey(parent.Bind(call.Caller)) &&
                        Check(visible[target], call) is { } diagnostic)
                        yield return diagnostic;
                }

                foreach (var pair in inherited.Pairs)
                {
                    var key = parent.Bind(pair.Key);
                    if (!visible.ContainsKey(key))
                        visible.Add(key, pair);
                }
            }

            foreach (var call in mapper.Calls)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (visible.TryGetValue(call.Target, out var implementation))
                {
                    if (Check(implementation, call) is { } diagnostic)
                        yield return diagnostic;
                }
                else if (call.Template is { } template && !byMapper.ContainsKey(template.Mapper) &&
                         seen.Add((call.Location, template.Location, "template", call.Contract)))
                {
                    yield return Diagnostic.Create(NestedMappingDiagnosticDescriptors.TemplateOnly,
                        call.Location, [template.Location], properties: null, call.Contract);
                }
            }
        }

        Diagnostic? Check(NestedPairContract pair, NestedCall call)
        {
            if (!pair.Valid || !pair.Settings.IsMappingModeValid)
                return null;

            var create = call.Operation == DeclarativeNestedMapOperation.Create;
            if (!(create ? pair.Settings.SupportsCreate : pair.Settings.SupportsUpdate))
            {
                if (!seen.Add((call.Location, pair.Location, call.Operation.ToString(), call.Contract)))
                    return null;
                return Diagnostic.Create(NestedMappingDiagnosticDescriptors.OperationDisabled,
                    call.Location, [pair.Location], properties: null,
                    call.Operation, call.Contract, pair.Settings.MappingMode);
            }

            var policy = pair.Settings.NullSourceHandling;
            if (!pair.Manual && call.NullableSourceToRequiredTarget &&
                (policy == NullSourceHandlingValue.ReturnNull ||
                 policy == NullSourceHandlingValue.ReturnDestination && (create || call.DestinationMayBeNull)) &&
                seen.Add((call.Location, pair.Location, "null", call.Contract)))
                return Diagnostic.Create(NestedMappingDiagnosticDescriptors.NullableResult,
                    call.Location, [pair.Location], properties: null, call.Operation, call.Contract, policy);

            if (call.UsesPreparedMember && pair.OnlyCreationValues &&
                seen.Add((call.Location, pair.Location, "reuse", call.Contract)))
                return Diagnostic.Create(NestedMappingDiagnosticDescriptors.CreationOnly,
                    call.Location, [pair.Location], properties: null, call.Contract);

            return null;
        }
    }
}

// DiagnosticPipeline rebinds retained locations to the current compilation.
// Recreating a tree with the same sites must not invalidate source requests.
internal readonly record struct NestedSite(Location Location)
{
    public bool Equals(NestedSite other) =>
        Location.SourceSpan == other.Location.SourceSpan &&
        Location.SourceTree?.FilePath == other.Location.SourceTree?.FilePath;

    public override int GetHashCode() => Location.SourceSpan.GetHashCode();

    public static implicit operator Location(NestedSite site) => site.Location;
}

internal sealed record NestedPairContract(
    MappingPairKey Key, EffectiveMappingSettings Settings, NestedSite Location,
    bool Valid, bool Manual, bool OnlyCreationValues);

internal sealed record NestedTemplate(string Mapper, NestedSite Location);

internal sealed record NestedMapperBase(
    string Mapper, ImmutableArray<(string Parameter, string Argument)> Substitutions)
{
    public bool Equals(NestedMapperBase? other) =>
        other is not null && Mapper == other.Mapper && Substitutions.SequenceEqual(other.Substitutions);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Mapper);

    public static NestedMapperBase Create(INamedTypeSymbol parent)
    {
        var name = SymbolNameHelper.GetFullMetadataName(parent.OriginalDefinition);
        var substitutions = parent.IsGenericType
            ? MapperTypeSubstitution.Build(parent.OriginalDefinition, parent)
                .Select(static item => (MappingTypeIdentityPolicy.Create(item.Key).Key,
                    MappingTypeIdentityPolicy.Create(item.Value).Key)).ToImmutableArray()
            : ImmutableArray<(string, string)>.Empty;
        return new NestedMapperBase(name, substitutions);
    }

    public MappingPairKey Bind(MappingPairKey key) => Substitutions.IsDefaultOrEmpty ? key :
        new MappingPairKey(MappingTypeIdentityPolicy.BindKey(key.Source, Substitutions),
            MappingTypeIdentityPolicy.BindKey(key.Destination, Substitutions));
}

internal sealed record NestedCall(
    MappingPairKey Caller, MappingPairKey Target, string Contract,
    DeclarativeNestedMapOperation Operation, NestedSite Location, NestedTemplate? Template,
    bool NullableSourceToRequiredTarget, bool DestinationMayBeNull, bool UsesPreparedMember);
