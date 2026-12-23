using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Morphant.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MorphantAnalyzer : DiagnosticAnalyzer
{
    private const string HelpRoot =
        "https://github.com/strangeman375/Morphant/blob/main/docs/diagnostics/";

    private static readonly DiagnosticDescriptor MissingAttribute = new(
        "MORPH0073", "Concrete mapper needs a mapper attribute",
        "Mark concrete mapper '{0}' with [MorphantMapper] or make the class abstract",
        "Morphant.Declaration", DiagnosticSeverity.Error, isEnabledByDefault: true,
        helpLinkUri: HelpRoot + "MORPH0073.md");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(MissingAttribute);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            if (start.Compilation is not CSharpCompilation { LanguageVersion: >= LanguageVersion.CSharp9 } ||
                start.Compilation.GetTypeByMetadataName("Morphant.TypeMapper") is not { } mapper ||
                mapper.ContainingAssembly is not { Name: "Morphant" } runtime ||
                runtime.GetTypeByMetadataName("Morphant.MorphantMapperAttribute") is not { } attribute ||
                runtime.GetTypeByMetadataName("Morphant.MapperBuilder") is not { } builder)
                return;

            var symbols = new MapperSymbols(mapper, attribute, builder);
            start.RegisterSymbolAction(symbols.CheckDeclaration, SymbolKind.NamedType);
            start.RegisterOperationAction(symbols.CheckInheritedRegistration, OperationKind.MethodBodyOperation);
        });
    }

    private sealed class MapperSymbols(
        INamedTypeSymbol mapper, INamedTypeSymbol attribute, INamedTypeSymbol builder)
    {
        private static bool Same(ISymbol? left, ISymbol? right) =>
            SymbolEqualityComparer.Default.Equals(left, right);

        private bool IsMarked(INamedTypeSymbol type) =>
            type.GetAttributes().Any(a => Same(a.AttributeClass, attribute));

        private bool HasMarkedBase(INamedTypeSymbol type)
        {
            for (var current = type.BaseType; current is not null; current = current.BaseType)
                if (IsMarked(current))
                    return true;

            return false;
        }

        public void CheckDeclaration(SymbolAnalysisContext context)
        {
            var type = (INamedTypeSymbol)context.Symbol;
            if (type.TypeKind != TypeKind.Class || type.IsAbstract || type.IsImplicitlyDeclared)
                return;

            for (var current = type.BaseType; current is not null; current = current.BaseType)
            {
                if (!Same(current, mapper))
                    continue;

                if (!IsMarked(type) && !HasMarkedBase(type))
                    context.ReportDiagnostic(Diagnostic.Create(MissingAttribute, type.Locations[0], type.Name));
                return;
            }
        }

        private bool IsConfigure(IMethodSymbol method)
        {
            if (method.Name != "Configure")
                return false;

            while (method.OverriddenMethod is { } parent)
            {
                if (Same(parent.ContainingType, mapper))
                    return true;
                method = parent;
            }

            return false;
        }

        public void CheckInheritedRegistration(OperationAnalysisContext context)
        {
            if (context.ContainingSymbol is not IMethodSymbol method || !IsConfigure(method))
                return;

            var type = method.ContainingType;
            if (type.IsAbstract || IsMarked(type) || !HasMarkedBase(type))
                return;

            // An unmarked subclass inherits implementations, but its own registrations
            // produce no interfaces. Report once even for a chain of several mappings.
            foreach (var operation in context.Operation.Descendants())
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                if (operation is IInvocationOperation { TargetMethod: { Name: "Map" } target } &&
                    Same(target.ContainingType, builder))
                {
                    context.ReportDiagnostic(Diagnostic.Create(MissingAttribute, type.Locations[0], type.Name));
                    return;
                }
            }
        }
    }
}
