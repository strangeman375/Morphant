using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Morphant.Analyzers;
using Morphant.Generator.UnitTests.TestUtils;

namespace Morphant.Generator.UnitTests.AnalyzerTests;

internal static class AnalyzerTest
{
    // Match all analyzer, generator and compiler diagnostics at the marked spans.
    public static async Task Verify(string input, MetadataReference? reference = null)
    {
        var expected = new List<(string Id, TextSpan Span)>();
        var removed = 0;
        var source = Regex.Replace(input, @"\{\|(\w+):(.*?)\|\}", match =>
        {
            var text = match.Groups[2].Value;
            expected.Add((match.Groups[1].Value, new TextSpan(match.Index - removed, text.Length)));
            removed += match.Length - text.Length;
            return text;
        });
        var result = GeneratorTestDriver.Run("Consumer", source, LanguageVersion.CSharp9,
            additionalReferences: reference is null ? null : [reference]);
        var diagnostics = await result.OutputCompilation
            .WithAnalyzers([new MorphantAnalyzer()])
            .GetAllDiagnosticsAsync();
        var actual = diagnostics.Concat(result.EffectiveDiagnostics)
            .Where(d => d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning)
            .OrderBy(d => d.Location.SourceSpan.Start).ToArray();

        Assert.That(actual.Select(d => (d.Id, d.Location.SourceSpan)), Is.EqualTo(expected),
            string.Join(Environment.NewLine, actual.Select(d => d.ToString())));
    }
}
