using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Morphant.Analyzers;
using Morphant.Generator.UnitTests.TestUtils;

namespace Morphant.Generator.UnitTests.AnalyzerTests;

[TestFixture]
internal sealed class MapperAttributeTests
{
    [TestCase("First.g.cs")]
    [TestCase("First.cs")]
    public async Task Partial_mappers_report_in_the_user_document_that_declares_the_mapping(string first)
    {
        var result = GeneratorTestDriver.Run("Consumer", [
            new GeneratorTestSourceFile("Repeated.g.cs", """
                internal partial class Inherited : Template { }
                """),
            new GeneratorTestSourceFile(first, """
                internal interface IMarker { }
                internal partial class Missing : IMarker { }
                internal partial class Inherited : IMarker { }
                internal partial class Own : Root { }
                """),
            new GeneratorTestSourceFile("Mappings.cs", """
                using Morphant;
                using Parent = Template;
                internal partial class Missing : TypeMapper
                {
                    protected override void Configure(MapperBuilder b) => b.Map<int, int>();
                }
                internal abstract class Template : TypeMapper
                {
                    protected override void Configure(MapperBuilder b) => b.Map<int, int>();
                }
                internal partial class Inherited : Parent { }
                internal partial class Own
                {
                    protected override void Configure(MapperBuilder b) => b.Map<string, string>();
                }
                """)
        ], LanguageVersion.CSharp9, additionalReferences: [GeneratorTestDriver.CompileReference("Library", """
            using Morphant;
            [MorphantMapper]
            public class Root : TypeMapper
            {
                protected override void Configure(MapperBuilder b) { }
            }
            """)]);

        var compilation = result.OutputCompilation;
        var tree = compilation.SyntaxTrees.Single(t => t.FilePath == "Mappings.cs");
        var build = await compilation.WithAnalyzers([new MorphantAnalyzer()]).GetAllDiagnosticsAsync();
        var editor = await compilation.WithAnalyzers([new MorphantAnalyzer()])
            .GetAnalyzerSemanticDiagnosticsAsync(compilation.GetSemanticModel(tree), null, default);
        foreach (var diagnostics in new[] { build, editor })
        {
            var errors = diagnostics.Where(d => d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning)
                .OrderBy(d => d.Location.SourceSpan.Start).ToArray();
            Assert.That(errors.Select(d => d.Id), Is.EqualTo(new[] { "MORPH0073", "MORPH0073", "MORPH0073" }));
            Assert.That(errors.All(d => d.Location.SourceTree == tree), Is.True);
            Assert.That(errors.Select(d => tree.GetText().ToString(d.Location.SourceSpan)),
                Is.EqualTo(new[] { "Missing", "Inherited", "Configure" }));
        }
    }

    [Test]
    public Task Concrete_mappers_without_a_marked_base_need_an_attribute_once_per_type() =>
        AnalyzerTest.Verify("""
            #nullable enable
            #pragma warning disable CS1591
            using Morphant;
            public abstract class Template<T> : TypeMapper
            {
                protected override void Configure(MapperBuilder b) => b.Map<T, string>();
            }
            public class {|MORPH0073:Concrete|} : Template<int> { }
            public partial class {|MORPH0073:Missing|} : TypeMapper
            {
                protected override void Configure(MapperBuilder b)
                {
                    b.Map<int, int>();
                    b.Map<int, long>();
                }
            }
            public partial class Missing { }
            public class TypeMapperLookalike { }
            public class Ordinary : TypeMapperLookalike { }
            """);

    [Test]
    public Task Only_local_registrations_need_an_attribute_on_an_inheriting_mapper() =>
        AnalyzerTest.Verify("""
            #nullable enable
            #pragma warning disable CS1591
            using Morphant;
            public class S { public int Id { get; set; } }
            public class D { public int Id { get; set; } }
            [MorphantMapper]
            public partial class Root : TypeMapper
            {
                protected override void Configure(MapperBuilder b) => b.Map<S, D>();
            }
            public class Double : Root { }
            public class Forward : Double
            {
                protected override void Configure(MapperBuilder b) => base.Configure(b);
            }
            public abstract class Shared : Forward
            {
                protected override void Configure(MapperBuilder b) => b.Map<S, D>();
            }
            public class Local : Shared
            {
                protected override void {|MORPH0073:Configure|}(MapperBuilder b)
                {
                    base.Configure(b);
                    b.Map<S, D>().Members(s => new() { Id = s.Id });
                    b.Map<D, S>();
                }
            }
            public class Short : Double
            {
                protected override void {|MORPH0073:Configure|}(MapperBuilder b) => b.Map<D, S>();
            }
            public class Unrelated : Root
            {
                protected override void Configure(MapperBuilder b) => Map<int, int>();
                private static void Map<T, U>() { }
            }
            """);

    [Test]
    public Task A_marked_metadata_base_allows_inheritance_but_not_silent_new_registrations() =>
        AnalyzerTest.Verify("""
            #nullable enable
            #pragma warning disable CS1591
            using Morphant;
            public class Child : LibraryMapper<int> { }
            public class Own : Child
            {
                protected override void {|MORPH0073:Configure|}(MapperBuilder b) => b.Map<int, string>();
            }
            """, GeneratorTestDriver.CompileReference("Library", """
                using Morphant;
                [MorphantMapper]
                public class LibraryMapper<T> : TypeMapper
                {
                    protected override void Configure(MapperBuilder b) { }
                }
                """));
}
