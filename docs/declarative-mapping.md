# Declarative mapping

[Documentation](README.md) → [Customizing mappings](README.md#customizing-mappings) → Declarative mapping

Start with [conventions](conventions.md). Add rules only where the models
differ.

```csharp
builder.Map<Customer, CustomerDto>();
```

Morphant reads `Configure` at compile time. It never calls it at runtime.
Keep settings and `Map` calls in an unconditional sequence
[inside the override](diagnostics/MORPH0074.md). Chain each pair's rules
directly on `Map`. Do not store or pass either builder.

## Map destination members

Use [`Members`](api/members.md) to rename a property, request a match by
convention or skip a member.

```csharp
builder.Map<OrderDto, Order>()
    .Members((source, _) => new()
    {
        DisplayName = source.Name,
        Revision = Auto(),
        LegacyCode = Ignore()
    });
```

- `DisplayName` takes the value of `Name`.
- `Auto()` looks up `Revision` by convention, even with
  explicit member selection.
- `Ignore()` skips `LegacyCode` and its [implicit constructor argument](api/members.md#constructor-parameters).
  An explicit `Auto()` on the parameter still requires a value.

Other members follow [`MemberSelection`](settings/member-selection.md).
Use [`Map`](nested-mapping.md) to call another mapping or
[`Value<T>`](api/declarative-expressions.md#exact-value-types) to specify
an expression's target type.

## Choose the destination

After [null handling](settings/null-handling.md), Morphant normally reuses a
supplied destination or [selects a constructor](settings/constructor-selection.md).
Use [`Construct`](api/construct.md) to supply arguments for a new destination.

```csharp
builder.Map<OrderDto, Order>()
    .Construct(source => new(source.Id));
```

## Existing destinations

Use [`Resolve`](api/resolve.md) when you also need to decide whether to reuse
an object. This mapping reuses a snapshot only if the IDs match.

```csharp
builder.Map<SnapshotDto, Snapshot>()
    .Resolve((source, previous) =>
    {
        if (previous.HasValue && previous.Value.Id == source.Id)
            return previous.Value;
        return new(source.Id);
    });
```

`previous` is an `Option` in both `Resolve` and `Members`. It is empty on
Create and when Update receives a null destination. Check `context.Operation`
to distinguish them. Always keep the [returned value](create-and-update.md).

For a factory, cache or interface, [choose a factory method](api/README.md#choose-a-method).
A [null factory result](api/construct-using.md#factory-result) ends the mapping
and skips `Members`.

## Lambda rules

Pass an inline lambda to `Construct`, `Resolve` or `Members`. Use a single
expression or a block with initialized locals, conditions, `return` and
`throw`. A local can hold a value or a set of member rules.

- Use `if`, `?:` or `switch` for alternative rules. Each path through a block
  must return or throw. A `switch` statement over `bool` with unguarded
  `case true` and `case false` needs no `default`.
- Use C# expressions and ordinary methods for individual values. For example,
  `int.TryParse(source.Code, out var code)` can introduce a local. You can
  also use `out _` or pass an existing local declared in this lambda.
- Leave `previous`, `result` and their members unchanged. Assignments,
  increments and `ref` arguments, including `ref source`, are invalid in
  value rules. For a read-only child, use a
  [standalone Update](nested-mapping.md#read-only-members).
- Use constants or accessible methods and members from outside the lambda.
  [Capture restrictions](diagnostics/MORPH0030.md) also apply to LINQ queries.

Only the selected branch and applicable rules are evaluated. Each written
call runs separately. Use a local to share a value. See
[constructor and member composition](api/members.md#constructor-parameters)
for automatic arguments and evaluation order.

For a complete algorithm, such as updating a collection by key in a loop,
use [`Convert`](api/convert.md).
