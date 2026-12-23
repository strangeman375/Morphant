using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Morphant.Analyzers;

namespace Morphant.Generator.UnitTests;

[TestFixture]
internal sealed class DiagnosticCatalogAuditTests
{
    private const string HelpLinkBase =
        "https://github.com/strangeman375/Morphant/blob/main/docs/diagnostics/";

    private static readonly CatalogEntry[] ExpectedCatalog =
    {
        new("MORPH0001", "Morphant.Compatibility", DiagnosticSeverity.Error),
        new("MORPH0002", "Morphant.Compatibility", DiagnosticSeverity.Error),
        new("MORPH0003", "Morphant.Compatibility", DiagnosticSeverity.Error),
        new("MORPH0004", "Morphant.Compatibility", DiagnosticSeverity.Error),
        new("MORPH0005", "Morphant.Declaration", DiagnosticSeverity.Error),
        new("MORPH0006", "Morphant.Declaration", DiagnosticSeverity.Error),
        new("MORPH0007", "Morphant.Declaration", DiagnosticSeverity.Error),
        new("MORPH0008", "Morphant.Declaration", DiagnosticSeverity.Error),
        new("MORPH0009", "Morphant.Declaration", DiagnosticSeverity.Error),
        new("MORPH0010", "Morphant.Declaration", DiagnosticSeverity.Error),
        new("MORPH0011", "Morphant.Registration", DiagnosticSeverity.Error),
        new("MORPH0012", "Morphant.Registration", DiagnosticSeverity.Error),
        new("MORPH0013", "Morphant.Registration", DiagnosticSeverity.Error),
        new("MORPH0014", "Morphant.Registration", DiagnosticSeverity.Error),
        new("MORPH0015", "Morphant.Configuration", DiagnosticSeverity.Error),
        new("MORPH0016", "Morphant.Configuration", DiagnosticSeverity.Error),
        new("MORPH0017", "Morphant.Configuration", DiagnosticSeverity.Error),
        new("MORPH0018", "Morphant.Configuration", DiagnosticSeverity.Error),
        new("MORPH0019", "Morphant.Composition", DiagnosticSeverity.Error),
        new("MORPH0020", "Morphant.Composition", DiagnosticSeverity.Error),
        new("MORPH0021", "Morphant.Settings", DiagnosticSeverity.Error),
        new("MORPH0022", "Morphant.Settings", DiagnosticSeverity.Error),
        new("MORPH0023", "Morphant.Settings", DiagnosticSeverity.Error),
        new("MORPH0024", "Morphant.Inheritance", DiagnosticSeverity.Error),
        new("MORPH0025", "Morphant.Inheritance", DiagnosticSeverity.Error),
        new("MORPH0026", "Morphant.Inheritance", DiagnosticSeverity.Error),
        new("MORPH0027", "Morphant.Inheritance", DiagnosticSeverity.Error),
        new("MORPH0028", "Morphant.Inheritance", DiagnosticSeverity.Error),
        new("MORPH0029", "Morphant.Callbacks", DiagnosticSeverity.Error),
        new("MORPH0030", "Morphant.Callbacks", DiagnosticSeverity.Error),
        new("MORPH0031", "Morphant.Callbacks", DiagnosticSeverity.Error),
        new("MORPH0032", "Morphant.Callbacks", DiagnosticSeverity.Error),
        new("MORPH0033", "Morphant.Callbacks", DiagnosticSeverity.Error),
        new("MORPH0034", "Morphant.Declaration", DiagnosticSeverity.Error),
        new("MORPH0035", "Morphant.Construction", DiagnosticSeverity.Error),
        new("MORPH0036", "Morphant.Construction", DiagnosticSeverity.Error),
        new("MORPH0037", "Morphant.Construction", DiagnosticSeverity.Error),
        new("MORPH0038", "Morphant.Construction", DiagnosticSeverity.Error),
        new("MORPH0039", "Morphant.Construction", DiagnosticSeverity.Error),
        new("MORPH0040", "Morphant.Members", DiagnosticSeverity.Error),
        new("MORPH0041", "Morphant.Members", DiagnosticSeverity.Error),
        new("MORPH0042", "Morphant.Members", DiagnosticSeverity.Error),
        new("MORPH0043", "Morphant.Members", DiagnosticSeverity.Error),
        new("MORPH0044", "Morphant.NestedMapping", DiagnosticSeverity.Error),
        new("MORPH0045", "Morphant.NestedMapping", DiagnosticSeverity.Error),
        new("MORPH0046", "Morphant.NestedMapping", DiagnosticSeverity.Error),
        new("MORPH0047", "Morphant.MappingCompleteness", DiagnosticSeverity.Warning),
        new("MORPH0048", "Morphant.MappingCompleteness", DiagnosticSeverity.Warning),
        new("MORPH0049", "Morphant.IncludeMembers", DiagnosticSeverity.Error),
        new("MORPH0050", "Morphant.IncludeMembers", DiagnosticSeverity.Error),
        new("MORPH0051", "Morphant.Flattening", DiagnosticSeverity.Error),
        new("MORPH0052", "Morphant.Polymorphism", DiagnosticSeverity.Error),
        new("MORPH0053", "Morphant.Polymorphism", DiagnosticSeverity.Error),
        new("MORPH0054", "Morphant.Polymorphism", DiagnosticSeverity.Error),
        new("MORPH0055", "Morphant.Polymorphism", DiagnosticSeverity.Error),
        new("MORPH0056", "Morphant.Registration", DiagnosticSeverity.Error),
        new("MORPH0057", "Morphant.Generator", DiagnosticSeverity.Error),
        new("MORPH0061", "Morphant.Polymorphism", DiagnosticSeverity.Error),
        new("MORPH0062", "Morphant.Construction", DiagnosticSeverity.Error),
        new("MORPH0063", "Morphant.Compatibility", DiagnosticSeverity.Error),
        new("MORPH0064", "Morphant.Registration", DiagnosticSeverity.Error),
        new("MORPH0065", "Morphant.Registration", DiagnosticSeverity.Error),
        new("MORPH0066", "Morphant.Settings", DiagnosticSeverity.Error),
        new("MORPH0067", "Morphant.MappingCompleteness", DiagnosticSeverity.Warning),
        new("MORPH0068", "Morphant.Inheritance", DiagnosticSeverity.Warning),
        new("MORPH0069", "Morphant.NestedMapping", DiagnosticSeverity.Warning),
        new("MORPH0070", "Morphant.NestedMapping", DiagnosticSeverity.Error),
        new("MORPH0071", "Morphant.NestedMapping", DiagnosticSeverity.Warning),
        new("MORPH0072", "Morphant.NestedMapping", DiagnosticSeverity.Warning),
        new("MORPH0073", "Morphant.Declaration", DiagnosticSeverity.Error),
        new("MORPH0074", "Morphant.Configuration", DiagnosticSeverity.Error),
        new("MORPH0075", "Morphant.Usage", DiagnosticSeverity.Warning),
        new("MORPH0076", "Morphant.Usage", DiagnosticSeverity.Warning)
    };

