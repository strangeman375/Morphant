using Scenario = Morphant.Generator.IntegrationTests.CSharp9.Scenarios.DiscardedConditions.Scenario;

namespace Morphant.Generator.IntegrationTests.TypeMapperEvaluationTests;

[TestFixture]
internal sealed class DiscardedConditionTests
{
    [Test]
    public void Preserves_truth_conversions_and_the_local_named_underscore(
        [Values(false, true)] bool local, [Values(false, true)] bool update) =>
        Scenario.Verify(local, update);
}
