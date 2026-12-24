# MORPH0038: Previous destination is unavailable

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0038`

## Cause

`Resolve` reads or returns the value of `previous` on a reachable path where no existing
destination is available. This includes Create and an Update that is allowed to
create a replacement for a null destination.

## Fix

Check `previous.HasValue` or `TryGetValue` before using its value and provide
a construction expression or throw on the empty path. Put the check before
any local initializer that reads `previous.Value`. Alternatively, restrict the mapping
to operations where a destination is guaranteed and use
`NullDestinationHandling.Throw` for null Update destinations.

In a `switch`, `case "reuse" when previous.HasValue` can safely return
`previous.Value`. If the guard reads a property or calls a method before
checking availability, Morphant may still report this diagnostic. Keep
that evaluation in the guard and check `previous.HasValue` inside the
case, preserving the original fallback when the check fails.

See [Declarative mapping](../declarative-mapping.md).