    // Help links of earlier releases point to main, so removed IDs keep a page.
    private static readonly (string Id, string Version)[] RemovedDiagnostics =
    {
        ("MORPH0058", "0.6.0"),
        ("MORPH0059", "0.6.0"),
        ("MORPH0060", "0.6.0")
    };

    [Test]
    public void Enumerates_the_exact_project_owned_diagnostic_catalog()
    {
        var descriptors = typeof(MorphantGenerator).Assembly
            .GetTypes()
            .SelectMany(static type => type.GetFields(
                BindingFlags.Public |
                BindingFlags.NonPublic |
                BindingFlags.Static))
            .Where(static field =>
                field.FieldType == typeof(DiagnosticDescriptor))
            .Select(static field =>
                (DiagnosticDescriptor)field.GetValue(null)!)
            .Concat(new MorphantAnalyzer().SupportedDiagnostics)
            .ToArray();
        var actual = descriptors
            .Select(static descriptor => new CatalogEntry(
                descriptor.Id,
                descriptor.Category,
                descriptor.DefaultSeverity))
            .OrderBy(static descriptor => descriptor.Id, StringComparer.Ordinal)
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(
                descriptors.GroupBy(static descriptor => descriptor.Id)
                    .Where(static group => group.Count() != 1)
                    .Select(static group => group.Key),
                Is.Empty,
                "Every diagnostic ID must have exactly one descriptor.");
            Assert.That(
                descriptors.Where(static descriptor =>
                    !Regex.IsMatch(
                        descriptor.Id,
                        "^MORPH[0-9]{4}$",
                        RegexOptions.CultureInvariant))
                    .Select(static descriptor => descriptor.Id),
                Is.Empty);
            Assert.That(
                descriptors.SelectMany(static descriptor =>
                    descriptor.CustomTags),
                Does.Not.Contain(WellKnownDiagnosticTags.NotConfigurable));
            Assert.That(
                descriptors.Select(static descriptor =>
                    descriptor.IsEnabledByDefault),
                Is.All.True);
            Assert.That(
                descriptors.Select(static descriptor =>
                    descriptor.Title.ToString()),
                Is.All.Not.Empty);
            Assert.That(
                descriptors.Select(static descriptor =>
                    descriptor.MessageFormat.ToString()),
                Is.All.Not.Empty);
            Assert.That(
                descriptors.Select(static descriptor =>
                    descriptor.HelpLinkUri),
                Is.EqualTo(descriptors.Select(static descriptor =>
                    HelpLinkBase + descriptor.Id + ".md")));
            Assert.That(actual, Is.EqualTo(ExpectedCatalog));
        });
    }

    [Test]
    public void Every_diagnostic_has_one_documentation_page_and_catalog_link()
    {
        var ids = ExpectedCatalog
            .Select(static entry => entry.Id)
            .ToArray();
        var repositoryRoot = FindRepositoryRoot();
        var documentationDirectory = Path.Combine(
            repositoryRoot,
            "docs",
            "diagnostics");
        var documentedIds = Directory
            .GetFiles(documentationDirectory, "MORPH*.md")
            .Select(Path.GetFileNameWithoutExtension)
            .OrderBy(static id => id, StringComparer.Ordinal)
            .ToArray();
        var catalog = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "docs",
            "diagnostics.md"));

        Assert.Multiple(() =>
        {
            Assert.That(
                documentedIds,
                Is.EqualTo(ids
                    .Concat(RemovedDiagnostics.Select(static removed => removed.Id))
                    .OrderBy(static id => id, StringComparer.Ordinal)));

            foreach (var id in ids)
            {
                var page = File.ReadAllText(Path.Combine(
                    documentationDirectory,
                    id + ".md"));

                Assert.That(
                    page,
                    Does.StartWith("# " + id + ": "),
                    id + " must start with its ID and title.");
                Assert.That(
                    page,
                    Does.Contain("## Cause"),
                    id + " must explain why it is reported.");
                Assert.That(
                    page,
                    Does.Contain("## Fix"),
                    id + " must explain how to fix it.");
                Assert.That(
                    catalog,
                    Does.Contain(
                        "[" + id + "](diagnostics/" + id + ".md)"),
                    id + " must be linked from the catalog.");
            }
        });
    }

    [Test]
    public void Every_removed_diagnostic_keeps_a_page_that_states_its_removal()
    {
        var repositoryRoot = FindRepositoryRoot();
        var catalog = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "docs",
            "diagnostics.md"));
        var removedSection = catalog[catalog.IndexOf(
            "## Removed diagnostics",
            StringComparison.Ordinal)..];

        Assert.Multiple(() =>
        {
            foreach (var (id, version) in RemovedDiagnostics)
            {
                var page = File.ReadAllText(Path.Combine(
                    repositoryRoot,
                    "docs",
                    "diagnostics",
                    id + ".md"));

                Assert.That(
                    ExpectedCatalog.Select(static entry => entry.Id),
                    Does.Not.Contain(id),
                    id + " must not be reported.");
                Assert.That(
                    page,
                    Does.StartWith("# " + id + ": "),
                    id + " must start with its ID and title.");
                Assert.That(
                    page,
                    Does.Contain("> **Removed in Morphant " + version + ".**"),
                    id + " must state when it was removed.");
                Assert.That(
                    removedSection,
                    Does.Contain(
                        "| [" + id + "](diagnostics/" + id + ".md) | " +
                        version + " |"),
                    id + " must be listed with its removal version.");
            }
        });
    }

    [Test]
    public void Every_MSBuild_error_has_a_stable_code_and_troubleshooting_entry()
    {
        var expected = new[]
        {
            "MORPHANTMSB001", "MORPHANTMSB002", "MORPHANTMSB003", "MORPHANTMSB004",
            "MORPHANTMSB005", "MORPHANTMSB006", "MORPHANTMSB007", "MORPHANTMSB008",
            "MORPHANTMSB015", "MORPHANTMSB016",
            "MORPHANTMSB020", "MORPHANTMSB022", "MORPHANTMSB999"
        };
        var root = FindRepositoryRoot();
        var targets = System.Xml.Linq.XDocument.Load(Path.Combine(root, "src", "Morphant", "build", "Morphant.targets"));
        var targetCodes = targets.Descendants("Error").Select(static error => (string?)error.Attribute("Code")).ToArray();
        var taskCodes = Directory.GetFiles(Path.Combine(root, "src", "Morphant.Build.Tasks"), "*.cs")
            .SelectMany(path => Regex.Matches(File.ReadAllText(path), "MORPHANTMSB[0-9]{3}")
                .Select(static match => match.Value));
        var guide = File.ReadAllText(Path.Combine(root, "docs", "build-diagnostics.md"));

        Assert.Multiple(() =>
        {
            Assert.That(targetCodes, Is.All.Not.Null.And.Not.Empty,
                "Every error raised by Morphant targets needs a stable code.");
            Assert.That(taskCodes.Concat(targetCodes).Distinct().Order(StringComparer.Ordinal), Is.EqualTo(expected));
            Assert.That(Regex.Matches(guide, "MORPHANTMSB[0-9]{3}")
                .Select(static match => match.Value).Order(StringComparer.Ordinal), Is.EqualTo(expected));
        });
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(
                TestContext.CurrentContext.TestDirectory);
            directory is not null;
            directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(
                    directory.FullName,
                    "docs",
                    "diagnostics.md")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException(
            "Could not find the Morphant repository root.");
    }

    private sealed record CatalogEntry(
        string Id,
        string Category,
        DiagnosticSeverity Severity);
}
