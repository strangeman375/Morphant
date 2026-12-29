# Changelog

Morphant follows Semantic Versioning. Patch releases within a `0.x` minor
line preserve compatibility. Until `1.0`, minor releases may contain
documented breaking changes.

See [current limitations](docs/limitations.md) for features not yet included.

## [Unreleased]

### Fixed

- Nested `Map` now accepts compatible current values when an enum or struct
  is declared in the mapper's project. This also covers nullable values,
  generic structs and tuples with different element names.
- Nested `Map<T>` and `Map<T?>` now check whether the actual type argument
  can accept a null current value. For a non-nullable value type, Morphant
  throws `NestedDestinationTypeMismatchException` before calling Update.
- [`MORPH0046`](docs/diagnostics/MORPH0046.md) now identifies incompatible
  current values involving nested nullable annotations or user-defined casts.
  For inherited `Map` calls, destination diagnostics now use the concrete type
  supplied by the mapper.

## [0.6.0]

Mappers now derive from `TypeMapper` without a type argument. Nested calls
prefer mappings on the current instance, and Update preserves the destination
by default when the source is null. The package now includes a C# analyzer
that checks declarations, configuration and mapping calls.

### Migrating from 0.5

1. **Upgrade the application and its libraries together.** Move every project
   using Morphant to `0.6.x` and rebuild it, including libraries without
   mapper declarations. Use compatible builds of third-party libraries.
   [`MORPH0063`](docs/diagnostics/MORPH0063.md) detects incompatible references
   visible in compiled metadata. A reference assembly can omit a dependency
   used only in method bodies. See [version compatibility](docs/compatibility.md).

2. **Update mapper declarations.** Replace `TypeMapper<OrderMapper>` with
   `TypeMapper`. Remove the self-type parameter and recursive constraint from
   reusable bases. Import `Morphant` for `MapperBuilder` and `IncludeMembers`.
   Use `MappingBuilder<TSource, TDestination>` for explicit builder types.
   Mark concrete mappers `partial` and add `[MorphantMapper]`. Subclasses that
   only inherit a marked mapper's implementations need no attribute. Make
   configuration templates abstract ([`MORPH0073`](docs/diagnostics/MORPH0073.md)).

3. **Check registrations and rules.** For the same CLR pair in one assembly,
   align tuple element names, nested nullable annotations and uses of
   `dynamic` across mappers ([`MORPH0056`](docs/diagnostics/MORPH0056.md)).
   For a nullable struct source, change the `IncludeMembers` selector from
   `source => source!.Value.Details` to `source => source.Details`.
   Keep configuration calls, method references and conversions to member or
   constructor rules inside `Configure`. Helpers can compute ordinary values
   ([`MORPH0074`](docs/diagnostics/MORPH0074.md)).

4. **Review DI and nested calls.** Register each application entry point once
   as `ITypeMapper<Source, Destination>`. The source type is now invariant.
   To pass a `Dog` to an `Animal` mapping, depend on `ITypeMapper<Animal, Dto>`
   or call `mapper.Update<Animal, Dto>(dog, dto)` on the concrete mapper
   to prevent inference of `Dog`. Declare and register a separate `Dog` pair
   if DI callers request that exact pair.

   A local or inherited implementation now takes precedence over DI for
   nested DSL calls and `context.Mapper`. To substitute a nested pair through
   DI, move it to a separate mapper and register the desired implementation.
   If a handwritten mapper exposed extra pairs through `IMapperDeclaration`,
   register them and use the application `IMapper`. See
   [runtime lookup](docs/runtime-dispatch.md).

