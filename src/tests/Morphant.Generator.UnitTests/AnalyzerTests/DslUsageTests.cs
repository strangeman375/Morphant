namespace Morphant.Generator.UnitTests.AnalyzerTests;

[TestFixture]
internal sealed class DslUsageTests
{
    [Test]
    public Task Methods_in_helpers_and_delegates_are_outside_the_override() =>
        AnalyzerTest.Verify("""
            #nullable enable
            #pragma warning disable CS1591
            using Morphant;
            using Morphant.Markers;
            using Morphant.Members;
            using System;
            [MorphantMapper]
            public partial class Example : TypeMapper
            {
                protected override void Configure(MapperBuilder b) => b.Map<int, int>().Convert(Compute);
                private static int Compute(int s)
                {
                    {|MORPH0074:Auto|}();
                    return s;
                }
                private void Configure()
                {
                    Func<IgnoreMarker> method = {|MORPH0074:Ignore|};
                    Func<MapMarker> lambda = () => {|MORPH0074:Map|}();
                    {|MORPH0074:ByConvention|}();
                    {|MORPH0074:Value|}(42);
                    {|MORPH0074:Create|}<int>(1);
                    {|MORPH0074:Update|}(1, 2);
                    _ = nameof(Auto);
                    _ = nameof(MapperBuilder.Map);
                }
                private Member<int> Rule() => {|MORPH0074:Auto|}();
                private Member<int> Literal() => {|MORPH0074:42|};
                private ConstructorParameter<int> Parameter(int n) => {|MORPH0074:n|};
            }
            """);

    [Test]
    public Task Each_chain_reports_the_first_real_DSL_operation() =>
        AnalyzerTest.Verify("""
            #nullable enable
            #pragma warning disable CS1591
            using Morphant;
            using System;
            public class S { public int Id { get; set; } }
            public class D { public int Id { get; set; } }
            [MorphantMapper]
            public partial class TestMapper : TypeMapper
            {
                protected override void Configure(MapperBuilder b) =>
                    b.Map<S, D>().Members(s => new() { Id = Auto() });
                public void Outside(MapperBuilder b, MappingBuilder<S, D> pair)
                {
                    b.{|MORPH0074:Map|}<S, D>().Members(s => new());
                    b.{|MORPH0074:MappingMode|}(MappingMode.Create).Map<S, D>();
                    pair.{|MORPH0074:MemberSelection|}(MemberSelection.Explicit).Members(s => new());
                    pair.{|MORPH0074:IncludeBase|}<S, D>();
                    pair.{|MORPH0074:Members|}(s => new());
                    pair.{|MORPH0074:Convert|}(s => new D());
                    Func<MappingMode, MappingBuilder<S, D>> registration = b.{|MORPH0074:Map|}<S, D>;
                    MorphantGeneratedMappingExtensions.{|MORPH0074:Members|}(pair, s => new());
                    MorphantGeneratedMappingExtensions.Members(members: s => new(), builder: b.{|MORPH0074:Map|}<S, D>());
                    b.{|MORPH0074:Map|}<S, D>()?.MemberSelection(MemberSelection.Explicit)?.Members(s => new());
                    pair?.{|MORPH0074:Members|}(s => new());
                    (b?.{|MORPH0074:Map|}<S, D>())?.Members(s => new());
                    b?.{|MORPH0074:MappingMode|}(MappingMode.Create)?.Map<S, D>();
                    new Other().Map();
                }
            }
            public class Other { public void Map() { } }
            """);

    [Test]
    public Task Inline_markers_remain_the_generators_responsibility() =>
        AnalyzerTest.Verify("""
            #nullable enable
            #pragma warning disable CS1591
            using Morphant;
            public class S { }
            public class D { }
            [MorphantMapper]
            public partial class Example : TypeMapper
            {
                protected override void Configure(MapperBuilder b)
                {
                    b.Map<S, D>().Convert(s => { {|MORPH0033:Auto|}(); return new D(); });
                }
            }
            """);

    [Test]
    public Task Configuration_and_runtime_calls_with_the_same_names_are_distinct() =>
        AnalyzerTest.Verify("""
            #nullable enable
            #pragma warning disable CS1591
            using Morphant;
            public abstract class Common : TypeMapper
            {
                protected override void Configure(MapperBuilder b) => b.Map<int, int>();
                public int Run(IMapper facade, ITypeMapper<int, int> direct) =>
                    facade.Map<int, int>(direct.Create(1), direct.Update(2, 3));
            }
            """);
}
