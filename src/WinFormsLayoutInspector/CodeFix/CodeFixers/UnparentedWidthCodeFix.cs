using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace WinFormsLayoutInspector.CodeFix.CodeFixers;

/// <summary>
/// WFL001: Replaces Width = parent.Width - X with Anchor = Anchor.Top | Anchor.Left | Anchor.Right
/// </summary>
public class UnparentedWidthCodeFix : ICodeFixProvider
{
    public string FixId => "WFL001";

    public async Task<Solution?> TryFixAsync(Solution solution, IEnumerable<Diagnostic> diagnostics, CancellationToken cancellationToken = default)
    {
        var doc = solution.Projects.FirstOrDefault()?.Documents.FirstOrDefault();
        if (doc == null)
            return null;

        var root = await doc.GetSyntaxRootAsync(cancellationToken);
        if (root == null)
            return null;

        var widthAssignments = root.DescendantNodes().OfType<AssignmentExpressionSyntax>()
            .Where(a => AssignmentTarget.Name(a.Left) == "Width" &&
                        a.Right.ToString().Contains(".Width"))
            .ToList();

        if (widthAssignments.Count == 0)
            return null;

        var anchorValue = SyntaxFactory.BinaryExpression(
            SyntaxKind.BitwiseOrExpression,
            SyntaxFactory.BinaryExpression(
                SyntaxKind.BitwiseOrExpression,
                SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, SyntaxFactory.IdentifierName("Anchor"), SyntaxFactory.IdentifierName("Top")),
                SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, SyntaxFactory.IdentifierName("Anchor"), SyntaxFactory.IdentifierName("Left"))),
            SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, SyntaxFactory.IdentifierName("Anchor"), SyntaxFactory.IdentifierName("Right")));

        var newRoot = root;
        foreach (var assign in widthAssignments)
        {
            // b.Width = ... -> b.Anchor = ...; Width = ... (object initializer) -> Anchor = ...
            var leftTarget = assign.Left is MemberAccessExpressionSyntax ma
                ? (ExpressionSyntax)SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, ma.Expression, SyntaxFactory.IdentifierName("Anchor"))
                : (ExpressionSyntax)SyntaxFactory.IdentifierName("Anchor");
            var newAssign = SyntaxFactory.AssignmentExpression(
                SyntaxKind.SimpleAssignmentExpression,
                leftTarget,
                anchorValue);
            newRoot = newRoot.ReplaceNode(assign, newAssign);
        }

        if (newRoot == root)
            return null;

        // Use WithUpdatedSyntaxTree to create new document with modified source
        var newDoc = doc.WithSyntaxRoot(newRoot);
        if (newDoc == null)
            return null;

        var newSolution = newDoc.Project.Solution;
        return newSolution;
    }
}
