# MORPH0072: Nested Update cannot apply creation values

## Cause

During outer Create, an adaptive `Map` passes the prepared member to
nested Update. If the member is non-null and all mapped values are
constructor or init-only inputs, reusing the instance leaves those values
unchanged. This can discard input data.

## Fix

Use `Create(source.Child)` to replace the prepared value. To request
reuse explicitly, use `Update(source.Child, result.Child)` in a callback
that receives the result. See [nested mapping](../nested-mapping.md).

[All diagnostics](../diagnostics.md)
