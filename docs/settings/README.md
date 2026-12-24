# Settings

[Documentation](../README.md) → [Configuration](../README.md#configuration) → Settings

Set an option for [one mapping](#mapping-overrides), [a mapper](#mapper-defaults)
or [the assembly](#assembly-defaults). Open the setting for examples.

| Setting | Default | MSBuild property |
|---|---|---|
| [`MappingMode`](mapping-mode.md) | `CreateAndUpdate` | `MorphantMappingMode` |
| [`NullSourceHandling`](null-handling.md#null-source) | `ReturnDestination` | `MorphantNullSourceHandling` |
| [`NullDestinationHandling`](null-handling.md#null-update-destination) | `Create` | `MorphantNullDestinationHandling` |
| [`UnknownDerivedTypeHandling`](unknown-derived-type-handling.md) | `UseBaseMapping` | `MorphantUnknownDerivedTypeHandling` |
| [`MemberSelection`](member-selection.md) | `Auto` | `MorphantMemberSelection` |
| [`Flattening`](flattening.md) | `Auto` | `MorphantFlattening` |
| [`ConstructorSelection`](constructor-selection.md) | `Unambiguous` | `MorphantConstructorSelection` |
| [`UnmappedMemberValidation`](unmapped-member-validation.md) | `None` | `MorphantUnmappedMemberValidation` |

## Precedence

For each setting, Morphant takes the first value other than `Default`.

1. Current mapping.
2. Included mappings, nearest first.
3. Current mapper.
4. Connected base mappers, nearest first.
5. MSBuild property.
6. Morphant default.

Base mappers and included mappings participate only through
[`base.Configure` and `IncludeBase`](../configuration-inheritance.md).

## Mapping overrides

Chain settings on `Map` to override defaults for one pair.

```csharp
builder.Map<OrderDto, Order>(MappingMode.Create)
    .NullSourceHandling(NullSourceHandling.ReturnNull)
    .UnknownDerivedTypeHandling(UnknownDerivedTypeHandling.UseBaseMapping)
    .MemberSelection(MemberSelection.Auto);
```

## Mapper defaults

Set defaults on the builder in `Configure`. They apply to every mapping
declared in this mapper regardless of call order.

```csharp
protected override void Configure(MapperBuilder builder)
{
    builder.NullSourceHandling(NullSourceHandling.Throw);
    builder.UnknownDerivedTypeHandling(UnknownDerivedTypeHandling.Throw);
    builder.MemberSelection(MemberSelection.Explicit);
    builder.Flattening(Flattening.None);

    builder.Map<OrderDto, Order>();
    builder.Map<CustomerDto, Customer>();
}
```

Set each option once per mapper and once per pair at most. Repeated calls
at the same level produce [`MORPH0066`](../diagnostics/MORPH0066.md), even
if the values agree or the last call uses `Default`.

## Assembly defaults

Use a project file or `Directory.Build.props`. Names are case-insensitive.
Missing, empty and `Default` values fall through to Morphant's defaults.

```xml
<PropertyGroup>
  <MorphantNullSourceHandling>Throw</MorphantNullSourceHandling>
  <MorphantUnknownDerivedTypeHandling>Throw</MorphantUnknownDerivedTypeHandling>
  <MorphantMemberSelection>Explicit</MorphantMemberSelection>
  <MorphantFlattening>None</MorphantFlattening>
</PropertyGroup>
```

## Applicability

Use supported compile-time constants. Morphant ignores shared defaults
where they do not apply. An unsupported setting on an individual mapping
produces [`MORPH0023`](../diagnostics/MORPH0023.md) even with `Default`.

- `NullDestinationHandling` requires Update.
- `ConstructorSelection` requires automatic selection. A reachable
  `ByConvention()` counts.
- With [`Convert`](../api/convert.md), only `MappingMode` and
  `UnknownDerivedTypeHandling` apply. The callback handles nulls,
  construction and member assignments.
