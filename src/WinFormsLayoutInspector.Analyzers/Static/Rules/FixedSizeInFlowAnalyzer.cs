using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace WinFormsLayoutInspector.Analyzers.Static.Rules;

/// <summary>
/// Detects controls with explicit Width inside a TopDown FlowLayoutPanel, where the width is ignored.
/// </summary>
/// <remarks>
/// Diagnostic ID: WFL004
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class FixedSizeInFlowAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        id: "WFL004",
        title: "Fixed width in TopDown FlowLayoutPanel",
        messageFormat: "Control with explicit Width inside a TopDown FlowLayoutPanel",
        category: "Layout",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A control with fixed Width inside a TopDown FlowLayoutPanel will have its Width ignored.",
        helpLinkUri: "https://github.com/ProxyBridgeApp/WinFormsLayoutInspector/wiki/WFL004");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSyntaxNodeAction(AnalyzeObjectCreation, SyntaxKind.ObjectCreationExpression);
    }

    private void AnalyzeObjectCreation(SyntaxNodeAnalysisContext ctx)
    {
        var creation = (ObjectCreationExpressionSyntax)ctx.Node;
        if (GetTypeName(creation) != "FlowLayoutPanel")
            return;
        if (!HasMember(creation, "FlowDirection", "TopDown"))
            return;
        var children = FindChildControls(creation);
        foreach (var child in children)
        {
            if (child.Initializer == null)
                continue;
            foreach (var expr in child.Initializer.Expressions)
            {
                if (expr is not AssignmentExpressionSyntax assign)
                    continue;
                if (assign.Left is MemberAccessExpressionSyntax ma &&
                    ma.Name.Identifier.Text == "Width" &&
                    assign.Right.ToString().Contains(".") == false)
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, ma.Name.GetLocation()));
                    return;
                }
            }
        }
    }

    private bool HasMember(ObjectCreationExpressionSyntax creation, string memberName, string value)
    {
        if (creation.Initializer == null)
            return false;
        foreach (var expr in creation.Initializer.Expressions)
        {
            if (expr is not AssignmentExpressionSyntax assign)
                continue;
            if (assign.Left is MemberAccessExpressionSyntax ma &&
                ma.Name.Identifier.Text == memberName &&
                assign.Right.ToString().Contains(value))
                return true;
        }
        return false;
    }

    private List<ObjectCreationExpressionSyntax> FindChildControls(ObjectCreationExpressionSyntax parent)
    {
        var children = new List<ObjectCreationExpressionSyntax>();
        var current = parent.Parent;
        while (current != null)
        {
            if (current is AssignmentExpressionSyntax assign &&
                assign.Left is MemberAccessExpressionSyntax ma &&
                ma.Name.Identifier.Text == "Controls")
            {
                if (assign.Right is ObjectCreationExpressionSyntax childCreation)
                    children.Add(childCreation);
                if (assign.Right is InvocationExpressionSyntax invocation &&
                    invocation.ArgumentList.Arguments.Count > 0 &&
                    invocation.ArgumentList.Arguments[0].Expression is ObjectCreationExpressionSyntax childCreation2)
                    children.Add(childCreation2);
                break;
            }
            current = current.Parent;
        }
        return children;
    }

    private string? GetTypeName(ObjectCreationExpressionSyntax objCreation)
    {
        if (objCreation.Type is IdentifierNameSyntax ident)
            return ident.Identifier.Text;
        if (objCreation.Type is GenericNameSyntax generic)
            return generic.Identifier.Text;
        return null;
    }
}
