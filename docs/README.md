# Morphant documentation

**[Quick start](quick-start.md)** — run your first mapping in a console app.

**[Recipes](recipes.md)** — copy an example for a rename, factory or collection.

**[API reference](api/README.md)** — find the right `Map` call or configuration method.

## Mapping guides

- [Create and Update](create-and-update.md) — when does the object get replaced?
- [Conventions](conventions.md) — what maps automatically?
- [Declarative mapping](declarative-mapping.md) — customize a constructor or member.
- [`Convert`](api/convert.md) — write the whole mapping in C#.
- [Settings and defaults](settings/README.md) — configure [null handling](settings/null-handling.md)
  and [unmapped member warnings](settings/unmapped-member-validation.md).

## Nested data

| From | To | Guide |
|---|---|---|
| `Customer.Name` | `CustomerName` | [Flattening](flattening.md) |
| `Customer.Name` | `Name` | [IncludeMembers](include-members.md) |
| `Customer` | A new or existing `CustomerDto` | [Nested mapping](nested-mapping.md) |

## Reuse and special cases

- [Share rules between mappings](configuration-inheritance.md)
- [Choose a mapping by runtime type](runtime-polymorphism.md)
- [Combine inputs, outputs or per-call data with tuples](tuple-mapping.md)

## Integration and testing

- [Register `IMapper` with DI](runtime-dispatch.md) or [use `ITypeMapper` directly](runtime-dispatch.md#calling-without-di)
- [Test your mappings](testing.md)
- [Inspect generated code or save snapshots to Git](generated-code.md)
- [Check version compatibility](compatibility.md) and [migration notes](../CHANGELOG.md#migrating-from-05)

## Troubleshooting

- [Compiler errors and warnings (`MORPH####`)](diagnostics.md)
- [MSBuild errors (`MORPHANTMSB###`)](build-diagnostics.md)
- [Exceptions at runtime](exceptions.md)
- [Current limitations](limitations.md)
