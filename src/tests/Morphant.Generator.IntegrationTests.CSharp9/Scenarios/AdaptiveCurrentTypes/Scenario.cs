#nullable enable
using System.Collections.Generic;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.AdaptiveCurrentTypes
{
    public sealed class Destination
    {
        public object? Number { get; set; }
        public object? Pair { get; set; }
        public object? Labels { get; set; }
    }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<int, int?>().Convert((_, previous, _) => previous.Value);
            builder.Map<int, (string? Name, int Count)?>().Convert((_, previous, _) => previous.Value);
            builder.Map<int, List<string?>>().Convert((_, previous, _) => previous.Value);
            builder.Map<int, Destination>().Members(source => new()
            {
                Number = Map<int?>(source),
                Pair = Map<(string? Name, int Count)?>(source),
                Labels = Map<List<string?>>(source)
            });
        }
    }
}
