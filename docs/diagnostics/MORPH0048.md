# MORPH0048: Destination member is not mapped

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0048`

## Cause

`UnmappedMemberValidation.Destination` or `Strict` is enabled and the
mapping leaves the reported member unmapped. This check also covers
members matched to parameters of the selected constructor. The warning
does not change generated behavior.

## Fix

Map the member by convention, `Auto()`, an explicit value, or a nested mapping.
Use `Ignore()` in `Members` for an intentional omission. If you cannot
assign a rule to the member, explicitly ignore the matching optional or
`params` argument in `Construct` or `Resolve`. You can also relax
`UnmappedMemberValidation` or configure the warning severity.

See [Unmapped member validation](../settings/unmapped-member-validation.md).
