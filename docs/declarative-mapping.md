# Declarative mapping

A bare mapping uses [automatic conventions](conventions.md):

```csharp
builder.Map<Customer, CustomerDto>();
```

When conventions are not enough, use [`Construct`](api/construct.md) or
[`Resolve`](api/resolve.md) to choose the destination and
[`Members`](api/members.md) to configure its members. See
[Choose a configuration method](api/README.md) for availability and overloads.

`Configure` is analyzed at compile time. Keep mapper settings and `Map`
registrations in an unconditional sequence, and keep each mapping on the
fluent chain returned by `Map`; do not store or pass either builder.
Calling [configuration methods outside the override](diagnostics/MORPH0074.md)
causes a compile-time error. Helpers can compute ordinary C# values.

## Choose the destination

Null handling runs before these destination rules. Choose at most one:

| Method | When it applies | Use it for |
|---|---|---|
| [`Construct`](api/construct.md) | No destination is available | Explicit constructor arguments |
| [`Resolve`](api/resolve.md) | Every Create and Update | Choosing reuse or replacement |
| [`ConstructUsing`](api/construct-using.md) | No destination is available | A factory or another custom creation method |
| [`ResolveUsing`](api/resolve-using.md) | Every Create and Update | Custom reuse or replacement logic |

`Construct` and `Resolve` are available when the destination has a supported
constructor. Their inline lambdas describe construction:

```csharp
builder.Map<OrderDto, Order>()
    .Construct(source => new(source.Id));
```

`Resolve` can use the existing destination:

```csharp
builder.Map<SnapshotDto, Snapshot>()
    .Resolve((source, previous) =>
    {
        if (previous.HasValue && previous.Value.Id == source.Id)
            return previous.Value;
        return new(source.Id);
    });
```

`ConstructUsing` and `ResolveUsing` are ordinary synchronous C# callbacks.
Use them for factories, caches, interfaces, abstract destinations or other
ready-made results:

```csharp
builder.Map<OrderDto, IOrder>()
    .ConstructUsing(source =>
        orderFactory.Create(source.Id));
```

Their context-aware overloads receive `MappingContext`, whose `Mapper` can
invoke another registered mapping.

If `ConstructUsing` or `ResolveUsing` returns `null`, that is the final mapping
result. `Members` is skipped, and null handling is not applied again.

## Map destination members

```csharp
builder.Map<OrderDto, Order>()
    .Members((source, _) => new()
    {
        DisplayName = source.Name,
        Revision = Auto(),
        LegacyCode = Ignore()
    });
```

A member value can supply a [matching automatic constructor argument](api/members.md#constructor-parameters).

| Rule | Meaning |
|---|---|
| Ordinary expression | Use that value |
| [`Auto()`](api/declarative-expressions.md) | Apply exact-name convention to this member |
| [`Ignore()`](api/declarative-expressions.md) | Skip the member and its implicit argument. An explicit parameter `Auto()` still requires a value |
| [`Map(...)`](api/declarative-expressions.md) | Run an explicit nested mapping |
| [`Value<T>(value)`](api/declarative-expressions.md) | Pin the exact receiving type |

Members not mentioned in `Members` follow the configured
[`MemberSelection`](settings/member-selection.md).

## Existing destinations

In `Resolve` and the overloads of `Members` that receive `previous`, the
`Option` indicates whether a non-null destination value was supplied:

```csharp
if (previous.TryGetValue(out var destination))
{
    // An existing destination is available.
}
```

`None` can mean Create or an Update whose destination is `null` and handled by
creating a replacement. Use the context overload and check
`context.Operation` when that distinction matters.

An Update can reuse the supplied instance or select a replacement. The caller
must always use the returned result.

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

If only destination selection needs custom logic, use `ConstructUsing` or
`ResolveUsing` and keep `Members` for the remaining rules. Use
[`Convert`](api/convert.md) for a complete algorithm, such as updating a
collection by matching keys in a loop or handling errors across the mapping.

See [Nested mapping](nested-mapping.md) for `Map`, `Create` and `Update` rules,
and [Constructor selection](settings/constructor-selection.md) for convention
construction.
