# MORPH0075: Update result is discarded

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0075`

## Cause

An Update call used as a statement discards its return value. The destination
has a value type, including a nullable value type or a type parameter constrained
to a struct, or the call supplies a constant null or a default value.

A value is passed by copy. Changes to objects referenced by the copy can
still be visible. With a null destination, Update can return a newly created
object. The check covers the two-argument `Map` on `Mapper` or `IMapper`,
`ITypeMapper.Update` and the `Update` extension.

## Fix

Keep the returned value, for example `destination = mapper.Map(source, destination);`.
Use `_ = mapper.Update(source, destination);` to discard it deliberately.

A reference stored in a variable might be null or might be replaced. The
analyzer does not predict those outcomes. See [Create and Update](../create-and-update.md).
