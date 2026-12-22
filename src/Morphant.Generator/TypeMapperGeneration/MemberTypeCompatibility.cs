using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Morphant.Generator.MappingPair;

namespace Morphant.Generator.TypeMapperGeneration;

internal enum ConventionConversion : byte
{
    Incompatible,
    NullableWarning,
    Compatible
}

internal static class MemberTypeCompatibility
{
    public static ImmutableArray<ConventionConversion> FindCompatibleCandidates(
        ITypeSymbol sourceType,
        ITypeSymbol destinationType,
        ImmutableArray<MemberTypeCompatibilityCandidate> candidates,
        CSharpCompilation compilation,
        INamedTypeSymbol mapperType,
        CancellationToken cancellationToken)
    {
        if (candidates.IsEmpty)
        {
            return ImmutableArray<ConventionConversion>.Empty;
        }

        var result = new ConventionConversion[candidates.Length];
        var probeCandidates =
            ImmutableArray.CreateBuilder<ProbeCandidate>();

        for (var index = 0;
             index < candidates.Length;
             index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var candidate = candidates[index];
            if (!MappingExpressionCompatibility
                    .HasPotentiallyCompatibleConversion(
                        candidate.SourceType,
                        candidate.DestinationType,
                        compilation) ||
                !PreservesTuplePresentation(
                    candidate.SourceType,
                    candidate.DestinationType))
            {
                continue;
            }

            result[index] = ConventionConversion.Compatible;
            probeCandidates.Add(
                new ProbeCandidate(
                    index,
                    candidate.SourceMemberName,
                    candidate.DestinationMemberName,
                    candidate.CanAssign,
                    candidate.SourceExpression,
                    candidate.UseValueProbe
                        ? candidate.DestinationType.ToDisplayString(
                            SymbolDisplayFormats.FullyQualifiedNullable)
                        : null));
        }

        if (probeCandidates.Count == 0)
        {
            return result.ToImmutableArray();
        }

        var probeTree = BuildProbeTree(
            sourceType,
            destinationType,
            probeCandidates.ToImmutable(),
            mapperType);
        var probeCompilation = compilation
            .WithOptions(
                compilation.Options
                    .WithReportSuppressedDiagnostics(true))
            .AddSyntaxTrees(probeTree);
        var semanticModel =
            probeCompilation.GetSemanticModel(probeTree);
        var assignments = probeTree
            .GetRoot(cancellationToken)
            .DescendantNodes()
            .OfType<AssignmentExpressionSyntax>()
            .ToImmutableArray();

        var diagnostics = semanticModel.GetDiagnostics(
            cancellationToken: cancellationToken);

        for (var index = 0;
             index < probeCandidates.Count;
             index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var assignment = assignments[index];
            var probeConversion = semanticModel.GetConversion(
                assignment.Right,
                cancellationToken);

            if (!probeConversion.IsImplicit || probeConversion.IsDynamic)
            {
                result[probeCandidates[index].CandidateIndex] = ConventionConversion.Incompatible;
            }
            else if (MappingExpressionCompatibility.HasNullableWarning(diagnostics, assignment.Span))
            {
                result[probeCandidates[index].CandidateIndex] = ConventionConversion.NullableWarning;
            }
        }

        return result.ToImmutableArray();
    }

    private static SyntaxTree BuildProbeTree(
        ITypeSymbol sourceType,
        ITypeSymbol destinationType,
        ImmutableArray<ProbeCandidate> candidates,
        INamedTypeSymbol mapperType)
    {
        var sourceTypeName =
            TypeMapperMappingTypePolicy.GetGeneratedTypeName(
                sourceType);
        var destinationTypeName =
            TypeMapperMappingTypePolicy.GetGeneratedTypeName(
                destinationType);

        return MapperProbeSyntax.Build(
            mapperType,
            "Morphant.MemberTypeCompatibilityProbe.g.cs",
            writer =>
            {
                for (var index = 0;
                     index < candidates.Length;
                     index++)
                {
                    if (index > 0)
                    {
                        writer.Line();
                    }

                    var candidate = candidates[index];

                    if (candidate.DestinationValueTypeName is
                            { } destinationValueTypeName)
                    {
                        writer.Line(
                            $"private static void __MorphantTypeCompatibilityProbe{index}(");
                        writer.Indent();
                        writer.Line($"{sourceTypeName} source,");
                        writer.Line($"{destinationValueTypeName} value)");
                        writer.Unindent();
                        writer.Line("{");
                        writer.Indent();
                        writer.Line(
                            "value = " +
                            SourceExpression(candidate, mapperType) + ";");
                        writer.Unindent();
                        writer.Line("}");
                        continue;
                    }

                    if (candidate.CanAssign)
                    {
                        writer.Line(
                            $"private static void __MorphantTypeCompatibilityProbe{index}(");
                        writer.Indent();
                        writer.Line($"{sourceTypeName} source,");
                        writer.Line(
                            $"{destinationTypeName} destination)");
                        writer.Unindent();
                        writer.Line("{");
                        writer.Indent();
                        writer.Line(
                            $"destination.{Identifier(candidate.DestinationMemberName)} = " +
                            SourceExpression(candidate, mapperType) + ";");
                        writer.Unindent();
                        writer.Line("}");
                        continue;
                    }

                    writer.Line(
                        $"private static {destinationTypeName} " +
                        $"__MorphantTypeCompatibilityProbe{index}(");
                    writer.Indent();
                    writer.Line($"{sourceTypeName} source)");
                    writer.Unindent();
                    writer.Line("{");
                    writer.Indent();
                    writer.Line(
                        $"return new {destinationTypeName}()");
                    writer.Line("{");
                    writer.Indent();
                    writer.Line(
                        $"{Identifier(candidate.DestinationMemberName)} = " +
                        SourceExpression(candidate, mapperType));
                    writer.Unindent();
                    writer.Line("};");
                    writer.Unindent();
                    writer.Line("}");
                }
            });
    }

    private static bool PreservesTuplePresentation(
        ITypeSymbol source,
        ITypeSymbol destination)
    {
        return !BclTupleShapePolicy.ContainsTuplePresentation(source) ||
               !BclTupleShapePolicy.ContainsTuplePresentation(destination) ||
               StringComparer.Ordinal.Equals(
                   BclTupleShapePolicy.BuildPresentationKey(source),
                   BclTupleShapePolicy.BuildPresentationKey(destination));
    }

    private static string Identifier(string value)
    {
        return SyntaxFacts.GetKeywordKind(value) !=
                   SyntaxKind.None ||
               SyntaxFacts.GetContextualKeywordKind(value) !=
                   SyntaxKind.None
            ? "@" + value
            : value;
    }

    private static string SourceExpression(
        ProbeCandidate candidate,
        INamedTypeSymbol mapperType)
    {
        var localNames = new GeneratedLocalNameAllocator(
            mapperType,
            "source",
            "destination");

        return candidate.SourceExpression?.Render(localNames) ??
               $"source!.{Identifier(candidate.SourceMemberName)}";
    }

    private readonly record struct ProbeCandidate(
        int CandidateIndex,
        string SourceMemberName,
        string DestinationMemberName,
        bool CanAssign,
        ConventionSourceValueExpressionModel? SourceExpression,
        string? DestinationValueTypeName);
}

internal readonly record struct MemberTypeCompatibilityCandidate(
    string SourceMemberName,
    string DestinationMemberName,
    ITypeSymbol SourceType,
    ITypeSymbol DestinationType,
    bool CanAssign,
    ConventionSourceValueExpressionModel? SourceExpression = null,
    bool UseValueProbe = false);
