# `Members`

Defines explicit destination-member rules. Use it for renames, computed
values, ignored members, or explicit nested mappings while leaving other
members to the configured convention.

## Availability

`Members` is available when the destination has at least one supported member:
an assignable property or field, or an eligible readable reference member
that can be updated in place.

## Overloads

Use an inline lambda.

| Callback | Available information |
|---|---|
| `source => rules` | Source |
| `(source, previous) => rules` | Source and existing destination |
| `(source, previous, result) => rules` | Source, existing destination, and selected result |
| `(source, previous, result, context) => rules` | All of the above plus current operation |

Return an object initializer describing the member rules. See [callback inputs](README.md#callback-inputs).

```csharp
builder.Map<OrderDto, Order>()
    .Members((source, _) => new()
    {
        Name = source.DisplayName,
        Revision = Auto(),
        LegacyCode = Ignore()
    });
```

Unmentioned members follow
[`MemberSelection`](../settings/member-selection.md). It can be combined with
one destination method, but not with `Convert`.

## Constructor parameters

An explicit constructor value and an explicit member value are independent.

```csharp
builder.Map<Source, Destination>()
    .Construct(source => new(FromConstruct(source)))
    .Members(source => new() { Name = Normalize(source.Name) });
```

Construction evaluates `FromConstruct` and member initialization evaluates
`Normalize`. Identical expressions written in both places also run twice.

If `Construct` or `Resolve` selects a branch, its conditions run before
the conditions in `Members` that determine which arguments to pass.
Reading `result` or updating a child in one branch of `Members` still
allows a separate branch to supply a constructor argument.

For an automatic argument, Morphant first looks for a matching member
value available before construction. It passes that value once and skips
the ordinary setter. If the member is ignored, the parameter rule decides
what happens.

| Constructor argument | With `Name = Ignore()` in `Members` |
|---|---|
| Automatic selection or `ByConvention()` without an override for `name` | Skip the argument without reading the source |
| Explicit `Auto()` for `name`, including a `ByConvention()` override | Look up the value by parameter convention, even for an optional parameter |
| Explicit value such as `source.RawName` | Pass the supplied value |
| `Ignore()` for `name` or an omitted optional argument | Keep the constructor default |

Automatic arguments match member names exactly first, then by a unique
case-insensitive match. A rule supplying an argument must be usable before
construction.

For example, with `Destination(int id, string name = "initial")`,
`.Construct(s => new(s.Id, Auto()))` and `Name = Ignore()` read `s.Name`
on creation and leave the name unchanged on reuse. A missing value for
the explicit `Auto()` produces [MORPH0037](../diagnostics/MORPH0037.md).
Use `new(s.Id, Ignore())` to skip the read and keep `"initial"`.

Only optional and `params` arguments can be omitted. Omitting a required
argument makes the constructor inapplicable. [Tuple elements](../tuple-mapping.md)
keep their positions and receive their type's default value when skipped,
subject to nullability checks.

An unmentioned or ignored member keeps its explicit constructor value.
An explicit member value or `Auto()` still applies after an explicit
constructor argument. Ignoring just the argument leaves member mapping
independent. Reuse skips construction and preserves ignored members.

If one rule writes to a local through `out` and another reads it, using
a rule as a constructor argument must preserve their order. Otherwise
Morphant reports [MORPH0042](../diagnostics/MORPH0042.md) for the affected
operations. Move the shared calculation before the `return` in `Members`.

See [nested operation selection](../nested-mapping.md#how-map-chooses-an-operation)
when a constructor or factory supplies a child used by a nested mapping.

## Reading `result`

A writable member can read the constructed destination:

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

An Update may also construct a destination, for example for a null input or
a replacement selected by `Resolve`. `previous` always refers to the original
supplied destination; check that it is present before reading its value.

Results returned by `ConstructUsing` or `ResolveUsing` follow the
[factory result rules](construct-using.md#factory-result): creation-only
members must already be initialized by the callback.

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
reserved name, use the alias offered by IntelliSense; its description
identifies the original member. Conventions and `Auto()` use the original name.

Related: [declarative expressions](declarative-expressions.md),
[nested mapping](../nested-mapping.md).
