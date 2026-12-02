using Morphant.Generator.IntegrationTests.CSharp9.Scenarios.SupportingLocals;

namespace Morphant.Generator.IntegrationTests.TypeMapperEvaluationTests;

[TestFixture]
internal sealed class SupportingLocalTests
{
    [Test]
    public void Preserves_user_locals_captured_storage_conversions_and_boxing(
        [Values("Stable", "Captured", "Converted")] string form,
        [Values(false, true)] bool resolve,
        [Values(0, 1, 2)] int operation,
        [Values(false, true)] bool throwWrite) => Scenario.Verify(form, resolve, operation, throwWrite);

    [Test]
    public void Preserves_separate_boxing_evaluations(
        [Values(false, true)] bool resolve,
        [Values(0, 1, 2)] int operation) => Scenario.Verify("Boxed", resolve, operation, throwWrite: false);

    [Test]
    public void Reads_constant_initialized_locals_in_Construct_and_Members([Values(false, true)] bool update) =>
        CSharp9.Scenarios.ConstantInitializedLocals.Scenario.VerifyMembers(update);

    [Test]
    public void Resolve_preserves_the_initializer_conversion_even_on_reuse([Values(false, true)] bool update) =>
        CSharp9.Scenarios.ConstantInitializedLocals.Scenario.VerifyResolve(update);
}
