using Scenario = Morphant.Generator.IntegrationTests.CSharp9.Scenarios.NullEntryPoints.Scenario;

namespace Morphant.Generator.IntegrationTests;

[TestFixture]
internal sealed class MappingInterfaceNullabilityTests
{
    [TestCase("CreateWithContext")]
    [TestCase("UpdateWithContext")]
    [TestCase("Create")]
    [TestCase("Update")]
    [TestCase("MapCreate")]
    [TestCase("MapUpdate")]
    public void Default_null_policy_returns_the_supplied_destination_on_update_and_null_on_create(string entryPoint)
    {
        Scenario.Verify(entryPoint);
    }
}
