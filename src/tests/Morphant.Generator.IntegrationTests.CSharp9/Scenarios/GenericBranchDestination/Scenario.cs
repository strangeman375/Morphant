#nullable enable
using System;
using Microsoft.Extensions.DependencyInjection;
using Morphant;
using Morphant.Context;
using Morphant.Exceptions;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.GenericBranchDestination
{
    public abstract class Animal { }
    public sealed class Dog : Animal { }

    [MorphantMapper]
    public partial class AnimalMapper<T> : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Animal, object?>()
                .ForDerived<Dog, T>()
                .UnknownDerivedTypeHandling(UnknownDerivedTypeHandling.Throw);
    }

    [MorphantMapper]
    public partial class TupleMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Animal, object?>()
                .ForDerived<Dog, (string? Name, int Count)>()
                .UnknownDerivedTypeHandling(UnknownDerivedTypeHandling.Throw);
    }

    [MorphantMapper]
    public partial class NullableTupleMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Animal, object?>()
                .ForDerived<Dog, (string? Name, int Count)?>()
                .UnknownDerivedTypeHandling(UnknownDerivedTypeHandling.Throw);
    }

    [MorphantMapper]
    public partial class TupleSourceMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<object, string>()
                .ForDerived<(string? Name, int Count), string>()
                .UnknownDerivedTypeHandling(UnknownDerivedTypeHandling.Throw)
                .Convert(_ => "base");
            builder.Map<(string? Name, int Count), string>()
                .Convert(source => source.Name ?? "unnamed");
        }
    }

    public static class Scenario
    {
        public static void Verify<T>(T existing, T replacement, bool allowsNull) =>
            Verify(new AnimalMapper<T>(), existing, replacement, allowsNull, new object());

        public static void VerifyTuple(bool nullable)
        {
            (string? Name, int Count) existing = (null, 1);
            (string? Name, int Count) replacement = ("mapped", 2);
            var incompatible = Tuple.Create("old", 1);
            if (nullable)
                Verify<(string? Name, int Count)?>(new NullableTupleMapper(), existing, replacement, true, incompatible);
            else
                Verify(new TupleMapper(), existing, replacement, false, incompatible);
        }

        public static void VerifyTupleSource()
        {
            ITypeMapper<object, string> mapper = new TupleSourceMapper();
            object source = ((string?)null, 7);
            if (mapper.Create(source) != "unnamed" || mapper.Update(source, "old") != "unnamed")
                throw new InvalidOperationException("The boxed tuple did not select its branch.");

            try { mapper.Create(Tuple.Create("old", 7)); }
            catch (UnmatchedPolymorphicMappingException) { return; }
            throw new InvalidOperationException("A reference tuple selected the value tuple branch.");
        }

        private static void Verify<T>(ITypeMapper<Animal, object> root, T existing, T replacement,
            bool allowsNull, object incompatible)
        {
            var branch = new Branch<T>(replacement);
            using var provider = new ServiceCollection()
                .AddSingleton(root)
                .AddSingleton<ITypeMapper<Dog, T>>(branch)
                .BuildServiceProvider();
            var mapper = new Mapper(provider);
            var source = new Dog();
            var result = mapper.Map<Animal, object>(source, existing);
            if (!Equals(result, replacement) || !Equals(branch.Previous, existing))
                throw new InvalidOperationException("The selected Update lost its destination or replacement.");

            if (allowsNull)
            {
                result = mapper.Map<Animal, object>(source, null);
                if (!Equals(result, replacement) || branch.Previous is not null)
                    throw new InvalidOperationException("The selected Update did not receive null.");
            }
            else
            {
                ExpectMismatch(null);
            }
            ExpectMismatch(incompatible);

            void ExpectMismatch(object? destination)
            {
                var previousCalls = branch.Updates;
                try
                {
                    mapper.Map<Animal, object>(source, destination);
                }
                catch (PolymorphicDestinationTypeMismatchException exception)
                    when (exception.ExpectedDestinationType == typeof(T) &&
                          exception.ActualDestinationType == destination?.GetType() &&
                          branch.Updates == previousCalls)
                {
                    return;
                }
                throw new InvalidOperationException("An incompatible destination reached the selected branch.");
            }
        }

        private sealed class Branch<T> : ITypeMapper<Dog, T>
        {
            private readonly T _replacement;
            public Branch(T replacement) => _replacement = replacement;
            public T? Previous { get; private set; }
            public int Updates { get; private set; }

            public T Create(Dog? source, MappingContext context) =>
                throw new InvalidOperationException("Expected Update.");

            public T Update(Dog? source, T? destination, MappingContext context)
            {
                if (context.Operation != MappingOperation.Update)
                    throw new InvalidOperationException("The selected branch received the wrong operation.");
                Previous = destination;
                Updates++;
                return _replacement;
            }
        }
    }
}
