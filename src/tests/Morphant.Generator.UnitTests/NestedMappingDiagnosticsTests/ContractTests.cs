using Microsoft.CodeAnalysis;

namespace Morphant.Generator.UnitTests.NestedMappingDiagnosticsTests;

[TestFixture]
internal sealed class ContractTests
{
    private const string Types =
"""
#nullable enable
#pragma warning disable CS1591
using Morphant;

public sealed class Input { public int Value { get; set; } }
public sealed class Child { public int Value { get; set; } }
public sealed class Source { public Input Child { get; set; } = new(); }
public sealed class Destination { public Child Child { get; set; } = new(); }

""";

    private const string Outer =
        "builder.Map<Source, Destination>(MappingMode.Create).Members(s => new() { Child = Map() });";

    private static string Mapper(string rules, string parent = "TypeMapper", string prefix = "") =>
        Types + prefix + $$"""

[MorphantMapper]
public partial class TestMapper : {{parent}}
{
    protected override void Configure(MapperBuilder builder)
    {
        {{rules}}
    }
}
""";

    private static NestedMappingDiagnosticsGeneratorResult Check(
        string source, string? expected, string marker = "Map", GeneratorDriver? driver = null)
    {
        var result = NestedMappingDiagnosticsGeneratorTest.Run(source, driver: driver);
        Assert.That(result.CompilerWarningsAndErrors, Is.Empty);
        Assert.That(result.EffectiveDiagnostics.Select(d => d.Id),
            Is.EqualTo(expected is null ? Array.Empty<string>() : new[] { expected }),
            string.Join(Environment.NewLine, result.EffectiveDiagnostics));
        if (expected is not null)
        {
            var diagnostic = result.NestedMappingDiagnostics.Single();
            Assert.That(NestedMappingDiagnosticsGeneratorTest.SourceText(diagnostic.Location), Is.EqualTo(marker));
            Assert.That(NestedMappingDiagnosticsGeneratorTest.SourceText(diagnostic.AdditionalLocations.Single()),
                Is.EqualTo("Map"));
            Assert.That(diagnostic.GetMessage(), Does.Contain("Child"));
        }
        return result;
    }

    [TestCase("Create", "Map()", "MORPH0070", "Map")]
    [TestCase("Update", "Map()", null, "Map")]
    [TestCase("Update", "Create(s.Child)", "MORPH0070", "Create")]
    [TestCase("Create", "Create(s.Child)", null, "Create")]
    [TestCase("Create", "Update(s.Child, new Child())", "MORPH0070", "Update")]
    [TestCase("Update", "Update(s.Child, new Child())", null, "Update")]
    public void Checks_only_the_selected_operation(
        string mode, string expression, string? diagnostic, string marker)
    {
        Check(Mapper(Outer.Replace("Map()", expression) +
            $"builder.Map<Input, Child>(MappingMode.{mode});"), diagnostic, marker);
    }

    [TestCase("Create(s.Child)", "", "MORPH0071", "Create")]
    [TestCase("Create(s.Child)", "Throw", null, "Create")]
    [TestCase("Create(s.Child!)", "ReturnNull", null, "Create")]
    [TestCase("Create(s.Child ?? new Input())", "ReturnNull", null, "Create")]
    [TestCase("Map()", "", null, "Map")]
    [TestCase("Map()", "ReturnNull", "MORPH0071", "Map")]
    [TestCase("Map()", "Throw", null, "Map")]
    [TestCase("Map(s.Child)", "ReturnNull", "MORPH0071", "Map")]
    [TestCase("s.Child is null ? Ignore() : Map()", "ReturnNull", null, "Map")]
    [TestCase("s.Child is null ? Ignore() : Create(s.Child)", "", null, "Create")]
    [TestCase("Update(s.Child, new Child())", "", null, "Update")]
    [TestCase("Update(s.Child, null!)", "", null, "Update")]
    [TestCase("Update(s.Child, null)", "", "MORPH0071", "Update")]
    [TestCase("Update(s.Child, (Child?)null)", "", "MORPH0071", "Update")]
    [TestCase("Update(s.Child, new Child())", "ReturnNull", "MORPH0071", "Update")]
    public void Null_result_depends_on_flow_effective_policy_and_current_value(
        string expression, string policy, string? diagnostic, string marker)
    {
        var settings = policy == "" ? "" : $".NullSourceHandling(NullSourceHandling.{policy})";
        var source = Mapper(Outer.Replace("Map()", expression) +
                $"builder.Map<Input, Child>(){settings};")
            .Replace("Input Child", "Input? Child");
        Check(source, diagnostic, marker);
    }

    [Test]
    public void A_nullable_target_or_an_external_policy_is_not_a_known_nullability_mismatch()
    {
        var caller = Outer.Replace("Map()", "Create(s.Child)");
        Check(Mapper(caller).Replace("Input Child", "Input? Child"), null);
        Check(Mapper(caller + "builder.Map<Input, Child>();")
            .Replace("Input Child", "Input? Child").Replace("Child Child", "Child? Child"), null);
    }

