namespace Morphant.Generator.IntegrationTests.TestUtils;

internal static class IntegrationTestEnvironment
{
    public static string RepositoryRoot { get; } = FindRepositoryRoot();

    public static string BuildConfiguration { get; } = GetBuildConfiguration();

    public static string GetPhysicalTempPath()
    {
        // Roslyn matches .editorconfig against source paths. Resolve ancestor
        // links such as /var on macOS so both paths use the same directory.
        var directory = new DirectoryInfo(Path.GetTempPath());
        var parts = new Stack<string>();
        for (var current = directory; current.Parent is not null; current = current.Parent)
            parts.Push(current.Name);
        var path = directory.Root.FullName;
        foreach (var part in parts)
        {
            var child = new DirectoryInfo(Path.Combine(path, part));
            path = child.ResolveLinkTarget(true)?.FullName ?? child.FullName;
        }
        return path;
    }

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? directory = new(
                 TestContext.CurrentContext.TestDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(
                    directory.FullName,
                    "src",
                    "Morphant.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException(
            "Could not locate the Morphant repository root.");
    }

    private static string GetBuildConfiguration()
    {
        const string configurationAttributeName =
            "System.Reflection.AssemblyConfigurationAttribute";
        var configuration = typeof(IntegrationTestEnvironment).Assembly
            .GetCustomAttributesData()
            .Single(attribute =>
                attribute.AttributeType.FullName ==
                    configurationAttributeName)
            .ConstructorArguments.Single().Value as string;

        return configuration ?? throw new InvalidOperationException(
            "Could not determine the integration-test build configuration.");
    }
}
