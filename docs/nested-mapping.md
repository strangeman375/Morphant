# Nested mapping

[Documentation](README.md) → [Nested mapping](README.md#nested-mapping) → Nested objects

Use `Map` inside a rule to call another mapping. For example,
`Address = Map<Address>(source.Address)` maps a child object.
Conventions and `Auto()` never call another mapping.

To copy a value such as `Customer.Name` directly, use
[flattening](flattening.md) for `CustomerName` or
[`IncludeMembers`](include-members.md) for `Name`.

## Forms

| Call | Nested operation |
|---|---|
| `Map(...)` | Update if the current value is available, otherwise Create |
| `Create(source)` | Always Create |
| `Update(source, destination)` | Always Update with the supplied destination |

In `Members`, `Customer = Map()` looks for a readable source member named
`Customer`, including the exact casing. If the name differs or changes,
[pass the source explicitly](diagnostics/MORPH0044.md). Specify the
destination type when Morphant cannot infer it.

```csharp
builder.Map<OrderDto, Order>()
    .Construct(source => new(
        source.Id,
        Map<Address>(source.Address)))
    .Members((source, _) => new()
    {
        Customer = Map(),
        BillingAddress = Map<Address>(source.InvoiceAddress),
        Audit = Create(source.AuditSnapshot)
    });
```

Declare the exact source and destination pair on the same mapper or
[register it with DI](runtime-dispatch.md#register-mappings).
The result must be implicitly convertible to the target member or parameter.
See [all call forms](api/declarative-expressions.md#nested-mapping-helpers).

## How `Map` chooses an operation

**Creating a parent can update a child.** A constructor or factory may
already have supplied a child. If `Map` can read that value, it selects
Update, even when the value is [null](#null-values).

| Where the child comes from | Nested operation |
|---|---|
| Readable, writable member on a new or factory-created result | Update |
| Readable member on an existing destination | Update |
| Tuple element explicitly supplied during construction, then mapped in `Members` | Update |
| Writable member without an accessible getter during Create | Create |
| Constructor or initializer input without a current value | Create |

When `Resolve` or `ResolveUsing` replaces the parent, `Map` reads the child
from the replacement. Writable members receive the nested result, which
can itself be a replacement.

For an existing parent, `Map` needs access to the current member, even
for a matching constructor argument. Use `Create(source.Child)` if the
getter is inaccessible.

### Null values

The current value must fit the nested destination type. For example, if
an `int?` member is null, `Map<int>(source.Id)` throws
[`NestedDestinationTypeMismatchException`](exceptions.md) before calling
Update. Use `Map<int?>` with a mapping to `int?` to pass null through, or
`Create<int>` to ignore the current value.

For declarative child mappings, the following policies apply.
[`Convert`](api/convert.md) handles nulls itself.

- **Null source.** By default, Create returns the destination type's default
  value and Update keeps the current child. Set
  [`NullSourceHandling.ReturnNull`](settings/null-handling.md#null-source)
  on the child mapping to clear a nullable child.
- **Null child with a non-null source.** When the nested destination type
  accepts null, Update applies the child mapping's
  [`NullDestinationHandling`](settings/null-handling.md#null-update-destination).

[`MORPH0071`](diagnostics/MORPH0071.md) warns when a nullable source can
produce null for a non-nullable target under the known policy. To skip a
missing source, use `source.Child is null ? Ignore() : Map()`.

### Children with creation-only values

Reusing a child that only accepts values during construction can leave
its initial values unchanged. For example, a record can keep an empty
name even when the source provides one.
[`MORPH0072`](diagnostics/MORPH0072.md) warns about this risk on parent
Create. Use `Create(source.Child)` to replace the child or
`Update(source.Child, result.Child)` to request reuse explicitly.

## Read-only members

Use a standalone Update to mutate a read-only reference member in place.
Eligibility depends on its declared type. Members declared as `object`,
`string` or `IReadOnlyList<T>` are excluded regardless of their actual value.

For a standalone call, pass `members.Address` from the object returned by
`Members`. Using `result.Address` here is [invalid](diagnostics/MORPH0046.md).
Import the namespace your IDE shows for the generated `OrderMembers` type.

```csharp
.Members((source, _) =>
{
    var members = new OrderMembers
    {
        Name = source.Name
    };

    Update(source.Address, members.Address);
    return members;
});
```

The call must be a separate statement. Morphant skips it if the child is null.
Otherwise the child can change in place, but the read-only member cannot
receive a replacement. Morphant discards the return value in this form only.

If a conditional [`Ignore()`](api/members.md#constructor-parameters) changes
which arguments the constructor receives, decide before the first nested
Update that needs the destination. Test the condition first or save it in
a local `bool` for later.
Waiting until after the call can produce
[`MORPH0042`](diagnostics/MORPH0042.md) on creation or replacement.
Reuse preserves statement order.

## Registration and result

Use the nested result unless you are updating a read-only member in place.
Update can return a replacement.

For declarative calls, the generator checks the operation on local and inherited
mappings ([`MORPH0070`](diagnostics/MORPH0070.md)).
A connected abstract base may supply only a configuration template
([`MORPH0069`](diagnostics/MORPH0069.md)). The generator cannot verify DI
registrations or arbitrary calls inside your own code.

See [mapping lookup](runtime-dispatch.md#mapping-context) and
[runtime exceptions](exceptions.md) for external mappings.
