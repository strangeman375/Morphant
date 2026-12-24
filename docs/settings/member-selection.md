# Member selection

[Documentation](../README.md) → [Settings](README.md) → Member selection

`MemberSelection` controls destination members that have no explicit
`Members` rule. Its default is `Auto`.

| Value | Unmentioned destination member |
|---|---|
| `Auto` | Use [conventions](../conventions.md#members), including [flattening](../flattening.md) |
| `Explicit` | Leave it unchanged |

Explicit rules always take precedence.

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

If you enable [destination validation](unmapped-member-validation.md),
`Explicit` still reports unmapped members. Use `Ignore()` for intentional
omissions.

Conventions and `Auto()` require a warning-free implicit C# conversion.
They prefer an exact, case-sensitive direct name. Members exposed through
[`IncludeMembers`](../include-members.md) also participate.
To call another mapping, use [`Map`, `Create` or `Update`](../nested-mapping.md).

`MemberSelection` applies to declarative mappings. For `Convert`, see
[setting applicability](README.md#applicability).

Configure an assembly default with `MorphantMemberSelection`. See the
[settings overview](README.md) for levels and precedence.
