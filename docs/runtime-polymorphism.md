# Runtime polymorphism

[Documentation](README.md) → [Advanced mapping](README.md#advanced-mapping) → Runtime polymorphism

Runtime polymorphism lets one exact base mapping route explicitly listed
runtime source types to other exact mapping pairs.

```csharp
builder.Map<Animal, AnimalDto>()
    .ForDerived<Dog, DogDto>()
    .ForDerived<Cat, CatDto>();

builder.Map<Dog, DogDto>();
builder.Map<Cat, CatDto>();
```

```csharp
Animal source = new Dog();
AnimalDto result = mapper.Map<Animal, AnimalDto>(source);
// result is DogDto
```

`ForDerived` adds only a link. It does not register the derived pair or
inherit rules. Use `IncludeBase` separately when a derived mapping should
reuse base configuration.

## Selection

Dispatch is local to the requested base pair. Morphant considers only its
`ForDerived` links and chooses the unique most-specific matching source type.
A proxy subtype therefore uses its nearest explicitly linked ancestor.

Registration order is not a priority. If several incomparable interface
branches are equally specific, Morphant throws
`AmbiguousPolymorphicMappingException`.

A selected branch uses the current mapper's derived pair when available.
Register an external branch with DI. Once a link matches, a missing pair
produces a lookup error. See the [lookup rules](runtime-dispatch.md).

## Unknown runtime types

The default `UnknownDerivedTypeHandling.UseBaseMapping` executes the base
mapping when no link matches. Adding a subtype without a matching link
does not produce a warning. Only base rules run, so subtype-specific data
can be lost. Choose `Throw` for a closed hierarchy:

```csharp
builder.Map<Animal, AnimalDto>()
    .ForDerived<Dog, DogDto>()
    .UnknownDerivedTypeHandling(UnknownDerivedTypeHandling.Throw);
```

`Throw` rejects a non-exact runtime source with
`UnmatchedPolymorphicMappingException`, including when the pair has no links.
An exact concrete base instance still uses the base mapping. A null source has
no runtime subtype and follows the base null-source policy.

## Update

Create and Update select the same source branch. Update passes a compatible
existing destination to the derived pair. A null destination is passed when
the derived destination can represent null, so that pair applies its own
`NullDestinationHandling`.

A destination incompatible with the selected pair throws
`PolymorphicDestinationTypeMismatchException`. A successful derived Update
may return a replacement according to its normal rules.

Class, interface and compatible value-type branches are supported.
Runtime polymorphism also applies to explicit nested mapping calls.

Related: [`ForDerived`](api/for-derived.md),
[`UnknownDerivedTypeHandling`](settings/unknown-derived-type-handling.md),
[`IncludeBase`](api/include-base.md), and [Exceptions](exceptions.md).
