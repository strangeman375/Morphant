# Tuple mapping

[Documentation](README.md) → [Advanced mapping](README.md#advanced-mapping) → Tuples

Use [multiple inputs](#multiple-inputs), pass per-call data or return
[multiple outputs](#multiple-outputs) with a C# value tuple or
[`System.Tuple`](#systemtuple-and-ituple).

Morphant matches **by name**. The last mapping below swaps the values
because `X` maps to `X` and `Y` maps to `Y`.

```csharp
builder.Map<Customer, (string Name, int Id)>();
builder.Map<(int Id, string Name), CustomerDto>();
builder.Map<(int X, int Y), (int Y, int X)>();
```

## Multiple inputs

In `Configure`, declare a tuple containing the two objects and the tax
rate for this call.

```csharp
builder.Map<
    (Order Order, Customer Customer, decimal TaxRate),
    OrderDto>()
    .Members(source => new()
    {
        CustomerName = source.Customer.Name,
        Total = source.Order.Subtotal * (1m + source.TaxRate)
    });
```

In your application, pass the values together.

```csharp
var dto = mapper.Map<
    (Order Order, Customer Customer, decimal TaxRate),
    OrderDto>((order, customer, taxRate));
```

## Multiple outputs

In `Configure`, specify each result. The [nested mappings](nested-mapping.md)
for `OrderDto` and `AuditDto` must be available. If a nested call needs
extra data, include it in that call's source tuple.

```csharp
builder.Map<Order, (OrderDto Order, AuditDto Audit)>()
    .Members(source => new()
    {
        Order = Map<OrderDto>(source),
        Audit = Map<AuditDto>(source)
    });
```

In your application, deconstruct the result.

```csharp
var (orderDto, auditDto) = mapper.Map<
    Order,
    (OrderDto Order, AuditDto Audit)>(order);
```

## Named and unnamed elements

**Keep the declared order at the call site.** C# passes tuple elements
by position even if you swap the names. This also matters when converting
a mapper to `ITypeMapper`. [`MORPH0076`](diagnostics/MORPH0076.md) can catch
a permutation when the concrete generated mapper is visible.

| Element | How Morphant finds a value |
|---|---|
| Named | [Member conventions](conventions.md#members) require an exact name and compatible value. Constructor matching also allows a unique case-insensitive match. |
| Unnamed | Supply an explicit rule using `Item1`, `Item2` and so on. |

These rules apply per element, including in partially named tuples.
`Auto()` and `ByConvention()` cannot infer unnamed elements by position.

```csharp
builder.Map<Source, (int, string)>()
    .Members(source => new()
    {
        Item1 = source.Id,
        Item2 = source.DisplayName
    });
```

## Construction

`Construct` and `Resolve` accept one argument per tuple element in `new(...)`.

```csharp
builder.Map<Source, (int Id, string Name)>()
    .Construct(source => new(
        source.Id,
        source.DisplayName));
```

`Members` can also set the final value of an element.

```csharp
builder.Map<Source, (int Id, string Name)>()
    .Construct(source => new(source.Id, source.RawName))
    .Members(source => new()
    {
        Name = Normalize(source.RawName)
    });
```

Both explicit expressions run, even if identical. Rules that read `result`
see the initial tuple before assignments.

When construction supplies an element, a subsequent `Map` uses that value
for [nested Update](nested-mapping.md#how-map-chooses-an-operation).
The returned value becomes the final element. Use `Create` to replace it.

### Skipping an element

For `(int Id, string? Name)`, the result depends on both the
[constructor and member rules](api/members.md#constructor-parameters).

| Construction | Member rule | Name on creation or replacement |
|---|---|---|
| `new(ByConvention())` | `Name = Ignore()` | `null` |
| `new(source.Id, Auto())` | `Name = Ignore()` | Look up `source.Name` |
| `new(source.Id, Ignore())` | No rule, even with `MemberSelection.Auto` | `null` |
| `new(source.Id, Ignore())` | `Name = Auto()` | Look up `source.Name` |

With [strict validation](settings/unmapped-member-validation.md), a
Create-only mapping that skips `Name` without a member rule reports both
the unused `source.Name` and the unmapped element. If Update can reuse the tuple
and assign `source.Name` by convention, that assignment covers both sides.

For `Tuple<int, string?>`, the second element has no name. If `Item2` is
ignored, supply a value or use `new(source.Id, Ignore())` for `null`.

## Update

**Keep the returned tuple.** C# passes a `ValueTuple` by value.

```csharp
current = mapper.Map(source, current);
```

Update can replace individual fields and run nested mappings. Unmatched
fields keep their values.

`System.Tuple` elements are read-only. Reuse preserves the instance.
Scalar rules apply only during creation or replacement. An explicit nested
`Update` can still mutate an eligible object stored in an element.

## Runtime factories

[`ConstructUsing` and `ResolveUsing`](api/construct-using.md#factory-result)
return an already constructed tuple. `Members` can change writable
`ValueTuple` fields or update referenced objects in place. Replacing a
read-only `System.Tuple` element produces
[`MORPH0042`](diagnostics/MORPH0042.md).

## `System.Tuple` and `ITuple`

`System.Tuple<T...>` has no element names. Use explicit `ItemN` rules
in `Construct`, `Resolve` or `Members`. Morphant can create it without a
factory when every required element has a value.

Custom `ITuple` implementations follow [ordinary object conventions](conventions.md).
