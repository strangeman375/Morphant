# Constructor selection

[Documentation](../README.md) → [Settings](README.md) → Constructor selection

`ConstructorSelection` controls convention-based destination creation. Its
default is `Unambiguous`.

| Value | Selection |
|---|---|
| `Explicit` | Do not select a constructor automatically |
| `Parameterless` | Select the supported parameterless constructor |
| `Single` | Select a constructor only when exactly one is supported |
| `Unambiguous` | Select the only parameterized constructor, or the parameterless constructor when none is parameterized |
| `Greediest` | Select the unique applicable constructor with the most mapped arguments |
| `Largest` | Select the unique supported constructor with the most declared parameters |

Morphant considers accessible constructors with ordinary by-value parameters
whose types the generated code can name.

- `Unambiguous` prefers a single parameterized constructor even if a
  parameterless one exists. Several parameterized constructors are ambiguous.
- `Greediest` checks which arguments can be supplied. `Largest` counts declared
  parameters first. A tie is ambiguous. If the chosen constructor cannot
  be called, Morphant does not fall back to a smaller one.

## Configure selection

```csharp
builder.Map<OrderDto, Order>()
    .ConstructorSelection(ConstructorSelection.Greediest);
```

## Override a parameter

Use `ByConvention()` to keep automatic selection. Here `id` and `name`
can match `Id` and `Name`, while `tenantId` comes from `Tenant.ExternalId`.

```csharp
builder.Map<OrderDto, Order>()
    .ConstructorSelection(ConstructorSelection.Greediest)
    .Construct(source => new(
        ByConvention(),
        new()
        {
            tenantId = source.Tenant.ExternalId
        }));
```

The second argument overrides only the named parameters. A matching
[`Members` rule](../api/members.md#constructor-parameters) available before
construction can supply an automatic argument and affects whether a
constructor is applicable.

## When selection applies

Set `ConstructorSelection` on a mapping with `Construct` or `Resolve` only
if an enabled operation can reach `ByConvention()`. Omit this setting for
explicit constructors alone, factories, [`Convert`](README.md#applicability)
and scalar or tuple destinations.

Morphant ignores inherited settings where automatic selection is unavailable.
An explicit setting in these cases produces [`MORPH0023`](../diagnostics/MORPH0023.md).

Configure an assembly default with `MorphantConstructorSelection`. See the
[settings overview](README.md) for levels and precedence.
