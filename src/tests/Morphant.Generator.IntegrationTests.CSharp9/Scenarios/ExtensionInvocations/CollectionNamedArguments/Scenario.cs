#nullable enable
#pragma warning disable CS1591
using System;
using System.Collections;
using System.Runtime.CompilerServices;
using Morphant;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.ExtensionInvocations.CollectionNamedArguments
{
    public sealed class Source
    {
        public int Reads { get; private set; }
        public int Next() => ++Reads;
        public int Read(int amount, int @class) => amount * 10 + @class;
        public int this[int index, [CallerMemberName] object? @class = null] =>
            Equals(@class, "Configure") ? index : throw new InvalidOperationException();
        public int this[int index, string @class] => throw new InvalidOperationException();
    }

    public sealed class Bag : IEnumerable
    {
        public int Value { get; private set; }
        public IEnumerator GetEnumerator() => Array.Empty<int>().GetEnumerator();
        public void Add<T>(T value, [CallerMemberName] object? file = null) =>
            Value = value is int number && Equals(file, "Configure") ? number : throw new InvalidOperationException();
        public void Add(int value, object? file) => throw new InvalidOperationException();
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, int>().Convert(source =>
                source is null ? 0 : new Bag { source.Read(@class: source[source.Next()], amount: source.Next()) }.Value);
    }
    public static class Scenario
    {
        public static void Verify(bool update)
        {
            var source = new Source();
            ITypeMapper<Source, int> mapper = new TestMapper();
            var value = update ? mapper.Update(source, 0) : mapper.Create(source);
            if (source.Reads != 2 || value != 21)
                throw new InvalidOperationException($"Expected two reads and value 21, got {source.Reads} and {value}.");
        }
    }
}
