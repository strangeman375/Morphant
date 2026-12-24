# Exceptions

[Documentation](README.md) → [Troubleshooting](README.md#troubleshooting) → Exceptions

Morphant exceptions are in the `Morphant.Exceptions` namespace and derive
from `MorphantException`.

Exceptions tied to one mapping operation also derive from `MappingException`.
They expose the operation, source type and destination type, so application
code does not need to parse exception messages.

## Failure types

| Situation | Exception |
|---|---|
| Invalid [mapping configuration](api/README.md) | `MappingConfigurationException` |
| Create or Update disabled by [`MappingMode`](settings/mapping-mode.md) | `MappingOperationNotSupportedException` |
| [Null source](settings/null-handling.md#null-source) rejected | `NullSourceException` |
| [Null destination](settings/null-handling.md#null-update-destination) rejected | `NullDestinationException` |
| No exact pair on the [standalone mapper](runtime-dispatch.md#calling-without-di) or [in DI](runtime-dispatch.md#how-a-mapping-is-found) | `MappingNotFoundException` |
| Multiple DI registrations for the same pair | `AmbiguousMappingException` |
| The only registration resolves to null | `InvalidMappingRegistrationException` |
| Several incomparable [`ForDerived` branches](runtime-polymorphism.md#selection) are most specific | `AmbiguousPolymorphicMappingException` |
| No `ForDerived` branch matches under [strict handling](runtime-polymorphism.md#unknown-runtime-types) | `UnmatchedPolymorphicMappingException` |
| [Update destination](runtime-polymorphism.md#update) is incompatible with the selected branch | `PolymorphicDestinationTypeMismatchException` |
| [`MappingContext.Mapper`](runtime-dispatch.md#mapping-context) used after the top-level call returned | `MappingScopeCompletedException` |
| Property read from a default `MappingContext` | `InvalidMappingContextException` |
| Current [nested value](nested-mapping.md) has an incompatible type | `NestedDestinationTypeMismatchException` |
| No branch of a mapping `switch` matches | `UnmatchedMappingSwitchException` |
| `Option<T>.Value` read while [empty](api/README.md#callback-inputs) | `OptionValueMissingException` |
| `Auto`, `Ignore`, `Map`, or another compile-time configuration API is executed as normal code | `RuntimeInvocationNotSupportedException` |

## Handling exceptions

Catch a specific exception when you can handle it. Use `MorphantException`
at an application boundary to catch all Morphant exceptions.

```csharp
try
{
    order = mapper.Map(orderDto, order);
}
catch (MappingNotFoundException exception)
{
    logger.LogError(
        exception,
        "Mapping {Source} -> {Destination} is not registered.",
        exception.SourceType,
        exception.DestinationType);
}
```

Morphant does not wrap exceptions thrown by user callbacks, constructors,
member expressions, dependencies or the DI container. They retain their
original type and stack trace.

Ordinary API argument validation follows .NET conventions and may throw
standard exceptions such as `ArgumentNullException`.

See [Compile-time diagnostics](diagnostics.md) for configuration problems
reported during compilation.
