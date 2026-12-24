# Mapping recipes

[Documentation](README.md) → [Getting started](README.md#getting-started) → Recipes

Use these examples inside [`Configure`](quick-start.md#declare-a-mapping).

[Rename a member](#rename-a-member) ·
[Constructor argument](#fill-one-constructor-parameter-explicitly) ·
[Factory](#create-an-interface-through-a-factory) ·
[Nested object](#map-a-nested-object) ·
[Collection](#map-a-collection-with-custom-code)

## Rename a member

Use [`Members`](api/members.md) for the rename. By default, other members map by convention.

```csharp
builder.Map<CustomerDto, Customer>()
    .Members((source, _) => new()
    {
        Name = source.DisplayName
    });
```

## Fill one constructor parameter explicitly

Override `tenantId` and let [`ByConvention()`](api/construct.md) supply the rest.

```csharp
builder.Map<OrderDto, Order>()
    .Construct(source => new(
        ByConvention(),
        new()
        {
            tenantId = source.Tenant.ExternalId
        }));
```

## Create an interface through a factory

Call an injected factory from [`ConstructUsing`](api/construct-using.md).

```csharp
builder.Map<OrderDto, IOrder>()
    .ConstructUsing(source =>
        orderFactory.Create(source.Id));
```

Use [`ResolveUsing`](api/resolve-using.md) instead when the factory also
decides whether to reuse an existing destination.

## Map a nested object

Use `Map` to call the mapping for the child.

```csharp
builder.Map<OrderDto, Order>()
    .Members((source, _) => new()
    {
        Address = Map<Address>(source.Address)
    });
```

Declare the `AddressDto -> Address` pair on this mapper or register its
external implementation with DI. See [Nested mapping](nested-mapping.md).

## Map a collection with custom code

Use [`Convert`](api/convert.md) and LINQ to map each element explicitly.
The example returns an empty list for a null source.

```csharp
builder.Map<IReadOnlyList<OrderDto>, List<Order>>()
    .Convert((source, _, context) =>
        source is null
            ? new List<Order>()
            : source
                .Select(context.Mapper.Map<OrderDto, Order>)
                .ToList());
```

Make the `OrderDto` to `Order` mapping available on the same mapper or
[register it with DI](runtime-dispatch.md#register-mappings).
