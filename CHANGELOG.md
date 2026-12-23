# Changelog

Morphant follows Semantic Versioning. Patch releases within a `0.x` minor
line preserve compatibility. Until `1.0`, minor releases may contain
documented breaking changes.

See [current limitations](docs/limitations.md) for features not yet included.

## [Unreleased]

### Added

- [`MORPH0076`](docs/diagnostics/MORPH0076.md) warns about reordered tuple
  elements in direct calls and conversions involving a local generated mapper.
- [`MORPH0075`](docs/diagnostics/MORPH0075.md) warns when an Update call
  discards its result for a value type or a null or default destination.
- [`MORPH0072`](docs/diagnostics/MORPH0072.md) warns when an adaptive
  nested call can reuse a prepared object and lose its construction inputs.
- [`MORPH0071`](docs/diagnostics/MORPH0071.md) warns when a nested call
  can assign null to a non-nullable reference under its null-source policy.
- [`MORPH0068`](docs/diagnostics/MORPH0068.md) warns when a local mapping
  hides configuration for the same pair from a connected base.
- [`MORPH0067`](docs/diagnostics/MORPH0067.md) warns when an implicit member
  convention skips a matching name because of case, conversion or nullability.
  Use an explicit rule or `Ignore()` to acknowledge the omission.
- Report `MORPH0063` when a compiled library reference records a dependency
  on an incompatible Morphant version. See
  [Version compatibility](docs/compatibility.md).
- Report `MORPH0064` when open mappings can supply ambiguous configuration
  methods, and `MORPH0065` when a friend assembly already exposes them for the
  same mapping.

### Changed

- [`MORPH0074`](docs/diagnostics/MORPH0074.md) rejects configuration calls,
  method references and conversions to member or constructor rules outside
  `Configure`. Move the rule into the override and keep helper methods
  responsible for computing ordinary values.
- [`MORPH0073`](docs/diagnostics/MORPH0073.md) requires `[MorphantMapper]`
  on concrete mappers, including subclasses that declare their own mappings.
  Mark these classes `partial` and add the attribute, or make configuration
  templates abstract. Subclasses that only inherit implementations are exempt.
- [Nested mappings](docs/nested-mapping.md) warn for a connected abstract
  template without an implementation (`MORPH0069`). Calls to a disabled
  operation of a known mapping now produce `MORPH0070`. Enable the operation
  or choose `Create` or `Update` explicitly.
- Remove explicit `NullDestinationHandling` on Create-only mappings and
  `ConstructorSelection` where no constructor can be selected automatically.
  [`MORPH0023`](docs/diagnostics/MORPH0023.md) also covers settings on an
  inherited `Convert`. A `ByConvention()` call only counts if an enabled
  operation can reach it. Shared defaults remain valid.
- Keep only one call per [setting](docs/settings/README.md) on a mapper or
  mapping. Repeated calls now produce `MORPH0066`. To migrate, keep the last
  value or remove the calls to inherit a default.
- [`MORPH0035`](docs/diagnostics/MORPH0035.md) explains when `ForDerived`
  still needs a base mapping and how to handle that case.
