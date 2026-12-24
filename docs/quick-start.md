# Quick start

[Documentation](README.md) → [Getting started](README.md#getting-started) → Quick start

Create a DTO, then update an existing one in a console app using dependency
injection (DI).

## Install Morphant

This example uses **Morphant 0.6**. For 0.5, follow the
[0.5 quick start](https://github.com/strangeman375/Morphant/blob/v0.5.0/docs/quick-start.md).

Run these commands with the .NET SDK.

```shell
dotnet new console -n MorphantDemo
cd MorphantDemo
dotnet add package Morphant
dotnet add package Microsoft.Extensions.DependencyInjection
```

Add Morphant directly to each project that declares mappers. Projects that
only use compiled mappers can get the runtime transitively. Use
[compatible versions](compatibility.md) across projects.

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

At compile time, Morphant reads [`Configure`](declarative-mapping.md) and
generates the `ITypeMapper<Customer, CustomerDto>` implementation. Both models
have a `Name` property, so it maps [by convention](conventions.md).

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

Run `dotnet run`. Create prints `Ada`. Update changes `existing` and prints
`Grace`.

Supplying a destination, even `null`, selects [Update](create-and-update.md).
Keep the returned value. It may be a replacement.

## Next steps

- [Rename a member](recipes.md#rename-a-member) or [customize a constructor](recipes.md#fill-one-constructor-parameter-explicitly).
- [Choose a configuration method](api/README.md) for more complex rules.
- [Register multiple pairs](runtime-dispatch.md#register-mappings) or [call a mapper without DI](runtime-dispatch.md#calling-without-di).
