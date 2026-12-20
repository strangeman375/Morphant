using Morphant.Generator.IntegrationTests.CSharp9.Scenarios.ConditionalNestedUpdate;

namespace Morphant.Generator.IntegrationTests.TypeMapperConstructorSelectionTests;

[TestFixture]
internal sealed class ConditionalNestedUpdateTests
{
    [TestCase(true)]
    [TestCase(false)]
    public void Guard_selects_the_argument_before_updating_the_new_child(bool skip)
    {
        ITypeMapper<Source, Destination> mapper = new GuardFirst();
        var original = new Destination("kept");
        var source = new Source { Skip = skip };
        var created = mapper.Create(source);
        var fromNull = mapper.Update(source, null);
        var replacement = mapper.Update(source, original);
        var reads = skip ? "guard " : "guard name child(supplied) ";

        Assert.That(source.Reads, Is.EqualTo(reads + reads + reads));
        Assert.That(replacement, Is.Not.SameAs(original));
        Assert.That(original.Child!.Writes, Is.Zero);
        foreach (var result in new[] { created, fromNull, replacement })
        {
            Assert.That(result.Name, Is.EqualTo(skip ? "initial" : "supplied"));
            Assert.That(result.Writes, Is.Zero);
            Assert.That(result.Child!.Writes, Is.EqualTo(skip ? 0 : 1));
        }

        source = new Source { Skip = skip, Reuse = true };
        Assert.That(mapper.Update(source, original), Is.SameAs(original));
        Assert.That(source.Reads, Is.EqualTo(skip ? "guard " : "guard child(kept) name "));
        Assert.That(original.Name, Is.EqualTo(skip ? "kept" : " supplied "));
        Assert.That(original.Child.Writes, Is.EqualTo(skip ? 0 : 1));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Throwing_selection_never_evaluates_the_member_guard(bool resolve)
    {
        ITypeMapper<Source, Destination> mapper = resolve
            ? new ResolveBeforeOmission() : new ConstructBeforeOmission();
        var source = new Source { Blocked = true };
        Assert.Throws<ArgumentException>(() => mapper.Create(source));
        Assert.Throws<ArgumentException>(() => mapper.Update(source, null));
        Assert.That(source.Reads, Is.EqualTo("select select "));

        var existing = new Destination("kept");
        source = new Source { Blocked = true, Skip = true };
        if (resolve)
            Assert.Throws<ArgumentException>(() => mapper.Update(source, existing));
        else
            Assert.That(mapper.Update(source, existing), Is.SameAs(existing));
        Assert.That(source.Reads, Is.EqualTo(resolve ? "select " : "guard "));
        Assert.That(existing.Name, Is.EqualTo("kept"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Selection_runs_once_before_the_member_guard_on_creation_replacement_and_reuse(bool skip)
    {
        ITypeMapper<Source, Destination> construct = new ConstructBeforeOmission();
        ITypeMapper<Source, Destination> resolve = new ResolveBeforeOmission();
        var source = new Source { Skip = skip };
        var existing = new Destination("kept");
        var created = construct.Create(source);
        var replacement = resolve.Update(source, existing);
        var reads = skip ? "select guard " : "select guard name ";
        Assert.That(source.Reads, Is.EqualTo(reads + reads));
        Assert.That(created.Name, Is.EqualTo(skip ? "initial" : "supplied"));
        Assert.That(replacement.Name, Is.EqualTo(created.Name));
        Assert.That(replacement, Is.Not.SameAs(existing));

        source = new Source { Skip = skip, Reuse = true };
        Assert.That(resolve.Update(source, existing), Is.SameAs(existing));
        Assert.That(source.Reads, Is.EqualTo(reads));
        Assert.That(existing.Name, Is.EqualTo(skip ? "kept" : " supplied "));
    }

    [TestCase(true, true, "initial", 0)]
    [TestCase(false, true, "initial", 0)]
    [TestCase(true, false, " supplied ", 1)]
    [TestCase(false, false, "supplied", 0)]
    public void Only_the_ignored_member_makes_both_constructor_choices_identical(
        bool omitArgument, bool ignoreMember, string expected, int writes)
    {
        ITypeMapper<Source, Destination> mapper = new ConditionalArgumentAndMember();
        var source = new Source { Blocked = omitArgument, Skip = ignoreMember };
        var existing = new Destination("kept");
        var created = mapper.Create(source);
        var replacement = mapper.Update(source, existing);
        var reads = ignoreMember ? "select guard " : "select guard name ";
        Assert.That(source.Reads, Is.EqualTo(reads + reads));
        Assert.That(replacement, Is.Not.SameAs(existing));
        foreach (var result in new[] { created, replacement })
        {
            Assert.That(result.Name, Is.EqualTo(expected));
            Assert.That(result.Writes, Is.EqualTo(writes));
        }

        source = new Source { Reuse = true, Skip = ignoreMember };
        Assert.That(mapper.Update(source, existing), Is.SameAs(existing));
        Assert.That(existing.Name, Is.EqualTo(ignoreMember ? "kept" : " supplied "));
        Assert.That(source.Reads, Is.EqualTo(ignoreMember ? "guard " : "guard name "));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Guarded_reuse_reads_the_switch_input_even_when_previous_is_missing(bool skip)
    {
        ITypeMapper<Source, Destination> mapper = new GuardedReuse();
        var source = new Source { Reuse = true, Skip = skip };
        var existing = new Destination("kept");
        var created = mapper.Create(source);
        var missing = mapper.Update(source, null);
        var reused = mapper.Update(source, existing);
        source.Reuse = false;
        var replacement = mapper.Update(source, existing);

        var reads = skip ? "select guard " : "select guard name ";
        Assert.That(source.Reads, Is.EqualTo(reads + reads + reads + reads));
        Assert.That(reused, Is.SameAs(existing));
        Assert.That(existing.Name, Is.EqualTo(skip ? "kept" : " supplied "));
        Assert.That(replacement, Is.Not.SameAs(existing));
        foreach (var result in new[] { created, missing, replacement })
        {
            Assert.That(result.Name, Is.EqualTo(skip ? "initial" : "supplied"));
            Assert.That(result.Writes, Is.Zero);
        }
    }

    [Test]
    public void Guarded_out_value_falls_through_to_construction_only_without_a_matching_destination()
    {
        ITypeMapper<Source, Destination> mapper = new GuardedOutValue();
        var source = new Source { Reuse = true };
        var existing = new Destination("kept");
        Assert.That(mapper.Create(source).Name, Is.EqualTo("supplied"));
        Assert.That(mapper.Update(source, null).Name, Is.EqualTo("supplied"));
        Assert.That(mapper.Update(source, existing), Is.SameAs(existing));
        Assert.That(existing.Name, Is.EqualTo(" supplied "));
        source.Reuse = false;
        Assert.That(mapper.Update(source, existing), Is.Not.SameAs(existing));
        Assert.That(source.Reads, Is.EqualTo("select name select name select name select name "));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void A_sibling_update_does_not_move_a_constructor_value_to_the_setter(bool skip)
    {
        ITypeMapper<Source, Destination> mapper = new ValueBeforeSiblingUpdate();
        var source = new Source { Skip = skip };
        var created = mapper.Create(source);

        Assert.That(source.Reads, Is.EqualTo(skip ? "guard " : "guard name child(other) "));
        Assert.That(created.Name, Is.EqualTo(skip ? "chosen" : "supplied"));
        Assert.That(created.Writes, Is.Zero);
        Assert.That(created.Child!.Writes, Is.EqualTo(skip ? 0 : 1));

        var existing = new Destination("kept");
        Assert.That(mapper.Update(source, existing), Is.SameAs(existing));
        Assert.That(existing.Name, Is.EqualTo(skip ? " chosen " : " supplied "));
        Assert.That(existing.Writes, Is.EqualTo(1));
        Assert.That(existing.Child!.Writes, Is.EqualTo(skip ? 0 : 1));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void A_later_result_local_does_not_decide_an_earlier_omission(bool skip)
    {
        ITypeMapper<Source, Destination> mapper = new IgnoreBeforeResultLocal();
        var original = new Destination("kept");
        var source = new Source { Skip = skip };
        var created = mapper.Create(source);
        var fromNull = mapper.Update(source, null);
        var replacement = mapper.Update(source, original);
        var reads = skip ? "guard " : "guard name ";
        Assert.That(source.Reads, Is.EqualTo(reads + reads + reads));
        Assert.That(replacement, Is.Not.SameAs(original));
        foreach (var result in new[] { created, fromNull, replacement })
        {
            Assert.That(result.Name, Is.EqualTo(skip ? "initial" : "supplied!"));
            Assert.That(result.Writes, Is.EqualTo(skip ? 0 : 1));
        }

        source = new Source { Skip = skip, Reuse = true };
        Assert.That(mapper.Update(source, original), Is.SameAs(original));
        Assert.That(original.Name, Is.EqualTo(skip ? "kept" : "kept!"));
        Assert.That(source.Reads, Is.EqualTo("guard "));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Stored_switch_input_is_read_once_and_both_updates_run_in_order(bool skip)
    {
        ITypeMapper<Source, Destination> mapper = new StoredGuard();
        var source = new Source { Skip = skip };
        var created = mapper.Create(source);
        Assert.That(source.Reads, Is.EqualTo(skip
            ? "guard child(initial) label child(second) "
            : "guard name child(supplied) label child(second) "));
        Assert.That(created.Writes, Is.Zero);
        Assert.That(created.Child!.Writes, Is.EqualTo(2));
        Assert.That(created.Child.Id, Is.EqualTo(2));

        var existing = new Destination("kept");
        source = new Source { Skip = skip };
        Assert.That(mapper.Update(source, existing), Is.SameAs(existing));
        Assert.That(source.Reads, Is.EqualTo("guard child(kept) label child(second) " + (skip ? "" : "name ")));
        Assert.That(existing.Writes, Is.EqualTo(skip ? 0 : 1));
        Assert.That(existing.Child!.Writes, Is.EqualTo(2));
        Assert.That(existing.Child.Id, Is.EqualTo(2));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Reuse_preserves_a_late_guard_and_skips_the_source_of_a_null_child(bool skip)
    {
        ITypeMapper<Source, Destination> mapper = new UpdateFirst();
        foreach (var initial in new[] { "kept", "empty" })
        {
            var source = new Source { Skip = skip };
            var existing = new Destination(initial);
            Assert.That(mapper.Update(source, existing), Is.SameAs(existing));
            Assert.That(source.Reads, Is.EqualTo(
                (initial == "empty" ? "" : "child(first) ") + "guard " + (skip ? "" : "name ")));
            Assert.That(existing.Name, Is.EqualTo(skip ? initial : " supplied "));
        }
    }

    [Test]
    public void Reuse_observes_a_guard_changed_by_an_update_argument()
    {
        ITypeMapper<Source, Destination> mapper = new ChangedGuard();
        var source = new Source();
        var existing = new Destination("kept");
        Assert.That(mapper.Update(source, existing), Is.SameAs(existing));
        Assert.That(source.Reads, Is.EqualTo("guard child(ref) "));
        Assert.That(existing.Child!.Id, Is.EqualTo(1));
        Assert.That(existing.Writes, Is.Zero);
    }

    [Test]
    public void Throw_uses_its_own_constructor_and_leaves_both_returns_available()
    {
        ITypeMapper<Source, Destination> mapper = new ThrowAfterUpdate();
        var skip = new Source { Skip = true };
        Assert.That(mapper.Create(skip).Name, Is.EqualTo("initial"));
        Assert.That(skip.Reads, Is.EqualTo("guard "));

        var mapped = new Source { Reuse = true };
        Assert.That(mapper.Create(mapped).Name, Is.EqualTo("supplied"));
        Assert.That(mapped.Reads, Is.EqualTo("guard name "));

        var source = new Source();
        var created = Assert.Throws<InvalidOperationException>(() => mapper.Create(source));
        var fromNull = Assert.Throws<InvalidOperationException>(() => mapper.Update(source, null));
        Assert.That(created!.Message, Is.EqualTo("supplied"));
        Assert.That(fromNull!.Message, Is.EqualTo("supplied"));
        const string reads = "guard name child(supplied) child(again) ";
        Assert.That(source.Reads, Is.EqualTo(reads + reads));
    }

    [TestCase("kept")]
    [TestCase("empty")]
    public void Throw_preserves_completed_updates_and_skips_a_missing_child(string initial)
    {
        ITypeMapper<Source, Destination> mapper = new ThrowAfterUpdate();
        var source = new Source();
        var existing = new Destination(initial);
        var child = existing.Child;

        var error = Assert.Throws<InvalidOperationException>(() => mapper.Update(source, existing));

        Assert.That(error!.Message, Is.EqualTo(initial));
        Assert.That(existing.Writes, Is.Zero);
        if (initial == "empty")
        {
            Assert.That(source.Reads, Is.EqualTo("guard "));
            Assert.That(child, Is.Null);
            return;
        }

        Assert.That(source.Reads, Is.EqualTo("guard child(kept) child(again) "));
        Assert.That(existing.Child, Is.SameAs(child));
        Assert.That(child!.Writes, Is.EqualTo(2));
        Assert.That(child.Id, Is.EqualTo(2));
    }

    [Test]
    public void Bare_throw_evaluates_only_the_exception_expression()
    {
        ITypeMapper<Source, Destination> mapper = new ThrowWithoutResult();
        var source = new Source();
        var existing = new Destination("kept");
        var created = Assert.Throws<InvalidOperationException>(() => mapper.Create(source));
        var updated = Assert.Throws<InvalidOperationException>(() => mapper.Update(source, existing));
        Assert.That(created!.Message, Is.EqualTo("second"));
        Assert.That(updated!.Message, Is.EqualTo("second"));
        Assert.That(source.Reads, Is.EqualTo("label label "));
        Assert.That(existing.Writes, Is.Zero);
    }

    [Test]
    public void Factory_selects_the_result_before_the_throw_only_block()
    {
        ITypeMapper<Source, Destination> mapper = new ThrowAfterFactory();
        var source = new Source();
        var existing = new Destination("kept");
        var replaced = Assert.Throws<InvalidOperationException>(() => mapper.Update(source, existing));
        Assert.That(replaced!.Message, Is.EqualTo("suppliedsecond"));
        Assert.That(source.Reads, Is.EqualTo("guard name label "));

        source = new Source { Reuse = true };
        var reused = Assert.Throws<InvalidOperationException>(() => mapper.Update(source, existing));
        Assert.That(reused!.Message, Is.EqualTo("keptsecond"));
        Assert.That(source.Reads, Is.EqualTo("guard label "));
        Assert.That(existing.Writes, Is.Zero);

        source = new Source { Skip = true };
        Assert.That(mapper.Create(source), Is.Null);
        Assert.That(source.Reads, Is.EqualTo("guard "));
    }

    [Test]
    public void Throw_preserves_tuple_argument_evaluation_only_during_construction()
    {
        var mapper = new ThrowAfterTuple();
        ITypeMapper<Source, (int Id, string? Name)> values = mapper;
        ITypeMapper<Source, Tuple<int, string?>> references = mapper;
        var source = new Source();

        Assert.Throws<InvalidOperationException>(() => values.Create(source));
        Assert.Throws<InvalidOperationException>(() => values.Update(source, (7, "kept")));
        Assert.That(source.Reads, Is.EqualTo("child(id) label label "));

        source = new Source();
        Assert.Throws<InvalidOperationException>(() => references.Create(source));
        Assert.Throws<InvalidOperationException>(() => references.Update(source, new Tuple<int, string?>(7, "kept")));
        Assert.That(source.Reads, Is.EqualTo("child(id) label label "));
    }
}
