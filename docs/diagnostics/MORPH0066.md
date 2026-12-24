# MORPH0066: Repeated mapping setting

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0066`

## Cause

The same setting appears more than once in one mapper's `Configure` defaults
or on one mapping. This includes equal values and `Default`. The diagnostic
points to the repeated call and links to the first one.

## Fix

Keep a single call with the intended value. Remove the setting to inherit
it. You can override a mapper default on a mapping and override settings
from a connected base or an included mapping. See [Settings](../settings/README.md).
