# MORPH0076: Tuple elements are out of order

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0076`

## Cause

The same tuple names appear in a different order at a direct mapping call
or a conversion from a concrete mapper to `ITypeMapper`. For example,
the mapper expects `(int Id, int Count)` and the caller uses
`(int Count, int Id)`. The first value still goes to `Id`.

The check covers named positions of a source or destination value tuple when
the implementation is generated in the same project. It skips unnamed
positions, simple renames and differences in capitalization. Calls through
`IMapper` or an existing interface variable do not identify a concrete mapper.

## Fix

Use the order declared by the mapping. Reorder the values as well as their
labels. See [Tuple mapping](../tuple-mapping.md).