    [TestCase("Map()", "Create", "MORPH0072")]
    [TestCase("Map(s.Child)", "CreateAndUpdate", "MORPH0072")]
    [TestCase("Map()", "Update", null)]
    [TestCase("Create(s.Child)", "Create", null)]
    [TestCase("Update(s.Child, new Child())", "Create", null)]
    public void Only_adaptive_use_of_a_prepared_immutable_child_warns(
        string expression, string mode, string? expected)
    {
        var source = Mapper(Outer.Replace("Map()", expression).Replace("MappingMode.Create", "MappingMode." + mode) +
                "builder.Map<Input, Child>();")
            .Replace("class Child { public int Value { get; set;", "class Child { public int Value { get; init;");
        Check(source, expected);
    }

    [Test]
    public void Positional_records_have_creation_values_but_mixed_and_empty_children_are_excluded()
    {
        var source = Mapper(Outer + "builder.Map<Input, Child>();");
        const string declaration = "class Child { public int Value { get; set; } }";
        Check(source.Replace(declaration, "record Child(int Value);")
            .Replace("Child Child { get; set; } = new();", "Child Child { get; set; } = new(0);"), "MORPH0072");
        Check(source.Replace(declaration,
            "class Child { public int Value { get; init; } public int More { get; set; } }"), null);
        Check(source.Replace(declaration, "class Child { }"), null);
        Check(source.Replace(declaration, "class Child { public int Value { get; init; } }")
            .Replace("builder.Map<Input, Child>();", "builder.Map<Input, Child>().Resolve((s, _) => new());"), null);
    }

    [Test]
    public void Constructor_and_init_only_member_do_not_use_a_prepared_value()
    {
        const string child = "builder.Map<Input, Child>(MappingMode.Update);";
        Check(Mapper(child + Outer).Replace("Child Child { get; set;", "Child Child { get; init;"),
            "MORPH0070");
        Check(Mapper(child + "builder.Map<Source, Destination>(MappingMode.Create)" +
            ".Construct(s => new(Map<Child>(s.Child)));")
            .Replace("class Destination {", "class Destination { public Destination(Child child) => Child = child;"),
            "MORPH0070");
    }

    [Test]
    public void Unreachable_call_and_unknown_provider_are_ignored()
    {
        Check(Mapper(Outer), null);
        Check(Mapper("builder.Map<Input, Child>(MappingMode.Create);" +
            Outer.Replace("Members(s =>", "Members((s, previous, result) =>")
                .Replace("Map()", "previous.HasValue ? Map() : Create(s.Child)")), null);
        Check(Mapper("builder.Map<Input, Child>(MappingMode.Create);" +
            Outer.Replace("Members(s =>", "Members((s, previous) =>")
                .Replace("Map()", "previous.HasValue ? (Map()) : Create(s.Child)")), null);
    }

    [TestCase("base.Configure(builder);", "MORPH0069")]
    [TestCase("", null)]
    [TestCase("base.Configure(builder); builder.Map<Input, Child>().IncludeBase<Input, Child>();", null)]
    public void Only_a_connected_template_without_an_implementation_warns(string configure, string? expected)
    {
        Check(Mapper(configure + Outer, "Parent<Input>", """
public abstract class Parent<T> : TypeMapper where T : class
{
    protected override void Configure(MapperBuilder builder) => builder.Map<T, Child>();
}
"""), expected);
    }

    [TestCase("builder.Map<Input, Child>(MappingMode.Create);", Outer)]
    [TestCase(Outer, "builder.Map<Input, Child>(MappingMode.Create);")]
    public void Uses_the_runtime_instance_for_inherited_callers_and_implementations(string parent, string derived)
    {
        Check(Mapper(derived, "Parent", $$"""
[MorphantMapper]
public partial class Parent : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        {{parent}}
    }
}
"""), "MORPH0070");
    }

    [TestCase("")]
    [TestCase("base.Configure(builder);")]
    public void Inherited_open_pairs_are_bound_even_without_configuration_import(string connection)
    {
        var source = Mapper(connection + Outer, "Parent<string>", """
[MorphantMapper]
public partial class Parent<T> : TypeMapper where T : class
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Input<T>, Child>(MappingMode.Create);
}
""").Replace("class Input {", "class Input<T> {").Replace("Input Child", "Input<string> Child");
        Check(source, "MORPH0070");
    }

    [Test]
    public void Standalone_read_only_Update_requires_Update_but_never_assigns_a_result()
    {
        var source = Mapper("""
builder.Map<Input, Child>(MappingMode.Create).NullSourceHandling(NullSourceHandling.ReturnNull);
builder.Map<Source, Destination>().Members((s, _) =>
{
    var members = new DestinationMembers();
    Update(s.Child, members.Child);
    return members;
});
""").Replace("using Morphant;", "using Morphant; using DestinationMembers = " +
            "Morphant.Generated.N_cd29fd459b8ac613e9646da1fedd2178.DestinationMembers;")
            .Replace("Input Child", "Input? Child")
            .Replace("Child Child { get; set;", "Child Child { get;");
        Check(source, "MORPH0070", "Update");
        Check(source.Replace("MappingMode.Create", "MappingMode.Update"), null);
    }

