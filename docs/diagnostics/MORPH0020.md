# MORPH0020: Convert cannot be combined with other mapping rules

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0020`

## Cause

The mapping combines `Convert` with `Construct`, `Resolve`, `ConstructUsing`,
`ResolveUsing`, `Members`, or `IncludeMembers`. `Convert` owns the complete
mapping and leaves no later construction or member step to apply.

## Fix

Choose one approach:

- keep `Convert` and perform the whole mapping in that callback; or
- remove `Convert` and describe construction and members with declarative
  rules.

See [Manual mapping](../api/convert.md).
