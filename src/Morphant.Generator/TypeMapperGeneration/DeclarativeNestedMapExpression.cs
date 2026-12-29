using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Morphant.Generator.ConstructionSurface;
using Morphant.Generator.MappingPair;

namespace Morphant.Generator.TypeMapperGeneration;

internal static class DeclarativeNestedMapExpression
{
    private const string MapMarkerMetadataName =
        "Morphant.Markers.MapMarker";

    private const string GenericMapMarkerMetadataName =
        "Morphant.Markers.MapMarker`1";

    private const string MemberMarkerMetadataName =
        "Morphant.Members.Member`1";

    public static bool TryBuild(
        ExpressionSyntax expression,
        ITypeSymbol? targetType,
        DeclarativeNestedMapTargetContext? targetContext,
        DeclarativeNestedMapUsageRegistry usageRegistry,
        IParameterSymbol sourceParameter,
        string? resultName,
        SemanticModel semanticModel,
        INamedTypeSymbol mapperType,
        CancellationToken cancellationToken,
        out IReadOnlyDictionary<
            InvocationExpressionSyntax,
            TypeMapperNestedMapExpressionModel> mappings)
    {
        var result = new Dictionary<
            InvocationExpressionSyntax,
            TypeMapperNestedMapExpressionModel>(
            InvocationReferenceComparer.Instance);
        var semanticMapperType = semanticModel.Compilation
                .GetTypeByMetadataName(
                    SymbolNameHelper.GetFullMetadataName(mapperType)) ??
            mapperType;
        var mapperTypeSubstitutions =
            MapperTypeSubstitution.BuildForHierarchy(
                semanticMapperType);
        var effectiveTargetType = targetType is null
            ? null
            : MapperTypeSubstitution.Substitute(
                targetType,
                mapperTypeSubstitutions,
                semanticModel.Compilation);
        DeclarativeNestedMapTargetContext? effectiveTargetContext =
            targetContext is { } context
                ? context with
                {
                    Type = MapperTypeSubstitution.Substitute(
                        context.Type,
                        mapperTypeSubstitutions,
                        semanticModel.Compilation),
                    CurrentDestinationType =
                        context.CurrentDestinationType is { } currentType
                            ? MapperTypeSubstitution.Substitute(
                                currentType,
                                mapperTypeSubstitutions,
                                semanticModel.Compilation)
                            : null
                }
                : null;

        foreach (var invocation in expression
                     .DescendantNodesAndSelf()
                     .OfType<InvocationExpressionSyntax>())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!TryGetMapMethod(
                    invocation,
                    semanticModel,
                    cancellationToken,
                    out var method))
            {
                continue;
            }

            if (!DeclarativeIntrinsic.HasSupportedTerminalPlacement(
                    expression,
                    invocation,
                    semanticModel,
                    cancellationToken) ||
                invocation.Ancestors()
                .OfType<InvocationExpressionSyntax>()
                .Any(ancestor =>
                    expression.Span.Contains(ancestor.Span) &&
                    TryGetMapMethod(
                        ancestor,
                        semanticModel,
                        cancellationToken,
                        out _)) ||
                !TryBuildMapping(
                    invocation,
                    expression,
                    method,
                    effectiveTargetType,
                    effectiveTargetContext,
                    usageRegistry,
                    sourceParameter,
                    resultName,
                    semanticModel,
                    mapperType,
                    mapperTypeSubstitutions,
                    cancellationToken,
                    out var mapping))
            {
                foreach (var observation in
                         BuildFailedObservations(
                        invocation,
                        expression,
                        method,
                        effectiveTargetType,
                        effectiveTargetContext,
                        usageRegistry,
                        sourceParameter,
                        resultName,
                        semanticModel,
                        mapperType,
                        mapperTypeSubstitutions,
                        cancellationToken))
                {
                    usageRegistry.Observe(observation);
                }

                mappings = ImmutableDictionary<
                    InvocationExpressionSyntax,
                    TypeMapperNestedMapExpressionModel>.Empty;
                return false;
            }

