#nullable enable

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.AdaptiveLocalValues
{
    public enum Wire { New, Old }
    public enum ApiStatus { Good, Bad, Frozen }

    public readonly struct Revision<T>
    {
        public Revision(T value, int number)
        {
            Value = value;
            Number = number;
        }

        public T Value { get; }
        public int Number { get; }
    }

    public sealed record Source(Wire Status);

    public sealed class Destination
    {
        public ApiStatus Status { get; set; } = ApiStatus.Frozen;
        public ApiStatus? Optional { get; set; } = ApiStatus.Bad;
        public Revision<ApiStatus> History { get; set; } = new(ApiStatus.Bad, 2);
        public (ApiStatus State, Revision<ApiStatus> Version)? Snapshot { get; set; } =
            (ApiStatus.Frozen, new Revision<ApiStatus>(ApiStatus.Bad, 10));
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<Wire, ApiStatus>()
                .Convert((value, previous) =>
                    previous.HasValue && previous.Value == ApiStatus.Frozen
                        ? ApiStatus.Frozen
                        : value == Wire.New ? ApiStatus.Good : ApiStatus.Bad);
            builder.Map<Wire, ApiStatus?>()
                .Convert((_, previous) => previous.HasValue ? previous.Value : null);
            builder.Map<Wire, Revision<ApiStatus>>()
                .Convert((value, previous) => new Revision<ApiStatus>(
                    value == Wire.New ? ApiStatus.Good : ApiStatus.Bad,
                    previous.HasValue ? previous.Value.Number + 1 : 1));
            builder.Map<Source, Destination>()
                .Members(source => new()
                {
                    Status = Map(),
                    Optional = Map(source.Status),
                    History = Map<Revision<ApiStatus>>(source.Status),
                    Snapshot = Map<(ApiStatus, Revision<ApiStatus>)>(source)
                });
            builder.Map<Source, (ApiStatus Status, Revision<ApiStatus> History)>()
                .Members(source => new()
                {
                    Status = Map<ApiStatus>(source.Status),
                    History = Map(source.Status)
                });
        }
    }
}
