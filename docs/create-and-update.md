# Create and Update

[Documentation](README.md) → [Basic mapping](README.md#basic-mapping) → Create and Update

The arguments to `IMapper.Map` determine the operation. Both are enabled
by default. [`MappingMode`](settings/mapping-mode.md) can restrict a mapping
to one operation.

| Call | Operation |
|---|---|
| `mapper.Map<TSource, TDestination>(source)` | Create |
| `mapper.Map(source, destination)` | Update, even when `destination` is null |

**Keep the returned value.** Update may reuse the destination or replace it,
even for reference types.

```csharp
destination = mapper.Map(source, destination);
```

[`MORPH0075`](diagnostics/MORPH0075.md) warns about discarded Update
results for value types and calls with a null or default destination.

## Choosing the destination

By default, Morphant reuses an existing destination or
[selects a constructor](settings/constructor-selection.md).
Use [`Resolve`](api/resolve.md) to choose when to reuse an object, for example
when its ID matches. For custom creation, [choose a factory](api/README.md#choose-a-method).

## Applying member rules

| Destination | What Morphant can assign |
|---|---|
| Newly constructed by convention, `Construct` or `Resolve` | Constructor arguments, `init` and settable properties, mutable fields |
| Reused or returned by a [factory](api/construct-using.md#factory-result) | Settable properties and mutable fields |

A reused immutable object stays unchanged. Use `Resolve` or
[`ResolveUsing`](api/resolve-using.md) to return a replacement on Update.
For tuple destinations, see [Tuple Update](tuple-mapping.md#update).

In [`Members`](api/members.md), `previous` refers to the original destination.
`result` refers to the one selected for this operation.

## Null values

By default, a null source makes Create return `default(TDestination)` and
Update return the supplied destination. [`NullSourceHandling`](settings/null-handling.md)
runs first.

With a non-null source and a null Update destination, the default
[`NullDestinationHandling.Create`](settings/null-handling.md#null-update-destination)
uses the creation rules. `MappingContext.Operation` remains Update.

## Manual mappings

[`Convert`](api/convert.md) handles nulls, construction and member assignments
itself and returns the final result.
