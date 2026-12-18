#nullable enable
using System;
using Microsoft.Extensions.DependencyInjection;
using Morphant;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.NullEntryPoints
{
    public sealed class Source { public int Id { get; set; } }
    public sealed class Destination { public int Id { get; set; } }

    [MorphantMapper]
    public partial class TestMapper : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>();
    }

    public static class Scenario
    {
        public static void Verify(string entryPoint)
        {
            using var provider = new ServiceCollection()
                .AddSingleton<ITypeMapper<Source, Destination>, TestMapper>()
                .AddSingleton<IMapper, Mapper>()
                .BuildServiceProvider();
            var direct = provider.GetRequiredService<ITypeMapper<Source, Destination>>();
            var facade = provider.GetRequiredService<IMapper>();
            var existing = new Destination { Id = 73 };
            var result = entryPoint switch
            {
                "CreateWithContext" => direct.Create(null, default),
                "UpdateWithContext" => direct.Update(null, existing, default),
                "Create" => direct.Create(null),
                "Update" => direct.Update(null, existing),
                "MapCreate" => facade.Map<Source, Destination>(null),
                "MapUpdate" => facade.Map<Source, Destination>(null, existing),
                _ => throw new ArgumentOutOfRangeException(nameof(entryPoint))
            };
            var expected = entryPoint is "UpdateWithContext" or "Update" or "MapUpdate" ? existing : null;
            if (!ReferenceEquals(result, expected) || existing.Id != 73)
            {
                throw new InvalidOperationException(
                    "A null source must preserve the supplied destination on Update and return null on Create.");
            }
        }
    }
}
