# MORPH0039: Construct or Resolve returned no destination

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0039`

## Cause

A reachable `Construct` or `Resolve` path returns `null` or `default` when the
operation requires an actual destination to continue. The message lists the
affected Create or Update cases.

## Fix

Return a construction expression on every affected path, reuse the available
value from `previous`, or
throw when mapping cannot continue. Do not use `null` or `default` as a
placeholder for an unhandled branch.

See [Declarative mapping](../declarative-mapping.md).
