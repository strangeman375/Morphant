# Constructor selection

`ConstructorSelection` controls convention-based destination creation. Its
default is `Unambiguous`.

| Value | Selection |
|---|---|
| `Explicit` | Do not select a constructor automatically |
| `Parameterless` | Select the supported parameterless constructor |
| `Single` | Select a constructor only when exactly one is supported |
| `Unambiguous` | Select the only parameterized constructor, or the parameterless constructor when none is parameterized |
| `Greediest` | Select the unique applicable constructor with the most mapped arguments |
| `Largest` | Select the unique supported constructor with the most declared parameters |

Only constructors accessible to generated code with ordinary by-value,
nameable parameters are considered.

`Unambiguous` deliberately prefers one parameterized constructor over a
simultaneously available parameterless constructor. Multiple parameterized
constructors are ambiguous.

`Greediest` considers whether arguments can actually be supplied. `Largest`
selects by declared parameter count first. If the selected constructor cannot
be called, Morphant does not silently fall back to a smaller one. Ties are
also ambiguous.

## Configure selection

```csharp
builder.Map<OrderDto, Order>()
    .ConstructorSelection(ConstructorSelection.Greediest);
```

`ByConvention()` combines automatic constructor selection with explicit rules
for selected parameters. For example, suppose `Order` has `id`, `name` and
`tenantId` constructor parameters, while `OrderDto` exposes `Id`, `Name`,
`Tenant.Id` and `Tenant.ExternalId`. `Id` and `Name` can be matched
automatically, while an explicit rule can deliberately select `ExternalId`:

```csharp
builder.Map<OrderDto, Order>()
    .ConstructorSelection(ConstructorSelection.Greediest)
    .Construct(source => new(
        ByConvention(),
        new()
        {
            tenantId = source.Tenant.ExternalId
        }));
```

The configured `ConstructorSelection` chooses the constructor used by
`ByConvention()`. Rules in the second argument override convention for the
named parameters; the remaining parameters are matched automatically.
For an automatic parameter, a corresponding
[`Members` rule](../api/members.md#constructor-parameters) available before
construction supplies the argument value and is also considered when checking
constructor applicability. A member's `Ignore()` skips an implicit argument.
Overriding the parameter with `Auto()` still requests its value by convention.
Explicit parameter values remain independent.

Remove a mapping-level `ConstructorSelection` when using `ConstructUsing`,
`ResolveUsing` or only explicit constructors. In `Construct` and `Resolve`,
at least one enabled operation must be able to reach `ByConvention()`.
Shared defaults are ignored when automatic selection is unavailable.
For `Convert`, see [setting applicability](README.md#applicability).

Scalar and tuple destinations ignore inherited constructor-selection settings.
Setting `ConstructorSelection` explicitly on these mappings produces
[`MORPH0023`](../diagnostics/MORPH0023.md).

Configure an assembly default with `MorphantConstructorSelection`. See the
[settings overview](README.md) for levels and precedence.
