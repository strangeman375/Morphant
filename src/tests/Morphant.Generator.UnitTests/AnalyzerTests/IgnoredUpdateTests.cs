namespace Morphant.Generator.UnitTests.AnalyzerTests;

[TestFixture]
internal sealed class IgnoredUpdateTests
{
    [Test]
    public Task Interfaces_concrete_facade_and_both_extension_forms_bind_by_parameter() =>
        AnalyzerTest.Verify("""
            #nullable enable
            #pragma warning disable CS1591
            using Morphant;
            public class Consumer
            {
                public void Run(IMapper facade, Mapper mapper, ITypeMapper<string, int> value,
                    ITypeMapper<string, object> reference, object existing, object? maybe)
                {
                    {|MORPH0075:facade.Map("source", 1)|};
                    {|MORPH0075:mapper.Map<string, object>("source", null)|};
                    {|MORPH0075:reference.Update("source", default)|};
                    {|MORPH0075:reference.Update(destination: null, source: "source", context: default)|};
                    {|MORPH0075:value.Update("source", 3, default)|};
                    {|MORPH0075:TypeMapperExtensions.Update(value, "source", 4)|};
                    {|MORPH0075:reference.Update("source", default(object))|};
                    const object? empty = null;
                    {|MORPH0075:reference.Update("source", empty)|};
                    reference.Update("source", maybe);
                    reference.Update(source: null, destination: existing, context: default);
                    facade.Map<string, int>("source");
                    value.Create("source");
                    _ = value.Update("source", 3);
                    int result = mapper.Map("source", 5);
                    System.Console.WriteLine(value.Update("source", result));
                }
            }
            """);

    [Test]
    public Task Value_tuple_nullable_struct_and_generic_destinations() =>
        AnalyzerTest.Verify("""
            #nullable enable
            #pragma warning disable CS1591
            using Morphant;
            public class Consumer
            {
                public void Run<T, U>(IMapper mapper, T value, U unknown, int? number) where T : struct
                {
                    {|MORPH0075:mapper.Map(1, value)|};
                    {|MORPH0075:mapper.Map(1, number)|};
                    {|MORPH0075:mapper.Map(1, (Id: 1, Count: 3))|};
                    {|MORPH0075:mapper.Map<int, U>(1, default)|};
                    {|MORPH0075:mapper.Map<int, U>(1, default(U))|};
                    {|MORPH0075:mapper.Map(1, (U)default!)|};
                    {|MORPH0075:mapper.Map<int, object>(1, default(int?))|};
                    {|MORPH0075:mapper.Map<int, object>(1, (int?)null)|};
                    mapper.Map<int, object>(1, default(int));
                    mapper.Map<int, object>(1, (int?)0);
                    mapper.Map<int, object>(1, default(U));
                    mapper.Map(1, unknown);
                    new Other().Update(1, 2);
                    new Other().Map(1, 2);
                }
            }
            public class Other
            {
                public int Update(int source, int destination) => 0;
                public int Map(int source, int destination) => 0;
            }
            """);

    [Test]
    public Task Only_unused_results_are_reported_in_conditional_access_and_delegates() =>
        AnalyzerTest.Verify("""
            #nullable enable
            #pragma warning disable CS1591
            using System;
            using Morphant;
            public class Consumer
            {
                public void Run(IMapper? optional, ITypeMapper<int, int> mapper)
                {
                    {|MORPH0075:optional?.Map(1, 2)|};
                    _ = optional?.Map(1, 2);
                    Action drop = () => {|MORPH0075:mapper.Update(1, 2)|};
                    Func<int> keep = () => mapper.Update(1, 2);
                    Action explicitDrop = () => _ = mapper.Update(1, 2);
                }
            }
            """);
}
