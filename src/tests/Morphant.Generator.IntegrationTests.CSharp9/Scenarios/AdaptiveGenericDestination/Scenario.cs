#nullable enable
using System;
using Morphant.Context;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.AdaptiveGenericDestination
{
    public sealed class Destination
    {
        public object? Value { get; set; }
    }

    [MorphantMapper]
    public partial class TestMapper<T> : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<int, Destination>()
                .Members(source => new() { Value = Map<T?>(source) });
    }

    public sealed class NestedMapper<T> : ITypeMapper<int, T>
    {
        private readonly T _replacement;

        public NestedMapper(T replacement) => _replacement = replacement;

        public int Updates { get; private set; }
        public T? Previous { get; private set; }

        public T Create(int source, MappingContext context) =>
            throw new InvalidOperationException("Expected a nested Update.");

        public T Update(int source, T? destination, MappingContext context)
        {
            Updates++;
            Previous = destination;
            return _replacement;
        }
    }
}
