# MORPH0046: Nested Update destination is invalid

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0046`

## Cause

A nested `Update` needs a compatible current destination. This also applies
when [`Map` selects Update](../nested-mapping.md#how-map-chooses-an-operation).
The current value may be unavailable, ambiguous or incompatible with the
nested destination type. For example, a member of type `long` can accept the
result of `Map<int>`, but its current value cannot serve as the `int` destination.
User-defined casts cannot make an existing object an instance of an unrelated
class. For tuples, element names can differ, but a `string?` element cannot
safely supply a required `string` element.

A standalone `Update` for a read-only member must refer to that member through
the generated `Members` callback result type.

## Fix

Pass a compatible current destination to `Update`. With `Map`, check the
readable member and the nested pair's destination type. Use `Create` if
the nested mapping should always produce a fresh value. A writable member
is required when a replacement result must be assigned back.

For a standalone call, use `Update(source.Child, members.Child)`, where
`members` is the generated object returned from `Members`. Access through the
callback's `result.Child` or an unrelated object is not supported. See the
[read-only member example](../nested-mapping.md#read-only-members).
