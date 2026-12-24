# MORPH0071: Nested mapping may assign null

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0071`

## Cause

A [nested call](../nested-mapping.md) receives a possibly null source and
assigns its result to a non-nullable reference. With a null source,
`ReturnNull` returns null. The default `ReturnDestination` returns null on
Create and preserves the supplied value on Update, which can itself be null.

## Fix

Guard the source, for example with `source.Child is null ? Ignore() : Map()`,
or make the target nullable. Use
[`NullSourceHandling.Throw`](../settings/null-handling.md) on the nested pair
if null indicates invalid input.