            result.Add(invocation, mapping);
        }

        var expressionType = semanticModel.GetTypeInfo(
                expression,
                cancellationToken)
            .Type;

        if (TryGetMarkerDestinationType(
                expressionType,
                out var markerDestination))
        {
            markerDestination = MapperTypeSubstitution.Substitute(
                markerDestination,
                mapperTypeSubstitutions,
                semanticModel.Compilation);

            if (effectiveTargetType is not null &&
                !HasWarningFreeImplicitConversion(
                    markerDestination,
                    effectiveTargetType,
                    semanticModel.Compilation,
                    mapperType,
                    cancellationToken))
            {
                mappings = ImmutableDictionary<
                    InvocationExpressionSyntax,
                    TypeMapperNestedMapExpressionModel>.Empty;
                return false;
            }
        }
        else if (IsNonGenericMapMarker(expressionType) &&
                 targetType is null &&
                 !result.Keys.Any(invocation =>
                     UnwrapParentheses(expression).Span.Equals(
                         invocation.Span)))
        {
            mappings = ImmutableDictionary<
                InvocationExpressionSyntax,
                TypeMapperNestedMapExpressionModel>.Empty;
            return false;
        }

        mappings = result;
        return true;
    }

    public static ITypeSymbol? GetEffectiveType(
        IOperation operation,
        ITypeSymbol? fallbackType,
        IReadOnlyDictionary<
            InvocationExpressionSyntax,
            TypeMapperNestedMapExpressionModel> mappings)
    {
        if (operation.Syntax is InvocationExpressionSyntax invocation &&
            mappings.TryGetValue(invocation, out var mapping))
        {
            return mapping.DestinationType;
        }

        if (DeclarativeIntrinsic.GetEffectiveValueType(operation) is
            { } valueType)
        {
            return valueType;
        }

        if (TryGetMarkerDestinationType(
                operation.Type,
                out var markerDestination))
        {
            return markerDestination;
        }

        if (IsNonGenericMapMarker(operation.Type))
        {
            return fallbackType;
        }

        return operation.Type ?? fallbackType;
    }

    public static bool TryGetMarkerDestinationType(
        ITypeSymbol? type,
        out ITypeSymbol destinationType)
    {
        if (type is INamedTypeSymbol
            {
                TypeArguments.Length: 1
            } namedType &&
            StringComparer.Ordinal.Equals(
                SymbolNameHelper.GetFullMetadataName(
                    namedType.OriginalDefinition),
                GenericMapMarkerMetadataName))
        {
            destinationType = namedType.TypeArguments[0]
                .WithNullableAnnotation(
                    namedType.TypeArgumentNullableAnnotations[0]);
            return true;
        }

        destinationType = null!;
        return false;
    }

    public static bool IsMapMarkerType(ITypeSymbol? type)
    {
        return TryGetMarkerDestinationType(type, out _) ||
               IsNonGenericMapMarker(type);
    }

    private static bool TryGetMemberMarkerDestinationType(
        ITypeSymbol? type,
        out ITypeSymbol destinationType)
    {
        if (type is INamedTypeSymbol
            {
                TypeArguments.Length: 1
            } namedType &&
            StringComparer.Ordinal.Equals(
                SymbolNameHelper.GetFullMetadataName(
                    namedType.OriginalDefinition),
                MemberMarkerMetadataName))
        {
            destinationType = namedType.TypeArguments[0]
                .WithNullableAnnotation(
                    namedType.TypeArgumentNullableAnnotations[0]);
            return true;
        }

        destinationType = null!;
        return false;
    }

    public static bool IsReadOnlyMemberUpdateStatement(
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        expression = UnwrapParentheses(expression);

        if (expression is not InvocationExpressionSyntax invocation ||
            !TryGetMapMethod(
                invocation,
                semanticModel,
                cancellationToken,
                out var method) ||
            method.Name != "Update" ||
            semanticModel.GetOperation(
                invocation,
                cancellationToken) is not IInvocationOperation operation)
        {
            return false;
        }

        return TryBuildReadOnlyMemberUpdateTarget(
            invocation,
            operation,
            resultName: "result",
            semanticModel,
            cancellationToken,
            out _);
    }

    public static bool IsNestedUpdateStatement(
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        expression = UnwrapParentheses(expression);

        return expression is InvocationExpressionSyntax invocation &&
               invocation.Parent is ExpressionStatementSyntax &&
               TryGetMapMethod(
                   invocation,
                   semanticModel,
                   cancellationToken,
                   out var method) &&
               method.Name == "Update";
    }

    // A suppression expression can make Roslyn associate an argument
    // operation with its operand. Keep the complete syntax for flow analysis.
    internal static ArgumentSyntax? FindArgument(IInvocationOperation? operation, string parameter) =>
        operation?.Arguments.FirstOrDefault(argument => argument.Parameter?.Name == parameter)?
            .Syntax.FirstAncestorOrSelf<ArgumentSyntax>();

    private static bool TryBuildMapping(
        InvocationExpressionSyntax invocation,
        SyntaxNode terminalTarget,
        IMethodSymbol method,
        ITypeSymbol? targetType,
        DeclarativeNestedMapTargetContext? targetContext,
        DeclarativeNestedMapUsageRegistry usageRegistry,
        IParameterSymbol sourceParameter,
        string? resultName,
        SemanticModel semanticModel,
        INamedTypeSymbol mapperType,
        IReadOnlyDictionary<ITypeParameterSymbol, ITypeSymbol>
            mapperTypeSubstitutions,
        CancellationToken cancellationToken,
        out TypeMapperNestedMapExpressionModel mapping)
    {
        var operation = semanticModel.GetOperation(
            invocation,
            cancellationToken) as IInvocationOperation;

        if (operation is null ||
            !TryGetOperation(method, targetContext, out var nestedOperation))
        {
            mapping = default;
            return false;
        }

        var sourceArgument = FindArgument(operation, "source");
        ITypeSymbol? sourceType;
        var sourceMayBeNull = false;
        ConventionReadableMember? inferredSourceMember = null;

        if (sourceArgument is not null)
        {
            var sourceTypeInfo = semanticModel.GetTypeInfo(
                sourceArgument.Expression,
                cancellationToken);
            sourceMayBeNull = sourceTypeInfo.Nullability.FlowState == NullableFlowState.MaybeNull;
            sourceType = sourceArgument.Expression.IsKind(
                    SyntaxKind.DefaultLiteralExpression)
                ? null
                : sourceTypeInfo.Type?.WithNullableAnnotation(
                    sourceTypeInfo.Nullability.Annotation);
        }
        else if (method.Name == "Map" &&
                 targetContext is { } inferredTarget &&
                 TryFindInferredSourceMember(
                     inferredTarget.SourceMemberName,
                     sourceParameter,
                     semanticModel,
                     mapperType,
                     cancellationToken) is { } sourceMember)
        {
            sourceType = sourceMember.Type;
            inferredSourceMember = sourceMember;
            if (targetType is { IsReferenceType: true, NullableAnnotation: NullableAnnotation.NotAnnotated } &&
                MayReadNull(sourceType, sourceMember.ReadNullability))
            {
                // Map() has no bound source expression. Ask the compiler about
                // the inferred read at the marker, including any enclosing guard.
                var read = SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression,
                    SyntaxFactory.IdentifierName(sourceParameter.Name), SyntaxFactory.IdentifierName(sourceMember.Name));
                sourceMayBeNull = semanticModel.GetSpeculativeTypeInfo(invocation.SpanStart, read,
                    SpeculativeBindingOption.BindAsExpression).Nullability.FlowState != NullableFlowState.NotNull;
            }
        }
        else
        {
            sourceType = null;
        }

        if (sourceType is not null)
        {
            sourceType = MapperTypeSubstitution.Substitute(
                sourceType,
                mapperTypeSubstitutions,
                semanticModel.Compilation);
        }

        if (sourceType is null ||
            !CanUseAsGenericArgument(sourceType))
        {
            mapping = default;
            return false;
        }

        ITypeSymbol? destinationType;
        var readOnlyTarget = default(ReadOnlyMemberUpdateTarget?);

        if (nestedOperation == DeclarativeNestedMapOperation.Update &&
            TryBuildReadOnlyMemberUpdateTarget(
                invocation,
                operation,
                resultName,
                semanticModel,
                cancellationToken,
                out var resolvedReadOnlyTarget))
        {
            readOnlyTarget = resolvedReadOnlyTarget with
            {
                MemberType = MapperTypeSubstitution.Substitute(
                    resolvedReadOnlyTarget.MemberType,
                    mapperTypeSubstitutions,
                    semanticModel.Compilation)
            };
        }

        if (method.IsGenericMethod && method.TypeArguments.Length == 1)
        {
            destinationType = method.TypeArguments[0]
                .WithNullableAnnotation(
                    method.TypeArgumentNullableAnnotations[0]);
        }
        else if (readOnlyTarget is { } inferredReadOnlyTarget)
        {
            destinationType = inferredReadOnlyTarget.MemberType;
        }
        else
        {
            destinationType = targetType;
        }

        if (destinationType is not null)
        {
            destinationType = MapperTypeSubstitution.Substitute(
                destinationType,
                mapperTypeSubstitutions,
                semanticModel.Compilation);
        }

        if (destinationType is null ||
            !CanUseAsGenericArgument(destinationType) ||
            targetType is not null &&
            !HasWarningFreeImplicitConversion(
                destinationType,
                targetType,
                semanticModel.Compilation,
                mapperType,
                cancellationToken) ||
            nestedOperation == DeclarativeNestedMapOperation.Update &&
            readOnlyTarget is null &&
            method.Name == "Update" &&
            !HasCompatibleDestinationArgument(
                operation,
                destinationType,
                semanticModel,
                mapperType,
                mapperTypeSubstitutions,
                cancellationToken))
        {
            mapping = default;
            return false;
        }

        string? generatedDestinationExpression = null;
        ITypeSymbol? generatedDestinationType = null;
        var requiresDestinationCheck = false;
        string? compatibleDestinationName = null;
        string? incompatibleDestinationName = null;

        if (readOnlyTarget is { } readOnly)
        {
            if (!readOnly.MemberType.IsReferenceType ||
                !TryBindRuntimeDestination(
                    readOnly.MemberType,
                    destinationType,
                    semanticModel.Compilation,
                    mapperType,
                    cancellationToken,
                    out requiresDestinationCheck))
            {
                mapping = default;
                return false;
            }

            generatedDestinationExpression = readOnly.Expression;
            generatedDestinationType = readOnly.MemberType;
        }
        else if (nestedOperation == DeclarativeNestedMapOperation.Update &&
                 method.Name == "Map")
        {
            var adaptiveCurrentType = targetContext?
                .CurrentDestinationType ?? targetContext?.Type;

            if (targetContext is not
                    {
                        CurrentDestinationExpression: { } currentDestination
                    } adaptiveTarget ||
                adaptiveCurrentType is null ||
                !TryBindRuntimeDestination(
                    adaptiveCurrentType,
                    destinationType,
                    semanticModel.Compilation,
                    mapperType,
                    cancellationToken,
                    out requiresDestinationCheck) ||
                !usageRegistry.TryRegisterAdaptiveUpdate(
                    invocation,
                    currentDestination,
                    targetContext?.TargetDesignator))
            {
                mapping = default;
                return false;
            }

            generatedDestinationExpression = currentDestination;
            generatedDestinationType = adaptiveCurrentType;

            if (requiresDestinationCheck)
            {
                var targetName = adaptiveTarget.SourceMemberName;
                var targetSuffix = char.ToUpperInvariant(targetName[0]) + targetName.Substring(1);
                compatibleDestinationName = usageRegistry.AllocateGuardName("compatible" + targetSuffix, mapperType);
                incompatibleDestinationName = usageRegistry.AllocateGuardName("incompatible" + targetSuffix, mapperType);
            }
        }

        var explicitDestination = FindArgument(operation, "destination")?.Expression;
        var destinationMayBeNull = false;
        if (sourceMayBeNull && nestedOperation == DeclarativeNestedMapOperation.Update && readOnlyTarget is null)
        {
            destinationMayBeNull = explicitDestination is not null
                ? semanticModel.GetTypeInfo(explicitDestination, cancellationToken).Nullability.FlowState ==
                    NullableFlowState.MaybeNull
                : targetContext?.CurrentDestinationSymbol switch
                {
                    IPropertySymbol property => MayReadNull(property.Type,
                        ConventionMemberMappingPlanner.GetReadNullability(property)),
                    IFieldSymbol field => MayReadNull(field.Type,
                        ConventionMemberMappingPlanner.GetReadNullability(field)),
                    _ => generatedDestinationType?.NullableAnnotation == NullableAnnotation.Annotated
                };
        }

        mapping = new TypeMapperNestedMapExpressionModel(
            sourceType,
            destinationType,
            TypeMapperMappingTypePolicy.GetGeneratedTypeName(sourceType),
            TypeMapperMappingTypePolicy.GetGeneratedTypeName(
                destinationType),
            nestedOperation,
            inferredSourceMember?.Name,
            generatedDestinationExpression,
            readOnlyTarget is not null,
            requiresDestinationCheck
                ? MappingTypeNormalization.NormalizePreviousDestination(
                    destinationType, semanticModel.Compilation)
                : null,
            compatibleDestinationName,
            incompatibleDestinationName,
            new NestedMappingObservation(
                invocation,
                method,
                terminalTarget,
                nestedOperation,
                sourceType,
                destinationType,
                NestedConversionStatus.Compatible,
                readOnlyTarget is not null
                    ? NestedDestinationOrigin.ReadOnlyProxy
                    : generatedDestinationExpression is not null
                        ? NestedDestinationOrigin.GeneratedCurrent
                        : operation.Arguments.Any(argument =>
                            argument.Parameter?.Name == "destination")
                            ? NestedDestinationOrigin.Explicit
                            : NestedDestinationOrigin.None,
                explicitDestination,
                operation.Arguments.FirstOrDefault(argument =>
                        argument.Parameter?.Name == "destination")
                    ?.Value.Type,
                generatedDestinationExpression,
                readOnlyTarget?.Member,
                usageRegistry.GetAdaptiveTargets(invocation),
                usageRegistry.GetAdaptiveTargetDesignators(invocation),
                NestedMappingFailureKind.None,
                sourceArgument?.Expression,
                targetType,
                targetContext?.SourceMemberName,
                targetContext?.TargetSymbol,
                targetContext?.TargetDesignator,
                readOnlyTarget?.MemberType ??
                targetContext?.CurrentDestinationType,
                readOnlyTarget?.Member ??
                targetContext?.CurrentDestinationSymbol,
                GetSourceMapper(invocation, semanticModel, mapperType),
                targetContext?.Paths ?? usageRegistry.Paths,
                sourceMayBeNull,
                destinationMayBeNull,
                inferredSourceMember?.Symbol));
        usageRegistry.Observe(mapping.Observation);
        return true;
    }

    private static ImmutableArray<NestedMappingObservation>
        BuildFailedObservations(
        InvocationExpressionSyntax invocation,
        SyntaxNode terminalTarget,
        IMethodSymbol method,
        ITypeSymbol? targetType,
        DeclarativeNestedMapTargetContext? targetContext,
        DeclarativeNestedMapUsageRegistry usageRegistry,
        IParameterSymbol sourceParameter,
        string? resultName,
        SemanticModel semanticModel,
        INamedTypeSymbol mapperType,
        IReadOnlyDictionary<ITypeParameterSymbol, ITypeSymbol>
            mapperTypeSubstitutions,
        CancellationToken cancellationToken)
    {
        var operation = semanticModel.GetOperation(
            invocation,
            cancellationToken) as IInvocationOperation;
        var sourceArgument = FindArgument(operation, "source");
        var sourceTypeInfo = sourceArgument is null
            ? default
            : semanticModel.GetTypeInfo(
                sourceArgument.Expression,
                cancellationToken);
        var sourceType = sourceArgument?.Expression.IsKind(
                SyntaxKind.DefaultLiteralExpression) == true
            ? null
            : sourceTypeInfo.Type?.WithNullableAnnotation(
                sourceTypeInfo.Nullability.Annotation);

        if (sourceType is null &&
            sourceArgument is null &&
            method.Name == "Map" &&
            targetContext is { } inferredTarget &&
            TryFindInferredSourceMember(
                inferredTarget.SourceMemberName,
                sourceParameter,
                semanticModel,
                mapperType,
                cancellationToken) is { } sourceMember)
        {
            sourceType = sourceMember.Type;
        }

        if (sourceType is not null)
        {
            sourceType = MapperTypeSubstitution.Substitute(
                sourceType,
                mapperTypeSubstitutions,
                semanticModel.Compilation);
        }

        var destinationType = method.IsGenericMethod &&
            method.TypeArguments.Length == 1
                ? method.TypeArguments[0]
                : targetType;
        var nestedOperation = TryGetOperation(
                method,
                targetContext,
                out var resolvedOperation)
            ? resolvedOperation
            : (DeclarativeNestedMapOperation?)null;
        var explicitDestination = FindArgument(operation, "destination")?.Expression;
        var readOnlyTarget = default(ReadOnlyMemberUpdateTarget);
        var hasReadOnlyProxy = operation is not null &&
            TryBuildReadOnlyMemberUpdateTarget(
                invocation,
                operation,
                resultName,
                semanticModel,
                cancellationToken,
                out readOnlyTarget);

        if (destinationType is null &&
            explicitDestination is not null &&
            TryGetMemberMarkerDestinationType(
                semanticModel.GetTypeInfo(
                        explicitDestination,
                        cancellationToken)
                    .Type,
                out var proxyDestinationType))
        {
            destinationType = proxyDestinationType;
        }

        if (destinationType is not null)
        {
            destinationType = MapperTypeSubstitution.Substitute(
                destinationType,
                mapperTypeSubstitutions,
                semanticModel.Compilation);
        }

        var currentDestinationType = hasReadOnlyProxy
            ? readOnlyTarget.MemberType
            : targetContext?.CurrentDestinationType ?? targetContext?.Type;

        if (currentDestinationType is not null)
        {
            currentDestinationType = MapperTypeSubstitution.Substitute(
                currentDestinationType,
                mapperTypeSubstitutions,
                semanticModel.Compilation);
        }

        var resultConversion = destinationType is null
            ? NestedConversionStatus.Unknown
            : targetType is null ||
              HasWarningFreeImplicitConversion(
                  destinationType,
                  targetType,
                  semanticModel.Compilation,
                  mapperType,
                  cancellationToken)
                ? NestedConversionStatus.Compatible
                : NestedConversionStatus.Incompatible;
        var adaptiveTargets = usageRegistry.GetAdaptiveTargets(invocation);
        var standaloneUpdate = method.Name == "Update" &&
            invocation.Parent is ExpressionStatementSyntax;
        var failureKind = ClassifyFailure(
            method,
            sourceArgument,
            sourceType,
            destinationType,
            resultConversion,
            nestedOperation,
            explicitDestination,
            standaloneUpdate,
            hasReadOnlyProxy,
            readOnlyTarget,
            targetContext,
            currentDestinationType,
            adaptiveTargets,
            operation,
            semanticModel,
            mapperType,
            mapperTypeSubstitutions,
            cancellationToken);

        var observation = new NestedMappingObservation(
            invocation,
            method,
            terminalTarget,
            nestedOperation,
            sourceType,
            destinationType,
            resultConversion,
            hasReadOnlyProxy
                ? NestedDestinationOrigin.ReadOnlyProxy
                : explicitDestination is not null
                    ? NestedDestinationOrigin.Explicit
                    : targetContext?.CurrentDestinationExpression is not null
                        ? NestedDestinationOrigin.GeneratedCurrent
                        : NestedDestinationOrigin.None,
            explicitDestination,
            explicitDestination is null
                ? null
                : semanticModel.GetTypeInfo(
                        explicitDestination,
                        cancellationToken)
                    .Type,
            targetContext?.CurrentDestinationExpression,
            hasReadOnlyProxy ? readOnlyTarget.Member : null,
            adaptiveTargets,
            usageRegistry.GetAdaptiveTargetDesignators(invocation),
            failureKind,
            sourceArgument?.Expression,
            targetType,
            targetContext?.SourceMemberName,
            targetContext?.TargetSymbol,
            targetContext?.TargetDesignator,
            currentDestinationType,
            hasReadOnlyProxy
                ? readOnlyTarget.Member
                : targetContext?.CurrentDestinationSymbol,
            GetSourceMapper(invocation, semanticModel, mapperType),
            targetContext?.Paths ?? usageRegistry.Paths);
        var result = ImmutableArray.CreateBuilder<
            NestedMappingObservation>();
        result.Add(observation);

        if (failureKind == NestedMappingFailureKind.ResultIncompatible &&
            nestedOperation == DeclarativeNestedMapOperation.Update &&
            explicitDestination is not null &&
            destinationType is not null &&
            method.Name == "Update")
        {
            var explicitFailure = ClassifyExplicitDestinationFailure(
                explicitDestination,
                destinationType,
                operation,
                semanticModel,
                mapperType,
                mapperTypeSubstitutions,
                cancellationToken);

            if (explicitFailure != NestedMappingFailureKind.None)
            {
                result.Add(observation with
                {
                    FailureKind = explicitFailure
                });
            }
        }

        return result.ToImmutable();
    }

    private static INamedTypeSymbol GetSourceMapper(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        INamedTypeSymbol fallback)
    {
        return semanticModel.GetEnclosingSymbol(invocation.SpanStart)
                   ?.ContainingType ??
               fallback;
    }

    private static NestedMappingFailureKind ClassifyFailure(
        IMethodSymbol method,
        ArgumentSyntax? sourceArgument,
        ITypeSymbol? sourceType,
        ITypeSymbol? destinationType,
        NestedConversionStatus resultConversion,
        DeclarativeNestedMapOperation? operation,
        ExpressionSyntax? explicitDestination,
        bool standaloneUpdate,
        bool hasReadOnlyProxy,
        ReadOnlyMemberUpdateTarget readOnlyTarget,
        DeclarativeNestedMapTargetContext? targetContext,
        ITypeSymbol? currentDestinationType,
        ImmutableArray<string> adaptiveTargets,
        IInvocationOperation? invocationOperation,
        SemanticModel semanticModel,
        INamedTypeSymbol mapperType,
        IReadOnlyDictionary<ITypeParameterSymbol, ITypeSymbol>
            mapperTypeSubstitutions,
        CancellationToken cancellationToken)
    {
        if (sourceType is null)
        {
            return sourceArgument is null && method.Name == "Map"
                ? NestedMappingFailureKind.ParameterlessSourceUnavailable
                : NestedMappingFailureKind.SourceTypeUnknown;
        }

        if (destinationType is null)
        {
            return standaloneUpdate
                ? NestedMappingFailureKind.ReadOnlyProxyInvalid
                : NestedMappingFailureKind.DestinationTypeUnknown;
        }

        if (resultConversion == NestedConversionStatus.Incompatible)
        {
            return NestedMappingFailureKind.ResultIncompatible;
        }

        if (operation != DeclarativeNestedMapOperation.Update)
        {
            return NestedMappingFailureKind.None;
        }

        if (standaloneUpdate && !hasReadOnlyProxy)
        {
            return NestedMappingFailureKind.ReadOnlyProxyInvalid;
        }

        if (hasReadOnlyProxy)
        {
            return !readOnlyTarget.MemberType.IsReferenceType ||
                   !TryBindRuntimeDestination(
                       readOnlyTarget.MemberType,
                       destinationType,
                       semanticModel.Compilation,
                       mapperType,
                       cancellationToken,
                       out _)
                ? NestedMappingFailureKind.AdaptiveCurrentIncompatible
                : NestedMappingFailureKind.None;
        }

        if (explicitDestination is not null && method.Name == "Update")
        {
            return ClassifyExplicitDestinationFailure(
                explicitDestination,
                destinationType,
                invocationOperation,
                semanticModel,
                mapperType,
                mapperTypeSubstitutions,
                cancellationToken);
        }

        if (method.Name != "Map")
        {
            return NestedMappingFailureKind.None;
        }

        if (targetContext?.CurrentDestinationExpression is null)
        {
            return NestedMappingFailureKind.AdaptiveCurrentUnavailable;
        }

        if (currentDestinationType is null ||
            !TryBindRuntimeDestination(
                currentDestinationType,
                destinationType,
                semanticModel.Compilation,
                mapperType,
                cancellationToken,
                out _))
        {
            return NestedMappingFailureKind.AdaptiveCurrentIncompatible;
        }

        return adaptiveTargets.Length > 1
            ? NestedMappingFailureKind.AdaptiveCurrentAmbiguous
            : NestedMappingFailureKind.None;
    }

    private static NestedMappingFailureKind
        ClassifyExplicitDestinationFailure(
            ExpressionSyntax explicitDestination,
            ITypeSymbol destinationType,
            IInvocationOperation? invocationOperation,
            SemanticModel semanticModel,
            INamedTypeSymbol mapperType,
            IReadOnlyDictionary<ITypeParameterSymbol, ITypeSymbol>
                mapperTypeSubstitutions,
            CancellationToken cancellationToken)
    {
        if (explicitDestination.IsKind(SyntaxKind.NullLiteralExpression) &&
            destinationType.IsValueType &&
            destinationType is not INamedTypeSymbol
            {
                OriginalDefinition.SpecialType:
                    SpecialType.System_Nullable_T
            })
        {
            return NestedMappingFailureKind
                .ExplicitNullForNonNullableValue;
        }

        return invocationOperation is null ||
               !HasCompatibleDestinationArgument(
                   invocationOperation,
                   destinationType,
                   semanticModel,
                   mapperType,
                   mapperTypeSubstitutions,
                   cancellationToken)
            ? NestedMappingFailureKind.ExplicitDestinationIncompatible
            : NestedMappingFailureKind.None;
    }

    private static bool HasCompatibleDestinationArgument(
        IInvocationOperation operation,
        ITypeSymbol destinationType,
        SemanticModel semanticModel,
        INamedTypeSymbol mapperType,
        IReadOnlyDictionary<ITypeParameterSymbol, ITypeSymbol>
            mapperTypeSubstitutions,
        CancellationToken cancellationToken)
    {
        if (FindArgument(operation, "destination") is not { } destinationArgument)
        {
            return false;
        }

        var expression = destinationArgument.Expression;
        var literal = UnwrapParentheses(expression);
        while (literal is PostfixUnaryExpressionSyntax suppression &&
               suppression.IsKind(SyntaxKind.SuppressNullableWarningExpression))
            literal = UnwrapParentheses(suppression.Operand);

        if (literal.IsKind(SyntaxKind.DefaultLiteralExpression))
        {
            return true;
        }

        if (literal.IsKind(SyntaxKind.NullLiteralExpression))
        {
            return destinationType.IsReferenceType ||
                   destinationType is INamedTypeSymbol namedType &&
                   namedType.OriginalDefinition.SpecialType ==
                       SpecialType.System_Nullable_T;
        }

        var argumentType = semanticModel.GetTypeInfo(
                expression,
                cancellationToken)
            .Type;

        if (argumentType is null)
        {
            return false;
        }

        argumentType = MapperTypeSubstitution.Substitute(
            argumentType,
            mapperTypeSubstitutions,
            semanticModel.Compilation);

        var inputType = destinationType.IsReferenceType
            ? destinationType.WithNullableAnnotation(
                NullableAnnotation.Annotated)
            : destinationType;

        return HasWarningFreeImplicitConversion(
            argumentType,
            inputType,
            semanticModel.Compilation,
            mapperType,
            cancellationToken);
    }

    private static bool TryGetOperation(
        IMethodSymbol method,
        DeclarativeNestedMapTargetContext? targetContext,
        out DeclarativeNestedMapOperation operation)
    {
        switch (method.Name)
        {
            case "Map" when method.Parameters.Length is 0 or 1 &&
                                 targetContext is { } target:
                operation = target.Operation;
                return true;

            case "Create" when method.Parameters.Length == 1:
                operation = DeclarativeNestedMapOperation.Create;
                return true;

            case "Update" when method.Parameters.Length == 2:
                operation = DeclarativeNestedMapOperation.Update;
                return true;

            default:
                operation = default;
                return false;
        }
    }

    private static bool MayReadNull(ITypeSymbol type, ConventionReadNullability annotations) =>
        annotations == ConventionReadNullability.MaybeNull ||
        annotations != ConventionReadNullability.NotNull &&
        (type.NullableAnnotation == NullableAnnotation.Annotated ||
         type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T);

    private static ConventionReadableMember? TryFindInferredSourceMember(
        string memberName,
        IParameterSymbol sourceParameter,
        SemanticModel semanticModel,
        INamedTypeSymbol mapperType,
        CancellationToken cancellationToken)
    {
        if (semanticModel.Compilation is not
            CSharpCompilation compilation)
        {
            return null;
        }

        var accessibleWithin = compilation.GetTypeByMetadataName(
                SymbolNameHelper.GetFullMetadataName(
                    mapperType.OriginalDefinition)) ??
            mapperType;

        foreach (var member in ConventionMemberMappingPlanner.BuildReadableMembers(
                     sourceParameter.Type,
                     compilation,
                     accessibleWithin,
                     cancellationToken))
        {
            if (StringComparer.Ordinal.Equals(member.Name, memberName))
                return member;
        }

        return null;
    }

    private static bool TryBuildReadOnlyMemberUpdateTarget(
        InvocationExpressionSyntax invocation,
        IInvocationOperation operation,
        string? resultName,
        SemanticModel semanticModel,
        CancellationToken cancellationToken,
        out ReadOnlyMemberUpdateTarget target)
    {
        if (resultName is null ||
            invocation.Parent is not ExpressionStatementSyntax ||
            FindArgument(operation, "destination") is not { } destinationArgument ||
            UnwrapParentheses(destinationArgument.Expression) is not
                MemberAccessExpressionSyntax memberAccess ||
            UnwrapParentheses(memberAccess.Expression) is not
                IdentifierNameSyntax receiver ||
            semanticModel.GetSymbolInfo(
                    receiver,
                    cancellationToken)
                .Symbol is not ILocalSymbol receiverLocal ||
            !IsDeclarativeResultLocal(
                invocation,
                receiverLocal,
                semanticModel,
                cancellationToken) ||
            semanticModel.GetSymbolInfo(
                    memberAccess,
                    cancellationToken)
                .Symbol is not IPropertySymbol
                {
                    GetMethod: not null,
                    Type: INamedTypeSymbol
                    {
                        TypeArguments.Length: 1
                    } memberMarkerType
                } property ||
            (property.SetMethod is not null &&
             !IsGeneratedSystemTupleMemberPlan(
                 invocation,
                 property.ContainingType,
                 semanticModel,
                 cancellationToken)) ||
            !StringComparer.Ordinal.Equals(
                SymbolNameHelper.GetFullMetadataName(
                    memberMarkerType.OriginalDefinition),
                MemberMarkerMetadataName))
        {
            target = default;
            return false;
        }

        var memberType = memberMarkerType.TypeArguments[0]
            .WithNullableAnnotation(
                memberMarkerType.TypeArgumentNullableAnnotations[0]);
        var destinationName = TryGetConfigurationDestination(
                invocation, semanticModel, cancellationToken) is { } destination
            ? GeneratedMemberNaming.GetDestinationName(destination, property.Name)
            : property.Name;
        target = new ReadOnlyMemberUpdateTarget(
            memberType,
            resultName + "." + Identifier(destinationName),
            property);
        return true;
    }

    private static bool IsGeneratedSystemTupleMemberPlan(
        InvocationExpressionSyntax invocation,
        INamedTypeSymbol type,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        return TryGetConfigurationDestination(
                   invocation, semanticModel, cancellationToken) is { } destination &&
               BclTupleShapePolicy.TryCreate(destination) is
                   { Kind: BclTupleKind.SystemTuple } shape &&
               type.Name == "TupleMembers" &&
               type.ContainingNamespace.ToDisplayString() ==
               BclTuplePlanNaming.BuildNamespace(shape, semanticModel.Compilation);
    }

    private static INamedTypeSymbol? TryGetConfigurationDestination(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var lambda = invocation.Ancestors()
            .OfType<LambdaExpressionSyntax>()
            .FirstOrDefault();
        var configuration = lambda?.Ancestors()
            .OfType<InvocationExpressionSyntax>()
            .FirstOrDefault();

        return configuration is not null &&
               semanticModel.GetSymbolInfo(configuration, cancellationToken)
                   .Symbol is IMethodSymbol
                   {
                       ReturnType: INamedTypeSymbol { TypeArguments.Length: 2 } builder
                   } &&
               SymbolNameHelper.GetFullMetadataName(builder.OriginalDefinition) ==
                   MetadataNames.PairMapperBuilder
            ? MappingTypeNormalization.NormalizePreviousDestination(
                builder.TypeArguments[1], semanticModel.Compilation) as INamedTypeSymbol
            : null;
    }

    private static bool IsDeclarativeResultLocal(
        InvocationExpressionSyntax invocation,
        ILocalSymbol local,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var lambda = invocation.Ancestors()
            .OfType<LambdaExpressionSyntax>()
            .FirstOrDefault();
        var resultType = lambda is null
            ? null
            : (semanticModel.GetTypeInfo(
                    lambda,
                    cancellationToken)
                .ConvertedType as INamedTypeSymbol)?
                .DelegateInvokeMethod?
                .ReturnType;

        return resultType is not null &&
               SymbolEqualityComparer.Default.Equals(
                   local.Type,
                   resultType);
    }

    private static bool TryBindRuntimeDestination(
        ITypeSymbol sourceType,
        ITypeSymbol destinationType,
        Compilation compilation,
        INamedTypeSymbol mapperType,
        CancellationToken cancellationToken,
        out bool requiresDestinationCheck)
    {
        requiresDestinationCheck = true;
        if (compilation is not CSharpCompilation csharpCompilation)
        {
            return false;
        }

        // The current slot and the nested result can come from the original
        // compilation and the one augmented with DSL declarations. Inspect
        // both sides of the actual conversion in the same bound probe.
        var model = BindWarningFreeImplicitConversion(
            destinationType,
            sourceType,
            compilation,
            mapperType,
            cancellationToken);
        if (model is not null)
        {
            var declaration = model.SyntaxTree.GetRoot(cancellationToken)
                .DescendantNodes().OfType<MethodDeclarationSyntax>().Single();
            var containment = model.GetConversion(
                declaration.ExpressionBody!.Expression, cancellationToken);
            if (containment.IsImplicit &&
                (containment.IsReference || containment.IsBoxing))
            {
                return true;
            }

            if (containment.IsIdentity || containment.IsNullable)
            {
                // ConvertedType can retain the expression's nullable annotations.
                // The declared return type describes what the slot can actually hold.
                var method = model.GetDeclaredSymbol(declaration, cancellationToken)!;
                var result = method.Parameters[0].Type;
                var slot = method.ReturnType;
                requiresDestinationCheck = !containment.IsIdentity;
                if (requiresDestinationCheck)
                {
                    if (slot is not INamedTypeSymbol
                        { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ||
                        !model.Compilation.ClassifyCommonConversion(
                            nullable.TypeArguments[0], result).IsIdentity)
                    {
                        return false;
                    }

                    slot = nullable.TypeArguments[0];
                }

                // Update accepts a null reference. Nested annotations still
                // apply when reading the current value back into the pair.
                slot = slot.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
                result = result.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
                return SymbolEqualityComparer.IncludeNullability.Equals(slot, result) ||
                    HasWarningFreeImplicitConversion(
                        slot, result, compilation, mapperType, cancellationToken);
            }
        }

        if (sourceType.IsValueType || destinationType.IsValueType)
        {
            return false;
        }

        var usedNames = UserResultMappingPlanner.BuildUsedLocalNames(
            mapperType);
        var methodName = UserResultMappingPlanner.AllocateName(
            "__MorphantBindNestedUpdateDestination",
            usedNames);
        var sourceTypeName =
            TypeMapperMappingTypePolicy.GetGeneratedTypeName(sourceType);
        var destinationTypeName = BuildMaybeNullTypeName(
            destinationType);
        var probeTree = MapperProbeSyntax.Build(
            mapperType,
            "Morphant.NestedUpdateDestinationProbe.g.cs",
            writer =>
            {
                writer.Line($"private {destinationTypeName} {methodName}({sourceTypeName} value) => ({destinationTypeName})value;");
            });
        var diagnostics = csharpCompilation
            .WithOptions(
                csharpCompilation.Options
                    .WithReportSuppressedDiagnostics(true))
            .AddSyntaxTrees(probeTree)
            .GetSemanticModel(probeTree)
            .GetDiagnostics(cancellationToken: cancellationToken);

        return diagnostics.All(diagnostic =>
            diagnostic.DefaultSeverity != DiagnosticSeverity.Error);
    }

    private static string BuildMaybeNullTypeName(ITypeSymbol type)
    {
        var typeName =
            TypeMapperMappingTypePolicy.GetGeneratedTypeName(type);

        if (type is INamedTypeSymbol namedType &&
            namedType.OriginalDefinition.SpecialType ==
                SpecialType.System_Nullable_T)
        {
            return typeName;
        }

        if (type.IsValueType)
        {
            return typeName;
        }

        return TypeMapperMappingTypePolicy.GetGeneratedTypeName(
            type.WithNullableAnnotation(NullableAnnotation.Annotated));
    }

    private static ExpressionSyntax UnwrapParentheses(
        ExpressionSyntax expression)
    {
        while (expression is ParenthesizedExpressionSyntax parenthesized)
        {
            expression = parenthesized.Expression;
        }

        return expression;
    }

    private static bool HasWarningFreeImplicitConversion(
        ITypeSymbol sourceType,
        ITypeSymbol destinationType,
        Compilation compilation,
        INamedTypeSymbol mapperType,
        CancellationToken cancellationToken)
        => BindWarningFreeImplicitConversion(
            sourceType, destinationType, compilation, mapperType, cancellationToken) is not null;

    private static SemanticModel? BindWarningFreeImplicitConversion(
        ITypeSymbol sourceType,
        ITypeSymbol destinationType,
        Compilation compilation,
        INamedTypeSymbol mapperType,
        CancellationToken cancellationToken)
    {
        if (compilation is not CSharpCompilation csharpCompilation)
        {
            return null;
        }

        var usedNames = UserResultMappingPlanner.BuildUsedLocalNames(
            mapperType);
        var methodName = UserResultMappingPlanner.AllocateName(
            "__MorphantBindNestedMapConversion",
            usedNames);
        var sourceTypeName =
            TypeMapperMappingTypePolicy.GetGeneratedTypeName(sourceType);
        var destinationTypeName =
            TypeMapperMappingTypePolicy.GetGeneratedTypeName(
                destinationType);
        var probeTree = MapperProbeSyntax.Build(
            mapperType,
            "Morphant.NestedMapConversionProbe.g.cs",
            writer => writer.Line(
                $"private {destinationTypeName} {methodName}(" +
                $"{sourceTypeName} value) => value;"));
        var probeCompilation = csharpCompilation
            .WithOptions(
                csharpCompilation.Options
                    .WithReportSuppressedDiagnostics(true))
            .AddSyntaxTrees(probeTree);
        var model = probeCompilation.GetSemanticModel(probeTree);
        var diagnostics = model
            .GetDiagnostics(cancellationToken: cancellationToken);

        return diagnostics.Any(diagnostic =>
            diagnostic.Severity is DiagnosticSeverity.Warning or DiagnosticSeverity.Error)
            ? null
            : model;
    }

    private static bool CanUseAsGenericArgument(ITypeSymbol type)
    {
        if (type.TypeKind is
                TypeKind.Error or
                TypeKind.Pointer or
                TypeKind.FunctionPointer ||
            type.SpecialType == SpecialType.System_Void ||
            type.IsRefLikeType)
        {
            return false;
        }

        if (type is IDynamicTypeSymbol or ITypeParameterSymbol)
        {
            return true;
        }

        if (type is IArrayTypeSymbol arrayType)
        {
            return CanUseAsGenericArgument(arrayType.ElementType);
        }

        if (type is not INamedTypeSymbol namedType ||
            namedType.IsAnonymousType ||
            namedType.IsFileLocal ||
            namedType.IsStatic ||
            namedType.IsUnboundGenericType ||
            !namedType.CanBeReferencedByName)
        {
            return false;
        }

        return namedType.TypeArguments.All(typeArgument =>
            CanUseAsGenericArgument(typeArgument));
    }

    private static bool TryGetMapMethod(
        InvocationExpressionSyntax invocation,
        SemanticModel semanticModel,
        CancellationToken cancellationToken,
        out IMethodSymbol method)
    {
        if (!DeclarativeIntrinsic.TryGetKind(
                invocation,
                semanticModel,
                cancellationToken,
                out var kind,
                out _) ||
            kind is not (
                DeclarativeIntrinsicKind.Map or
                DeclarativeIntrinsicKind.Create or
                DeclarativeIntrinsicKind.Update) ||
            semanticModel.GetSymbolInfo(
                    invocation,
                    cancellationToken)
                .Symbol is not IMethodSymbol boundMethod)
        {
            method = null!;
            return false;
        }

        method = boundMethod;
        return true;
    }

    private static bool IsNonGenericMapMarker(ITypeSymbol? type)
    {
        return type is INamedTypeSymbol namedType &&
               StringComparer.Ordinal.Equals(
                   SymbolNameHelper.GetFullMetadataName(
                       namedType.OriginalDefinition),
                   MapMarkerMetadataName);
    }

    private static string Identifier(string value)
    {
        return SyntaxFacts.GetKeywordKind(value) != SyntaxKind.None ||
               SyntaxFacts.GetContextualKeywordKind(value) != SyntaxKind.None
            ? "@" + value
            : value;
    }

    internal sealed class InvocationReferenceComparer
        : IEqualityComparer<InvocationExpressionSyntax>
    {
        public static InvocationReferenceComparer Instance { get; } = new();

        public bool Equals(
            InvocationExpressionSyntax? left,
            InvocationExpressionSyntax? right) =>
            ReferenceEquals(left, right);

        public int GetHashCode(InvocationExpressionSyntax value) =>
            System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value);
    }
}

