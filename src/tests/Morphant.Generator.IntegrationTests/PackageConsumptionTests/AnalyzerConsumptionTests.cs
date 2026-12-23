namespace Morphant.Generator.IntegrationTests.PackageConsumptionTests;

internal sealed partial class PackageConsumptionTests
{
    [Test]
    public async Task Packaged_analyzer_reports_all_rules_and_honors_editorconfig()
    {
        await File.WriteAllTextAsync(Path.Combine(ConsumerDirectory, "Usage.cs"), """
            #nullable enable
            using Morphant;
            internal class Missing : TypeMapper
            {
                protected override void Configure(MapperBuilder builder) => builder.Map<int, int>();
                public void Outside() => Auto();
            }
            [MorphantMapper]
            internal partial class StockMapper : TypeMapper
            {
                protected override void Configure(MapperBuilder builder) =>
                    builder.Map<(int Id, int Count), int>().Convert(s => s.Id);

                public void Test(IMapper facade)
                {
                    facade.Map(1, 2);
                    ITypeMapper<(int Count, int Id), int> pair = this;
                }
            }
            """);

        var build = await DotNetCli.Run(RepositoryRoot, BuildArguments(BaseConsumerArguments, ConsumerProject));
        AssertFailed(build);
        foreach (var id in new[] { "MORPH0073", "MORPH0074", "MORPH0075", "MORPH0076" })
            Assert.That(build.Output, Does.Contain(id), build.Output);

        await File.WriteAllTextAsync(Path.Combine(ConsumerDirectory, ".editorconfig"), """
            root = true

            [Usage.cs]
            dotnet_diagnostic.MORPH0073.severity = none
            dotnet_diagnostic.MORPH0074.severity = none
            dotnet_diagnostic.MORPH0075.severity = none
            dotnet_diagnostic.MORPH0076.severity = none
            """);
        AssertSucceeded(await DotNetCli.Run(RepositoryRoot, BaseConsumerArguments));
    }
}
