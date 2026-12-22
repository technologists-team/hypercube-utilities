using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Hypercube.Utilities.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PreferWrapperAnalyzer : DiagnosticAnalyzer
{
    private const string AttributeMetadataName = "Hypercube.Utilities.Attributes.PreferWrapperAttribute";

    private static readonly DiagnosticDescriptor Rule = new(
        "HUA0002",
        "Use the inherited wrapper method",
        "Use '{0}' instead of calling '{1}' through '{2}'",
        "Usage",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var attribute = start.Compilation.GetTypeByMetadataName(AttributeMetadataName);
            if (attribute is not null)
                start.RegisterOperationAction(operation => AnalyzeInvocation(operation, attribute), OperationKind.Invocation);
        });
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context, INamedTypeSymbol attribute)
    {
        var invocation = (IInvocationOperation) context.Operation;
        
        var receiver = FindReceiverProperty(invocation.Instance);
        if (receiver is null)
            return;

        var callerType = context.ContainingSymbol.ContainingType;
        if (callerType is null || SymbolEqualityComparer.Default.Equals(callerType, receiver.ContainingType))
            return;

        var target = invocation.TargetMethod;
        foreach (var member in receiver.ContainingType.GetMembers())
        {
            if (member is not IMethodSymbol { IsStatic: false, MethodKind: MethodKind.Ordinary } wrapper ||
                wrapper.Arity != target.Arity ||
                wrapper.Parameters.Length != target.Parameters.Length)
                continue;

            foreach (var data in wrapper.GetAttributes())
            {
                if (!SymbolEqualityComparer.Default.Equals(data.AttributeClass, attribute) ||
                    data.ConstructorArguments.Length != 3 ||
                    data.ConstructorArguments[0].Value is not string receiverName || receiverName != receiver.Name ||
                    data.ConstructorArguments[1].Value is not INamedTypeSymbol methodType ||
                    data.ConstructorArguments[2].Value is not string methodName || methodName != target.Name ||
                    !MatchesMethodType(target, methodType) || !MatchesSignature(wrapper, target) ||
                    !context.Compilation.IsSymbolAccessibleWithin(wrapper, callerType))
                    continue;

                context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation(),
                    wrapper.Name, target.Name, receiver.Name));
                return;
            }
        }
    }

    private static bool MatchesMethodType(IMethodSymbol target, INamedTypeSymbol methodType)
    {
        for (var method = target; method is not null; method = method.OverriddenMethod)
        {
            if (SymbolEqualityComparer.Default.Equals(method.ContainingType.OriginalDefinition, methodType.OriginalDefinition))
                return true;
        }

        return false;
    }

    private static bool MatchesSignature(IMethodSymbol wrapper, IMethodSymbol target)
    {
        var symbols = SymbolEqualityComparer.Default;
        if (wrapper.Arity != 0)
            wrapper = wrapper.Construct([.. target.TypeArguments]);

        if (wrapper.RefKind != target.RefKind || !symbols.Equals(wrapper.ReturnType, target.ReturnType))
            return false;

        for (var i = 0; i < wrapper.Parameters.Length; i++)
        {
            var wrapperParameter = wrapper.Parameters[i];
            var targetParameter = target.Parameters[i];
            if (wrapperParameter.RefKind != targetParameter.RefKind || !symbols.Equals(wrapperParameter.Type, targetParameter.Type))
                return false;
        }

        return true;
    }

    private static IPropertySymbol? FindReceiverProperty(IOperation? operation)
    {
        IPropertySymbol? receiver = null;
        while (operation is not null)
        {
            switch (operation)
            {
                case IPropertyReferenceOperation property:
                    receiver = property.Property;
                    operation = property.Instance;
                    break;
                
                case IConversionOperation { Conversion.IsIdentity: true } conversion:
                    operation = conversion.Operand;
                    break;
                
                case IConditionalAccessInstanceOperation conditionalInstance:
                    operation = FindConditionalReceiver(conditionalInstance);
                    break;
                
                case IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance }:
                    return receiver;
                
                default:
                    return null;
            }
        }

        return null;
    }

    private static IOperation? FindConditionalReceiver(IOperation operation)
    {
        for (var child = operation; child.Parent is { } parent; child = parent)
        {
            if (parent is IConditionalAccessOperation conditional && child == conditional.WhenNotNull)
                return conditional.Operation;
        }

        return null;
    }
}
