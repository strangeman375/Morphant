namespace Morphant;

/// <summary>
/// Marks a partial mapper derived from <see cref="TypeMapper"/> for
/// generation.
/// </summary>
/// <seealso href="https://github.com/strangeman375/Morphant/blob/main/docs/api/map.md#mapper-declarations"/>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class MorphantMapperAttribute : Attribute;
