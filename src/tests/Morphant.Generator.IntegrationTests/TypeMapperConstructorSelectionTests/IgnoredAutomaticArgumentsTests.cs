using Morphant.Generator.IntegrationTests.CSharp9.Scenarios.IgnoredAutomaticArguments;

namespace Morphant.Generator.IntegrationTests.TypeMapperConstructorSelectionTests;

[TestFixture]
internal sealed class IgnoredAutomaticArgumentsTests
{
    [TestCase(true)]
    [TestCase(false)]
    public void Conditional_ignore_only_skips_the_setter_in_its_own_branch(bool skip) =>
        Scenario.VerifyConditionalSetter(skip);

    [TestCase(true)]
    [TestCase(false)]
    public void Conditional_ignore_controls_argument_evaluation_and_setter_calls(bool skip) =>
        Scenario.VerifyConditionalIgnore(skip);

    [Test]
    public void Explicit_auto_reads_the_ignored_member_only_when_constructing() =>
        Scenario.VerifyExplicitAuto();

    [Test]
    public void Ignores_automatic_parameters_before_selecting_and_invoking_the_constructor() =>
        Scenario.VerifyObjects();

    [Test]
    public void Defaults_ignored_elements_on_creation_and_preserves_them_on_reuse() =>
        Scenario.VerifyTuples();
}
