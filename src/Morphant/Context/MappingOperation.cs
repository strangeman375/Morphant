namespace Morphant.Context;

/// <summary>
/// Specifies the mapping operation performed by the current call.
/// </summary>
/// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/create-and-update.md"/>
public enum MappingOperation
{
    /// <summary>
    /// Maps a source without a supplied destination.
    /// </summary>
    Create = 1,

    /// <summary>
    /// Maps a source with a supplied destination argument.
    /// </summary>
    Update = 2
}
