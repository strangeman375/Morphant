using Morphant.Generator.IntegrationTests.CSharp9.Scenarios.IgnoredAutomaticArguments;

namespace Morphant.Generator.IntegrationTests.TypeMapperConstructorSelectionTests;

[TestFixture]
internal sealed class IgnoredAutomaticArgumentsTests
{
    [Test]
    public void Ignores_automatic_parameters_before_selecting_and_invoking_the_constructor() =>
        Scenario.VerifyObjects();

    [Test]
    public void Defaults_ignored_elements_on_creation_and_preserves_them_on_reuse() =>
        Scenario.VerifyTuples();
}
