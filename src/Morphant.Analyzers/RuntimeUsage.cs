using Microsoft.CodeAnalysis;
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
        // Roslyn wraps a target-typed default in a conversion for unconstrained T.
        return value.ConstantValue is { HasValue: true, Value: null } ||
            value is IDefaultValueOperation ||
            value is IConversionOperation
            {
                IsImplicit: true, OperatorMethod: null, Operand: IDefaultValueOperation operand
            } && Same(operand.Type, value.Type);
    }

    private static IOperation? DiscardedExpression(IInvocationOperation call)
    {
        IOperation expression = call;
        while (expression.Parent is IConditionalAccessOperation access && access.WhenNotNull == expression)
            expression = access;

        return expression.Parent is IExpressionStatementOperation ? expression : null;
    }
}
