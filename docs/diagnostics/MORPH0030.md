# MORPH0030: Mapping expression is unavailable

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0030`

## Cause

The generated mapper cannot access part of a callback, or an expression
does not satisfy the input type or nullability requirements where it is
used. This includes a `Members` value used as a constructor argument.
The end of the diagnostic identifies the problem.

## Fix

### Inaccessible name or incompatible value

These checks apply to [all mapping callbacks](../api/README.md#callback-forms),
including factories and `Convert`.

- Use constants or accessible mapper or static members. Avoid file-local
  symbols, non-constant locals and local functions from `Configure`.
- For nullable values, supply a value the target accepts, for example
  with `??`.

### A nested lambda or LINQ query captures a callback input

In `Construct`, `Resolve` and `Members`, nested lambdas and query clauses
such as `select` cannot capture `previous`, `result` or `context` directly.
Read the value first, for example `var offset = result.Offset;`, then
use `offset` in the query.

### Collection initializer with caller information

If `Add` uses caller-information parameters, the diagnostic may include
`CS8852` for a later `init` assignment in the same initializer or `CS4032`
for `await` in a nested property collection initializer.

Move the entire object creation into an accessible mapper or static method
and call it from the callback. If an async operation surrounds the
initializer, move that operation as a whole.
