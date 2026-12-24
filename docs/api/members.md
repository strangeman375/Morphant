# `Members`

[Documentation](../README.md) → [API reference](README.md) → `Members`

Use `Members` to rename or skip a member, compute a value or
[map a child](../nested-mapping.md).
It works with any one [destination method](README.md#choose-a-method).
`Convert` handles its own assignments and cannot use `Members`.

## Availability

The destination needs at least one assignable property or field, or a
readable reference member that supports [in-place Update](../nested-mapping.md#read-only-members).

## Overloads

Return an object initializer from an [inline lambda](../declarative-mapping.md#lambda-rules).

| Callback | Available information |
|---|---|
| `source => rules` | Source |
| `(source, previous) => rules` | Source and existing destination |
| `(source, previous, result) => rules` | Source, existing destination, and selected result |
| `(source, previous, result, context) => rules` | All of the above plus current operation |

```csharp
builder.Map<OrderDto, Order>()
    .Members((source, _) => new()
    {
        Name = source.DisplayName,
        Revision = Auto(),
        LegacyCode = Ignore()
    });
```

Unmentioned members follow [`MemberSelection`](../settings/member-selection.md).
See [callback inputs](README.md#callback-inputs) for `previous`, `result` and `context`.

## Constructor parameters

### Automatic arguments

A member rule can also supply a constructor argument. Morphant matches
the parameter to a member by exact name first, then by a unique
case-insensitive match. If the value is available before construction,
Morphant passes it once and skips the ordinary setter.

When the member is ignored, check the rule for the parameter.

| Constructor argument | With `Name = Ignore()` in `Members` |
|---|---|
| Automatic selection or `ByConvention()` without an override for `name` | Skip the argument without reading the source |
| Explicit `Auto()` for `name`, including a `ByConvention()` override | Look up the value by parameter convention, even for an optional parameter |
| Explicit value such as `source.RawName` | Pass the supplied value |
| `Ignore()` for `name` or an omitted optional argument | Keep the constructor default |

For example, with `Destination(int id, string name = "initial")`,
`.Construct(s => new(s.Id, Auto()))` and `Name = Ignore()` read `s.Name`
on creation and leave the name unchanged on reuse. A missing value for
the explicit `Auto()` produces [MORPH0037](../diagnostics/MORPH0037.md).
Use `new(s.Id, Ignore())` to skip the read and keep `"initial"`.

Only optional and `params` arguments can be omitted. Omitting a required
argument makes the constructor inapplicable. [Tuple elements](../tuple-mapping.md)
keep their positions and receive their type's default value when skipped,
subject to nullability checks.

### Explicit arguments

Explicit constructor and member values run independently.

```csharp
builder.Map<Source, Destination>()
    .Construct(source => new(FromConstruct(source)))
    .Members(source => new() { Name = Normalize(source.Name) });
```

Construction calls `FromConstruct`, then member initialization calls
`Normalize`. Even identical expressions run twice. A member's `Auto()` also
applies after an explicit argument. An unmentioned or ignored member keeps
the constructor value. Ignoring just the argument leaves member mapping
independent. Reuse skips construction and preserves ignored members.

### Evaluation order

`Construct` or `Resolve` selects its branch before Morphant checks conditions
in `Members` that determine which arguments to pass. One branch of `Members`
can supply an argument even if another reads `result` or updates a child.

If one rule writes to a local through `out` and another reads it, using
a rule as a constructor argument must preserve their order. Otherwise
Morphant reports [MORPH0042](../diagnostics/MORPH0042.md) for the affected
operations. Move the shared calculation before the `return` in `Members`.

See [nested operation selection](../nested-mapping.md#how-map-chooses-an-operation)
when a constructor or factory supplies a child used by a nested mapping.

## Reading `result`

A writable member can read the constructed destination.

```csharp
builder.Map<Source, Destination>()
    .Construct(source => new(source.Value))
    .Members((_, _, result) => new() { Value = result.Value + 10 });
```

`result` must exist before a rule reads it. A constructor argument or
initializer that requires the not-yet-created destination produces
[`MORPH0042`](../diagnostics/MORPH0042.md).

Member expressions read the initial `result` before writable member
assignments, so swapping two members works. Calls inside those expressions
can still have side effects. Source-only rules follow normal assignment order,
so later reads can observe earlier writes to the same object.

Update can also construct a destination when the supplied destination is
[null](../settings/null-handling.md#null-update-destination) or `Resolve`
chooses a replacement. Check `previous.HasValue` before reading the
original destination.

`ConstructUsing` and `ResolveUsing` must initialize creation-only members
[inside the factory](construct-using.md#factory-result).

For tuple destinations, `Members` configures tuple elements. See
[Tuple mapping](../tuple-mapping.md) for construction, Update, and factory
behavior for `ValueTuple` and `System.Tuple`.

## Throwing an exception

A branch of `Members` can end in `throw`, even when the callback has no
`return` statements. Changes made by an earlier
[nested Update](../nested-mapping.md#read-only-members) remain visible
on the child. Morphant skips assignments from other branches.

Explicit construction and factories follow their usual rules. With implicit
construction, a branch that only throws needs no destination. Reading
`result` or updating a child requires a destination on that branch.

## Member names

Configuration properties normally keep the destination member's name. For a
reserved name, use the alias offered by IntelliSense. Its description
identifies the original member. Conventions and `Auto()` use the original name.

See [declarative expressions](declarative-expressions.md) for the available helpers.
