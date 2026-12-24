# Configuration API

Start with [`builder.Map<TSource, TDestination>()`](map.md) in
`TypeMapper.Configure`. It uses [conventions](../conventions.md) by default.
To call a mapping from your application, see [Create and Update](../create-and-update.md).

## Choose a method

| Task | Method |
|---|---|
| Rename, compute or skip a destination member | [`Members`](members.md) |
| Use a nested source object's members in conventions | [`IncludeMembers`](include-members.md) |
| Share rules and settings with a base mapping | [`IncludeBase`](include-base.md) |
| Select a mapping for a derived source type | [`ForDerived`](for-derived.md) |
| Write the entire mapping in C# | [`Convert`](convert.md) |

To override [constructor selection](../settings/constructor-selection.md),
pick one destination method. These methods run after null handling.

| When it runs | Constructor expression | Factory or other C# code |
|---|---|---|
| Only when no destination is available | [`Construct`](construct.md) | [`ConstructUsing`](construct-using.md) |
| Every Create and Update, to choose reuse or replacement | [`Resolve`](resolve.md) | [`ResolveUsing`](resolve-using.md) |

`Construct` and `Resolve` need a supported constructor or a
[tuple](../tuple-mapping.md). Factories and `Convert` work with any valid pair,
including interface or abstract destinations. If `Members` is missing, the
destination has no supported member to assign or update.

## Combine methods

Chain methods on `Map`. You can combine `Members` with any one destination
method. `Convert` handles the entire mapping and excludes all four destination
methods, `Members` and `IncludeMembers`.

## Callback forms

- `Construct`, `Resolve` and `Members` require [inline lambdas](../declarative-mapping.md#lambda-rules).
  See [declarative expressions](declarative-expressions.md) for the helpers
  available in each lambda.
- `ConstructUsing`, `ResolveUsing` and `Convert` also accept method groups
  and compatible delegates.

Callbacks can use constants and accessible mapper or static members.
They cannot capture non-constant locals or local functions from `Configure`.

## Callback inputs

| Input | Meaning |
|---|---|
| `source` | Non-null after null handling. `Convert` receives the original source, including `null`. |
| `previous` | An `Option` containing the supplied destination. `None` for Create and for `Update(source, null)`. |
| `result` | The selected non-null destination. Only [`Members`](members.md#reading-result) can read it, after construction. |
| `context` | `Operation` identifies Create or Update. Only factories and `Convert` also get [`Mapper` for nested calls](../runtime-dispatch.md#mapping-context). |

## Settings

See [settings and defaults](../settings/README.md) for available options,
[precedence](../settings/README.md#precedence) and
[which settings apply](../settings/README.md#applicability).

[All guides and reference pages](../README.md)