- [Declarative lambdas](docs/declarative-mapping.md#lambda-rules) reject
  `ref source` and other mutations in value rules consistently. Pass the
  source by value or use `Convert` if the algorithm needs mutation.
- [Null source handling](docs/settings/null-handling.md) now defaults to
  `ReturnDestination`. Update preserves the supplied destination, including
  an existing child passed to a nested Update. Create still returns the
  destination type's default value.
- [`Ignore()` in `Members`](docs/api/members.md#constructor-parameters)
  skips the matching implicit constructor argument, including unmodified
  arguments of `ByConvention()`. An explicit parameter `Auto()` still
  requests a value. Ignored implicit tuple elements receive their default
  values on creation.
- With [destination validation](docs/settings/unmapped-member-validation.md)
  enabled, ignoring a constructor parameter covers a matching member only
  when it cannot be ignored independently in `Members`. Validation counts
  reachable member rules, nested updates and replacements selected by
  `Resolve`. It remains opt-in.
- Nested calls from the DSL and `context.Mapper` use the executing mapper's
  exact pairs, including inherited implementations. Only external nested pairs
  require a DI registration. See [runtime lookup](docs/runtime-dispatch.md).
- `ITypeMapper<TSource, TDestination>` is now invariant in `TSource`.
  An inherited mapping keeps its implementation when a derived mapper adds a
  mapping for a broader source type.
- Derive mappers from the non-generic `TypeMapper`. All mappers in an assembly
  share the configuration methods of each mapping pair, so their registrations
  must agree on tuple element names, nested nullable annotations and `dynamic`
  ([`MORPH0056`](docs/diagnostics/MORPH0056.md)).
- `Map<Source, Destination>` and `Map<Source?, Destination?>` now produce the
  same mapping. The mapper implements `ITypeMapper<Source, Destination>`, and
  `Convert`, `ConstructUsing` and `ResolveUsing` may return null; see
  [result nullability](docs/settings/null-handling.md#result-nullability).
- `IncludeMembers` is a generated configuration method in the `Morphant`
  namespace, offered only for pairs where it can affect conventions. Its
  selector receives the same source as `Members`, including for
  `Map<Source?, Destination>()` and nullable structs.
- A nested mapper and its containing types can be `private` or `protected`,
  and a generic mapper's type parameters no longer need to occur in each
  mapping pair.

### Removed

- `Morphant.RuntimeSupport.MappingHelpers`. Rebuild libraries containing
  generated mappers when upgrading from 0.5.
- `TypeMapper<TMapper>`, `MappingBuilder<TMapper, TSource, TDestination>`,
  `IMappingBuilder<TMapper, TSource, TDestination>` and `IMapperDeclaration`.
- Diagnostics `MORPH0058`, `MORPH0059` and `MORPH0060`; see
  [removed diagnostics](docs/diagnostics.md#removed-diagnostics).

### Fixed

- Conditional registrations now report [`MORPH0017`](docs/diagnostics/MORPH0017.md)
  even when followed by generated configuration methods. Empty `IncludeMembers`
  selectors and discards of unrelated nested paths are diagnosed.
- Declarative mappings support `out` arguments targeting a local or a discard.
  Conditions and member validation account for reassigned locals.
  [MORPH0042](docs/diagnostics/MORPH0042.md) flags constructor arguments
  that would reverse a read and an `out` write to the same local in separate
  member rules. Move the shared calculation before `return` in `Members`.
  `Resolve` recognizes a successful `previous.TryGetValue` on the selected
  branch even when the variable was declared earlier. Casts of `null` and
  `default` in local initializers no longer cause `MORPH0057`.
- Declarative mappings support complete boolean switches and constant branches.
  Local rule selectors work with `result`. Unsupported captures in LINQ queries, indirect
  `ByConvention()` arguments and methods returning member rules now report
  diagnostics.
- [`Members` can throw](docs/api/members.md#throwing-an-exception) even
  when no branch returns member rules. Nested updates run in order before
  the exception, including when other branches omit constructor arguments.
- A conditional `Ignore()` can now select constructor arguments before
  a [standalone nested Update](docs/nested-mapping.md#read-only-members).
  When the decision comes too late, [`MORPH0042`](docs/diagnostics/MORPH0042.md)
  identifies the affected cases. Reuse still runs the nested update.
- A conditional [`Ignore()`](docs/api/members.md#constructor-parameters)
  no longer skips a setter in a sibling branch when the constructor
  receives no matching argument.
- `Construct` and `Resolve` select their branch before `Members` chooses
  arguments for it. Reading `result` or updating a child in one branch
  no longer prevents another branch from supplying constructor arguments
  or initializing an `init` property.
- `if` and `switch` statements using `previous.HasValue` in `Members` no
  longer trigger a false [`MORPH0030`](docs/diagnostics/MORPH0030.md) for
  unreachable code.
- `Resolve` supports runtime `when` guards. With no previous destination,
  Morphant skips `case "reuse" when previous.HasValue` without reporting
  [`MORPH0038`](docs/diagnostics/MORPH0038.md) for a return of `previous.Value`
  in that case.
- When a mapping combines `ConstructUsing` or `ResolveUsing` with a single
  `Members` callback, `MORPH0030` now points to the failing callback.
- Ignoring a [named tuple argument](docs/tuple-mapping.md#construction)
  no longer hides `MORPH0047` or `MORPH0048` when no enabled operation
  reads the matching source member or maps the element.
- [`MORPH0047`](docs/diagnostics/MORPH0047.md) now reports source members
  read only in unreachable branches of conditional expressions, including
  in constructor arguments and `Members` callbacks that always throw.
- [`MORPH0048`](docs/diagnostics/MORPH0048.md) checks the same destination
  members for a struct and its nullable form. A reachable standalone
  `Update` now counts as mapping the selected read-only member or tuple
  element.
- `ForDerived` matches boxed value tuples by their type, including tuples
  with null elements. Update supports named nullable tuple destinations.
- A nested `Update` on a read-only member can use a boxed value tuple as
  its destination. A type mismatch reports the selected mapping pair,
  including a nullable value-type destination.
- A nested `Map` on a writable member can reuse a boxed named tuple or a
  collection with nullable elements. A type mismatch reports the declared
  source and destination types.
- Mapping callbacks preserve caller information and overload selection for
  indexers, including conditional access. Multiline UTF-8 literals keep
  their original bytes and line endings.
- Update a mapping after edits to the types selected by `IncludeMembers`,
  including selectors inherited through `IncludeBase` or chained after `Members`.

### Migrating from 0.5

To restore the previous behavior for null sources, set
`NullSourceHandling.ReturnNull` on the mapping or mapper, or set
`MorphantNullSourceHandling` to `ReturnNull` in the project.

To preserve an existing name on Update and read `source.Name` during
construction, combine `Name = Ignore()` with `.Construct(_ => new(Auto()))`
or the corresponding `Resolve` expression. If the getter should never run,
omit the optional argument or use `Ignore()` for the parameter too.
An omission that changes the selected overload now produces
[`MORPH0037`](docs/diagnostics/MORPH0037.md).

Derive mappers from `TypeMapper`. Replace `TypeMapper<OrderMapper>` with
`TypeMapper`, and remove the self-type parameter and its recursive constraint
from reusable mapper bases. The `Configure` parameter is now
`Morphant.MapperBuilder`. Import `Morphant` for the short type name and for
`IncludeMembers`. Explicit pair-builder references now use
`MappingBuilder<TSource, TDestination>`. Write the
`IncludeMembers` selector of a nullable struct source against its value:
`source => source.Details` instead of `source => source!.Value.Details`.

Mappers in one assembly share one configuration surface per CLR pair. Align
tuple names, nested nullable annotations and uses of `dynamic` when migrating
independent mappers. Register reference pairs in DI as
`ITypeMapper<Source, Destination>`. Factories and converters may return null.
See [result nullability](docs/settings/null-handling.md#result-nullability).

If a consumer used an `ITypeMapper<Animal, Dto>` as an `ITypeMapper<Dog, Dto>`,
change the dependency to `ITypeMapper<Animal, Dto>` and pass the `Dog` value
directly. On a concrete mapper with several pairs, `mapper.Update(dog, dto)`
can infer `Dog` as the source. Call `mapper.Update<Animal, Dto>(dog, dto)` to
select the base pair. If callers need the `Dog` pair itself, declare
`Map<Dog, Dto>()` and register it for DI callers. Rebuild consumers that used
the conversion.

If a handwritten mapper used `IMapperDeclaration` to expose additional pairs
for nested calls, register those pairs with DI and call the application
`IMapper`. See [calling without DI](docs/runtime-dispatch.md#calling-without-di).

If you used DI to substitute a nested pair also declared by the calling
mapper, move that pair to a separate mapper and register the desired
implementation. Application-level calls still require one registration.

## [0.5.0]

### Added

- Support `ValueTuple` and `System.Tuple` mappings, including named, unnamed,
  long and nullable tuples, multiple inputs and outputs, and call-specific data.
- Report unexpected generator failures as `MORPH0057`, with a generated report
  to attach when reporting the problem.
- Diagnose invalid mapper declarations and unsupported polymorphic or
  construction rules instead of producing invalid C#.

### Changed

- Introduce the self-typed `TypeMapper<TMapper>` and
  `MappingBuilder<TMapper, TSource, TDestination>` API. Independent mappers can
  configure the same pair separately.
- Return the existing destination directly from `Resolve` after checking its
  availability. Use `ConstructUsing` or `ResolveUsing` for factories and
  arbitrary destination objects; see the migration instructions below.
- Let nested `Map` in `Members` update a child supplied by construction or a
  factory, including during outer Create, and retain the nested result.
- Reduce generator work and memory use for large projects. Keep generated code
  compact and preserve the readability of user-written expressions.
- Use file-scoped namespaces in generated files for C# 10 and newer while
  retaining C# 9 compatibility.
- Use stable generated filenames and shorter namespaces for callback result
  types. Publish Git snapshots for each enabled target framework.

### Fixed

- Keep generated mappings, declarations and diagnostic locations current after
  source edits and project-reference changes.
- Preserve independent generated output after generator failures or filename
  conflicts, and keep failure reports available.
- Preserve callback behavior, including evaluation order, side effects,
  nullability, overload selection, caller information and interpolated strings.
- Keep relevant C# warnings visible without unnecessary generated duplicates.
- Evaluate explicit constructor and member expressions independently; share
  values only with automatic constructor arguments. Preserve reads of the
  initial `result` and diagnose circular construction dependencies.
- Correct tuple mapping and source-usage validation, inherited callbacks and
  checks for existing-destination reuse.
- Correct Git snapshot updates after renames and with custom output paths;
  preserve compilation hooks and package the correct assemblies.
- Clarify documentation, shorten IntelliSense and verify mapping examples.

### Migrating from 0.4.0

Replace `return previous` in `Resolve` with `return previous.Value` after the
availability check, or return the variable from `TryGetValue`. For a mixed
conditional expression, name the construction type explicitly in its creation
branch. Use `ConstructUsing` or `ResolveUsing` for arbitrary destination objects.

Give each concrete mapper its own self type:

```csharp
// Before
public partial class OrderMapper : TypeMapper

// After
public partial class OrderMapper : TypeMapper<OrderMapper>
```

Keep `[MorphantMapper]` and the `Configure(MapperBuilder builder)` override.
If you use a reusable base, pass the final mapper type through every layer:

```csharp
public abstract class CommonMapper<TMapper> : TypeMapper<TMapper>
    where TMapper : CommonMapper<TMapper>
```

The concrete mapper then inherits `CommonMapper<OrderMapper>`. Keep the
`base.Configure` and `IncludeBase` calls described in
[Configuration inheritance](docs/configuration-inheritance.md).

If your configuration explicitly names builder types, replace
`Morphant.MapperBuilder` with the inherited `MapperBuilder`, and
`MapperBuilder<TSource, TDestination>` with
`MappingBuilder<TMapper, TSource, TDestination>`. For explicit generated
callback result types such as `OrderMembers`, update imports to the namespace
shown by the IDE for the assembly containing the mapper. Short type names
remain unchanged.

Every additional generic family parameter must participate in each declared
pair ([`MORPH0060`](https://github.com/strangeman375/Morphant/blob/v0.5.0/docs/diagnostics/MORPH0060.md)). Nested mappers and their
containing types must be accessible to generated code
([`MORPH0059`](https://github.com/strangeman375/Morphant/blob/v0.5.0/docs/diagnostics/MORPH0059.md)).

Application-side `IMapper.Map`, direct `Create`/`Update` calls and DI
registration keep their existing form.

For Git snapshots:

- Replace `MorphantGitSnapshotTargetFrameworks` with MSBuild conditions on
  `MorphantGitSnapshot`; see [snapshot configuration](docs/generated-code.md).
- Delete the old `.morphant` file once and rebuild to update the snapshot
  format.
- A successful compilation replaces old snapshot filenames with the new ones.
  Commit those renames together with your mapping changes.

## [0.4.0]

### Added

- Add explicit pair-local runtime polymorphism with `ForDerived`,
  most-specific class/interface selection, strict Update destination checks,
  value-type support, nested and DI routing, and typed runtime failures.
- Add `UnknownDerivedTypeHandling` at assembly, mapper and mapping levels,
  including strict closed-hierarchy handling and dedicated diagnostics.

### Changed

- Omit the redundant `ByConvention()` construction overload when a destination
  has no supported constructor parameters; parameterless construction uses
  `new()` directly.

## [0.3.0]

### Added

- Add `IncludeMembers` for opting selected nested source objects into
  constructor and destination-member conventions, including nullable paths,
  one-call multi-scope selection, `IncludeBase` composition, source-validation
  discards, and dedicated diagnostics for invalid or ambiguous selections.
- Add automatic source flattening for convention mappings, including nullable
  path handling, constructor and `IncludeMembers` support, configurable
  `Flattening` defaults, and an ambiguity diagnostic that never guesses a
  source path.

## [0.2.0]

### Added

- Add opt-in Git snapshots of generated mapper implementations with
  `MorphantGitSnapshot`. Snapshots update after successful builds, preserve the
  last successful output after failed builds, and are excluded from
  compilation.
- Add settings for snapshot detail, location, and target frameworks. Mapper
  implementations are saved by default; multi-target projects save only the
  last declared target framework unless configured otherwise.

## [0.1.0]

Initial stable release.

### Added

- Compile-time Create and Update mappings generated from explicit
  configuration.
- Convention and explicit destination construction and member mapping.
- Manual whole-value mappings with `Convert`.
- Explicit nested mappings and runtime dispatch through DI and `IMapper`.
- Mapper settings, mapping inheritance and configuration composition.
- Forty-eight documented compile-time diagnostics and typed runtime
  exceptions.
- C# 9 and newer consumer support on Roslyn 4.4.0 or later.
- Strong-named runtime and generator assemblies with public key token
  `ba27fb6be8f80649`.

[Unreleased]: https://github.com/strangeman375/Morphant/compare/v0.5.0...HEAD
[0.5.0]: https://github.com/strangeman375/Morphant/compare/v0.4.0...v0.5.0
[0.4.0]: https://github.com/strangeman375/Morphant/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/strangeman375/Morphant/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/strangeman375/Morphant/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/strangeman375/Morphant/releases/tag/v0.1.0
