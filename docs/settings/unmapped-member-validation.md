# Unmapped member validation

`UnmappedMemberValidation` reports supported members omitted from the final
declarative mapping. Its default is `None`.

| Value | Validation |
|---|---|
| `None` | Disabled |
| `Source` | Check source members |
| `Destination` | Check destination members |
| `Strict` | Check both sides |

```csharp
builder.Map<OrderDto, Order>()
    .UnmappedMemberValidation(UnmappedMemberValidation.Strict);
```

Unused source members produce
[`MORPH0047`](../diagnostics/MORPH0047.md); destination members that are not
mapped produce [`MORPH0048`](../diagnostics/MORPH0048.md). Both are warnings
and do not change the mapping.

Explicit expressions, conventions, `Auto()`, constructor arguments and nested
rules count according to their actual use. Use `Ignore()` in
[`Members`](../api/members.md#constructor-parameters) to mark a destination
member as intentionally unmapped.

Participation in one reachable branch of any enabled operation is enough.
This includes a constructor called by [`Resolve`](../api/resolve.md) when
Update replaces an existing destination. In Create, a guard such as
`source.Enabled && previous.HasValue` reads `Enabled`, but a nested Update
inside that branch cannot run and does not cover its target.

For a struct `S`, destination validation checks the same members for `S`
and `S?`. A [standalone `Update`](../nested-mapping.md#read-only-members)
such as `Update(source.Child, members.Child)` covers `Child` even if its
value can be null at runtime. Reading a member alone does not cover it.

Ignoring a constructor parameter also covers its uniquely matching member
when the member cannot be assigned `Ignore()` in `Members`. This includes
read-only members that support only a nested Update. Simply omitting an
optional or `params` argument leaves the member subject to validation.

`Destination` and `Strict` check unmentioned members even with
[`MemberSelection.Explicit`](member-selection.md). Assignments inside a
`ConstructUsing` or `ResolveUsing` factory do not count as member rules.

For [`IncludeMembers`](../include-members.md), the selected path counts as
used and the readable members of the included object are checked.

A `Construct`, `Resolve` or `Members` lambda can acknowledge an intentionally
unused source member without reading it when the mapping runs:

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

The discard must appear as a statement on its own in the lambda body. It can
refer to a direct source member, one nested member exposed by
`IncludeMembers`, or an included source object to acknowledge its complete
set of readable members. The getters on that path are not invoked.
For example, `_ = source.Customer.LegacyCode;` requires the matching
`IncludeMembers(source => source.Customer)` path. An unrelated path to the
same type does not qualify. Invalid discards produce
[`MORPH0031`](../diagnostics/MORPH0031.md) even when validation is `None`.

For `Convert`, see [setting applicability](README.md#applicability).

Configure an assembly default with `MorphantUnmappedMemberValidation`. See the
[settings overview](README.md) for levels and precedence, and
[Diagnostics](../diagnostics.md) for severity configuration.
