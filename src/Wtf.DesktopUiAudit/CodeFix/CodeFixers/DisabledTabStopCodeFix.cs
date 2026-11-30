using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Wtf.DesktopUiAudit.CodeFix.CodeFixers;

/// <summary>
/// A11y009: control disabled but still a tab stop. Where the same file unconditionally
/// assigns <c>this.x.Enabled = false;</c>, flip <c>this.x.TabStop = true;</c> to false.
/// Assignments under a branch or loop are skipped — the enabled state is not certain there.
/// </summary>
public class DisabledTabStopCodeFix : ICodeFixProvider
{
    public string FixId => "A11y009";

    public async Task<Solution?> TryFixAsync(Solution solution, IEnumerable<Diagnostic> diagnostics, CancellationToken cancellationToken = default)
    {
        var doc = solution.Projects.FirstOrDefault()?.Documents.FirstOrDefault();
        if (doc == null)
            return null;

        var root = await doc.GetSyntaxRootAsync(cancellationToken);
        if (root == null)
            return null;

        var disabled = new HashSet<string>(StringComparer.Ordinal);
        foreach (var a in root.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (AssignmentTarget.Name(a.Left) == "Enabled"
                && a.Right is LiteralExpressionSyntax f && f.IsKind(SyntaxKind.FalseLiteralExpression)
                && IsUnconditional(a)
                && a.Left is MemberAccessExpressionSyntax ma
                && FixerHelpers.LastIdentifier(ma.Expression) is { } ctrl)
                disabled.Add(ctrl);
        }
        if (disabled.Count == 0)
            return null;

        var newRoot = root;
        var changed = false;
        foreach (var a in root.DescendantNodes().OfType<AssignmentExpressionSyntax>().ToList())
        {
            if (AssignmentTarget.Name(a.Left) == "TabStop"
                && a.Right is LiteralExpressionSyntax t && t.IsKind(SyntaxKind.TrueLiteralExpression)
                && IsUnconditional(a)
                && a.Left is MemberAccessExpressionSyntax ma
                && FixerHelpers.LastIdentifier(ma.Expression) is { } ctrl
                && disabled.Contains(ctrl))
            {
                newRoot = newRoot.ReplaceNode(a.Right, SyntaxFactory.LiteralExpression(SyntaxKind.FalseLiteralExpression));
                changed = true;
            }
        }

        if (!changed)
            return null;

        var newDoc = doc.WithSyntaxRoot(newRoot);
        return newDoc?.Project.Solution;
    }

    // Designer-code premise: a branch or loop between the assignment and its method
    // means the value is conditional and must not be rewritten.
    static bool IsUnconditional(SyntaxNode node)
    {
        for (var n = node.Parent; n != null && n is not MethodDeclarationSyntax; n = n.Parent)
            if (n is IfStatementSyntax or ForStatementSyntax or ForEachStatementSyntax
                or WhileStatementSyntax or DoStatementSyntax
                or ConditionalExpressionSyntax or SwitchStatementSyntax)
                return false;
        return true;
    }
}
