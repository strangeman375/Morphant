using Microsoft.Extensions.DependencyInjection;
using Morphant.Exceptions;
using Morphant.Generator.IntegrationTests.CSharp9.Scenarios.AdaptiveGenericDestination;

namespace Morphant.Generator.IntegrationTests.TypeMapperNestedMapTests;

[TestFixture]
internal sealed class AdaptiveGenericDestinationTests
{
    [Test]
    public void Rejects_null_before_calling_a_non_nullable_value_mapping()
    {
        var nested = new NestedMapper<int>(5);
        using var provider = BuildProvider(nested);
        var mapper = new Mapper(provider);
        var destination = new Destination();

        var error = Assert.Throws<NestedDestinationTypeMismatchException>(() =>
            mapper.Map<int, Destination>(1, destination))!;

        Assert.Multiple(() =>
        {
            Assert.That(error.ExpectedDestinationType, Is.EqualTo(typeof(int)));
            Assert.That(error.ActualDestinationType, Is.Null);
            Assert.That(nested.Updates, Is.Zero);
            Assert.That(destination.Value, Is.Null);
        });
    }

    [Test]
    public void Passes_null_to_a_nullable_value_mapping() =>
        VerifyUpdate<int?>(null, 5);

    [Test]
    public void Passes_null_to_a_reference_mapping() =>
        VerifyUpdate<string>(null, "new");

    [Test]
    public void Passes_a_boxed_value_to_a_nullable_mapping() =>
        VerifyUpdate<int?>(3, 5);

    private static void VerifyUpdate<T>(T? current, T replacement)
    {
        var nested = new NestedMapper<T>(replacement);
        using var provider = BuildProvider(nested);
        var mapper = new Mapper(provider);
        var destination = new Destination { Value = current };

        var result = mapper.Map<int, Destination>(1, destination);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.SameAs(destination));
            Assert.That(nested.Updates, Is.EqualTo(1));
            Assert.That(nested.Previous, Is.EqualTo(current));
            Assert.That(result.Value, Is.EqualTo(replacement));
        });
    }

    private static ServiceProvider BuildProvider<T>(NestedMapper<T> nested) =>
        new ServiceCollection()
            .AddSingleton<ITypeMapper<int, Destination>>(new TestMapper<T>())
            .AddSingleton<ITypeMapper<int, T>>(nested)
            .BuildServiceProvider();
}
