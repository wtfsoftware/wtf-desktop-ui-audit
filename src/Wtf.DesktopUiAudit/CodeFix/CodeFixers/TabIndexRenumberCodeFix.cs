using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Wtf.DesktopUiAudit.CodeFix.CodeFixers;

/// <summary>
/// UX001: duplicate TabIndex values among sibling controls (undefined focus order).
/// Keeps the first assignment per value, renumbers the rest from group max + 1.
/// Only touches <c>this.x.TabIndex = N;</c> assignments for controls with an explicit
/// <c>parent.Controls.Add(x)</c> in the same file — dynamically created controls are
/// never renumbered, so groups that are syntactically invisible are left alone.
/// </summary>
public class TabIndexRenumberCodeFix : ICodeFixProvider
{
    public string FixId => "UX001";

    public async Task<Solution?> TryFixAsync(Solution solution, IEnumerable<Diagnostic> diagnostics, CancellationToken cancellationToken = default)
    {
        var doc = solution.Projects.FirstOrDefault()?.Documents.FirstOrDefault();
        if (doc == null)
            return null;

        var root = await doc.GetSyntaxRootAsync(cancellationToken);
        if (root == null)
            return null;

        var parentOf = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var inv in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (inv.Expression is not MemberAccessExpressionSyntax add
                || add.Name.Identifier.Text != "Add"
                || add.Expression is not MemberAccessExpressionSyntax coll
                || coll.Name.Identifier.Text != "Controls"
                || inv.ArgumentList.Arguments.Count != 1)
                continue;

            var parent = FixerHelpers.LastIdentifier(coll.Expression);
            var child = FixerHelpers.LastIdentifier(inv.ArgumentList.Arguments[0].Expression);
            if (parent != null && child != null)
                parentOf[child] = parent;
        }
        if (parentOf.Count == 0)
            return null;

        var assigns = new List<(string Ctrl, AssignmentExpressionSyntax Node, int Value)>();
        foreach (var a in root.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (AssignmentTarget.Name(a.Left) != "TabIndex"
                || a.Left is not MemberAccessExpressionSyntax ma
                || FixerHelpers.LastIdentifier(ma.Expression) is not { } ctrl
                || !parentOf.ContainsKey(ctrl)
                || a.Right is not LiteralExpressionSyntax lit
                || !lit.Token.IsKind(SyntaxKind.NumericLiteralToken))
                continue;

            assigns.Add((ctrl, a, Convert.ToInt32(lit.Token.Value)));
        }

        var newRoot = root;
        var changed = false;
        foreach (var group in assigns.GroupBy(x => parentOf[x.Ctrl]))
        {
            var seen = new HashSet<int>();
            var next = group.Max(v => v.Value) + 1;
            foreach (var v in group)
            {
                if (seen.Add(v.Value))
                    continue;
                newRoot = newRoot.ReplaceNode(v.Node.Right,
                    SyntaxFactory.LiteralExpression(SyntaxKind.NumericLiteralExpression, SyntaxFactory.Literal(next++)));
                changed = true;
            }
        }

        if (!changed)
            return null;

        var newDoc = doc.WithSyntaxRoot(newRoot);
        return newDoc?.Project.Solution;
    }
}

internal static class FixerHelpers
{
    /// <summary>Final identifier of a member chain: this.panel1 -> panel1, b -> b.</summary>
    public static string? LastIdentifier(ExpressionSyntax e) => e switch
    {
        MemberAccessExpressionSyntax ma => ma.Name.Identifier.Text,
        IdentifierNameSyntax id => id.Identifier.Text,
        ThisExpressionSyntax => "this",
        _ => null,
    };
}
