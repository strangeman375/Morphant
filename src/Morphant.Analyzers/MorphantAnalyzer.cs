using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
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

    private static readonly DiagnosticDescriptor DslOutsideConfigure = new(
        "MORPH0074", "Configuration API used outside Configure",
        "Use '{0}' only inside the TypeMapper.Configure override",
        "Morphant.Configuration", DiagnosticSeverity.Error, isEnabledByDefault: true,
        helpLinkUri: HelpRoot + "MORPH0074.md");

    internal static readonly DiagnosticDescriptor IgnoredUpdate = new(
        "MORPH0075", "Update result is discarded",
        "Keep the value returned by Update or explicitly discard it with '_ ='",
        "Morphant.Usage", DiagnosticSeverity.Warning, isEnabledByDefault: true,
        helpLinkUri: HelpRoot + "MORPH0075.md");

    internal static readonly DiagnosticDescriptor TupleOrder = new(
        "MORPH0076", "Tuple elements are out of order",
        "The {0} tuple '{1}' has a different element order from the generated mapping '{2}'",
        "Morphant.Usage", DiagnosticSeverity.Warning, isEnabledByDefault: true,
        helpLinkUri: HelpRoot + "MORPH0076.md");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(MissingAttribute, DslOutsideConfigure, IgnoredUpdate, TupleOrder);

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
            start.RegisterOperationAction(symbols.CheckDslUse, OperationKind.Invocation, OperationKind.MethodReference);
            start.RegisterOperationAction(symbols.CheckDslConversion, OperationKind.Conversion);

            var usage = new RuntimeUsage(runtime);
            start.RegisterOperationAction(usage.CheckUpdate, OperationKind.Invocation);
            start.RegisterOperationAction(usage.CheckTupleOrder, OperationKind.Conversion);
        });
    }

    private sealed class MapperSymbols(
        INamedTypeSymbol mapper, INamedTypeSymbol attribute, INamedTypeSymbol builder)
    {
        private readonly INamedTypeSymbol? _settings = mapper.ContainingAssembly.GetTypeByMetadataName("Morphant.MapperBuilderBase`1");
        private readonly INamedTypeSymbol? _pair = mapper.ContainingAssembly.GetTypeByMetadataName("Morphant.MappingBuilder`2");
        private readonly INamedTypeSymbol? _member = mapper.ContainingAssembly.GetTypeByMetadataName("Morphant.Members.Member`1");
        private readonly INamedTypeSymbol? _parameter = mapper.ContainingAssembly.GetTypeByMetadataName("Morphant.Members.ConstructorParameter`1");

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
                    context.ReportDiagnostic(Diagnostic.Create(MissingAttribute,
                        MapperLocation(type, context), type.Name));
                return;
            }
        }

        private Location MapperLocation(INamedTypeSymbol type, SymbolAnalysisContext context)
        {
            // A generated partial declaration can come first. Diagnostics there are suppressed.
            if (type.Locations.Length == 1)
                return type.Locations[0];

            var token = context.CancellationToken;
            var configure = type.GetMembers("Configure").OfType<IMethodSymbol>().FirstOrDefault(IsConfigure);
            if (configure?.DeclaringSyntaxReferences.FirstOrDefault() is { } method && !IsGenerated(method) &&
                method.GetSyntax(token).Parent is ClassDeclarationSyntax owner)
                return owner.Identifier.GetLocation();

            // Both a generated companion and user code can specify the same base class.
            foreach (var part in type.DeclaringSyntaxReferences.OrderBy(IsGenerated))
            {
                if (part.GetSyntax(token) is not ClassDeclarationSyntax { BaseList.Types.Count: > 0 } declaration)
                    continue;

                if (type.Interfaces.IsEmpty || Same(type.BaseType, context.Compilation.GetSemanticModel(part.SyntaxTree)
                    .GetTypeInfo(declaration.BaseList.Types[0].Type, token).Type))
                    return declaration.Identifier.GetLocation();
            }

            return type.Locations[0];

            bool IsGenerated(SyntaxReference part) =>
                context.Compilation.Options.SyntaxTreeOptionsProvider?.IsGenerated(part.SyntaxTree, token) switch
                {
                    GeneratedKind.MarkedGenerated => true,
                    GeneratedKind.NotGenerated => false,
                    _ => part.SyntaxTree.FilePath.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
                };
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
                    // The editor only returns local diagnostics within the analyzed method.
                    context.ReportDiagnostic(Diagnostic.Create(MissingAttribute, method.Locations[0], type.Name));
                    return;
                }
            }
        }

        public void CheckDslUse(OperationAnalysisContext context)
        {
            var (method, receiver) = context.Operation switch
            {
                IInvocationOperation call => (call.TargetMethod, call.Instance),
                IMethodReferenceOperation reference => (reference.Method, reference.Instance),
                _ => default
            };
            if (method is null || !IsDslMethod(method) || InConfiguration(context))
                return;

            // Report the first DSL call in a fluent chain.
            if (receiver is null && method.IsExtensionMethod && context.Operation is IInvocationOperation extension)
                receiver = extension.Arguments.FirstOrDefault(static a => a.Parameter?.Ordinal == 0)?.Value;
            if (receiver is IConditionalAccessInstanceOperation)
            {
                // In a?.B()?.C(), the receiver of B belongs to the outer access.
                for (var child = receiver; child.Parent is { } parent; child = parent)
                {
                    if (parent is IConditionalAccessOperation access && access.WhenNotNull == child)
                    {
                        receiver = access.Operation;
                        break;
                    }
                }
            }
            while (receiver is IConditionalAccessOperation nested)
                receiver = nested.WhenNotNull;
            if (receiver is IInvocationOperation previous && IsDslMethod(previous.TargetMethod))
                return;

            var expression = context.Operation.Syntax is InvocationExpressionSyntax invocation
                ? invocation.Expression : context.Operation.Syntax;
            var location = expression switch
            {
                MemberAccessExpressionSyntax access => access.Name.Identifier.GetLocation(),
                MemberBindingExpressionSyntax binding => binding.Name.Identifier.GetLocation(),
                SimpleNameSyntax name => name.Identifier.GetLocation(),
                _ => expression.GetLocation()
            };
            context.ReportDiagnostic(Diagnostic.Create(DslOutsideConfigure, location, method.Name));
        }

        private bool IsDslMethod(IMethodSymbol method)
        {
            method = method.ReducedFrom ?? method;
            if (method.ContainingType is not { } type)
                return false;

            if (Same(type.ContainingAssembly, mapper.ContainingAssembly))
                return (method.IsStatic && Same(type, mapper)) || Same(type, builder) ||
                    Same(type.OriginalDefinition, _settings) || Same(type.OriginalDefinition, _pair);

            if (!method.IsExtensionMethod || type.Name != "MorphantGeneratedMappingExtensions" ||
                type.ContainingType is not null || type.ContainingNamespace.Name != "Morphant" ||
                !type.ContainingNamespace.ContainingNamespace.IsGlobalNamespace ||
                method.Parameters.Length != 2 || !Same(method.ReturnType.OriginalDefinition, _pair) ||
                !Same(method.Parameters[0].Type, method.ReturnType) ||
                method.Parameters[1].Type.TypeKind != TypeKind.Delegate ||
                method.Name is not ("Members" or "Construct" or "Resolve" or "Convert" or
                    "ConstructUsing" or "ResolveUsing" or "IncludeMembers"))
                return false;

            // Friend assemblies expose metadata only. In source distinguish generated
            // methods from user extensions in the same partial container.
            return method.DeclaringSyntaxReferences.IsEmpty || method.DeclaringSyntaxReferences.Any(
                static reference => Path.GetFileName(reference.SyntaxTree.FilePath) is { } file &&
                    (file.StartsWith("Morphant.Generated.MappingExtension.", StringComparison.Ordinal) ||
                     file.StartsWith("Morphant.Generated.MemberExtension.", StringComparison.Ordinal)) &&
                    file.EndsWith(".g.cs", StringComparison.Ordinal));
        }

        public void CheckDslConversion(OperationAnalysisContext context)
        {
            var conversion = (IConversionOperation)context.Operation;
            if (conversion.OperatorMethod?.ContainingType.OriginalDefinition is not { } type ||
                (!Same(type, _member) && !Same(type, _parameter)) || InConfiguration(context))
                return;

            IOperation value = conversion.Operand;
            while (value is IConversionOperation { IsImplicit: true, OperatorMethod: null } implicitConversion)
                value = implicitConversion.Operand;
            if (value is IInvocationOperation call && IsDslMethod(call.TargetMethod))
                return;

            context.ReportDiagnostic(Diagnostic.Create(DslOutsideConfigure, conversion.Syntax.GetLocation(), type.Name));
        }

        private bool InConfiguration(OperationAnalysisContext context)
        {
            for (var symbol = context.ContainingSymbol; symbol is IMethodSymbol method; symbol = symbol.ContainingSymbol)
                if (IsConfigure(method))
                    return true;

            for (var parent = context.Operation.Parent; parent is not null; parent = parent.Parent)
                if (parent is INameOfOperation)
                    return true;

            return false;
        }
    }
}
