# MORPH0069: Nested mapping refers to a base template

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0069`

## Cause

The pair is configured in a connected abstract base. Its configuration can
be reused, but the current mapper does not implement that exact pair. The call
will use external lookup and can fail if no mapping is registered.

## Fix

Register the pair on this mapper and use [`IncludeBase`](../api/include-base.md)
to import its rules. Alternatively, generate the base mapper or register the
intended external mapper and suppress the warning for this call.
