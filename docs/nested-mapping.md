# Nested mapping

Nested mapping is always explicit. A convention or `Auto()` rule never starts
another mapping automatically. The
[declarative expressions reference](api/declarative-expressions.md) lists
every `Map`, `Create`, and `Update` form.

## Forms

| Form | Operation |
|---|---|
| `Map(...)` | Use an available current destination value for Update; otherwise Create |
| `Create(source)` | Always nested Create |
| `Update(source, destination)` | Always nested Update |

The source can be inferred from the destination member name or supplied as an
expression. Add a generic destination argument when it cannot be inferred:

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

The nested source and destination types identify one exact
`ITypeMapper<TSource, TDestination>` mapping. Its result must be implicitly
convertible to the destination member or constructor parameter.

## How `Map` chooses an operation

`Map` uses the current value of its destination member or tuple element when
that value is available:

| Target state | Nested operation |
|---|---|
| Readable and writable member of a constructed or factory-created result | Update its current value |
| Writable member with no accessible getter during Create | Create |
| Tuple element explicitly supplied by construction, followed by a member rule | Update the supplied element |
| Readable member of an existing destination | Update its current value |
| Constructor or initializer input with no available current value | Create |

During outer Create or Update with a null destination, nested Update
receives the child prepared by the constructor or factory if the mapper can
read it. When updating an existing destination, `Map` needs access to the
current member, including for corresponding constructor arguments. Use
`Create(source.Child)` to replace a child whose getter is inaccessible.

With a null source, nested Update returns the current child by default.
Set [`NullSourceHandling.ReturnNull`](settings/null-handling.md#null-source)
on the child mapping to clear a nullable child.

[`MORPH0071`](diagnostics/MORPH0071.md) warns when a nullable source can
produce null for a non-nullable target under the known nested policy.
With the default policy, Create can return null and Update preserves its
argument. For an optional source, guard the call with
`source.Child is null ? Ignore() : Map()`.

An available current value is passed to nested Update even when it is `null`.
With a non-null source, that mapping applies its own
[`NullDestinationHandling`](settings/null-handling.md#null-update-destination),
and its operation remains Update.

When `Resolve` or `ResolveUsing` selects a replacement, nested member rules use
the replacement's member values. The returned nested result is assigned back
to the writable member.

If the child only accepts mapped values during construction, updating a
prepared instance leaves those values unchanged. For example, a child
record initialized with an empty name can keep that name even when the
source provides one. [`MORPH0072`](diagnostics/MORPH0072.md) warns about
this risk on outer Create. Use `Create(source.Child)` to replace the child
or `Update(source.Child, result.Child)` to request reuse explicitly.

## Read-only members

A readable reference-type property or field exposed by the generated member
plan can be updated in place. Its declared type determines eligibility. For
example, the plan omits read-only members declared as `object`, `string`, or
`IReadOnlyList<T>`, regardless of their current value.

`OrderMembers` below is the generated callback result type; import the
namespace shown for it by the IDE. Pass a member selected through this object
(`members.Address`), not through the callback's `result` destination.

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

`Update(..., members.Member)` must appear as a statement on its own. If the
current member value is `null`, the nested call is skipped because a
replacement could not be assigned back. Otherwise, nested Update runs in
place and its returned value is discarded because the member cannot be
reassigned.

When a conditional [`Ignore()`](api/members.md#constructor-parameters)
changes which arguments the constructor receives, make the decision
available before the first nested Update that needs the destination.
You can test the condition before the call or store it in a local `bool`
and test that flag afterward. Reading the condition for the first time
after the call can produce [`MORPH0042`](diagnostics/MORPH0042.md) on
creation or replacement. Reuse preserves the order of the statements.

## Registration and result

Declare a nested pair on the current mapper to use its implementation
directly. Register a pair with DI when another mapper supplies it.

For declarative calls the generator checks the selected operation against
local and inherited implementations ([`MORPH0070`](diagnostics/MORPH0070.md)).
A connected abstract base may supply only a configuration template
([`MORPH0069`](diagnostics/MORPH0069.md)). The generator does not inspect
DI registrations or arbitrary calls inside user code.

Except for the standalone read-only form above, always use the nested result.
A nested Update may reuse its destination or return a replacement; writable
destination members receive the returned value.

See [Dependency injection and `IMapper`](runtime-dispatch.md) for registration
and [Exceptions](exceptions.md) for lookup or destination-type failures.
