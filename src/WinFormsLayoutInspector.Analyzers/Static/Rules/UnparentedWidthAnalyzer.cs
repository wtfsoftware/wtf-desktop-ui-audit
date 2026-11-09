using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace WinFormsLayoutInspector.Analyzers.Static.Rules;

/// <summary>
/// Detects cases where a control's Width is assigned from an unparented parent.Width value,
/// which is zero at construction time and leads to incorrect sizing.
/// </summary>
/// <remarks>
/// Diagnostic ID: WFL001
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class UnparentedWidthAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        id: "WFL001",
        title: "Width of unparented control",
        messageFormat: "Control Width is set from an unparented parent.Width (value is 0 at construction time)",
        category: "Layout",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Setting Width = parent.Width - X in a constructor reads parent.Width when it is 0. " +
            "Use Anchor or a layout event handler instead.",
        helpLinkUri: "https://github.com/ProxyBridgeApp/WinFormsLayoutInspector/wiki/WFL001");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSyntaxNodeAction(AnalyzeObjectInitializer, SyntaxKind.ObjectInitializerExpression);
    }

    private void AnalyzeObjectInitializer(SyntaxNodeAnalysisContext ctx)
    {
        var init = (InitializerExpressionSyntax)ctx.Node;
        foreach (var expr in init.Expressions)
        {
            if (expr is not AssignmentExpressionSyntax assign)
                continue;
            if (assign.Left is not MemberAccessExpressionSyntax memberAccess ||
                memberAccess.Name.Identifier.Text != "Width")
                continue;
            if (assign.Right.ToString().Contains(".Width"))
            {
                ctx.ReportDiagnostic(Diagnostic.Create(Rule, assign.GetLocation()));
                return;
            }
        }
    }
}
