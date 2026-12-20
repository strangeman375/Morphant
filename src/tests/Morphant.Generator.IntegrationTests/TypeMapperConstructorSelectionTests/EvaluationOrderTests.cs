using Morphant.Generator.IntegrationTests.CSharp9.Scenarios.ConstructionAndMembersEvaluation;

namespace Morphant.Generator.IntegrationTests.TypeMapperConstructorSelectionTests;

[TestFixture]
internal sealed class EvaluationOrderTests
{
    [TestCase(Route.Expressions)]
    [TestCase(Route.Local)]
    [TestCase(Route.Condition)]
    [TestCase(Route.Factory)]
    [TestCase(Route.Swap)]
    [TestCase(Route.Convention)]
    [TestCase(Route.InitialResult)]
    public void Preserves_constructor_evaluations_and_member_initialization(Route route) => Scenario.Verify(route);

    [TestCase(false)]
    [TestCase(true)]
    public void User_expressions_preserve_conversions_branches_and_independent_members(bool preferred) =>
        Scenario.VerifyComplexArguments(preferred);

    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void User_calls_evaluate_the_receiver_before_arguments_with_or_without_written_locals(bool locals, bool preferred) =>
        CSharp9.Scenarios.UserExpressionEvaluation.Scenario.Verify(locals, preferred);

    [Test]
    public void Rejects_ref_source_only_when_construct_is_needed() =>
        CSharp9.Scenarios.ComplexArgumentEvaluation.Scenario.VerifyRejectedRefArgument();

    [Test]
    public void Complex_arguments_keep_the_source_before_closure_reassignment() =>
        CSharp9.Scenarios.ComplexArgumentEvaluation.Scenario.VerifyReference();

    [Test]
    public void Complex_arguments_keep_the_struct_before_a_mutating_method() =>
        CSharp9.Scenarios.ComplexArgumentEvaluation.Scenario.VerifyValue();

    [TestCase(false)]
    [TestCase(true)]
    public void Preserves_both_tuple_stages_and_the_initial_result(bool readsResult) => Scenario.VerifyTuple(readsResult);
    [TestCase(false)]
    [TestCase(true)]
    public void Evaluates_initial_tuple_elements_before_member_locals_and_conditions(bool condition) =>
        Scenario.VerifyTupleBlock(condition);

    [TestCase(false)]
    [TestCase(true)]
    public void Preserves_the_original_operation_when_a_member_switch_does_not_match(bool update) =>
        Scenario.VerifyUnmatchedSwitch(update);
}
