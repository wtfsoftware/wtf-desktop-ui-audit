using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Wtf.DesktopUiAudit.Analyzers.Static.Rules;

/// <summary>
/// Detects self-referential font re-assignment: control.Font = new Font(control.Font, ...)
/// replaces the control's previous Font instance, which is then unreachable and never
/// disposed - every call leaks one GDI font handle (process limit ~10 000).
/// </summary>
/// <remarks>
/// Diagnostic ID: WFL006
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class FontReassignLeakAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        id: "WFL006",
        title: "Font re-assignment leaks the previous font",
        messageFormat: "'{0}' replaces the control's Font without disposing the previous instance (GDI handle leak when repeated)",
        category: "Performance",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A Font wraps a GDI handle. Re-assigning control.Font = new Font(control.Font, ...) in code that runs more than once " +
                     "(event handlers, paint, selection changes) leaks a handle per call. Store the previous font and dispose it when you own it " +
                     "(never dispose a font you did not create - it may be the shared default), or cache the variants.",
        helpLinkUri: "https://github.com/wtfsoftware/wtf-desktop-ui-audit/wiki/WFL006");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSyntaxNodeAction(AnalyzeAssignment, SyntaxKind.SimpleAssignmentExpression);
    }

    private static void AnalyzeAssignment(SyntaxNodeAnalysisContext ctx)
    {
        var assign = (AssignmentExpressionSyntax)ctx.Node;
        if (assign.Left is not MemberAccessExpressionSyntax lhs || lhs.Name.Identifier.Text != "Font")
            return;
        if (assign.Right is not ObjectCreationExpressionSyntax create || !IsFontType(create.Type.ToString()))
            return;

        // The replaced value is definitely lost only when the new Font is built FROM the
        // very font being replaced: x.Font = new Font(x.Font, ...). If the old font is
        // captured first (var old = x.Font;), the author has somewhere to dispose it -
        // out of scope for this syntactic rule.
        var target = lhs.Expression.ToString();
        if (create.ArgumentList != null && create.ArgumentList.Arguments.Any(a =>
                a.Expression is MemberAccessExpressionSyntax baseFont
                && baseFont.Name.Identifier.Text == "Font"
                && baseFont.Expression.ToString() == target))
            ctx.ReportDiagnostic(Diagnostic.Create(Rule, assign.GetLocation(), target + ".Font"));
    }

    // Plain "Font" (using System.Drawing) or fully qualified "System.Drawing.Font".
    private static bool IsFontType(string typeName) =>
        typeName == "Font" || typeName.EndsWith(".Drawing.Font", System.StringComparison.Ordinal);
}
