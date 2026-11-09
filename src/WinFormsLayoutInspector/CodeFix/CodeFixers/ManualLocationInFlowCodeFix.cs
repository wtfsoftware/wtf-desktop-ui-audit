using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace WinFormsLayoutInspector.CodeFix.CodeFixers;

/// <summary>
/// WFL005: Removes explicit Location/Left/Top in FlowLayoutPanel children
/// </summary>
public class ManualLocationInFlowCodeFix : ICodeFixProvider
{
    public string FixId => "WFL005";

    public async Task<Solution?> TryFixAsync(Solution solution, IEnumerable<Diagnostic> diagnostics, CancellationToken cancellationToken = default)
    {
        var project = solution.Projects.FirstOrDefault();
        if (project == null)
            return null!;

        var doc = project.Documents.FirstOrDefault();
        if (doc == null)
            return null!;

        var root = await doc.GetSyntaxRootAsync(cancellationToken);
        if (root == null)
            return null!;

        var locTexts = root.DescendantNodes().OfType<AssignmentExpressionSyntax>()
            .Where(a => AssignmentTarget.Name(a.Left) is "Location" or "Left" or "Top")
            .Select(a => a.ToString())
            .ToHashSet();

        if (locTexts.Count == 0)
            return null!;

        var remover = new AssignmentRemoverRewriter(locTexts);
        var newRoot = remover.Visit(root);

        if (newRoot == root || newRoot.ToString() == root.ToString())
            return null!;

        var newDoc = doc.WithSyntaxRoot(newRoot);
        return newDoc?.Project.Solution;
    }

    private class AssignmentRemoverRewriter : CSharpSyntaxRewriter
    {
        private readonly HashSet<string> _removeTexts;

        public AssignmentRemoverRewriter(HashSet<string> removeTexts)
        {
            _removeTexts = removeTexts;
        }

        public override SyntaxNode? VisitExpressionStatement(ExpressionStatementSyntax node)
        {
            var expr = Visit(node.Expression);
            if (expr == null)
                return null;
            return node.WithExpression((ExpressionSyntax)expr);
        }

        public override SyntaxNode? VisitInitializerExpression(InitializerExpressionSyntax node)
        {
            if (node.Kind() == SyntaxKind.ObjectInitializerExpression)
            {
                var kept = node.Expressions
                    .Where(e => !_removeTexts.Contains(e.ToString()))
                    .ToList();
                if (kept.Count == node.Expressions.Count)
                    return node;
                var separators = Enumerable.Repeat(SyntaxFactory.Token(SyntaxKind.CommaToken), Math.Max(0, kept.Count - 1));
                return node.WithExpressions(SyntaxFactory.SeparatedList(kept, separators));
            }
            return base.VisitInitializerExpression(node);
        }

        public override SyntaxNode? VisitAssignmentExpression(AssignmentExpressionSyntax node)
        {
            if (_removeTexts.Contains(node.ToString()))
            {
                return null;
            }
            return base.VisitAssignmentExpression(node);
        }
    }
}


