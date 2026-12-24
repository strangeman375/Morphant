using Morphant.Exceptions;

namespace Morphant;

/// <summary>
/// Specifies which operations a mapping supports.
/// </summary>
/// <remarks>
/// Calling a disabled operation throws
/// <see cref="MappingOperationNotSupportedException"/>.
/// </remarks>
/// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/settings/mapping-mode.md"/>
[Flags]
public enum MappingMode
{
    /// <summary>
    /// Inherits the setting. The fallback is <see cref="CreateAndUpdate"/>.
    /// </summary>
    Default = 0,

    /// <summary>
    /// Supports calls without a destination argument.
    /// </summary>
    Create = 1 << 0,

    /// <summary>
    /// Supports calls with a destination argument, even when it is null.
    /// </summary>
    Update = 1 << 1,

    /// <summary>
    /// Supports both creation and update.
    /// </summary>
    CreateAndUpdate = Create | Update
}
