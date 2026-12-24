# Unmapped member validation

[Documentation](../README.md) → [Settings](README.md) → Unmapped member validation

Enable `UnmappedMemberValidation` to catch omissions as your models change.
It checks supported members of declarative mappings. The warnings leave
the mapping unchanged.

| Value | Checks |
|---|---|
| `None` (default) | Disabled |
| `Source` | Unused source members ([`MORPH0047`](../diagnostics/MORPH0047.md)) |
| `Destination` | Unmapped destination members ([`MORPH0048`](../diagnostics/MORPH0048.md)) |
| `Strict` | Both sides |

```csharp
builder.Map<OrderDto, Order>()
    .UnmappedMemberValidation(UnmappedMemberValidation.Strict);
```

**Intentional omissions.** Use `Ignore()` in [`Members`](../api/members.md#constructor-parameters)
for a destination member. For an unused source member, write a standalone
discard in `Construct`, `Resolve` or `Members`. Morphant skips the getters
on that path at runtime.

```csharp
.Members(source =>
{
    _ = source.LegacyValue;

    return new()
    {
        Name = source.Name
    };
});
```

## Included source members

[`IncludeMembers`](../include-members.md) marks the selected path as used
and checks the included object's readable members. A discard can name a
direct source member, an exposed member or an entire included object to
acknowledge all its readable members.

For example, `_ = source.Customer.LegacyCode;` requires
`IncludeMembers(source => source.Customer)`. Including another path to
the same type is insufficient. Invalid discards produce
[`MORPH0031`](../diagnostics/MORPH0031.md) even with validation disabled.

## What counts as mapped

A member needs to participate in only one reachable branch of any enabled
operation. Expressions, conventions, `Auto()`, constructor arguments and
nested rules count according to actual use.

- A constructor called by [`Resolve`](../api/resolve.md) when Update replaces
  an object counts. On Create, `source.Enabled && previous.HasValue` reads
  `Enabled`, but a nested Update inside that branch cannot run.
- A [standalone Update](../nested-mapping.md#read-only-members) covers its
  destination member even if the child can be null. Reading it alone does
  not count.
- Ignoring a constructor parameter covers its uniquely matching member if
  `Members` cannot assign `Ignore()` to it. This includes read-only members
  that only support nested Update. Omitting an optional or `params`
  argument leaves the member subject to validation.
- Assignments inside `ConstructUsing` or `ResolveUsing` do not count as member
  rules. For `Convert`, see [applicability](README.md#applicability).

`Destination` and `Strict` also check unmentioned members with
[`MemberSelection.Explicit`](member-selection.md). They check the same
destination members for a struct `S` and its nullable form `S?`.

Use `MorphantUnmappedMemberValidation` for the [assembly default](README.md#assembly-defaults).
[Change warning severity](../diagnostics.md#configure-severity) in `.editorconfig`.
