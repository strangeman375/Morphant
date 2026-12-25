# Dependency injection and `IMapper`

[Documentation](README.md) → [Integration](README.md#integration) → Dependency injection

Use `IMapper` to call [Create or Update](create-and-update.md) through DI.
If you already have the exact mapper, you can [call it directly](#calling-without-di).

## Register mappings

Register the generated mapper, the pairs that callers need from DI, and
`IMapper`. The example exposes two entry points through
`Microsoft.Extensions.DependencyInjection`.

```csharp
services.AddScoped<ApplicationMapper>();

services.AddScoped<ITypeMapper<OrderDto, Order>>(
    provider => provider.GetRequiredService<ApplicationMapper>());
services.AddScoped<ITypeMapper<CustomerDto, Customer>>(
    provider => provider.GetRequiredService<ApplicationMapper>());

services.AddScoped<IMapper, Mapper>();
```

Resolve all pairs from one mapper to the same scoped instance. You can
inject dependencies through its constructor. Pairs used only by nested
calls within that mapper need no DI registration.

Register pairs from other assemblies the same way. Morphant does not scan
assemblies or generate DI registrations.

## How a mapping is found

The application `IMapper` asks the current `IServiceProvider` for
`IEnumerable<ITypeMapper<TSource, TDestination>>`. A custom provider must
support this exact lookup. Morphant never retries with a base type or an
open generic type.

| Registrations for the pair | Result |
|---|---|
| None | `MappingNotFoundException` |
| One valid mapper | The mapping runs |
| One registration that returns null | `InvalidMappingRegistrationException` |
| More than one, in any order | `AmbiguousMappingException` |

C# uses the argument types to infer the pair for Update. For example,
`mapper.Map(dog, dto)` requests `Dog` if `dog` is declared as `Dog`.
To use a registered [base mapping](runtime-polymorphism.md), specify
`mapper.Map<Animal, Dto>(dog, dto)`.

## Mapping context

In a factory or `Convert`, `MappingContext.Operation` identifies Create or
Update and `MappingContext.Mapper` lets you call another mapping.
[Declarative lambdas](api/README.md#callback-inputs) can only read `Operation`.

Nested calls, including `context.Mapper.Map`, prefer an exact pair on the
current mapper, including inherited pairs. This takes priority over DI.
For an external pair the same provider performs a fresh lookup. Nested
calls inside the selected mapper then prefer its own pairs.

Use `context.Mapper` only during the current top-level call. Do not retain it
or use it concurrently. Parallel calls through the application `IMapper`
have independent scopes.

## Returned result

For Create, specify both types in `mapper.Map<OrderDto, Order>(source)`.
Supplying a destination selects Update, even with a literal null, as in
`mapper.Map<OrderDto, Order>(source, null)`.

Keep the result. Update can replace the destination.

```csharp
destination = mapper.Map(source, destination);
```

When the result can be null, [choose a nullable destination type](settings/null-handling.md#result-nullability).

## Calling without DI

Import `Morphant` for the `Create` and `Update` extension methods. They
supply the mapping context. Pass only the source and, for Update, the
destination.

```csharp
ITypeMapper<OrderDto, Order> typeMapper = new ApplicationMapper();

var created = typeMapper.Create(orderDto);
var updated = typeMapper.Update(orderDto, order);
```

Direct calls can return null even when the generated interface declares
a non-nullable reference result. See [result nullability](settings/null-handling.md#result-nullability).

The source type is invariant. An `ITypeMapper<Animal, Dto>` accepts a `Dog`
value in both `Create` and `Update`. A caller that requests
`ITypeMapper<Dog, Dto>` needs a mapper that implements that pair.

Nested calls can use each exact pair declared by the same generated mapper.
For a handwritten implementation of `ITypeMapper<TSource, TDestination>`,
only the pair selected for the top-level call is available. To reach other
pairs, register them with DI and use the application `IMapper`.

See [Nested mapping](nested-mapping.md) for nested operations and
[Exceptions](exceptions.md) for runtime failure types.
