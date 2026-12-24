# `ForDerived`

[Documentation](../README.md) → [API reference](README.md) → `ForDerived`

Adds one runtime source branch to an exact base mapping.

```csharp
builder.Map<Animal, AnimalDto>()
    .ForDerived<Dog, DogDto>();

builder.Map<Dog, DogDto>();
```

## Overload

```csharp
ForDerived<TDerivedSource, TDerivedDestination>()
    where TDerivedSource : TSource
    where TDerivedDestination : TDestination
```

The derived source must differ from the base source. Configure each derived
source at most once on the pair. Both types must be accessible to generated
code.

The method returns the same mapping builder. Declare the derived pair with
`Map` on this mapper or supply it through DI. Use `IncludeBase` to reuse
mapping rules.

See [Runtime polymorphism](../runtime-polymorphism.md) for selection, unknown
types, Update behavior and runtime errors.
