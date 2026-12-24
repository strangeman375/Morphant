# MORPH0002: Morphant runtime not found

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0002`

## Cause

The source generator is loaded, but the project does not reference the
compatible Morphant runtime types used by generated mappers.

## Fix

Reference the `Morphant` package as shown in the
[quick start](../quick-start.md). If you reference the runtime and
source generator separately, remove the standalone generator reference
or ensure the matching runtime is also referenced.