internal readonly record struct TypeMapperNestedMapExpressionModel
(
    ITypeSymbol SourceType,
    ITypeSymbol DestinationType,
    string SourceTypeName,
    string DestinationTypeName,
    DeclarativeNestedMapOperation Operation,
    string? InferredSourceMemberName,
    string? GeneratedDestinationExpression,
    bool IsReadOnlyUpdate,
    ITypeSymbol? DestinationMatchType,
    string? CompatibleDestinationName,
    string? IncompatibleDestinationName,
    NestedMappingObservation Observation
);

internal enum DeclarativeNestedMapOperation
{
    Create,
    Update
}

internal readonly record struct DeclarativeNestedMapTargetContext(
    ITypeSymbol Type,
    string SourceMemberName,
    DeclarativeNestedMapOperation Operation,
    string? CurrentDestinationExpression,
    ITypeSymbol? CurrentDestinationType,
    ISymbol? TargetSymbol,
    SyntaxNode? TargetDesignator,
    ISymbol? CurrentDestinationSymbol,
    MappingExecutionPathSet Paths);

internal sealed class DeclarativeNestedMapUsageRegistry
{
    private readonly Dictionary<InvocationExpressionSyntax, string>
        _adaptiveUpdateTargets = new(
            DeclarativeNestedMapExpression
                .InvocationReferenceComparer.Instance);
    private readonly Dictionary<InvocationExpressionSyntax, List<string>>
        _adaptiveUpdateTargetUses = new(
            DeclarativeNestedMapExpression
                .InvocationReferenceComparer.Instance);
    private readonly Dictionary<InvocationExpressionSyntax, List<SyntaxNode>>
        _adaptiveUpdateTargetDesignators = new(
            DeclarativeNestedMapExpression
                .InvocationReferenceComparer.Instance);
    private readonly HashSet<string> _usedGuardNames =
        new(StringComparer.Ordinal);
    private readonly List<NestedMappingObservation> _observations = [];

