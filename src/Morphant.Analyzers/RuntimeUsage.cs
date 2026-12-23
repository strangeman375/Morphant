using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Morphant.Analyzers;

internal sealed class RuntimeUsage(IAssemblySymbol runtime)
{
    private readonly INamedTypeSymbol? _facade = runtime.GetTypeByMetadataName("Morphant.IMapper");
    private readonly INamedTypeSymbol? _mapper = runtime.GetTypeByMetadataName("Morphant.Mapper");
    private readonly INamedTypeSymbol? _contract = runtime.GetTypeByMetadataName("Morphant.ITypeMapper`2");
    private readonly INamedTypeSymbol? _extensions = runtime.GetTypeByMetadataName("Morphant.TypeMapperExtensions");

    private static bool Same(ISymbol? left, ISymbol? right) =>
        SymbolEqualityComparer.Default.Equals(left, right);

    public void CheckUpdate(OperationAnalysisContext context)
    {
        var call = (IInvocationOperation)context.Operation;
        var method = call.TargetMethod;
        if (method.Name is not ("Map" or "Update") || DiscardedExpression(call) is not { } expression)
            return;

        var owner = (method.ReducedFrom ?? method).ContainingType?.OriginalDefinition;
        if (method.Name == "Map"
                ? method.Parameters.Length != 2 || !(Same(owner, _facade) || Same(owner, _mapper))
                : !(Same(owner, _contract) || Same(owner, _extensions)))
            return;

        // Bind by parameter even for a static extension call or reordered named arguments.
        foreach (var argument in call.Arguments)
        {
            if (argument.Parameter?.Name != "destination")
                continue;

            if (call.Type?.IsValueType == true || IsNullOrDefault(argument.Value))
            {
                context.ReportDiagnostic(Diagnostic.Create(MorphantAnalyzer.IgnoredUpdate,
                    expression.Syntax.GetLocation()));
            }
            return;
        }
    }

    private static bool IsNullOrDefault(IOperation value)
    {
        // Both default and (T)default can have conversion nodes. Boxing an empty
        // nullable also produces null, whereas boxing default(int) produces an object.
        while (value is IConversionOperation { OperatorMethod: null } conversion &&
               (Same(conversion.Operand.Type, conversion.Type) ||
                (conversion.Type?.IsReferenceType == true && conversion.Operand.Type is INamedTypeSymbol
                    { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T })))
            value = conversion.Operand;

        return value.ConstantValue is { HasValue: true, Value: null } || value is IDefaultValueOperation;
    }

    private static IOperation? DiscardedExpression(IInvocationOperation call)
    {
        IOperation expression = call;
        while (expression.Parent is IConditionalAccessOperation access && access.WhenNotNull == expression)
            expression = access;

        return expression.Parent is IExpressionStatementOperation ? expression : null;
    }

