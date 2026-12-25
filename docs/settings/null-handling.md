# Null handling

[Documentation](../README.md) → [Settings](README.md) → Null handling

Morphant has separate settings for a null source and a null Update
destination.

## Null source

`NullSourceHandling` defaults to `ReturnDestination`. With a null source,
Update preserves the supplied destination. This applies to
[nested calls](../nested-mapping.md#how-map-chooses-an-operation) as well.

| Value | Create | Update |
|---|---|---|
| `ReturnNull` | Return `default(TDestination)` | Return `default(TDestination)` |
| `ReturnDestination` | Return `default(TDestination)` | Return the supplied destination |
| `Throw` | Throw `NullSourceException` | Throw `NullSourceException` |

For a non-nullable value destination, `ReturnNull` returns its zero-initialized
default value.

`NullSourceHandling` is applied before destination handling or mapping
expressions. If mapping continues, mapping lambdas receive the non-null source
value.

## Null Update destination

`NullDestinationHandling` defaults to `Create` and applies only to Update:

| Value | Behavior |
|---|---|
| `Create` | Use the same creation rules as when no destination is available |
| `Throw` | Throw `NullDestinationException` |

Remove a mapping-level `NullDestinationHandling` when Update is disabled
([`MORPH0023`](../diagnostics/MORPH0023.md)). Shared defaults remain valid.

With `Create`, the public operation remains Update; `MappingMode.Update` must
be enabled, while `MappingMode.Create` is not required.

When both source and destination are null, `NullSourceHandling` is applied
first.

## Configure null handling

```csharp
builder.Map<OrderDto?, Order?>()
    .NullSourceHandling(NullSourceHandling.Throw)
    .NullDestinationHandling(NullDestinationHandling.Create);
```

The assembly properties are `MorphantNullSourceHandling` and
`MorphantNullDestinationHandling`.

[`Convert`](../api/convert.md) handles nulls itself. Both settings follow the
[manual-mapping applicability rules](README.md#applicability).

## Result nullability

**Through `IMapper.Map`**, choose a nullable reference destination when your
inputs or mapping can produce null.

```csharp
var order = mapper.Map<OrderDto, Order?>(orderDto);
```

**For direct `Create` and `Update` calls**, use the interface the generated
mapper implements. For reference types, both `Map<Source, Destination>` and
`Map<Source?, Destination?>` generate `ITypeMapper<Source, Destination>`.
Assigning the mapper to `ITypeMapper<Source, Destination?>` can trigger
`CS8619` with nullable warnings enabled.

Check the result if null handling, a factory or `Convert` can return null,
even if your IDE marks the check as redundant. Reference annotations
neither change null handling nor add runtime checks. Nullable value types
such as `int?` are distinct mapping types.

See the [settings overview](README.md) for levels and precedence.