    public DeclarativeNestedMapUsageRegistry(
        MappingExecutionPathSet paths = MappingExecutionPathSet.All)
    {
        Paths = paths;
    }

    public MappingExecutionPathSet Paths { get; }

    public ImmutableArray<NestedMappingObservation> Observations =>
        _observations.ToImmutableArray();

    public void Observe(NestedMappingObservation observation)
    {
        _observations.Add(observation);
    }

    public ImmutableArray<string> GetAdaptiveTargets(
        InvocationExpressionSyntax invocation)
    {
        return _adaptiveUpdateTargetUses.TryGetValue(
            invocation,
            out var targets)
                ? targets.ToImmutableArray()
                : ImmutableArray<string>.Empty;
    }

    public ImmutableArray<SyntaxNode> GetAdaptiveTargetDesignators(
        InvocationExpressionSyntax invocation)
    {
        return _adaptiveUpdateTargetDesignators.TryGetValue(
            invocation,
            out var designators)
                ? designators
                    .OrderBy(static designator =>
                        designator.SyntaxTree.FilePath,
                        StringComparer.Ordinal)
                    .ThenBy(static designator => designator.SpanStart)
                    .ToImmutableArray()
                : ImmutableArray<SyntaxNode>.Empty;
    }

    public bool TryRegisterAdaptiveUpdate(
        InvocationExpressionSyntax invocation,
        string currentDestinationExpression,
        SyntaxNode? targetDesignator)
    {
        if (!_adaptiveUpdateTargetUses.TryGetValue(
                invocation,
                out var targets))
        {
            targets = [];
            _adaptiveUpdateTargetUses.Add(invocation, targets);
        }

        if (!targets.Contains(
                currentDestinationExpression,
                StringComparer.Ordinal))
        {
            targets.Add(currentDestinationExpression);
        }

        if (targetDesignator is not null)
        {
            if (!_adaptiveUpdateTargetDesignators.TryGetValue(
                    invocation,
                    out var designators))
            {
                designators = [];
                _adaptiveUpdateTargetDesignators.Add(
                    invocation,
                    designators);
            }

            if (!designators.Any(existing =>
                    ReferenceEquals(
                        existing.SyntaxTree,
                        targetDesignator.SyntaxTree) &&
                    existing.Span == targetDesignator.Span))
            {
                designators.Add(targetDesignator);
            }
        }

        if (_adaptiveUpdateTargets.TryGetValue(
                invocation,
                out var existingTarget))
        {
            return StringComparer.Ordinal.Equals(
                existingTarget,
                currentDestinationExpression);
        }

        _adaptiveUpdateTargets.Add(
            invocation,
            currentDestinationExpression);
        return true;
    }

    public string AllocateGuardName(
        string preferredName,
        INamedTypeSymbol mapperType)
    {
        if (_usedGuardNames.Count == 0)
        {
            _usedGuardNames.UnionWith(
                UserResultMappingPlanner.BuildUsedLocalNames(mapperType));
        }

        return UserResultMappingPlanner.AllocateName(
            preferredName,
            _usedGuardNames);
    }
}

internal readonly record struct ReadOnlyMemberUpdateTarget(
    ITypeSymbol MemberType,
    string Expression,
    ISymbol Member);
