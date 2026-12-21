using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Morphant.Generator.TypeMapperGeneration;

// One Members rule writes a local through out and another consumes its value.
// Keep the original order until the actual constructor has been selected.
internal readonly record struct MemberOutDependency(
    SyntaxNode EarlierRule,
    ILocalSymbol Local)
{
    public static void Collect(
        ImmutableArray<MemberRuleObservation>.Builder rules,
        SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (rules.Count < 2 || !rules.Any(rule =>
                rule.OriginNode?.DescendantTokens().Any(token => token.IsKind(SyntaxKind.OutKeyword)) == true))
            return;

        var flows = rules.Select(rule =>
            rule.Origin == MemberRuleOrigin.ExplicitValue &&
            rule.OriginNode is ExpressionSyntax value && value.SyntaxTree == model.SyntaxTree
                ? model.AnalyzeDataFlow(value) : null).ToArray();

        for (var writer = 0; writer < flows.Length; writer++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (flows[writer] is not { Succeeded: true } write) continue;

            foreach (var local in write.WrittenInside.OfType<ILocalSymbol>())
            {
                for (var reader = 0; reader < flows.Length; reader++)
                {
                    if (reader == writer || flows[reader] is not { Succeeded: true } read ||
                        !read.DataFlowsIn.Contains(local, SymbolEqualityComparer.Default))
                        continue;

                    var earlier = rules[Math.Min(writer, reader)];
                    var later = Math.Max(writer, reader);
                    var dependencies = rules[later].OutDependencies;
                    if (dependencies.IsDefault) dependencies = ImmutableArray<MemberOutDependency>.Empty;
                    rules[later] = rules[later] with
                    {
                        OutDependencies = dependencies.Add(new MemberOutDependency(earlier.OriginNode!, local))
                    };
                }
            }
        }
    }

    public static IEnumerable<(MemberRuleObservation Rule, MemberRuleObservation Earlier, ILocalSymbol Local)>
        FindConflicts(MemberPlanningObservation members, TypeMapperConstructorMappingModel constructor)
    {
        // Only arguments supplied by Members move a rule. Explicit arguments
        // with the same name leave both independent member assignments in place.
        foreach (var argument in constructor.Arguments)
        {
            if (argument.MemberValueTypeName is null || argument.RuleOriginNode is null) continue;
            var rule = members.Rules.FirstOrDefault(candidate => candidate.OriginNode == argument.RuleOriginNode);
            if (rule is null || rule.OutDependencies.IsDefaultOrEmpty) continue;

            foreach (var dependency in rule.OutDependencies)
            {
                var earlier = members.Rules.FirstOrDefault(candidate => candidate.OriginNode == dependency.EarlierRule);
                if (earlier is null) continue;
                if (constructor.Arguments.TakeWhile(other => other.RuleOriginNode != argument.RuleOriginNode)
                    .Any(other => other.MemberValueTypeName is not null && other.RuleOriginNode == earlier.OriginNode))
                    continue;

                yield return (rule, earlier, dependency.Local);
            }
        }
    }
}
