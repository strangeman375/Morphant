# Mapping API

[Documentation](../README.md) → [API reference](../README.md#api-reference) → Method guide

| Task | Call |
|---|---|
| Create a destination with [`IMapper`](../create-and-update.md) | `mapper.Map<Source, Destination>(source)` |
| [Update or replace a destination](../create-and-update.md#applying-member-rules) | `destination = mapper.Map(source, destination)` |
| [Call an `ITypeMapper` directly](../runtime-dispatch.md#calling-without-di) | `typeMapper.Create(source)` or `typeMapper.Update(source, destination)` |
| [Declare a pair](map.md) in `TypeMapper.Configure` | `builder.Map<Source, Destination>()` |
| [Map a child](../nested-mapping.md) inside a rule | `Address = Map<Address>(source.Address)` |

## Choose a method

A bare `builder.Map` uses [conventions](../conventions.md). Add rules only
where you need different behavior.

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

Use `Members` alone or with one destination method. `Convert` handles the
entire mapping and excludes all four destination methods, `Members` and
`IncludeMembers`.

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
| `previous` | An [`Option<T>`](resolve.md#overloads) holding the original destination. `None` on Create and on `Update(source, null)`. |
| `result` | The selected non-null destination. Only [`Members`](members.md#reading-result) can read it, after construction. |
| `context` | `Operation` identifies Create or Update. In `Construct`, `Resolve` and `Members`, this is the only property. Factories and `Convert` also get [`Mapper`](../runtime-dispatch.md#mapping-context). |

## Settings

See [settings and defaults](../settings/README.md) for available options,
[precedence](../settings/README.md#precedence) and
[which settings apply](../settings/README.md#applicability).
