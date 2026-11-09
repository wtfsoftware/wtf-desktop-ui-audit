using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace WinFormsLayoutInspector.Analyzers.Static.Rules;

/// <summary>
/// Detects conflicting AutoSize and explicit Width settings on the same control.
/// </summary>
/// <remarks>
/// Diagnostic ID: WFL002
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class AutoSizeConflictAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        id: "WFL002",
        title: "AutoSize + Width conflict",
        messageFormat: "AutoSize with explicit Width on the same control creates a layout conflict",
        category: "Layout",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Setting both AutoSize=true and a fixed Width is contradictory.",
        helpLinkUri: "https://github.com/ProxyBridgeApp/WinFormsLayoutInspector/wiki/WFL002");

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
        bool hasAutoSizeTrue = false;
        SyntaxToken? widthToken = null;
        foreach (var expr in init.Expressions)
        {
            if (expr is not AssignmentExpressionSyntax assign)
                continue;
            if (assign.Left is not MemberAccessExpressionSyntax memberAccess)
                continue;
            var name = memberAccess.Name.Identifier.Text;
            if (name == "AutoSize" && assign.Right.ToString() == "true")
                hasAutoSizeTrue = true;
            if (name == "Width" && widthToken == default)
                widthToken = memberAccess.Name.Identifier;
        }
        if (hasAutoSizeTrue && widthToken.HasValue)
            ctx.ReportDiagnostic(Diagnostic.Create(Rule, widthToken.Value.GetLocation()));
    }
}
