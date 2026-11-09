using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace WinFormsLayoutInspector.Analyzers.Static.Rules;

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
        helpLinkUri: "https://github.com/ProxyBridgeApp/WinFormsLayoutInspector/wiki/WFL003");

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
        var typeName = GetTypeName(creation);
        if (typeName != "Panel" && typeName != "TabControl" && typeName != "GroupBox")
            return;
        bool hasDockFill = HasMember(creation, "Dock", "Fill");
        if (!hasDockFill)
            return;
        var parentPanel = FindParentPanelWithDockFill(creation);
        if (parentPanel != null)
            ctx.ReportDiagnostic(Diagnostic.Create(Rule, creation.GetLocation()));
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

    private ObjectCreationExpressionSyntax? FindParentPanelWithDockFill(SyntaxNode node)
    {
        var current = node.Parent;
        while (current != null)
        {
            if (current is ObjectCreationExpressionSyntax objCreation)
            {
                var typeName = GetTypeName(objCreation);
                if ((typeName == "Panel" || typeName == "TabControl" || typeName == "GroupBox") &&
                    HasMember(objCreation, "Dock", "Fill"))
                    return objCreation;
            }
            if (current is AssignmentExpressionSyntax assign &&
                assign.Left is MemberAccessExpressionSyntax ma &&
                ma.Name.Identifier.Text == "Controls")
                current = assign.Parent;
            else
                current = current.Parent;
        }
        return null;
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
