<img src="logo.png" alt="Morphant logo" width="128" height="128">

# Morphant

[![CI](https://github.com/strangeman375/Morphant/actions/workflows/ci.yml/badge.svg?branch=main&event=push)](https://github.com/strangeman375/Morphant/actions/workflows/ci.yml?query=branch%3Amain+event%3Apush)
[![Line coverage](https://github.com/strangeman375/Morphant/raw/badges/coverage.svg)](https://github.com/strangeman375/Morphant/blob/badges/coverage.md)
[![NuGet](https://img.shields.io/nuget/v/Morphant.svg)](https://www.nuget.org/packages/Morphant)
[![NuGet downloads](https://img.shields.io/nuget/dt/Morphant.svg)](https://www.nuget.org/packages/Morphant)

Morphant is a compile-time object mapper for C#. It turns explicit
configuration into strongly typed mapping code without runtime reflection.
`IMapper` is the main application entry point.

If Morphant saves you time, you can
[support its development on Boosty](https://boosty.to/strangeman375).

> Automatic collection mapping, projection and several other general-purpose
> mapper features are not included yet. See
> [Current limitations](https://github.com/strangeman375/Morphant/blob/main/docs/limitations.md).

## Install

The Morphant package includes the runtime, source generator and C# analyzer.

```shell
dotnet add package Morphant
```

Add the package directly to each project that declares mappers. Projects
that only use another library's compiled mappers receive the runtime transitively.

The DI examples use `Microsoft.Extensions.DependencyInjection`, which is
included in ASP.NET Core shared frameworks or available as a separate package.

## Define a mapper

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

## Register with DI

In your application's `IServiceCollection` (`services`), register the generated
mapper and the pairs that the application or other mappers call through DI.

```csharp
using Microsoft.Extensions.DependencyInjection;

services.AddScoped<ApplicationMapper>();
services.AddScoped<ITypeMapper<Customer, CustomerDto>>(
    provider => provider.GetRequiredService<ApplicationMapper>());
services.AddScoped<IMapper, Mapper>();
```

## Map objects

Inject `IMapper` into your service and use it to map a `Customer`.
For a runnable console example, see the
[Quick start](https://github.com/strangeman375/Morphant/blob/main/docs/quick-start.md).

```csharp
var customer = new Customer { Name = "Ada" };
var created = mapper.Map<Customer, CustomerDto>(customer);

var existing = new CustomerDto();
existing = mapper.Map(customer, existing);
```

Always use the value returned by Update: a mapping may reuse the supplied
destination or replace it.

Mappings can rely on conventions, flatten nested source member names,
include selected nested source members,
configure construction and members explicitly, call other registered
mappings, explicitly route derived runtime source types, or use `Convert` for
an ordinary synchronous C# algorithm.

First-class tuple mappings can combine multiple inputs, return multiple
outputs or carry call-specific state as one statically typed mapping pair.

[Choose a configuration method](https://github.com/strangeman375/Morphant/blob/main/docs/api/README.md)
or browse the
[documentation](https://github.com/strangeman375/Morphant/blob/main/docs/README.md).

## Requirements

- C# 9 or newer;
- a compiler host compatible with Roslyn 4.4.0 or newer;
- a runtime compatible with `netstandard2.0`.

Roslyn 4.4.0 is the minimum host baseline, not a language-version cap.
Consumer code can use newer C# features when its compiler and target types
support them.

## Versioning

Morphant follows Semantic Versioning. Patch releases within a `0.x` minor
line preserve compatibility. Until `1.0`, minor releases may contain
documented breaking changes. See the
[changelog](https://github.com/strangeman375/Morphant/blob/main/CHANGELOG.md).
Libraries that use Morphant must be built with a version compatible with the
application; see
[Version compatibility](https://github.com/strangeman375/Morphant/blob/main/docs/compatibility.md).

## License

Morphant is licensed under the
[MIT License](https://github.com/strangeman375/Morphant/blob/main/LICENSE).
