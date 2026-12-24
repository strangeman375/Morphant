# MORPH0073: Concrete mapper needs a mapper attribute

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0073`

## Cause

A concrete subclass of `TypeMapper` has no `[MorphantMapper]` on itself or
any base class. The same error occurs when an unmarked concrete subclass of
a marked mapper registers its own pairs. Only the marked class gets generated
implementations for its registrations.

## Fix

Declare the mapper and any containing types `partial` and mark the mapper
with `[MorphantMapper]`. For a configuration template, make the class
abstract. A subclass that only needs the implementations of a marked base
can inherit them without registering the pairs again.

See [Configuration inheritance](../configuration-inheritance.md).
