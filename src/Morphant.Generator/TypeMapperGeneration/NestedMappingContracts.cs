using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Morphant.Generator.MapperDeclaration;
using Morphant.Generator.PairConfiguration;
using Morphant.Generator.Settings;

namespace Morphant.Generator.TypeMapperGeneration;

// Keep symbols and semantic queries inside the owning mapper's compilation.
// The existing diagnostic aggregation joins exact pairs by CLR identity.
internal sealed record NestedMappingContracts(
    string Mapper,
    ImmutableArray<string> Bases,
    ImmutableArray<NestedPairContract> Pairs,
    ImmutableArray<NestedCall> Calls)
{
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
                var bases = ImmutableArray.CreateBuilder<BasePair>();
                if (!configuration.ConnectedPairs.IsDefaultOrEmpty)
                {
                    foreach (var origin in configuration.ConnectedPairs)
                    {
                        if (MappingPairKey.Create(origin.Registration.SourceType,
                                origin.Registration.DestinationType) != target)
                            continue;

                        bases.Add(new BasePair(
                            SymbolNameHelper.GetFullMetadataName(origin.DeclaringMapperType.OriginalDefinition),
                            MappingPairKey.Create(origin.DeclaredRegistration.SourceType,
                                origin.DeclaredRegistration.DestinationType),
                            origin.DeclaringMapperType.IsAbstract,
                            NameLocation(origin.DeclaredRegistration.Syntax)));
                    }
                }

                calls.Add(new NestedCall(key, target, MapperContractDisplay.Create(source, destination),
                    operation, NameLocation(call.Producer), bases.ToImmutable(),
                    call.SourceMayBeNull && call.DestinationOrigin != NestedDestinationOrigin.ReadOnlyProxy &&
                    call.TargetType is { IsReferenceType: true, NullableAnnotation: NullableAnnotation.NotAnnotated },
                    call.DestinationMayBeNull,
                    (call.Paths & MappingExecutionPathSet.Create) != 0 &&
                    call.DestinationOrigin == NestedDestinationOrigin.GeneratedCurrent &&
                    call.TargetSymbol is IPropertySymbol or IFieldSymbol));
            }
        }

        var hierarchy = ImmutableArray.CreateBuilder<string>();
        for (var parent = mapper.BaseType; parent is not null &&
             SymbolEqualityComparer.Default.Equals(parent.ContainingAssembly, mapper.ContainingAssembly);
             parent = parent.BaseType)
        {
            hierarchy.Add(SymbolNameHelper.GetFullMetadataName(parent.OriginalDefinition));
        }

        return new NestedMappingContracts(SymbolNameHelper.GetFullMetadataName(mapper.OriginalDefinition),
            hierarchy.ToImmutable(), pairs.ToImmutable(), calls.ToImmutable());
    }

    private static Location NameLocation(InvocationExpressionSyntax invocation) =>
        invocation.Expression switch
        {
            SimpleNameSyntax name => name.Identifier.GetLocation(),
            MemberAccessExpressionSyntax access => access.Name.Identifier.GetLocation(),
            _ => invocation.GetLocation()
        };

    public static IEnumerable<Diagnostic> Diagnose(
        ImmutableArray<TypeMapperGenerationInput> inputs, CancellationToken cancellationToken)
    {
        if (!inputs.Any(static input => !input.Contracts.Calls.IsEmpty))
            yield break;

        var byMapper = new Dictionary<string, NestedMappingContracts>(StringComparer.Ordinal);
        var implementations = new Dictionary<(string, MappingPairKey), NestedPairContract>();
        foreach (var input in inputs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            byMapper[input.Contracts.Mapper] = input.Contracts;
            foreach (var pair in input.Contracts.Pairs)
                implementations[(input.Contracts.Mapper, pair.Key)] = pair;
        }

        var seen = new HashSet<(Location, Location, string, string)>();
        foreach (var input in inputs)
        {
            var mapper = input.Contracts;
            foreach (var call in mapper.Calls)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (FindImplementation(mapper, call) is { } implementation)
                {
                    if (Check(implementation, call) is { } error)
                        yield return error;
                }
                else if (call.Connected.FirstOrDefault() is { Abstract: true } template &&
                         !byMapper.ContainsKey(template.Mapper) &&
                         seen.Add((call.Location, template.Location, "template", call.Contract)))
                {
                    yield return Diagnostic.Create(NestedMappingDiagnosticDescriptors.TemplateOnly,
                        call.Location, [template.Location], properties: null, call.Contract);
                }
            }

            // Inherited bodies dispatch against the current instance. Check a
            // changed target only while its caller still comes from that base.
            foreach (var parent in mapper.Bases)
            {
                if (!byMapper.TryGetValue(parent, out var inherited))
                    continue;
                foreach (var call in inherited.Calls)
                {
                    if (implementations.TryGetValue((mapper.Mapper, call.Target), out var replacement) &&
                        !implementations.ContainsKey((mapper.Mapper, call.Caller)) &&
                        !mapper.Bases.TakeWhile(name => name != parent)
                            .Any(name => implementations.ContainsKey((name, call.Caller))) &&
                        Check(replacement, call) is { } error)
                        yield return error;
                }
            }
        }

        NestedPairContract? FindImplementation(NestedMappingContracts mapper, NestedCall call)
        {
            if (implementations.TryGetValue((mapper.Mapper, call.Target), out var local))
                return local;
            foreach (var parent in mapper.Bases)
            {
                var declared = call.Connected.FirstOrDefault(pair => pair.Mapper == parent);
                if (implementations.TryGetValue((parent, declared?.Key ?? call.Target), out var inherited))
                    return inherited;
            }
            return null;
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

internal sealed record NestedPairContract(
    MappingPairKey Key, EffectiveMappingSettings Settings, Location Location,
    bool Valid, bool Manual, bool OnlyCreationValues);

internal sealed record BasePair(string Mapper, MappingPairKey Key, bool Abstract, Location Location);

internal sealed record NestedCall(
    MappingPairKey Caller, MappingPairKey Target, string Contract,
    DeclarativeNestedMapOperation Operation, Location Location, ImmutableArray<BasePair> Connected,
    bool NullableSourceToRequiredTarget, bool DestinationMayBeNull, bool UsesPreparedMember);
