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
        helpLinkUri: "https://github.com/your-username/WinFormsLayoutInspector/wiki/WFL004");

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
        if (SyntaxHelpers.GetTypeName(creation) != "FlowLayoutPanel")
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
                if (SyntaxHelpers.TargetName(assign.Left) == "Width" &&
                    assign.Right.ToString().Contains(".") == false)
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, assign.Left.GetLocation()));
                    return;
                }
            }
        }
    }

    private static bool HasMember(ObjectCreationExpressionSyntax creation, string memberName, string value)
    {
        if (creation.Initializer == null)
            return false;
        foreach (var expr in creation.Initializer.Expressions)
        {
            if (expr is not AssignmentExpressionSyntax assign)
                continue;
            if (SyntaxHelpers.TargetName(assign.Left) == memberName &&
                assign.Right.ToString().Contains(value))
                return true;
        }
        return false;
    }

    // shortcut: tracks only inline `Controls = { child }` nesting; variable-based
    // `flow.Controls.Add(child)` needs semantic analysis — upgrade if requested.
    private static List<ObjectCreationExpressionSyntax> FindChildControls(ObjectCreationExpressionSyntax parent)
    {
        var children = new List<ObjectCreationExpressionSyntax>();
        if (parent.Initializer == null)
            return children;
        foreach (var expr in parent.Initializer.Expressions)
        {
            if (expr is AssignmentExpressionSyntax assign &&
                SyntaxHelpers.TargetName(assign.Left) == "Controls" &&
                assign.Right is InitializerExpressionSyntax collection)
            {
                foreach (var element in collection.Expressions)
                    if (element is ObjectCreationExpressionSyntax childCreation)
                        children.Add(childCreation);
            }
        }
        return children;
    }
}
