using Morphant.Generator.UnitTests.TestUtils;

namespace Morphant.Generator.UnitTests.AnalyzerTests;

[TestFixture]
internal sealed class TupleOrderTests
{
    [Test]
    public Task Concrete_conversions_and_extension_receivers_keep_the_declared_order() =>
        AnalyzerTest.Verify("""
            #nullable enable
            #pragma warning disable CS1591
            using Morphant;
            public class Stock { public int Id { get; set; } public int Count { get; set; } }
            [MorphantMapper]
            public partial class Inventory : TypeMapper
            {
                protected override void Configure(MapperBuilder b) => b.Map<(int Id, int Count), Stock>();
            }
            public class Child : Inventory { }
            public class Consumer
            {
                public void Map(Inventory mapper, IMapper facade)
                {
                    ITypeMapper<(int Count, int Id), Stock> bad = {|MORPH0076:new Inventory()|};
                    var cast = {|MORPH0076:(ITypeMapper<(int Count, int Id), Stock>)mapper|};
                    ITypeMapper<(int Id, int Count), Stock> correct = mapper;
                    var reversed = (Count: 5, Id: 1);
                    _ = mapper.Create({|MORPH0076:reversed|});
                    _ = new Child().Update({|MORPH0076:reversed|}, new Stock());
                    _ = {|MORPH0076:mapper.Create<(int Count, int Id), Stock>(reversed)|};
                    _ = {|MORPH0076:TypeMapperExtensions.Create<(int Count, int Id), Stock>(mapper, reversed)|};
                    _ = correct.Create(reversed);
                    _ = bad.Create(reversed);
                    _ = facade.Map<(int Count, int Id), Stock>(reversed);
                    _ = mapper.Create((1, 2));
                    var renamed = (Quantity: 1, Key: 2);
                    _ = mapper.Create(renamed);
                    int id = 1, count = 2;
                    _ = mapper.Create((id, count));
                    _ = mapper.Create(({|CS8123:Count: 5|}, {|CS8123:Id: 1|}));
                }
            }
            """);

    [Test]
    public Task A_nullable_tuple_mapping_is_checked_alongside_an_ordinary_pair() =>
        AnalyzerTest.Verify("""
            #nullable enable
            #pragma warning disable CS1591
            using Morphant;
            [MorphantMapper]
            public partial class Mixed : TypeMapper
            {
                protected override void Configure(MapperBuilder b)
                {
                    b.Map<int, int>().Convert(s => s);
                    b.Map<(int Id, int Count)?, int>().Convert(s => s?.Id ?? 0);
                }
            }
            public class Consumer
            {
                public void Map(Mixed mapper)
                {
                    ITypeMapper<int, int> plain = mapper;
                    ITypeMapper<(int Id, int Count)?, int> correct = mapper;
                    ITypeMapper<(int Count, int Id)?, int> reversed = {|MORPH0076:mapper|};
                    (int Count, int Id)? wrong = (5, 1);
                    _ = mapper.Create<(int Id, int Count)?, int>({|MORPH0076:wrong|});
                }
            }
            """);

    [Test]
    public Task A_retained_explicit_label_does_not_hide_reordered_inferred_names() =>
        AnalyzerTest.Verify("""
            #nullable enable
            #pragma warning disable CS1591
            using Morphant;
            [MorphantMapper]
            public partial class Projection : TypeMapper
            {
                protected override void Configure(MapperBuilder b) =>
                    b.Map<(int First, int Last, int Key), int>().Convert(s => s.Last);
            }
            public class Consumer
            {
                public void Map(Projection mapper, int Last, int Key)
                {
                    _ = mapper.Create((First: 1, Last, Key));
                    _ = mapper.Create({|MORPH0076:(First: 1, Key, Last)|});
                    _ = mapper.Create<(int First, int Last, int Key), int>({|MORPH0076:(First: 1, Key, Last)|});
                    _ = mapper.Create((First: 1, {|CS8123:Key: 2|}, {|CS8123:Last: 3|}));
                }
            }
            """);

