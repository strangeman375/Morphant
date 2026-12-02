using Morphant.Exceptions;
using Morphant.Generator.IntegrationTests.CSharp9.Scenarios.AdaptiveCurrentTypes;

namespace Morphant.Generator.IntegrationTests.TypeMapperNestedMapTests;

[TestFixture]
internal sealed class AdaptiveTests
{
    [Test]
    public void Uses_available_destinations_in_all_four_forms_and_checks_generic_destination()
    {
        global::Morphant.Generator.IntegrationTests.CSharp9.Scenarios.Adaptive_4f7bdae8.Scenario.Verify();
    }

    [Test]
    public void Uses_the_actual_replacement_member_for_adaptive_update()
    {
        global::Morphant.Generator.IntegrationTests.CSharp9.Scenarios.Adaptive_9e31b559.Scenario.Verify();
    }

    [Test]
    public void Casts_a_broad_current_member_to_a_value_destination()
    {
        global::Morphant.Generator.IntegrationTests.CSharp9.Scenarios.Adaptive_94672b4d.Scenario.Verify();
    }

    [Test]
    public void Preserves_nullable_tuple_and_list_values_in_broad_members()
    {
        ITypeMapper<int, Destination> mapper = new TestMapper();
        var labels = new List<string?> { null, "label" };
        var destination = new Destination { Number = 7, Pair = ((string?)null, 3), Labels = labels };
        var result = mapper.Update(1, destination);
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.SameAs(destination));
            Assert.That(result.Number, Is.EqualTo(7));
            Assert.That(result.Pair, Is.EqualTo(((string?)null, 3)));
            Assert.That(result.Labels, Is.SameAs(labels));
        });
    }

    [Test]
    public void Reports_the_declared_nullable_type_for_an_incompatible_current_value()
    {
        ITypeMapper<int, Destination> mapper = new TestMapper();
        var error = Assert.Throws<NestedDestinationTypeMismatchException>(() =>
            mapper.Update(1, new Destination { Number = "wrong" }))!;
        Assert.Multiple(() =>
        {
            Assert.That(error.DestinationType, Is.EqualTo(typeof(int?)));
            Assert.That(error.ExpectedDestinationType, Is.EqualTo(typeof(int?)));
            Assert.That(error.ActualDestinationType, Is.EqualTo(typeof(string)));
        });
    }
}
