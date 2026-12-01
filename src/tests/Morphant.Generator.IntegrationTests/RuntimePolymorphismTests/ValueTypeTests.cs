namespace Morphant.Generator.IntegrationTests.RuntimePolymorphismTests;

[TestFixture]
internal sealed class ValueTypeTests
{
    [Test]
    public void Checks_the_closed_destination_type_before_calling_an_external_generic_branch()
    {
        CSharp9.Scenarios.GenericBranchDestination.Scenario.Verify("old", "new", allowsNull: true);
        CSharp9.Scenarios.GenericBranchDestination.Scenario.Verify(1, 2, allowsNull: false);
        CSharp9.Scenarios.GenericBranchDestination.Scenario.Verify<int?>(1, 2, allowsNull: true);
    }

    [Test]
    public void Supports_boxed_sources_destinations_and_nullable_values() =>
        global::Morphant.Generator.IntegrationTests.CSharp9.Scenarios
            .RuntimePolymorphismValues_b82d0008.Scenario.Verify();

    [TestCase(false, "Create")]
    [TestCase(false, "UpdateExisting")]
    [TestCase(true, "Create")]
    [TestCase(true, "UpdateExisting")]
    [TestCase(true, "UpdateNull")]
    public void Preserves_strongly_typed_value_destination_branches(bool nullable, string operation) =>
        CSharp9.Scenarios.ValueDestinationPolymorphism.Scenario.Verify(nullable, operation);
}
