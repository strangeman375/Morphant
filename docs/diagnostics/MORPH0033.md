# MORPH0033: Invalid declarative API use

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0033`

## Cause

A declarative API such as `Auto`, `Ignore`, `Value`, `ByConvention`, `Map`,
`Create`, `Update` or `context` is used in an unsupported position within a mapping callback.

## Fix

Use these methods only in the positions shown in
[Declarative mapping](../declarative-mapping.md) and
[Nested mapping](../nested-mapping.md). Do not call them from `Convert`, save
their marker values for later runtime use, or wrap them in unrelated runtime
operations. Pass [`ByConvention()`](../api/declarative-expressions.md#convention-and-value-helpers)
directly to the construction expression.
