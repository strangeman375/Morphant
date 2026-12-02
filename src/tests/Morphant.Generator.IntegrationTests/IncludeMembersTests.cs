using Morphant.Generator.IntegrationTests.CSharp9.Scenarios.IncludedReceiverCast;

namespace Morphant.Generator.IntegrationTests;

[TestFixture]
internal sealed class IncludeMembersTests
{
    [Test]
    public void Guards_only_the_nullable_link_before_the_base_receiver(
        [Range(0, 3)] int depth, [Values(false, true)] bool update)
    {
        var head = depth < 2 ? null : new Derived();
        if (depth == 3) ((Base)head!).After = new Details { Name = "base" };
        var holder = depth == 0 ? null : new Holder<Derived>(head!);
        var source = new Envelope<Derived>(holder);
        ITypeMapper<Envelope<Derived>, Destination> mapper = new TestMapper();
        Destination Map() => update ? mapper.Update(source, new Destination()) : mapper.Create(source);

        if (depth == 1) Assert.Throws<NullReferenceException>(() => Map());
        else Assert.That(Map().Name, Is.EqualTo(depth == 3 ? "base" : null));
        Assert.That(source.Reads, Is.EqualTo(1));
        if (holder is not null) Assert.That(holder.Reads, Is.EqualTo(1));
    }

    [Test]
    public void Includes_nested_source_scopes_in_all_supported_forms() =>
        global::Morphant.Generator.IntegrationTests.CSharp9.Scenarios
            .IncludeMembers_7e2b0901.Scenario.Verify();

    [Test]
    public void Preserves_invalid_pair_recovery_and_independent_mappings() =>
        global::Morphant.Generator.IntegrationTests.CSharp9.Scenarios
            .IncludeMembersDiagnosticsRecovery_7e2b0902.Scenario.Verify();

    [TestCase(0, null)]
    [TestCase(1, null)]
    [TestCase(2, "base")]
    public void Reads_the_optional_receiver_once_and_uses_the_selected_base_member(int depth, string? expected)
    {
        var tail = depth == 0 ? null : new Derived();
        if (depth == 2) ((Base)tail!).After = new Details { Name = "base" };
        var source = new Box<Derived>(tail);
        ITypeMapper<Box<Derived>, Destination> mapper = new TestMapper();
        Assert.That(mapper.Create(source).Name, Is.EqualTo(expected));
        Assert.That(source.Reads, Is.EqualTo(1));
        Assert.That(mapper.Update(source, new Destination { Name = "old" }).Name, Is.EqualTo(expected));
        Assert.That(source.Reads, Is.EqualTo(2));
    }
}
