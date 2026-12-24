using Morphant.Context;
using Morphant.Exceptions;

namespace Morphant;

/// <summary>
/// Invokes an exact type mapper without an application-wide
/// <see cref="IMapper"/>.
/// </summary>
/// <remarks>
/// Nested mappings can use other pairs declared by the same generated mapper.
/// </remarks>
/// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/runtime-dispatch.md#calling-without-di"/>
public static class TypeMapperExtensions
{
    /// <summary>
    /// Maps the specified source without a supplied destination.
    /// </summary>
    /// <typeparam name="TSource">The source type.</typeparam>
    /// <typeparam name="TDestination">
    /// The destination type. Use a nullable reference type when the mapping
    /// can return null.
    /// </typeparam>
    /// <param name="mapper">The mapper to invoke.</param>
    /// <param name="source">The source to map.</param>
    /// <returns>
    /// The mapping result, which may be <see langword="default"/> when allowed
    /// by the mapping.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="mapper"/> is
    /// <see langword="null"/>.</exception>
    /// <exception cref="MappingException">
    /// The mapping cannot complete the requested operation.
    /// </exception>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/runtime-dispatch.md#calling-without-di"/>
    public static TDestination Create<TSource, TDestination>(
        this ITypeMapper<TSource, TDestination> mapper,
        TSource? source)
    {
        if (mapper is null)
        {
            throw new ArgumentNullException(nameof(mapper));
        }

        var scope = new MappingScope();

        try
        {
            return mapper.Create(
                source,
                scope.Bind(MappingOperation.Create, mapper));
        }
        finally
        {
            scope.Complete();
        }
    }

    /// <summary>
    /// Runs Update even for a null destination. Keep the returned value.
    /// </summary>
    /// <typeparam name="TSource">The source type.</typeparam>
    /// <typeparam name="TDestination">
    /// The destination type. Use a nullable reference type when the mapping
    /// can return null.
    /// </typeparam>
    /// <param name="mapper">The mapper to invoke.</param>
    /// <param name="source">The source to map.</param>
    /// <param name="destination">The supplied destination.</param>
    /// <returns>
    /// The mapping result. It may replace <paramref name="destination"/> or be
    /// <see langword="default"/> when allowed by the mapping.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="mapper"/> is
    /// <see langword="null"/>.</exception>
    /// <exception cref="MappingException">
    /// The mapping cannot complete the requested operation.
    /// </exception>
    /// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/runtime-dispatch.md#calling-without-di"/>
    public static TDestination Update<TSource, TDestination>(
        this ITypeMapper<TSource, TDestination> mapper,
        TSource? source,
        TDestination? destination)
    {
        if (mapper is null)
        {
            throw new ArgumentNullException(nameof(mapper));
        }

        var scope = new MappingScope();

        try
        {
            return mapper.Update(
                source,
                destination,
                scope.Bind(MappingOperation.Update, mapper));
        }
        finally
        {
            scope.Complete();
        }
    }
}
