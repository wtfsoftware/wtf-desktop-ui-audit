using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace WinFormsLayoutInspector.Analyzers.Static.Rules;

/// <summary>
/// Detects controls with explicit Location inside a FlowLayoutPanel, where the location is ignored.
/// </summary>
/// <remarks>
/// Diagnostic ID: WFL005
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class ManualLocationInFlowAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        id: "WFL005",
        title: "Manual Location in FlowLayoutPanel",
        messageFormat: "Control with explicit Location inside FlowLayoutPanel",
        category: "Layout",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A control with explicit Location inside a FlowLayoutPanel will have its Location ignored.",
        helpLinkUri: "https://github.com/your-username/WinFormsLayoutInspector/wiki/WFL005");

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
        if (SyntaxHelpers.GetTypeName(creation) == "FlowLayoutPanel")
        {
            if (!HasMember(creation, "FlowDirection", "TopDown"))
                return;
            foreach (var child in FindChildControls(creation))
                CheckForManualLocation(ctx, child);
            return;
        }

        // variable-based child: flow.Controls.Add(child) where flow is a FlowLayoutPanel
        if (creation.Initializer == null)
            return;
        var childVar = SyntaxHelpers.LocalVariableName(creation);
        if (childVar == null)
            return;
        var scope = SyntaxHelpers.ContainingScope(creation);
        foreach (var receiver in SyntaxHelpers.FindControlsAddReceivers(scope, childVar))
        {
            var flow = SyntaxHelpers.FindLocalCreation(scope, receiver);
            if (flow == null ||
                SyntaxHelpers.GetTypeName(flow) != "FlowLayoutPanel" ||
                !HasMember(flow, "FlowDirection", "TopDown"))
                continue;
            CheckForManualLocation(ctx, creation);
            return;
        }
    }

    private void CheckForManualLocation(SyntaxNodeAnalysisContext ctx, ObjectCreationExpressionSyntax child)
    {
        if (child.Initializer == null)
            return;
        foreach (var expr in child.Initializer.Expressions)
        {
            if (expr is AssignmentExpressionSyntax assign)
            {
                var name = SyntaxHelpers.TargetName(assign.Left);
                if (name == "Location" || name == "Left" || name == "Top")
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

    // shortcut: tracks inline `Controls = { child }` nesting and name-resolved
    // `flow.Controls.Add(child)` locals; fields/cross-method need semantic analysis.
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
