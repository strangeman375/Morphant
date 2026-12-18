namespace Morphant.Generator.IntegrationTests.TypeMapperDeclarativeControlFlowTests;

[TestFixture]
internal sealed class PreviousAvailabilityTests
{
    [TestCase("Create", true, "L", "new", false)]
    [TestCase("UpdateNull", true, "L", "new", false)]
    [TestCase("UpdateExisting", true, "L", "left", true)]
    [TestCase("UpdateExisting", false, "LR", "right", true)]
    public void Short_circuit_guards_keep_required_calls_in_order(
        string operation, bool enabled, string calls, string name, bool reuse) =>
        CSharp9.Scenarios.PreviousAvailability.Scenario.Verify(false, operation, enabled, calls, name, reuse);

    [TestCase("Create", true, "", "Create", false)]
    [TestCase("UpdateNull", true, "", "Update", false)]
    [TestCase("UpdateExisting", true, "RM", "reuse", true)]
    [TestCase("UpdateExisting", false, "RM", "replacement", false)]
    public void Switch_guards_distinguish_the_incoming_destination_from_the_resolved_result(
        string operation, bool enabled, string calls, string name, bool reuse) =>
        CSharp9.Scenarios.PreviousAvailability.Scenario.Verify(true, operation, enabled, calls, name, reuse);
}
