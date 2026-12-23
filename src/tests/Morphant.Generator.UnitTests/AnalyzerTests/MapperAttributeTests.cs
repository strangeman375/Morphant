using Morphant.Generator.UnitTests.TestUtils;

namespace Morphant.Generator.UnitTests.AnalyzerTests;

[TestFixture]
internal sealed class MapperAttributeTests
{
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
            public class {|MORPH0073:Local|} : Shared
            {
                protected override void Configure(MapperBuilder b)
                {
                    base.Configure(b);
                    b.Map<S, D>().Members(s => new() { Id = s.Id });
                    b.Map<D, S>();
                }
            }
            public class {|MORPH0073:Short|} : Double
            {
                protected override void Configure(MapperBuilder b) => b.Map<D, S>();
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
            public class {|MORPH0073:Own|} : Child
            {
                protected override void Configure(MapperBuilder b) => b.Map<int, string>();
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
