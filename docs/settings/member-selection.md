# Member selection

`MemberSelection` controls destination members that have no explicit
`Members` rule. Its default is `Auto`.

| Value | Unmentioned destination member |
|---|---|
| `Auto` | Map it by exact-name convention when the conversion is valid |
| `Explicit` | Leave it unchanged |

Explicit rules always take precedence:

```csharp
builder.Map<OrderDto, Order>()
    .MemberSelection(MemberSelection.Explicit)
    .Members((source, _) => new()
    {
        Name = source.DisplayName,
        Revision = Auto(),
        LegacyCode = Ignore()
    });
```

- `Name` uses the explicit expression.
- `Revision` explicitly requests convention mapping.
- `LegacyCode` is intentionally ignored.

`Explicit` leaves unmentioned members unchanged. The default
[destination validation](unmapped-member-validation.md) still warns about
unmapped members. Use `Ignore()` for intentional omissions.

Conventions and `Auto()` require a warning-free implicit C# conversion. They
prefer an exact, case-sensitive direct name and can use
[`auto flattening`](../flattening.md). They never start a nested mapping; use
an explicit [`Map`, `Create` or `Update`](../nested-mapping.md).
Members exposed through [`IncludeMembers`](../include-members.md) participate
in the same lookup.

`MemberSelection` applies to declarative mappings. For `Convert`, see
[setting applicability](README.md#applicability).

Configure an assembly default with `MorphantMemberSelection`. See the
[settings overview](README.md) for levels and precedence.
