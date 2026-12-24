# MORPH0067: Convention cannot map a matching source member

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0067`

## Cause

A destination member is left unmapped because the source name differs in case
or the direct member or flattened path has no supported warning-free implicit
conversion. A direct match takes priority over flattened paths.

This warning applies to implicit member conventions even when unmapped member
validation is off. After `ConstructUsing` or `ResolveUsing`, conventions
can assign writable members only. Set `init` properties in the factory.
With destination or strict validation, [`MORPH0048`](MORPH0048.md) reports
the omission instead.

## Fix

Assign an explicit value in [`Members`](../api/members.md). Check for null
before using a nullable source. Use a [nested mapping](../nested-mapping.md)
for a separate pair or `Ignore()` to skip this member intentionally.