    [Test]
    public Task Direct_calls_check_the_selected_implementation_when_only_one_operation_is_generated() =>
        AnalyzerTest.Verify("""
            #nullable enable
            #pragma warning disable CS1591
            using Morphant;
            using Morphant.Context;
            [MorphantMapper]
            public partial class Inventory : TypeMapper
            {
                protected override void Configure(MapperBuilder b) =>
                    b.Map<(int Id, int Count), int>().Convert(s => s.Id);
            }
            public class CustomUpdate : Inventory, ITypeMapper<(int Id, int Count), int>
            {
                public int Update((int Id, int Count) source, int destination, MappingContext context) => source.Count;
            }
            public class CustomCreate : Inventory, ITypeMapper<(int Id, int Count), int>
            {
                public int Create((int Id, int Count) source, MappingContext context) => source.Count;
            }
            public class Consumer
            {
                public void Map(CustomUpdate update, CustomCreate create)
                {
                    var reversed = (Count: 5, Id: 1);
                    _ = update.Update(reversed, 0);
                    _ = update.Create({|MORPH0076:reversed|});
                    _ = create.Create(reversed);
                    _ = create.Update({|MORPH0076:reversed|}, 0);
                    ITypeMapper<(int Count, int Id), int> a = {|MORPH0076:update|};
                    ITypeMapper<(int Count, int Id), int> b = {|MORPH0076:create|};
                }
            }
            """);

    [Test]
    public Task Generic_mapper_and_partially_named_destination_use_the_closed_interface() =>
        AnalyzerTest.Verify("""
            #nullable enable
            #pragma warning disable CS1591
            using Morphant;
            public class Source<T> { public T First { get; set; } = default!; public T Last { get; set; } = default!; }
            [MorphantMapper]
            public partial class Projection<T> : TypeMapper
            {
                protected override void Configure(MapperBuilder b) =>
                    b.Map<Source<T>, (T First, int, T Last)>().Members(s => new() { Item2 = 1 });
            }
            public class Consumer
            {
                public void Map(Projection<int> mapper, Source<int> source)
                {
                    var wrong = (Last: 5, 2, First: 1);
                    _ = mapper.Update(source, {|MORPH0076:wrong|});
                    ITypeMapper<Source<int>, (int Last, int, int First)> bad = {|MORPH0076:mapper|};
                    ITypeMapper<Source<int>, (int First, int, int Last)> ok = mapper;
                    ITypeMapper<Source<int>, (int, int, int)> unnamed = mapper;
                    _ = {|MORPH0076:mapper.Create<Source<int>, (int Last, int, int First)>(source)|};
                }
            }
            """);

    [Test]
    public Task Handwritten_and_external_implementations_do_not_imply_a_local_contract() =>
        AnalyzerTest.Verify("""
            #nullable enable
            #pragma warning disable CS1591
            using Morphant;
            using Morphant.Context;
            public class Manual : ITypeMapper<(int Id, int Count), int>
            {
                public int Create((int Id, int Count) source, MappingContext context) => source.Id;
                public int Update((int Id, int Count) source, int destination, MappingContext context) => source.Id;
            }
            public class Consumer
            {
                public void Map(Manual manual, LibraryMapper external)
                {
                    ITypeMapper<(int Count, int Id), int> a = manual;
                    ITypeMapper<(int Count, int Id), int> b = external;
                }
            }
            """, GeneratorTestDriver.CompileReference("Library", """
                using Morphant;
                using Morphant.Context;
                [MorphantMapper]
                public class LibraryMapper : TypeMapper, ITypeMapper<(int Id, int Count), int>
                {
                    protected override void Configure(MapperBuilder builder) { }
                    public int Create((int Id, int Count) source, MappingContext context) => source.Id;
                    public int Update((int Id, int Count) source, int destination, MappingContext context) => source.Id;
                }
                """));
}