    public void CheckTupleOrder(OperationAnalysisContext context)
    {
        var conversion = (IConversionOperation)context.Operation;
        if (conversion.Type is not INamedTypeSymbol { TypeKind: TypeKind.Interface, Arity: 2 } target ||
            !Same(target.OriginalDefinition, _contract) ||
            conversion.Operand.Type is not INamedTypeSymbol { TypeKind: TypeKind.Class, IsAbstract: false } mapper ||
            !Same(mapper.ContainingAssembly, context.Compilation.Assembly) ||
            !conversion.Conversion.IsReference ||
            !HasTuple(target))
            return;

        // Extension calls convert their receiver to ITypeMapper too. Inference can
        // erase tuple names, so keep the original argument types as well.
        var call = DirectCall(conversion);
        foreach (var implemented in mapper.AllInterfaces)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (!Same(implemented.OriginalDefinition, _contract) || !HasTuple(implemented) ||
                !context.Compilation.ClassifyCommonConversion(implemented, target).IsIdentity)
                continue;

            for (var index = 0; index < 2; index++)
            {
                if (Tuple(implemented.TypeArguments[index]) is not { } expected)
                    continue;

                var name = index == 0 ? "source" : "destination";
                var supplied = Tuple(target.TypeArguments[index]);
                var location = conversion.IsImplicit && call is not null ? call.Syntax : conversion.Syntax;
                if (!Reordered(expected, supplied))
                {
                    var argument = call?.Arguments.FirstOrDefault(a => a.Parameter?.Name == name);
                    if (argument is null)
                        continue;

                    var value = argument.Value;
                    while (value is IConversionOperation { IsImplicit: true, OperatorMethod: null } implicitValue)
                        value = implicitValue.Operand;

                    if (value.Syntax is TupleExpressionSyntax literal && supplied is not null &&
                        DropsExplicitLabel(literal, supplied))
                        continue;

                    supplied = Tuple(value.Type);
                    if (!Reordered(expected, supplied))
                        continue;
                    location = value.Syntax;
                }

                // A subclass can reimplement just one operation. An interface conversion
                // exposes both, but a direct call must dispatch to the generated member.
                if (!IsGeneratedImplementation(mapper, implemented, call?.TargetMethod.Name))
                    return;

                context.ReportDiagnostic(Diagnostic.Create(MorphantAnalyzer.TupleOrder,
                    location.GetLocation(), name, supplied, expected));
            }
            return;
        }
    }

    private IInvocationOperation? DirectCall(IConversionOperation conversion)
    {
        if (conversion.Parent is IArgumentOperation
            { Parameter.Ordinal: 0, Parent: IInvocationOperation extension } &&
            Same(extension.TargetMethod.ContainingType, _extensions))
            return extension;

        return conversion.Parent is IInvocationOperation call && call.Instance == conversion &&
            Same(call.TargetMethod.ContainingType.OriginalDefinition, _contract) ? call : null;
    }

    private static bool IsGeneratedImplementation(
        INamedTypeSymbol mapper, INamedTypeSymbol contract, string? operation)
    {
        foreach (var member in contract.GetMembers())
        {
            if (operation is not null && member.Name != operation)
                continue;

            if (mapper.FindImplementationForInterfaceMember(member) is { } implementation &&
                implementation.DeclaringSyntaxReferences.Any(static reference =>
                    Path.GetFileName(reference.SyntaxTree.FilePath) is { } file &&
                    file.StartsWith("Morphant.Generated.TypeMapper.", StringComparison.Ordinal) &&
                    file.EndsWith(".g.cs", StringComparison.Ordinal)))
                return true;
        }

        return false;
    }

    private static bool HasTuple(INamedTypeSymbol contract) =>
        Tuple(contract.TypeArguments[0]) is not null || Tuple(contract.TypeArguments[1]) is not null;

    private static INamedTypeSymbol? Tuple(ITypeSymbol? type)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
            type = nullable.TypeArguments[0];
        return type is INamedTypeSymbol { IsTupleType: true } tuple ? tuple : null;
    }

    private static bool DropsExplicitLabel(TupleExpressionSyntax literal, INamedTypeSymbol target)
    {
        // CS8123 covers discarded labels, but not inferred names next to a retained label.
        for (var i = 0; i < literal.Arguments.Count && i < target.TupleElements.Length; i++)
            if (literal.Arguments[i].NameColon is { } label &&
                label.Name.Identifier.ValueText != target.TupleElements[i].Name)
                return true;

        return false;
    }

    private static bool Reordered(INamedTypeSymbol expected, INamedTypeSymbol? supplied)
    {
        if (supplied is null || expected.TupleElements.Length != supplied.TupleElements.Length)
            return false;

        HashSet<string>? declared = null;
        HashSet<string>? actual = null;
        for (var i = 0; i < expected.TupleElements.Length; i++)
        {
            var left = expected.TupleElements[i];
            var right = supplied.TupleElements[i];
            if (!left.IsExplicitlyNamedTupleElement || !right.IsExplicitlyNamedTupleElement ||
                StringComparer.OrdinalIgnoreCase.Equals(left.Name, right.Name))
                continue;

            declared ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            actual ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!declared.Add(left.Name) || !actual.Add(right.Name))
                return false;
        }

        return declared is { Count: > 1 } && declared.SetEquals(actual!);
    }
}
