# Create and Update

Every mapping has two operations:

| Call | Operation |
|---|---|
| `mapper.Map<TSource, TDestination>(source)` | Create |
| `mapper.Map(source, destination)` | Update |

Create produces a destination without an existing value. Update receives a
destination, but may reuse it or return a replacement. Always keep the returned
value.

```csharp
destination = mapper.Map(source, destination);
```

[`MORPH0075`](diagnostics/MORPH0075.md) warns about discarded Update
results for value types and calls with a null or default destination.
Keep the result for reference types too, since Update can replace an object.

## Choosing the destination

- [`Construct`](api/construct.md) and
  [`ConstructUsing`](api/construct-using.md) run when no destination is
  available.
- After null handling, [`Resolve`](api/resolve.md) and
  [`ResolveUsing`](api/resolve-using.md) choose the result for every Create
  and Update.
- Without an explicit rule, Morphant uses constructor conventions when
  possible.

`Resolve` can inspect `previous` to decide whether to
reuse the existing destination:

```csharp
.Resolve((source, previous) =>
{
    if (previous.TryGetValue(out var destination) && destination.Id == source.Id)
        return destination;
    return new(source.Id);
});
```

## Applying member rules

Create can assign constructor arguments, `init` properties, settable
properties and mutable fields. During Update, a replacement constructed by
`Resolve` also receives applicable creation-only rules. Reusing an existing
destination applies only post-construction rules, so its creation-only
members keep their values. Reusing a fully immutable destination leaves it
unchanged. To return a replacement on Update, use `Resolve` or `ResolveUsing`.

[`Members`](api/members.md) may use `previous` to read the supplied
destination and `result` to read the destination selected for the current
operation.

For differences between mutable value tuples and read-only `System.Tuple`,
see [Tuple Update](tuple-mapping.md#update).

## Null values

With a null source, Create returns the default value of the destination type
and Update returns the supplied destination. Change this behavior with
[`NullSourceHandling`](settings/null-handling.md).

When the source is available, `NullDestinationHandling.Create` treats a null
Update destination as unavailable and uses the creation rules. The operation
exposed by `MappingContext.Operation` remains Update.

[`MappingMode`](settings/mapping-mode.md) controls whether Create and Update
may be called.

## Manual mappings

[`Convert`](api/convert.md) receives the source, optional previous destination
and mapping context, then returns the final result. Constructor, member and
null-handling rules are not applied around it.

See [Choose a configuration method](api/README.md) for the complete decision
table and overload reference.