    [Test]
    public void Null_contract_respects_manual_conversion_and_the_read_contract_of_a_prepared_value()
    {
        var source = Mapper(Outer + "builder.Map<Input, Child>();")
            .Replace("Input Child", "Input? Child")
            .Replace("public Child Child", "[System.Diagnostics.CodeAnalysis.MaybeNull] public Child Child");
        Check(source, "MORPH0071");
        Check(source.Replace("builder.Map<Input, Child>();",
            "builder.Map<Input, Child>().Convert(s => new Child());"), null);
    }

    [Test]
    public void A_redeclared_caller_does_not_run_the_hidden_base_body()
    {
        Check(Mapper(Outer.Replace("Map()", "Create(s.Child)") +
            "builder.Map<Input, Child>(MappingMode.Create);", "Parent", $$"""
[MorphantMapper]
public partial class Parent : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        {{Outer}}
    }
}
"""), null);
    }

    [TestCase(".ConstructUsing(s => new Destination())", "private get; set;")]
    [TestCase(".ResolveUsing((s, p) => new Destination())", "private get; set;")]
    [TestCase(".ConstructUsing(s => new Destination())", "set { }")]
    public void Unreadable_factory_member_uses_nested_Create(string factory, string accessors)
    {
        var outer = Outer.Replace(".Members", factory + ".Members");
        var source = Mapper(outer + "builder.Map<Input, Child>(MappingMode.Update);")
            .Replace("Child Child { get; set; } = new();", "Child Child { " + accessors + " }" +
                (accessors.Contains("get;") ? " = new();" : ""));
        var invalid = Check(source, "MORPH0070");
        if (accessors.Contains("get;"))
            Check(source.Replace("private get;", "get;"), null, driver: invalid.Driver);
        var create = source.Replace("MappingMode.Update", "MappingMode.Create");
        var valid = Check(create, null, driver: invalid.Driver);
        Check(create.Replace("Input Child", "Input? Child"), "MORPH0071", driver: valid.Driver);
    }

    [Test]
    public void A_conditional_post_assignment_without_a_getter_still_calls_the_connected_template()
    {
        var outer = Outer.Replace("s => new() { Child = Map() }",
            "s => { if (s.Child.Value > 0) return new() { Child = Map() }; return new() { Child = Ignore() }; }");
        var source = Mapper("base.Configure(builder);" + outer, "Parent", """
public abstract class Parent : TypeMapper
{
    protected override void Configure(MapperBuilder builder) => builder.Map<Input, Child>();
}
""").Replace("Child Child { get; set;", "Child Child { private get; set;");
        Check(source, "MORPH0069");

        var readable = Mapper(outer + "builder.Map<Input, Child>(MappingMode.Update);");
        var valid = Check(readable, null);
        Check(readable.Replace("Child>(MappingMode.Update)", "Child>(MappingMode.Create)"),
            "MORPH0070", driver: valid.Driver);
    }

    [TestCase("if (p.HasValue) return p.Value; return new();", "MORPH0072")]
    [TestCase("if (p.TryGetValue(out var child)) return child; return new();", "MORPH0072")]
    [TestCase("if (p.HasValue && s.Value == 0) return p.Value; return new();", null)]
    [TestCase("return new();", null)]
    public void Resolve_warns_only_for_proven_reuse_of_immutable_values(string body, string? expected)
    {
        var source = Mapper(Outer + "builder.Map<Input, Child>().Resolve((s, p) => { " + body + " });")
            .Replace("class Child { public int Value { get; set;", "class Child { public int Value { get; init;");
        var result = Check(source, expected);
        Check(source.Replace("Child = Map()", "Child = Create(s.Child)"), null, driver: result.Driver);
    }

    [Test]
    public void Mode_edits_match_a_clean_run_and_recover_without_changing_caller_code()
    {
        var first = Mapper(Outer + "builder.Map<Input, Child>(MappingMode.Create);");
        var second = first.Replace("Child>(MappingMode.Create)", "Child>(MappingMode.Update)");
        var invalid = Check(first, "MORPH0070");
        var valid = Check(second, null, driver: invalid.Driver);
        var clean = Check(second, null);
        var again = Check(first, "MORPH0070", driver: valid.Driver);
        Assert.That(Sources(valid), Is.EqualTo(Sources(clean)));
        Assert.That(Sources(again), Is.EqualTo(Sources(invalid)));

        static string[] Sources(NestedMappingDiagnosticsGeneratorResult run) =>
            run.GeneratedSources.OrderBy(s => s.HintName, StringComparer.Ordinal)
                .Select(s => s.HintName + "\n" + s.SourceText).ToArray();
    }
}
