# MORPH0037: Constructor parameter rule is invalid

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0037`

## Cause

An effective constructor-parameter rule cannot be applied. Examples include an
`Auto()` rule without exactly one compatible source member, `Ignore()` on a
required parameter, a `Value<T>` type that differs from the parameter type, or
a `ByConvention()` override for a parameter absent from the selected
constructor.

An explicit `Auto()` requests a value even if the matching member is
ignored or the parameter is optional. Omitting an argument with `Ignore()`
fails if the parameter is required or the call would select a different
overload. For example, with both `Destination(int id)` and
`Destination(int id, string name = "initial")`, removing the second
argument from `new(source.Id, Ignore())` would change the constructor.

## Fix

Follow the reason in the diagnostic message. Supply a compatible expression,
omit only optional or `params` parameters, make `Value<T>` use the exact
parameter type, or update the named overrides to match the selected
constructor. If [`Members`](../api/members.md#constructor-parameters) supplies
the argument, check that value against the constructor parameter's input contract.
To keep ignoring a member on Update, supply the constructor argument with
`Auto()` when convention can resolve it, or pass an explicit value.

See [Constructor selection](../settings/constructor-selection.md).
