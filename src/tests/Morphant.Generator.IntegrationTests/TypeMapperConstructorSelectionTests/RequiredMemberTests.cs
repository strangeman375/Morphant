using Morphant.Generator.IntegrationTests.CSharp11.Scenarios.RequiredConstructorMembers_s0501;

namespace Morphant.Generator.IntegrationTests.TypeMapperConstructorSelectionTests;

[TestFixture]
internal sealed class RequiredMemberTests
{
    [TestCase(ConstructionRoute.Automatic)]
    [TestCase(ConstructionRoute.ByConvention)]
    [TestCase(ConstructionRoute.Explicit)]
    public void Keeps_explicit_required_init(ConstructionRoute route) => Scenario.VerifyRequiredInit(route);

    [TestCase(ConstructionRoute.Automatic)]
    [TestCase(ConstructionRoute.ByConvention)]
    [TestCase(ConstructionRoute.Explicit)]
    public void Keeps_explicit_required_setter(ConstructionRoute route) => Scenario.VerifyRequiredSet(route);

    [TestCase(ConstructionRoute.Automatic)]
    [TestCase(ConstructionRoute.ByConvention)]
    [TestCase(ConstructionRoute.Explicit)]
    public void Keeps_explicit_init_after_SetsRequiredMembers(ConstructionRoute route) => Scenario.VerifyAttributedInit(route);

    [TestCase(ConstructionRoute.Automatic)]
    [TestCase(ConstructionRoute.ByConvention)]
    [TestCase(ConstructionRoute.Explicit)]
    public void Keeps_explicit_setter_after_SetsRequiredMembers(ConstructionRoute route) => Scenario.VerifyAttributedSet(route);

    [Test]
    public void Preserves_automatic_required_member_evaluation() => Scenario.VerifyAutomaticControls();

    [Test]
    public void Throw_reads_the_required_value_supplied_by_the_constructor()
    {
        ITypeMapper<Source, InitializedByConstructor> mapper = new ThrowReadingRequired();
        var source = new Source();
        var error = Assert.Throws<InvalidOperationException>(() => mapper.Create(source));
        Assert.That(error!.Message, Is.EqualTo("23"));
        Assert.That(source.Reads, Is.Zero);
    }

    [Test]
    public void Throw_initializes_a_required_member_only_when_creating_the_destination()
    {
        ITypeMapper<Source, NeedsInitializer> mapper = new ThrowReadingRequired();
        var source = new Source();
        var created = Assert.Throws<InvalidOperationException>(() => mapper.Create(source));
        Assert.That(created!.Message, Is.EqualTo("7"));
        Assert.That(source.Reads, Is.EqualTo(1));

        var existing = new NeedsInitializer { Value = 42 };
        var reused = Assert.Throws<InvalidOperationException>(() => mapper.Update(source, existing));
        Assert.That(reused!.Message, Is.EqualTo("42"));
        Assert.That(source.Reads, Is.EqualTo(1));
    }
}
