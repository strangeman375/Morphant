# Morphant documentation

**Guides** · [Getting started](#getting-started) · [Basics](#basic-mapping) · [Custom rules](#customizing-mappings) · [Nested data](#nested-mapping) · [Advanced](#advanced-mapping)

**Reference** · [Configuration](#configuration) · [API](#api-reference) · [Integration](#integration) · [Troubleshooting](#troubleshooting) · [Compatibility](#compatibility)

## Getting started

- [Quick start](quick-start.md) — create and update a DTO in a console app.
- [Recipes](recipes.md) — copy an example for a rename, factory or collection.

## Basic mapping

- [Declare a mapping](api/map.md) — pair a source type with a destination type.
- [Conventions](conventions.md) — see what maps automatically.
- [Create and Update](create-and-update.md) — find out when an object is reused or replaced.

## Customizing mappings

- [Declarative mapping](declarative-mapping.md) — override individual rules and keep conventions for the rest.
- [Member rules](api/members.md) — rename, compute or skip a destination member.
- [Constructors and factories](api/README.md#choose-a-method) — choose how to create or reuse an object.
- [Custom mapping](api/convert.md) — write the entire mapping in C#.

## Nested mapping

- [Flattening](flattening.md) — map `Customer.Name` to `CustomerName`.
- [IncludeMembers](include-members.md) — map `Customer.Name` to `Name`.
- [Nested objects](nested-mapping.md) — map `Customer` to a new or existing `CustomerDto`.

## Advanced mapping

- [Configuration inheritance](configuration-inheritance.md) — share rules between mappings.
- [Runtime polymorphism](runtime-polymorphism.md) — choose a mapping by runtime type.
- [Tuples](tuple-mapping.md) — combine inputs, return multiple outputs or pass per-call data.

## Configuration

See [settings and defaults](settings/README.md) for available values and precedence.

- [`MappingMode`](settings/mapping-mode.md) — enable Create, Update or both.
- [`NullSourceHandling`](settings/null-handling.md#null-source) — handle a null source on Create and Update.
- [`NullDestinationHandling`](settings/null-handling.md#null-update-destination) — decide what Update does with a null destination.
- [`MemberSelection`](settings/member-selection.md) — decide which members to map automatically.
- [`Flattening`](settings/flattening.md) — control lookup through nested source objects.
- [`ConstructorSelection`](settings/constructor-selection.md) — choose how to match a constructor.
- [`UnknownDerivedTypeHandling`](settings/unknown-derived-type-handling.md) — handle a derived type with no matching rule.
- [`UnmappedMemberValidation`](settings/unmapped-member-validation.md) — warn about unmapped members.

## API reference

[Compare methods and callback inputs](api/README.md) or go straight to a method.

| Task | Methods |
|---|---|
| Call a mapping | [`IMapper.Map`](runtime-dispatch.md), [`ITypeMapper.Create` and `Update`](runtime-dispatch.md#calling-without-di) |
| Declare a pair | [`builder.Map`](api/map.md) |
| Set member rules | [`Members`](api/members.md), [`IncludeMembers`](api/include-members.md) |
| Create a destination | [`Construct`](api/construct.md), [`ConstructUsing`](api/construct-using.md) |
| Choose reuse or replacement | [`Resolve`](api/resolve.md), [`ResolveUsing`](api/resolve-using.md) |
| Supply the entire mapping | [`Convert`](api/convert.md) |
| Work with base and derived types | [`IncludeBase`](api/include-base.md), [`ForDerived`](api/for-derived.md) |
| Write a rule | [`Auto`, `Ignore`, `ByConvention`, `Value`](api/declarative-expressions.md#convention-and-value-helpers) |
| Map a child inside a rule | [`Map`, `Create`, `Update`](api/declarative-expressions.md#nested-mapping-helpers) |

## Integration

- [Dependency injection](runtime-dispatch.md) — register mappings or [call a mapper directly](runtime-dispatch.md#calling-without-di).
- [Testing](testing.md) — check mapping results and compiler diagnostics.
- [Generated code](generated-code.md) — inspect it in your IDE or save snapshots to Git.

## Troubleshooting

- [Compiler diagnostics](diagnostics.md) — look up a `MORPH####` error or warning.
- [Build diagnostics](build-diagnostics.md) — fix a `MORPHANTMSB###` error.
- [Exceptions](exceptions.md) — identify runtime failures.
- [Current limitations](limitations.md) — check which scenarios are unsupported.

## Compatibility

- [Version compatibility](compatibility.md) — check which versions work together.
- [Migrating from 0.5](../CHANGELOG.md#migrating-from-05) — update your mappers for 0.6.
- [Changelog](../CHANGELOG.md) — review changes by release.
