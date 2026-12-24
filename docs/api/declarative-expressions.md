# Declarative expressions

[Documentation](../README.md) → [API reference](README.md) → Declarative expressions

These helpers are used inside `Construct`, `Resolve`, and `Members`. They
describe a mapping rule; they are not runtime methods for application code.

## Convention and value helpers

| Call | Use |
|---|---|
| `ByConvention()` | Select a constructor by convention; optional overrides can follow |
| `Auto()` | Request a value for the inferred target, even for an optional argument |
| `Auto<T>()` | Apply convention mapping to target type `T` |
| `Ignore()` | Skip the member or argument. A member also skips its [matching implicit argument](members.md#constructor-parameters) |
| `Ignore<T>()` | Apply the same rule to a target of type `T` |
| `Value<T>(value)` | Use `value` with the exact target type `T` |

Use the generic forms when target typing would otherwise be ambiguous.
In `Construct` and `Resolve`, pass `ByConvention()` directly to `new`.
For a conditional choice, select the whole construction, for example
`s.UseDefaults ? new(ByConvention()) : new(s.Id)`. A stored marker or a
method returning the marker cannot select a constructor.
The `new(ByConvention(), ...)` overload is available when there are supported
constructor parameters to override. Use `new()` for parameterless construction.

For a tuple, the target is an element. Convention helpers use semantic element
names and never infer unnamed `ItemN` elements by position. See
[Tuple mapping](../tuple-mapping.md).

## Exact value types

Use `Value<T>` when an expression needs an explicit receiving type:

```csharp
.Members(source => new()
{
    Payload = Value<object>(source.PayloadId),
    Label = Value<string?>(source.Label)
});
```

For a collection expression in C# 12 or newer, supply its target type in the
same way: `Values = Value<int[]>([.. source.Values])`.

## Nested mapping helpers

| Call | Source | Destination | Operation |
|---|---|---|---|
| `Map()` | Inferred by target name | Inferred from target | Create or Update from current state |
| `Map(source)` | `source` | Inferred from target | Create or Update from current state |
| `Map<T>()` | Inferred by target name | `T` | Create or Update from current state |
| `Map<T>(source)` | `source` | `T` | Create or Update from current state |
| `Create(source)` | `source` | Inferred from target | Create |
| `Create<T>(source)` | `source` | `T` | Create |
| `Update(source, destination)` | `source` | Inferred from target | Update supplied `destination` |
| `Update<T>(source, destination)` | `source` | `T` | Update supplied `destination` |

| Parameter | Description |
|---|---|
| `T` | Nested destination type when it cannot or should not be inferred |
| `source` | Value passed to the nested mapping |
| `destination` | Existing nested destination passed to Update; may be `null` |

Nested mappings select an exact source/destination pair.
See [Nested mapping](../nested-mapping.md) for operation selection and
read-only members.
