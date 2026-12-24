# Configuration inheritance

[Documentation](README.md) → [Advanced mapping](README.md#advanced-mapping) → Configuration inheritance

Morphant has two explicit reuse mechanisms:

- `base.Configure(builder)` connects mapper-level defaults and makes base
  mappings available for inclusion;
- [`IncludeBase<TSource, TDestination>()`](api/include-base.md) imports rules
  from one named mapping configuration.

## Connect a base mapper

```csharp
public abstract class CommonMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        builder.NullSourceHandling(NullSourceHandling.Throw);
        builder.Map<Order, OrderDto>();
    }
}

[MorphantMapper]
public partial class ApplicationMapper : CommonMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        base.Configure(builder);
        builder.Map<Invoice, InvoiceDto>();
    }
}
```

`ApplicationMapper` inherits the mapper-level null setting. The base mapping
is available for `IncludeBase`, but does not automatically become a mapping
implemented by `ApplicationMapper`. A nested call to a connected abstract
base template without an implementation triggers
[`MORPH0069`](diagnostics/MORPH0069.md). Declare the pair and use
`IncludeBase` to implement the template locally.

If `base.Configure(builder)` is not called, base configuration is not
included.

A base class marked `[MorphantMapper]` also supplies its implemented mapping
pairs through ordinary inheritance. A nested call from either class uses the
derived instance's implementation when the derived mapper redeclares a pair.

A concrete subclass can use inherited mappings without another attribute.
If it registers any mappings of its own, mark it `[MorphantMapper]` and
declare it `partial`. Use an abstract class for configuration templates
([MORPH0073](diagnostics/MORPH0073.md)).

When you redeclare a pair with explicit base configuration, use
`IncludeBase` for that pair to reuse the rules. Otherwise the new mapping
hides them and [`MORPH0068`](diagnostics/MORPH0068.md) warns about the
replacement. Repeat any `ForDerived` links you still need.

## Include mapping rules

```csharp
public abstract class AnimalMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Animal, AnimalDto>()
            .Members((source, _) => new()
            {
                Name = source.Name
            });
}

[MorphantMapper]
public partial class DogMapper : AnimalMapper
{
    protected override void Configure(MapperBuilder builder)
    {
        base.Configure(builder);

        builder.Map<Dog, DogDto>()
            .IncludeBase<Animal, AnimalDto>()
            .Members((source, _) => new()
            {
                Breed = source.Breed
            });
    }
}
```

`Dog` must be assignable to `Animal`, and `DogDto` to `AnimalDto`. The included
mapping may also be declared in the same mapper; declaration order does not
matter.

Local member rules replace inherited rules for the same destination member.
Other inherited member rules remain. `IncludeMembers` scopes are also
inherited, with base scopes considered before local scopes.

When the current and included mappings use different source or destination
types, `IncludeBase` reuses member rules and mapping settings, but not
`Construct`, `Resolve`, `ConstructUsing`, `ResolveUsing` or `Convert`. For the
same source and destination types, those rules can also be inherited from a
base mapper.

## Settings precedence

Local mapping settings take precedence over included mapping settings, and
current mapper settings take precedence over connected base mapper settings.
Each setting is resolved independently. See the
[settings overview](settings/README.md) for the complete order and examples.

## Boundaries

- Include base configuration only once at each level.
- Helpers used by inherited rules must be accessible from the derived mapper
  ([`MORPH0028`](diagnostics/MORPH0028.md)).
- Cross-assembly configuration inheritance is not supported. Mappings from
  another assembly can still be registered independently with DI.
