# MORPH0043: Members returned no rules

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0043`

## Cause

A reachable path through `Members` returns `null` or `default`. Morphant cannot
obtain member rules from that path.

## Fix

Return a member initializer on every reachable path, even when it is empty, or
throw when the path must not continue:

```csharp
.Members(source => source.Skip
    ? new()
    : new() { Value = source.Value })
```

An omitted `Members` call and an empty `new()` are both valid.
