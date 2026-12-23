# Quick start

## Install Morphant

The Morphant package includes the runtime, source generator and C# analyzer.

```shell
dotnet add package Morphant
dotnet add package Microsoft.Extensions.DependencyInjection
```

Reference Morphant directly in each project that declares mappers. A project
that only calls a library's compiled mappers can use its transitive runtime dependency.
Libraries and the application must use compatible Morphant versions; see
[Version compatibility](compatibility.md).

## Declare a mapping

```csharp
using Morphant;

public sealed class Customer
{
    public string Name { get; set; } = string.Empty;
}

public sealed class CustomerDto
{
    public string Name { get; set; } = string.Empty;
}

[MorphantMapper]
public sealed partial class ApplicationMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Customer, CustomerDto>();
}
```

The generated `ApplicationMapper` implements
`ITypeMapper<Customer, CustomerDto>` and maps `Name` by
[convention](conventions.md).

## Register it with DI

Register the concrete mapper, its application entry point and `IMapper` with
`Microsoft.Extensions.DependencyInjection`.

```csharp
using Microsoft.Extensions.DependencyInjection;

services.AddScoped<ApplicationMapper>();
services.AddScoped<ITypeMapper<Customer, CustomerDto>>(
    provider => provider.GetRequiredService<ApplicationMapper>());
services.AddScoped<IMapper, Mapper>();
```

If you expose several pairs from one mapper through DI, register them against
the same scoped instance. A pair used only inside that mapper needs no DI
registration.

## Create and update

Resolve `IMapper` from the current application scope:

```csharp
var created = mapper.Map<Customer, CustomerDto>(customer);

var existing = new CustomerDto();
existing = mapper.Map(customer, existing);
```

The source-only overload performs Create. Supplying a destination performs
Update, even when that destination is `null`.

Always keep the returned value. Update may mutate and reuse `existing`, or
return a replacement.

## Add explicit rules

Use [`Construct`](api/construct.md) and [`Members`](api/members.md) when
conventions are not enough:

```csharp
builder.Map<OrderDto, Order>()
    .Construct(source => new(source.Id))
    .Members((source, _) => new()
    {
        DisplayName = source.Name,
        Revision = Auto(),
        LegacyCode = Ignore()
    });
```

Use [`Convert`](api/convert.md) when the whole mapping is clearer as ordinary
synchronous C#:

```csharp
builder.Map<string, Uri>()
    .Convert(source =>
        new Uri(source!, UriKind.RelativeOrAbsolute));
```

Continue with [Choose a configuration method](api/README.md),
[Create and Update](create-and-update.md), [Conventions](conventions.md), or
[Dependency injection and `IMapper`](runtime-dispatch.md). For reusable mapper
bases, see [Configuration inheritance](configuration-inheritance.md).

To use a generated mapper directly, see
[Calling without DI](runtime-dispatch.md#calling-without-di).
