# MORPH0072: Nested Update cannot apply creation values

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0072`

## Cause

During outer Create, an adaptive `Map` passes the prepared member to
nested Update. If the member is non-null and all mapped values are
constructor or init-only inputs, reusing the instance leaves those values
unchanged. This can discard input data. The warning also applies when
`Resolve` always returns the existing child if one is available. If
`Resolve` can replace that child, the generator skips this warning.

## Fix

Use `Create(source.Child)` to replace the prepared value. To request
reuse explicitly, use `Update(source.Child, result.Child)` in a callback
that receives the result. See [nested mapping](../nested-mapping.md).
