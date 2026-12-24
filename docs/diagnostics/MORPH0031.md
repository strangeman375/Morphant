# MORPH0031: Unsupported mapping expression

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0031`

## Cause

An inline `Construct`, `Resolve`, or `Members` lambda uses unsupported
syntax. Examples include loops, `try`, `goto`, mutation in a value rule,
a method returning a set of member rules, and a nested
[source discard](../settings/unmapped-member-validation.md) outside an
included path.

## Fix

Use expressions, initialized locals, complete `if` or `switch` branches,
returns and throws. Build member rules directly in the lambda. A helper can
compute an individual member value. Use `Convert` for a custom algorithm
or a suitable `...Using` callback for destination selection.

See [Declarative mapping](../declarative-mapping.md).
