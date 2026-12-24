# Conventions

[Documentation](README.md) → [Basic mapping](README.md#basic-mapping) → Conventions

A bare mapping uses conventions for destination construction and members:

```csharp
builder.Map<Customer, CustomerDto>();
```

Use explicit rules when a convention does not describe the intended mapping.
Morphant does not normalize names or start nested mappings automatically.
When no direct source member matches, it can
[`flatten` a nested source path](flattening.md) by joining member names.

Use [`IncludeMembers`](include-members.md) to opt a selected nested source
object into the same constructor and member conventions.

## Members

For a direct match, Morphant maps a property or field when all three
conditions hold.

- The source has one readable instance property or field with the exact,
  case-sensitive name.
- The destination member can be assigned during the current operation.
- C# provides an implicit conversion without a compiler warning.

If a case difference or incompatible conversion leaves a member unmapped,
[`MORPH0067`](diagnostics/MORPH0067.md) explains why. A missing source name
alone is silent. With [destination validation](settings/unmapped-member-validation.md),
[`MORPH0048`](diagnostics/MORPH0048.md) covers both cases instead.

Inherited members are included. Static members, indexers and inaccessible
members are ignored.

When constructing a destination, Morphant can initialize `init` properties,
required members and mutable fields. When [Update reuses an existing
destination](create-and-update.md#applying-member-rules), only settable
properties and mutable fields can receive new values by convention.

Use [`MemberSelection.Explicit`](settings/member-selection.md) to disable
automatic member mapping. `Auto()` enables the convention for one explicitly
listed member.

## Constructors

Automatic construction follows
[`ConstructorSelection`](settings/constructor-selection.md). Constructor
parameters are matched to readable source members by exact name first, then by
a unique case-insensitive name. Nested paths participate through auto
flattening. Optional parameters may keep their defaults.

Only accessible constructors with ordinary by-value parameters participate.
If no constructor can be selected unambiguously, choose an explicit
[destination method](api/README.md) or [`Convert`](api/convert.md).

## Tuples

Tuple elements map by semantic name, never by position. Unnamed elements need
explicit rules through their `ItemN` names. See [Tuple mapping](tuple-mapping.md)
for construction and Update examples.

## Destination types

Mappings can use classes, structs, records, tuples, nullable value types and
closed generic types. Interfaces, abstract classes and scalar types can also be
destinations, but Create needs an explicit result when Morphant cannot
construct one.

An existing interface or abstract destination can still be updated when its
members are assignable. For a custom whole-value mapping, use
[`Convert`](api/convert.md).

See [Declarative mapping](declarative-mapping.md) for explicit rules and
[Current limitations](limitations.md) for unsupported features.
