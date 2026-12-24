# Quick start

## Install Morphant

The Morphant package includes the runtime, source generator and C# analyzer.
Create a console project and install Morphant and the DI container.

```shell
dotnet new console -n MorphantDemo
cd MorphantDemo
dotnet add package Morphant
dotnet add package Microsoft.Extensions.DependencyInjection
```

Reference Morphant directly in each project that declares mappers. A project
that only calls a library's compiled mappers can use its transitive runtime dependency.
Libraries and the application must use compatible Morphant versions; see
[Version compatibility](compatibility.md).

## Declare a mapping

Create `ApplicationMapper.cs` in the project directory.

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

The source generator [reads `Configure` at compile time](declarative-mapping.md).
Morphant never calls it at runtime.

The generated `ApplicationMapper` implements
`ITypeMapper<Customer, CustomerDto>` and maps `Name` by
[convention](conventions.md).

## Register it with DI

Replace the contents of `Program.cs` with the following registrations.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Morphant;

var services = new ServiceCollection();
services.AddScoped<ApplicationMapper>();
services.AddScoped<ITypeMapper<Customer, CustomerDto>>(
    provider => provider.GetRequiredService<ApplicationMapper>());
services.AddScoped<IMapper, Mapper>();
```

If you expose several pairs from one mapper through DI, register them against
the same scoped instance. A pair used only inside that mapper needs no DI
registration.

## Create and update

Append this code to `Program.cs` to resolve `IMapper` in a scope and map a
customer.

```csharp
using var root = services.BuildServiceProvider();
using var scope = root.CreateScope();
var mapper = scope.ServiceProvider.GetRequiredService<IMapper>();

var customer = new Customer { Name = "Ada" };
var created = mapper.Map<Customer, CustomerDto>(customer);
System.Console.WriteLine(created.Name);

customer.Name = "Grace";
var existing = new CustomerDto();
var updated = mapper.Map(customer, existing);
System.Console.WriteLine(updated.Name);
```

Run `dotnet run`. The first call creates a DTO and prints `Ada`. The second
updates `existing` and prints `Grace`. Supplying a destination selects Update
even when that destination is `null`.

Always keep the returned value. Update may mutate and reuse `existing`, or
return a replacement.

## Add explicit rules

The following examples show other mappings you can declare inside `Configure`.
Use [`Construct`](api/construct.md) and [`Members`](api/members.md) when
conventions are insufficient.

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