5. **Check null inputs and results.** [`NullSourceHandling`](docs/settings/null-handling.md)
   now defaults to `ReturnDestination`. For a null source, Create still returns
   `default(TDestination)`. Update now keeps the supplied destination, including
   a child passed to a nested Update. To restore the old behavior, set
   `NullSourceHandling.ReturnNull` on the affected pair or mapper, or set
   `MorphantNullSourceHandling` to `ReturnNull` in the project. `Convert`
   handles nulls itself. Check
   [result nullability](docs/settings/null-handling.md#result-nullability)
   when a factory or converter can return null.

6. **Check constructor arguments.**
   [`Ignore()` in `Members`](docs/api/members.md#constructor-parameters)
   also skips the matching implicit argument, including in `ByConvention()`.
   To read `source.Name` during construction and preserve the name on reuse,
   combine `Name = Ignore()` with `.Construct(_ => new(Auto()))` or the
   corresponding `Resolve` expression. To skip the read, omit the optional
   argument or use `Ignore()` for the parameter too. An omission that changes
   overloads produces [`MORPH0037`](docs/diagnostics/MORPH0037.md). Ignored implicit
   tuple elements receive their default values on creation or replacement.

7. **Resolve configuration errors and review warnings.** Keep one call per
   setting at each level ([`MORPH0066`](docs/diagnostics/MORPH0066.md)).
   Keep the last value or remove the calls to inherit a default.
   Remove `NullDestinationHandling` on Create-only mappings and
   `ConstructorSelection` where no enabled operation can select a constructor
   automatically. Only reachable `ByConvention()` calls count. Check explicit
   settings on inherited `Convert` mappings too
   ([`MORPH0023`](docs/diagnostics/MORPH0023.md)). Shared defaults remain valid.
   For a disabled nested operation, enable it or select `Create` or `Update`
   explicitly ([`MORPH0070`](docs/diagnostics/MORPH0070.md)). With
   `TreatWarningsAsErrors`, the new warnings below can also fail the build.

### Added

- New errors flag ambiguous open mappings ([`MORPH0064`](docs/diagnostics/MORPH0064.md))
  and configuration methods visible from a friend assembly
  ([`MORPH0065`](docs/diagnostics/MORPH0065.md)).
- New warnings flag a skipped member convention due to case, type or
  nullability ([`MORPH0067`](docs/diagnostics/MORPH0067.md)), hidden base
  configuration ([`MORPH0068`](docs/diagnostics/MORPH0068.md)) and a nested
  call to a base template without an implementation ([`MORPH0069`](docs/diagnostics/MORPH0069.md)).
- Nested calls warn about possible null assignments to non-nullable references
  ([`MORPH0071`](docs/diagnostics/MORPH0071.md)) and reuse of a prepared child
  that can discard construction inputs ([`MORPH0072`](docs/diagnostics/MORPH0072.md)).
- The analyzer warns about discarded Update results for value types or
  null/default destinations ([`MORPH0075`](docs/diagnostics/MORPH0075.md))
  and reordered named tuple elements in direct calls or conversions involving
  a locally generated mapper ([`MORPH0076`](docs/diagnostics/MORPH0076.md)).

### Changed

- Nested mappers and their containing types can be private or protected.
  Generic mapper parameters can be absent from individual pairs. An inherited
  pair keeps its implementation when a subclass adds a broader source pair.
- For reference types, `Map<Source?, Destination?>` and `Map<Source, Destination>`
  generate the same `ITypeMapper<Source, Destination>` implementation.
  `Convert`, `ConstructUsing` and `ResolveUsing` can return null.
  [`IncludeMembers`](docs/api/include-members.md) is available where it can
  affect conventions and receives the same source as `Members`.
- [Declarative lambdas](docs/declarative-mapping.md#lambda-rules) reject
  `ref source` and other input mutations. Pass the source by value or use
  `Convert`.
- [`MORPH0035`](docs/diagnostics/MORPH0035.md) explains when
  `ForDerived` still needs a base mapping.
- [Member validation](docs/settings/unmapped-member-validation.md) remains
  opt-in. Ignoring a constructor parameter covers a matching member only
  when it cannot be ignored independently in `Members`.

### Removed

- `TypeMapper<TMapper>`, `MappingBuilder<TMapper, TSource, TDestination>`,
  `IMappingBuilder<TMapper, TSource, TDestination>`, `IMapperDeclaration`
  and `Morphant.RuntimeSupport.MappingHelpers`.
- [Diagnostics `MORPH0058`, `MORPH0059` and `MORPH0060`](docs/diagnostics.md#removed-diagnostics).

### Fixed

- `Construct` and `Resolve` select their branch before `Members` supplies
  arguments. A conditional `Ignore()`, a read of `result` or a nested Update
  no longer interferes with assignments in other branches.
  [`Members` can throw](docs/api/members.md#throwing-an-exception) after
  ordered nested updates, even when no path returns member rules.
- Declarative mappings handle `out` locals and discards, boolean switches,
  constant branches and local rule selectors that use `result`.
  [`MORPH0042`](docs/diagnostics/MORPH0042.md) flags late constructor
  decisions or reordered reads and `out` writes. Move shared calculations
  before `return` in `Members`.
- `Resolve` recognizes successful `previous.TryGetValue` checks with existing
  locals. A `when previous.HasValue` guard prevents a false
  [`MORPH0038`](docs/diagnostics/MORPH0038.md) on an unreachable reuse branch.
- Conditional registrations ([`MORPH0017`](docs/diagnostics/MORPH0017.md)),
  empty `IncludeMembers` selectors, invalid discards, unsupported LINQ
  captures, indirect `ByConvention()` calls and helpers returning member
  rules now produce diagnostics. [`MORPH0030`](docs/diagnostics/MORPH0030.md)
  points to the failing factory or member callback. Casts of `null` and
  `default` in local initializers no longer trigger `MORPH0057`.
- [`MORPH0047`](docs/diagnostics/MORPH0047.md) and [`MORPH0048`](docs/diagnostics/MORPH0048.md)
  account for reachable reads, replacements, ignored tuple arguments and
  standalone nested updates. Destination checks cover the same
  members for a struct `S` and its nullable form `S?`.
- `ForDerived` matches boxed tuples even with null elements. Update handles
  named nullable tuples. Nested mappings handle boxed tuples and collections
  with nullable elements and report the selected types on a mismatch.
- Callbacks preserve caller information and overloads for indexers and the
  original bytes and line endings of multiline UTF-8 literals.
- Edits to types selected by `IncludeMembers` now update affected mappings,
  including selectors inherited through `IncludeBase` or chained after `Members`.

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

[Unreleased]: https://github.com/strangeman375/Morphant/compare/v0.6.0...HEAD
[0.6.0]: https://github.com/strangeman375/Morphant/compare/v0.5.0...v0.6.0
[0.5.0]: https://github.com/strangeman375/Morphant/compare/v0.4.0...v0.5.0
[0.4.0]: https://github.com/strangeman375/Morphant/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/strangeman375/Morphant/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/strangeman375/Morphant/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/strangeman375/Morphant/releases/tag/v0.1.0
