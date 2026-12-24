using Morphant.Exceptions;

namespace Morphant;

/// <summary>
/// Specifies how a polymorphic mapping handles an unknown derived runtime
/// source type.
/// </summary>
/// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/settings/unknown-derived-type-handling.md"/>
public enum UnknownDerivedTypeHandling
{
    /// <summary>
    /// Inherits the setting. The fallback is <see cref="UseBaseMapping"/>.
    /// </summary>
    Default = 0,

    /// <summary>
    /// Uses the requested base mapping when no derived branch matches a
    /// non-exact runtime source type.
    /// </summary>
    UseBaseMapping,

    /// <summary>
    /// Throws <see cref="UnmatchedPolymorphicMappingException"/> when no
    /// derived branch matches a non-exact runtime source type.
    /// </summary>
    Throw
}
