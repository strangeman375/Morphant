using Morphant.Generator.IntegrationTests.CSharp9.Scenarios.FactoryMemberOperations;

namespace Morphant.Generator.IntegrationTests.TypeMapperNestedMapTests;

[TestFixture]
internal sealed class FactoryMemberOperationsTests
{
    [Test]
    public void Factory_values_and_nested_operations_follow_each_selected_assignment()
    {
        var result = Scenario.Create();
        Assert.That(result.Number, Is.EqualTo(31));
        Assert.That(result.ReadChild(), Is.EqualTo(37));
        Assert.That(result.Preserved.Value, Is.EqualTo(17));
        Assert.That(result.Replaced.Value, Is.EqualTo(43));
    }
}
