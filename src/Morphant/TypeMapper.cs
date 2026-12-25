using System.Diagnostics.CodeAnalysis;
using Morphant.Context;
using Morphant.Exceptions;
using Morphant.Markers;

namespace Morphant;

/// <summary>
/// Maps <typeparamref name="TSource"/> to
/// <typeparamref name="TDestination"/>.
/// </summary>
/// <typeparam name="TSource">
/// The declared source type. Calls may pass an instance of a derived type.
/// </typeparam>
/// <typeparam name="TDestination">
/// Generated mappers omit the outer <c>?</c> on reference destinations.
/// The result can still be <see langword="null"/>.
/// </typeparam>
/// <remarks>
/// For direct calls, <see cref="IMapper"/> and <see cref="TypeMapperExtensions"/>
/// supply the mapping context for you.
/// </remarks>
/// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/runtime-dispatch.md#calling-without-di"/>
/// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/settings/null-handling.md#result-nullability"/>
public interface ITypeMapper<TSource, TDestination>
{
    /// <summary>
    /// Runs Create without a supplied destination.
    /// </summary>
    /// <param name="source">
    /// The source, which may be null.
    /// </param>
    /// <param name="context">
    /// The current mapping context.
    /// </param>
    /// <returns>
    /// The mapped value or <see langword="default"/>. A reference result
    /// can be <see langword="null"/> even when declared non-nullable.
    /// </returns>
    /// <exception cref="MappingConfigurationException">
    /// The mapping configuration is invalid.
    /// </exception>
    /// <exception cref="MappingOperationNotSupportedException">
    /// The mapping does not support <see cref="MappingMode.Create"/>.
    /// </exception>
    /// <exception cref="NullSourceException">
    /// The null-source policy rejects <paramref name="source"/>.
    /// </exception>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/create-and-update.md"/>
    TDestination Create(TSource? source, MappingContext context);

    /// <summary>
    /// Runs Update, including when the supplied destination is null.
    /// </summary>
    /// <param name="source">
    /// The source, which may be null.
    /// </param>
    /// <param name="destination">
    /// The existing destination, which may be <see langword="null"/>.
    /// </param>
    /// <param name="context">
    /// The current mapping context.
    /// </param>
    /// <returns>
    /// The original destination, a replacement or <see langword="default"/>.
    /// A reference result can be <see langword="null"/> even when declared non-nullable.
    /// </returns>
    /// <exception cref="MappingConfigurationException">
    /// The mapping configuration is invalid.
    /// </exception>
    /// <exception cref="MappingOperationNotSupportedException">
    /// The mapping does not support <see cref="MappingMode.Update"/>.
    /// </exception>
    /// <exception cref="NullSourceException">
    /// The null-source policy rejects <paramref name="source"/>.
    /// </exception>
    /// <exception cref="NullDestinationException">
    /// The null-destination policy rejects <paramref name="destination"/>.
    /// </exception>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/create-and-update.md#applying-member-rules"/>
    TDestination Update(
        TSource? source,
        TDestination? destination,
        MappingContext context);
}

/// <summary>
/// Base class for compile-time mapper declarations.
/// </summary>
/// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/api/map.md"/>
[ExcludeFromCodeCoverage]
public abstract class TypeMapper
{
    /// <summary>
    /// Checks whether this mapper declares an exact mapping pair.
    /// </summary>
    /// <param name="sourceType">The exact source type.</param>
    /// <param name="destinationType">The exact destination type.</param>
    /// <returns>Whether the pair is declared.</returns>
    /// <remarks>
    /// Morphant generates this override. Mapper declarations must not
    /// override it manually.
    /// </remarks>
    protected internal virtual bool Supports(
        global::System.Type sourceType,
        global::System.Type destinationType) =>
        false;

    /// <summary>
    /// Declares mappings at compile time. Morphant never calls it at runtime.
    /// </summary>
    /// <param name="builder">The mapper builder.</param>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/declarative-mapping.md"/>
    protected abstract void Configure(MapperBuilder builder);

    /// <summary>
    /// Selects a constructor by convention, with optional argument overrides.
    /// </summary>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/api/declarative-expressions.md"/>
    protected static ByConventionMarker ByConvention() =>
        throw new RuntimeInvocationNotSupportedException();

    /// <summary>
    /// Selects convention-based mapping for the current target.
    /// </summary>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/api/declarative-expressions.md"/>
    protected static AutoMarker Auto() =>
        throw new RuntimeInvocationNotSupportedException();

