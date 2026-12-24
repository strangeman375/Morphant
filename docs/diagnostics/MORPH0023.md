# MORPH0023: Mapping setting is not applicable

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0023`

## Cause

A setting is explicitly configured on a mapping that does not support it:

- `NullSourceHandling`, `NullDestinationHandling`, `ConstructorSelection`,
  `MemberSelection`, `Flattening` or `UnmappedMemberValidation` on a mapping
  with an effective `Convert` callback, including one inherited for the same pair;
- `NullDestinationHandling` when Update is disabled;
- `ConstructorSelection` without automatic constructor selection. Examples
  include scalar and tuple destinations, a factory, an explicitly chosen
  constructor and an Update-only mapping that can only reuse a destination.

An explicit `Default` is also diagnosed in these cases. Inherited defaults
can be shared with other mappings and do not produce this diagnostic.

## Fix

Remove the setting from the reported mapping. Keep shared defaults at the
mapper or assembly level, and configure the manual behavior inside `Convert`.
The diagnostic points to the setting and the incompatible mapping declaration.

Keep `ConstructorSelection` if an enabled operation can reach
`ByConvention()`. An Update-only mapping can select a constructor for a
null destination or a replacement in `Resolve`. With
`NullDestinationHandling.Throw`, a branch that requires an absent
destination cannot run during Update.

See [Settings](../settings/README.md#applicability).
