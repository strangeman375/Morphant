# MORPH0042: Member rule cannot be applied

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0042`

## Cause

A member rule needs a destination too early, runs too late to initialize
a member or would change the order of two operations. The diagnostic
identifies the affected rule and operations.

## Fix

### An `init` property or read-only tuple element follows a factory

`ConstructUsing` and `ResolveUsing` return an already constructed object.
Initialize creation-only members and scalar `System.Tuple` elements
[inside the factory](../api/construct-using.md#factory-result).
Remove those assignments from `Members`. Use a settable property for
values that must change later.

Ordinary Update that reuses a destination skips `init` assignments.
Those assignments alone do not trigger this error.

### Construction depends on `result`

A constructor argument or initializer cannot [read `result`](../api/members.md#reading-result)
before it exists. Check conditions too, including a branch that uses
`Ignore()` to omit an implicit argument.

Supply the argument from `source` or an available `previous` value.
Read `result` in a writable member rule or guard the read so it runs only
on reuse. Checking `Operation == Update` alone still allows a null
destination or a replacement selected by `Resolve`.

### A nested Update runs before a constructor decision

A [standalone Update](../nested-mapping.md#read-only-members) needs the
destination to access its child. A later `Ignore()` may still affect the
constructor arguments. The diagnostic points to both statements.

- If only one branch needs the call, test the condition first.
- If both branches need it, save the condition in a local `bool` before
  Update and test it afterward. The call must leave the flag unchanged.
- If both branches need the argument, supply it explicitly.

### A constructor would read a local before an `out` write

In `new() { Ok = int.TryParse(s.Text, out n), Value = n }`, a constructor
that takes `value` from the second rule would read `n` before parsing.
The diagnostic points to both rules.

Move the parse before the return in `Members`. Use
`var ok = int.TryParse(s.Text, out n);` for an existing local or
`out var n` for a new one. Then write `return new() { Ok = ok, Value = n };`.
Reusing a destination skips construction and preserves statement order.
