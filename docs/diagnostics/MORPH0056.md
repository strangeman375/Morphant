# MORPH0056: Mapping pair presentations conflict

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0056`

## Cause

Two registrations in one assembly use the same CLR types with different tuple
element names, nested nullable annotations, or uses of `dynamic` and `object`.
These differences affect the callbacks and member names available for that pair.
The same rule applies to open registrations inherited by different mappers,
even when the derived mappers supply different concrete type arguments.

## Fix

Use matching names and annotations throughout the assembly. For example,
register `(int Id, string Name)` with those names in each mapper, or introduce
a separate DTO for a different meaning. Top-level reference annotations can
differ. See [result nullability](../settings/null-handling.md#result-nullability).
