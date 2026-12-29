using Morphant.Exceptions;
using Morphant.Generator.IntegrationTests.CSharp9.Scenarios.AdaptiveLocalValues;

namespace Morphant.Generator.IntegrationTests.TypeMapperNestedMapTests;

[TestFixture]
internal sealed class AdaptiveLocalValuesTests
{
    [TestCase(false)]
    [TestCase(true)]
    public void Uses_prepared_members_when_creating_the_destination(bool update)
    {
        ITypeMapper<Source, Destination> mapper = new TestMapper();
        var source = new Source(Wire.New);
        var result = update ? mapper.Update(source, null) : mapper.Create(source);

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(ApiStatus.Frozen));
            Assert.That(result.Optional, Is.EqualTo(ApiStatus.Bad));
            Assert.That(result.History.Value, Is.EqualTo(ApiStatus.Good));
            Assert.That(result.History.Number, Is.EqualTo(3));
            Assert.That(result.Snapshot?.State, Is.EqualTo(ApiStatus.Frozen));
            Assert.That(result.Snapshot?.Version.Value, Is.EqualTo(ApiStatus.Good));
            Assert.That(result.Snapshot?.Version.Number, Is.EqualTo(11));
        });
    }

    [Test]
    public void Updates_existing_members_including_an_empty_nullable_enum()
    {
        ITypeMapper<Source, Destination> mapper = new TestMapper();
        var destination = new Destination
        {
            Status = ApiStatus.Good,
            Optional = null,
            History = new Revision<ApiStatus>(ApiStatus.Good, 7),
            Snapshot = (ApiStatus.Good, new Revision<ApiStatus>(ApiStatus.Good, 12))
        };

        var result = mapper.Update(new Source(Wire.Old), destination);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.SameAs(destination));
            Assert.That(result.Status, Is.EqualTo(ApiStatus.Bad));
            Assert.That(result.Optional, Is.Null);
            Assert.That(result.History.Value, Is.EqualTo(ApiStatus.Bad));
            Assert.That(result.History.Number, Is.EqualTo(8));
            Assert.That(result.Snapshot?.State, Is.EqualTo(ApiStatus.Bad));
            Assert.That(result.Snapshot?.Version.Value, Is.EqualTo(ApiStatus.Bad));
            Assert.That(result.Snapshot?.Version.Number, Is.EqualTo(13));
        });
    }

    [Test]
    public void Rejects_an_empty_nullable_tuple_for_a_non_nullable_nested_destination()
    {
        ITypeMapper<Source, Destination> mapper = new TestMapper();
        var destination = new Destination { Snapshot = null };

        var error = Assert.Throws<NestedDestinationTypeMismatchException>(() =>
            mapper.Update(new Source(Wire.New), destination))!;

        Assert.Multiple(() =>
        {
            Assert.That(error.ExpectedDestinationType, Is.EqualTo(typeof((ApiStatus, Revision<ApiStatus>))));
            Assert.That(error.ActualDestinationType, Is.Null);
            Assert.That(destination.Snapshot, Is.Null);
        });
    }

    [Test]
    public void Creates_tuple_elements_and_passes_their_current_values_on_update()
    {
        ITypeMapper<Source, (ApiStatus Status, Revision<ApiStatus> History)> mapper =
            new TestMapper();
        var source = new Source(Wire.New);

        var created = mapper.Create(source);
        var updated = mapper.Update(source,
            (Status: ApiStatus.Frozen, History: new Revision<ApiStatus>(ApiStatus.Bad, 5)));

        Assert.Multiple(() =>
        {
            Assert.That(created.Status, Is.EqualTo(ApiStatus.Good));
            Assert.That(created.History.Value, Is.EqualTo(ApiStatus.Good));
            Assert.That(created.History.Number, Is.EqualTo(1));
            Assert.That(updated.Status, Is.EqualTo(ApiStatus.Frozen));
            Assert.That(updated.History.Value, Is.EqualTo(ApiStatus.Good));
            Assert.That(updated.History.Number, Is.EqualTo(6));
        });
    }
}
