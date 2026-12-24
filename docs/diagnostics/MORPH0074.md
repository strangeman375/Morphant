# MORPH0074: Configuration API used outside Configure

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0074`

## Cause

User code calls or references a configuration method outside the
`TypeMapper.Configure` override, or converts a value to `Member<T>` or
`ConstructorParameter<T>` there. Executing these operations throws
`RuntimeInvocationNotSupportedException`. A separate helper method stays
outside the override even when a mapping calls it.

## Fix

Keep registrations, settings and declarative rules inside `Configure`.
Return ordinary values from helpers. Use `IMapper.Map` or the
[direct mapping API](../create-and-update.md) to map at runtime.
For invalid marker positions inside callbacks, see
[MORPH0033](MORPH0033.md).
