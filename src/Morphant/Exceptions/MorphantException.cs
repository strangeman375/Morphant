namespace Morphant.Exceptions;

/// <summary>
/// Base class for exceptions reported by Morphant.
/// </summary>
/// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/exceptions.md"/>
public abstract class MorphantException : Exception
{
    private protected MorphantException(string message)
        : base(message)
    {
    }
}
