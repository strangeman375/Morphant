# MORPH0037: Constructor parameter rule is invalid

## Cause

An effective constructor-parameter rule cannot be applied. Examples include an
`Auto()` rule without exactly one compatible source member, `Ignore()` on a
required parameter, a `Value<T>` type that differs from the parameter type, or
a `ByConvention()` override for a parameter absent from the selected
constructor.

An `Ignore()` rule in `Members` also skips the matching `Auto()` argument.
Whether the rule is on the member or the argument, omission fails if the
parameter is required or the call would select a different overload.

## Fix

Follow the reason in the diagnostic message. Supply a compatible expression,
omit only optional or `params` parameters, make `Value<T>` use the exact
parameter type, or update the named overrides to match the selected
constructor. If [`Members`](../api/members.md#constructor-parameters) supplies
the argument, check that value against the constructor parameter's input contract.
To keep ignoring a member on Update, pass an explicit constructor value
instead of `Auto()`.

See [Constructor selection](../settings/constructor-selection.md).

[All diagnostics](../diagnostics.md)
