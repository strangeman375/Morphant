# MORPH0042: Member rule cannot be applied

## Cause

A member rule reaches an operation where it cannot run. An explicit value for
an `init`-only member cannot be assigned after `ConstructUsing`/`ResolveUsing`
returns an already constructed result. The same restriction applies to a
scalar rule for a read-only `System.Tuple` element after a runtime factory.

Ordinary Update that reuses a destination skips its `init`-only assignments;
those rules alone do not produce this diagnostic.

A value required during construction cannot read `result` before the
destination exists. This occurs when an automatic constructor argument depends
on a member value or condition that itself needs `result`, or when an
initializer needs the not-yet-created destination. The same cycle occurs
if a condition on `result` decides whether to omit an implicit argument
with `Ignore()`. The diagnostic identifies the affected rule and operations.

A [standalone nested Update](../nested-mapping.md#read-only-members) needs
the destination before it can read the child. If a later condition decides
whether to omit an implicit constructor argument, Morphant cannot construct
the destination in time. The diagnostic points to the ignored member and
the earlier Update. Reusing an existing destination needs no constructor
and can still run the statements in their original order.

Two rules can also depend on the same local. For example, in
`new() { Ok = int.TryParse(s.Text, out n), Value = n }`, a constructor
that takes `value` from the second rule would read `n` before parsing.
The diagnostic points to both rules whenever construction would reverse
an `out` write and a read. Reusing the destination preserves their order.

## Fix

Initialize creation-only members inside the runtime factory and remove their
assignments from `Members`. Use a settable member if it must change afterward.

Supply an independent constructor value from `source` or an available
`previous` destination, then read `result` in a writable member rule.
Alternatively, guard `result` access with conditions that exclude creation.
`Operation == Update` alone does not exclude `Update(null)` or
a replacement selected by `Resolve`. See
[reading `result`](../api/members.md#reading-result) for valid examples.

If the nested Update should run only on one branch, put the condition
before the call. If both branches need the call, read the condition into
a local `bool` before Update and test that variable afterward. The call
must leave the flag unchanged. An explicit constructor argument also works
when the argument should be supplied on both branches.

For the parsing example, move the call before the return in `Members`.
Use `var ok = int.TryParse(s.Text, out n);` with the existing local, or
`out var n` to declare it in the call. Then use
`return new() { Ok = ok, Value = n };`. Both rules now have their values
before construction.

See [factory result rules](../api/construct-using.md#factory-result) for the
member operations allowed after a runtime callback.

[All diagnostics](../diagnostics.md)
