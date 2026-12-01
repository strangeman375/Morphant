namespace Morphant.Generator.IntegrationTests.MapperDispatchTests;

[TestFixture]
internal sealed class SuccessfulMappingTests
{
    [Test]
    public void Dispatches_create_and_update_to_the_exact_generated_pair()
    {
        global::Morphant.Generator.IntegrationTests.CSharp9.Scenarios.ApplicationMapping_9d7a0101.Scenario.Verify();
    }

    [Test]
    public void Uses_scoped_dependencies_for_closed_generic_and_nullable_pairs()
    {
        global::Morphant.Generator.IntegrationTests.CSharp9.Scenarios.ApplicationServices_9d7a0304.Scenario.Verify();
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void Inherited_DSL_and_callbacks_use_the_current_mappers_pair(int childRegistrations) =>
        CSharp9.Scenarios.LocalNestedDispatch.Scenario.Verify(childRegistrations);

    [TestCase(true)]
    [TestCase(false)]
    public void An_inherited_exact_source_wins_over_a_broader_source_on_the_derived_mapper(bool useDi) =>
        CSharp9.Scenarios.LocalNestedDispatch.Scenario.VerifyOverlappingSources(useDi);
}
