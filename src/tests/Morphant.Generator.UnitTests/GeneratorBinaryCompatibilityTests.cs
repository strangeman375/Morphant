using Morphant.Analyzers;

namespace Morphant.Generator.UnitTests;

public class GeneratorBinaryCompatibilityTests
{
    [TestCase("Microsoft.CodeAnalysis")]
    [TestCase("Microsoft.CodeAnalysis.CSharp")]
    public void Compiler_components_reference_the_minimum_supported_Roslyn(string assemblyName)
    {
        foreach (var component in new[] { typeof(MorphantGenerator), typeof(MorphantAnalyzer) })
        {
            var reference = component.Assembly.GetReferencedAssemblies()
                .Single(assembly => assembly.Name == assemblyName);
            Assert.That(reference.Version, Is.EqualTo(new Version(4, 4, 0, 0)), component.Name);
        }
    }
}
