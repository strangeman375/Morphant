using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Morphant.Generator.UnitTests.TestUtils;

internal sealed class ConventionTypeMapperGeneratorTest
    : CSharpSourceGeneratorTest<
        TestConventionTypeMapperGenerator,
        DefaultVerifier>
{
    private readonly LanguageVersion _languageVersion;

    private ConventionTypeMapperGeneratorTest(
        LanguageVersion languageVersion)
    {
        _languageVersion = languageVersion;
        CompilerDiagnostics = CompilerDiagnostics.Warnings;
        TestState.AdditionalReferences.Add(typeof(TypeMapper).Assembly);
    }

    protected override ParseOptions CreateParseOptions()
    {
        return new CSharpParseOptions(
            _languageVersion,
            DocumentationMode.Diagnose);
    }

    public static Task RunAndAssert(
        LanguageVersion languageVersion,
        string source,
        string expected,
        params DiagnosticResult[] diagnostics)
    {
        return RunAndAssert(
            languageVersion,
            source,
            "Morphant.Generated.TypeMapper.TestMapper__3257fb115d47a54e47a0d30bb8ee81d3.g.cs",
            expected,
            allowUnsafe: false, diagnostics);
    }

    public static Task RunAndAssert(
        LanguageVersion languageVersion,
        string source,
        string hintName,
        string expected)
    {
        return RunAndAssert(
            languageVersion,
            source,
            hintName,
            expected,
            allowUnsafe: false);
    }

    public static Task RunAndAssertUnsafe(
        LanguageVersion languageVersion,
        string source,
        string expected)
    {
        return RunAndAssert(
            languageVersion,
            source,
            "Morphant.Generated.TypeMapper.TestMapper__3257fb115d47a54e47a0d30bb8ee81d3.g.cs",
            expected,
            allowUnsafe: true);
    }

    private static async Task RunAndAssert(
        LanguageVersion languageVersion,
        string source,
        string hintName,
        string expected,
        bool allowUnsafe,
        params DiagnosticResult[] diagnostics)
    {
        var test = new ConventionTypeMapperGeneratorTest(languageVersion)
        {
            TestCode = source
        };

        test.ExpectedDiagnostics.AddRange(diagnostics);
        if (allowUnsafe)
        {
            test.SolutionTransforms.Add((solution, projectId) =>
            {
                var project = solution.GetProject(projectId) ??
                    throw new InvalidOperationException(
                        "The test project is unavailable.");
                var options = project.CompilationOptions as
                    CSharpCompilationOptions ??
                    throw new InvalidOperationException(
                        "C# compilation options are unavailable.");

                return solution.WithProjectCompilationOptions(
                    projectId,
                    options.WithAllowUnsafe(true));
            });
        }

        test.TestState.GeneratedSources.Add(
        (
            typeof(TestConventionTypeMapperGenerator),
            hintName,
            GeneratedSourceText.CreateForGenerator(hintName, expected)
        ));

        await test.RunAsync();
    }

    public static async Task RunAndAssertWithAnalyzerConfig(
        LanguageVersion languageVersion,
        string source,
        string analyzerConfig,
        params (string FileName, string Content)[] expectedSources)
    {
        var test = new ConventionTypeMapperGeneratorTest(languageVersion)
        {
            TestCode = source
        };

        test.TestState.AnalyzerConfigFiles.Add(
        (
            "/.globalconfig",
            analyzerConfig
        ));
        AddExpectedSources(test, expectedSources);

        await test.RunAsync();
    }

    private static void AddExpectedSources(
        ConventionTypeMapperGeneratorTest test,
        IEnumerable<(string FileName, string Content)> expectedSources)
    {
        foreach (var expectedSource in expectedSources)
        {
            test.TestState.GeneratedSources.Add(
            (
                typeof(TestConventionTypeMapperGenerator),
                expectedSource.FileName,
                GeneratedSourceText.CreateForGenerator(expectedSource.FileName, expectedSource.Content)
            ));
        }
    }

}
