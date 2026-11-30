using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Wtf.DesktopUiAudit.Analyzers.Static.Rules;

/// <summary>
/// Detects Dock=Fill nested inside another Dock=Fill, which creates ambiguous layout.
/// </summary>
/// <remarks>
/// Diagnostic ID: WFL003
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class DockConflictAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        id: "WFL003",
        title: "Dock=Fill inside Dock=Fill",
        messageFormat: "Control with Dock=Fill is nested inside another with Dock=Fill",
        category: "Layout",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A control with Dock=Fill nested inside another with Dock=Fill creates ambiguous layout.",
        helpLinkUri: "https://github.com/wtfsoftware/wtf-desktop-ui-audit/wiki/WFL003");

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
        var typeName = SyntaxHelpers.GetTypeName(creation);
        if (typeName != "Panel" && typeName != "TabControl" && typeName != "GroupBox")
            return;
        bool hasDockFill = HasMember(creation, "Dock", "Fill");
        if (!hasDockFill)
            return;
        if (FindParentPanelWithDockFill(creation) != null)
        {
            ctx.ReportDiagnostic(Diagnostic.Create(Rule, creation.GetLocation()));
            return;
        }

        // variable-based or inline form: parent.Controls.Add(child) with a Dock=Fill parent —
        // receiver resolved by symbol (local in any method, field, property)
        var childSymbol = creation.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax decl }
            ? ctx.SemanticModel.GetDeclaredSymbol(decl, ctx.CancellationToken)
            : null;
        foreach (var receiver in SyntaxHelpers.FindControlsAddReceiversFor(ctx, childSymbol, creation))
        {
            var receiverSymbol = ctx.SemanticModel.GetSymbolInfo(receiver, ctx.CancellationToken).Symbol;
            foreach (var parentCreation in SyntaxHelpers.CreationsAssigningTo(ctx, receiverSymbol))
            {
                var parentType = SyntaxHelpers.GetTypeName(parentCreation);
                if ((parentType == "Panel" || parentType == "TabControl" || parentType == "GroupBox") &&
                    HasMember(parentCreation, "Dock", "Fill"))
                {
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, creation.GetLocation()));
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

    private ObjectCreationExpressionSyntax? FindParentPanelWithDockFill(SyntaxNode node)
    {
        var current = node.Parent;
        bool viaControls = false;
        while (current != null)
        {
            if (current is AssignmentExpressionSyntax assign &&
                SyntaxHelpers.TargetName(assign.Left) == "Controls")
                viaControls = true;
            else if (current is ObjectCreationExpressionSyntax objCreation && viaControls)
            {
                var typeName = SyntaxHelpers.GetTypeName(objCreation);
                if ((typeName == "Panel" || typeName == "TabControl" || typeName == "GroupBox") &&
                    HasMember(objCreation, "Dock", "Fill"))
                    return objCreation;
                viaControls = false;
            }
            current = current.Parent;
        }
        return null;
    }
}