    /// <summary>
    /// Selects convention-based mapping to <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The target type.</typeparam>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/api/declarative-expressions.md"/>
    protected static AutoMarker<T> Auto<T>() =>
        throw new RuntimeInvocationNotSupportedException();

    /// <summary>
    /// Skips the current member or constructor argument.
    /// Ignoring a member skips its matching implicit argument. An explicit <c>Auto()</c> still requires a value.
    /// </summary>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/api/declarative-expressions.md"/>
    protected static IgnoreMarker Ignore() =>
        throw new RuntimeInvocationNotSupportedException();

    /// <summary>
    /// Skips a target of type <typeparamref name="T"/>.
    /// Ignoring a member skips its matching implicit argument. An explicit <c>Auto()</c> still requires a value.
    /// </summary>
    /// <typeparam name="T">The target type.</typeparam>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/api/declarative-expressions.md"/>
    protected static IgnoreMarker<T> Ignore<T>() =>
        throw new RuntimeInvocationNotSupportedException();

    /// <summary>
    /// Uses an explicit value for the current target.
    /// </summary>
    /// <typeparam name="T">The target value type.</typeparam>
    /// <param name="value">The value expression.</param>
    /// <remarks>
    /// Use only inside <c>Construct</c>, <c>Resolve</c>, or <c>Members</c>.
    /// </remarks>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/api/declarative-expressions.md"/>
    protected static ValueMarker<T> Value<T>(T value) =>
        throw new RuntimeInvocationNotSupportedException();

    /// <summary>
    /// Maps a value inferred by name, updating an available current destination
    /// or creating a nested value when none is available.
    /// </summary>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/nested-mapping.md"/>
    protected static MapMarker Map() =>
        throw new RuntimeInvocationNotSupportedException();

    /// <summary>
    /// Maps a supplied value, updating an available current destination
    /// or creating a nested value when none is available.
    /// </summary>
    /// <param name="source">The source passed to the nested mapping.</param>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/nested-mapping.md"/>
    protected static MapMarker Map(object? source) =>
        throw new RuntimeInvocationNotSupportedException();

    /// <summary>
    /// Maps a value inferred by name to <typeparamref name="T"/>, updating an
    /// available current destination or creating a nested value.
    /// </summary>
    /// <typeparam name="T">The nested destination type.</typeparam>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/nested-mapping.md"/>
    protected static MapMarker<T> Map<T>() =>
        throw new RuntimeInvocationNotSupportedException();

    /// <summary>
    /// Maps a supplied value to <typeparamref name="T"/>, updating an available
    /// current destination or creating a nested value.
    /// </summary>
    /// <typeparam name="T">The nested destination type.</typeparam>
    /// <param name="source">The source passed to the nested mapping.</param>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/nested-mapping.md"/>
    protected static MapMarker<T> Map<T>(object? source) =>
        throw new RuntimeInvocationNotSupportedException();

    /// <summary>
    /// Creates a nested destination whose type is inferred from the target.
    /// </summary>
    /// <param name="source">The source passed to the nested mapping.</param>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/nested-mapping.md"/>
    protected static MapMarker Create(object? source) =>
        throw new RuntimeInvocationNotSupportedException();

    /// <summary>
    /// Creates a nested destination of type <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The nested destination type.</typeparam>
    /// <param name="source">The source passed to the nested mapping.</param>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/nested-mapping.md"/>
    protected static MapMarker<T> Create<T>(object? source) =>
        throw new RuntimeInvocationNotSupportedException();

    /// <summary>
    /// Updates a nested destination whose type is inferred from the target.
    /// </summary>
    /// <param name="source">The source passed to the nested mapping.</param>
    /// <param name="destination">
    /// The existing destination, which may be <see langword="null"/>.
    /// </param>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/nested-mapping.md"/>
    protected static MapMarker Update(
        object? source,
        object? destination) =>
        throw new RuntimeInvocationNotSupportedException();

    /// <summary>
    /// Updates a nested destination of type <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The nested destination type.</typeparam>
    /// <param name="source">The source passed to the nested mapping.</param>
    /// <param name="destination">
    /// The existing destination, which may be <see langword="null"/>.
    /// </param>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/nested-mapping.md"/>
    protected static MapMarker<T> Update<T>(
        object? source,
        object? destination) =>
        throw new RuntimeInvocationNotSupportedException();
}
