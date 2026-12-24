# `Map`

[Documentation](../README.md) → [API reference](README.md) → `Map`

`builder.Map<TSource, TDestination>()` declares one exact pair at compile
time. For application calls and nested mappings, see [Mapping API](README.md).

## Availability

Use `MapperBuilder` inside `Configure` to set mapper defaults and declare
pairs. The source and destination types must be supported and accessible.
Import `Morphant` for the builder and generated extension methods.

## Mapper declarations

Mark a `partial` subclass of `TypeMapper` with `[MorphantMapper]`.

```csharp
[MorphantMapper]
public partial class OrderMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<OrderDto, Order>();
}
```

For a nested mapper, declare each containing type `partial`.

Mappers can configure the same pair with different rules. Registrations in one
assembly must agree on tuple element names, nested nullable annotations and
`dynamic`. See [conflicting pair presentations](../diagnostics/MORPH0056.md)
and [configuration inheritance](../configuration-inheritance.md).

## Call forms

| Call | Meaning |
|---|---|
| `Map<TSource, TDestination>()` | Register the pair and inherit `MappingMode` |
| `Map<TSource, TDestination>(mappingMode)` | Register the pair with an operation override |

| Parameter | Description |
|---|---|
| `TSource` | Exact source type |
| `TDestination` | Exact destination type |
| `mappingMode` | Compile-time `MappingMode` value, `Default` if omitted |

`Map` returns a `MappingBuilder<TSource, TDestination>`. Chain rules on it
to customize just this pair. Keep the chain inside `Configure`.

```csharp
builder.Map<OrderDto, Order>()
    .Members(source => new()
    {
        Name = source.DisplayName
    });
```

See [conventions](../conventions.md) for automatic matches and
[mapping modes](../settings/mapping-mode.md) for supported operations.
