# Flatten nested source members

[Documentation](README.md) → [Nested mapping](README.md#nested-mapping) → Flattening

Auto flattening maps a destination name to a nested source path by joining
property and field names.

```csharp
// CustomerAddressCity <- source.Customer.Address.City
builder.Map<Order, OrderDto>();
```

[Flattening](settings/flattening.md) is on by default for constructor parameters
and destination members. Paths can have any depth. Each segment must be a
readable instance property or field. Member names must match exactly.
For parameters, Morphant looks for an exact match first, then a unique
case-insensitive match.
Morphant does not remove underscores, normalize words, call methods or start a
nested mapping.

## Precedence and ambiguity

Morphant checks explicit rules, direct root members, direct
[`IncludeMembers`](include-members.md) members, root flattened paths, and
included flattened paths, in that order. A direct member takes precedence even
when its type is incompatible. A nested path is considered only when its value
can be assigned to the target without conversion or nullability warnings.

If several compatible paths have the same joined name, Morphant reports
[`MORPH0051`](diagnostics/MORPH0051.md) instead of choosing by declaration
order. Select the intended path explicitly.

```csharp
.Members(source => new()
{
    CustomerAddressCity = source.Customer.Address.City
})
```

[`MemberSelection.Explicit`](settings/member-selection.md) disables implicit
destination-member flattening. `Auto()` requests it again for one listed
member. Constructor conventions still use flattening.

## Nullable paths

If an intermediate object can be `null`, the flattened value is nullable.
For example, an `int` at the end of that path needs a nullable target such
as `int?`. A missing object produces `null`. The same rule applies to
reference types and constructor arguments.

Use an explicit expression when your application has a stronger invariant or
needs a fallback value.

Flattening works in one direction. For a nested destination, configure
[the child mapping](nested-mapping.md) explicitly.
