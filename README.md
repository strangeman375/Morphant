<img src="logo.png" alt="Morphant logo" width="128" height="128">

# Morphant

[![CI](https://github.com/strangeman375/Morphant/actions/workflows/ci.yml/badge.svg?branch=main&event=push)](https://github.com/strangeman375/Morphant/actions/workflows/ci.yml?query=branch%3Amain+event%3Apush)
[![Line coverage](https://github.com/strangeman375/Morphant/raw/badges/coverage.svg)](https://github.com/strangeman375/Morphant/blob/badges/coverage.md)
[![NuGet](https://img.shields.io/nuget/v/Morphant.svg)](https://www.nuget.org/packages/Morphant)
[![NuGet downloads](https://img.shields.io/nuget/dt/Morphant.svg)](https://www.nuget.org/packages/Morphant)

Morphant is a compile-time object mapper for C#. It generates strongly typed
code to create and update objects without runtime reflection.

Write rules for the differences between your models. Catch [configuration errors](https://github.com/strangeman375/Morphant/blob/main/docs/diagnostics.md)
at build time and review the [generated code](https://github.com/strangeman375/Morphant/blob/main/docs/generated-code.md)
in your IDE or as a Git diff.

[Quick start](https://github.com/strangeman375/Morphant/blob/main/docs/quick-start.md)
· **[Documentation](https://github.com/strangeman375/Morphant/blob/main/docs/README.md)**
· [API reference](https://github.com/strangeman375/Morphant/blob/main/docs/api/README.md)
· [Recipes](https://github.com/strangeman375/Morphant/blob/main/docs/recipes.md)

## Install

```shell
dotnet add package Morphant
```

Add Morphant directly to each project that declares mappers. The package
includes the runtime, source generator and C# analyzer.

This example uses **Morphant 0.6**. If NuGet installs 0.5, use the
[0.5 quick start](https://github.com/strangeman375/Morphant/blob/v0.5.0/docs/quick-start.md).

## Define a mapper

One rule builds `Name`. Morphant maps `Address.City` to `AddressCity`
[by convention](https://github.com/strangeman375/Morphant/blob/main/docs/flattening.md).

```csharp
using Morphant;

public sealed class Address
{
    public string City { get; set; } = "";
}

public sealed class Customer
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public Address Address { get; set; } = new();
}

public sealed class CustomerDto
{
    public string Name { get; set; } = "";
    public string AddressCity { get; set; } = "";
}

[MorphantMapper]
public sealed partial class ApplicationMapper : TypeMapper
{
    protected override void Configure(MapperBuilder builder) =>
        builder.Map<Customer, CustomerDto>()
            .Members(c => new() { Name = $"{c.FirstName} {c.LastName}" });
}
```

## Register with DI

You can also [call a mapper without DI](https://github.com/strangeman375/Morphant/blob/main/docs/runtime-dispatch.md#calling-without-di).

Import `Microsoft.Extensions.DependencyInjection` (included with ASP.NET Core
or available as a package). Register the mapper and pair in your
`IServiceCollection` (`services`).

```csharp
services.AddScoped<ApplicationMapper>();
services.AddScoped<ITypeMapper<Customer, CustomerDto>>(
    provider => provider.GetRequiredService<ApplicationMapper>());
services.AddScoped<IMapper, Mapper>();
```

## Map objects

Inject `IMapper` into your service as `mapper`.

```csharp
var customer = new Customer
{
    FirstName = "Ada", LastName = "Lovelace",
    Address = new Address { City = "London" }
};
var dto = mapper.Map<Customer, CustomerDto>(customer);
// dto.Name == "Ada Lovelace", dto.AddressCity == "London"

var existing = new CustomerDto();
var updated = mapper.Map(customer, existing);
```

Keep the result. [Update](https://github.com/strangeman375/Morphant/blob/main/docs/create-and-update.md)
can reuse the supplied object or return a replacement.

## Beyond the first mapping

- Get IntelliSense for [member rules](https://github.com/strangeman375/Morphant/blob/main/docs/api/members.md)
  and enable [unmapped member warnings](https://github.com/strangeman375/Morphant/blob/main/docs/settings/unmapped-member-validation.md)
  to catch omissions as models change.
- Choose [constructors or factories](https://github.com/strangeman375/Morphant/blob/main/docs/api/README.md),
  set [null handling](https://github.com/strangeman375/Morphant/blob/main/docs/settings/null-handling.md)
  or write a custom mapping with [`Convert`](https://github.com/strangeman375/Morphant/blob/main/docs/api/convert.md).
- [Map nested objects](https://github.com/strangeman375/Morphant/blob/main/docs/nested-mapping.md)
  or [expose their members](https://github.com/strangeman375/Morphant/blob/main/docs/include-members.md)
  for convention matching.
- [Share base rules](https://github.com/strangeman375/Morphant/blob/main/docs/configuration-inheritance.md)
  and [route derived types](https://github.com/strangeman375/Morphant/blob/main/docs/runtime-polymorphism.md).
- Combine inputs, return multiple outputs or pass per-call data with
  [tuples](https://github.com/strangeman375/Morphant/blob/main/docs/tuple-mapping.md).

Automatic collection mapping and `IQueryable` projection are
[not included](https://github.com/strangeman375/Morphant/blob/main/docs/limitations.md).
See the [collection recipe](https://github.com/strangeman375/Morphant/blob/main/docs/recipes.md#map-a-collection-with-custom-code).

## Requirements

C# 9+, a Roslyn 4.4.0+ compiler host and a runtime supporting `netstandard2.0`.
Before 1.0, use the same [minor version](https://github.com/strangeman375/Morphant/blob/main/docs/compatibility.md)
across your application and libraries. Patch releases are compatible.
See the [changelog and migration guide](https://github.com/strangeman375/Morphant/blob/main/CHANGELOG.md).

[MIT License](https://github.com/strangeman375/Morphant/blob/main/LICENSE)
· [Support Morphant on Boosty](https://boosty.to/strangeman375).
