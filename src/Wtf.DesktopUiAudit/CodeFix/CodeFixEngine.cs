using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using System.Collections.Immutable;
using Wtf.DesktopUiAudit.CodeFix.CodeFixers;

namespace Wtf.DesktopUiAudit.CodeFix;

/// <summary>
/// Roslyn-based code fix engine.
/// Registers fix providers and applies them to source code.
/// </summary>
public static class CodeFixEngine
{
    static CodeFixEngine()
    {
        Register<UnparentedWidthCodeFix>();
        Register<AutoSizeConflictCodeFix>();
        Register<DockConflictCodeFix>();
        Register<FixedSizeInFlowCodeFix>();
        Register<ManualLocationInFlowCodeFix>();
        Register<TabIndexRenumberCodeFix>();
        Register<DisabledTabStopCodeFix>();
    }

    private static readonly List<ICodeFixProvider> _providers = new();
    private static void Register<T>() where T : ICodeFixProvider, new() => _providers.Add(new T());

    /// <summary>Rule ids that have a registered fix recipe (agent-contract fixable/fixId,
    /// derived from the provider list so the two can never drift).</summary>
    public static IReadOnlyList<string> FixableRuleIds => _providers.Select(p => p.FixId).ToList();

    /// <summary>
    /// Apply all applicable fixes to source code using Roslyn AST manipulation.
    /// </summary>
    public static AutofixResult Fix(string sourceCode, IEnumerable<LayoutIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(sourceCode) || !issues.Any())
            return AutofixResult.NoChange();

        foreach (var provider in _providers)
        {
            var issuesForProvider = issues.Where(i => i.RuleId == provider.FixId).ToList();
            if (issuesForProvider.Any())
            {
                var roslynResult = TryRoslynFix(provider, sourceCode, issuesForProvider);
                if (roslynResult != null)
                    return roslynResult;
            }
        }

        return AutofixResult.ManualReview($"No Roslyn fix available for rules: {string.Join(", ", issues.Select(i => i.RuleId))}");
    }

    /// <summary>
    /// Apply all registered fixers repeatedly (pattern-based, no diagnostics required)
    /// until the source stops changing.
    /// </summary>
    public static AutofixResult FixAll(string sourceCode)
    {
        if (string.IsNullOrWhiteSpace(sourceCode))
            return AutofixResult.NoChange();

        var current = sourceCode;
        var appliedIds = new List<string>();
        for (int pass = 0; pass < 10; pass++)
        {
            var changed = false;
            foreach (var provider in _providers)
            {
                var result = TryRoslynFix(provider, current, Array.Empty<LayoutIssue>());
                if (result is { Applied: true } && result.NewSource != null)
                {
                    current = result.NewSource;
                    appliedIds.Add(provider.FixId);
                    changed = true;
                }
            }
            if (!changed) break;
        }

        return current == sourceCode
            ? AutofixResult.NoChange()
            : AutofixResult.AppliedFix($"{string.Join(", ", appliedIds.Distinct())} fixes applied", current);
    }

    private static AutofixResult? TryRoslynFix(ICodeFixProvider provider, string sourceCode, IEnumerable<LayoutIssue> issues)
    {
        try
        {
            var workspace = new AdhocWorkspace();
            var projectId = ProjectId.CreateNewId();
            var documentId = DocumentId.CreateNewId(projectId);

            var solution = workspace.CurrentSolution
                .AddProject(projectId, "AutoFixProject", "AutoFixProject", LanguageNames.CSharp)
                .AddMetadataReference(projectId, MetadataReference.CreateFromFile(typeof(Form).Assembly.Location))
                .WithProjectCompilationOptions(projectId, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
                .AddDocument(documentId, "temp.cs", SourceText.From(sourceCode));

            var tempDoc = solution.GetDocument(documentId);
            if (tempDoc == null)
                return null;

            var diagnostics = issues.Select(i =>
            {
                var loc = i.Line.HasValue
                    ? Location.Create("temp.cs", TextSpan.FromBounds(0, 0), new LinePositionSpan(new LinePosition(i.Line.Value - 1, 0), new LinePosition(i.Line.Value - 1, 100)))
                    : Location.None;
                return Diagnostic.Create(
                    new DiagnosticDescriptor(i.RuleId, i.RuleName, i.Detail, "Layout",
                        i.Severity == Severity.Error ? DiagnosticSeverity.Error :
                        i.Severity == Severity.Warning ? DiagnosticSeverity.Warning : DiagnosticSeverity.Info,
                        true, i.Detail, i.FixSuggestion ?? i.Detail), loc);
            }).ToImmutableArray();

            var newSolution = provider.TryFixAsync(tempDoc.Project.Solution, diagnostics, default).GetAwaiter().GetResult();
            if (newSolution == null)
                return null;

            var newDoc = newSolution.GetDocument(documentId);
            if (newDoc == null)
                return null;

            var newSource = newDoc.GetTextAsync(default).GetAwaiter().GetResult();
            var newSourceStr = newSource.ToString();
            if (newSourceStr == sourceCode)
                return null;

            return AutofixResult.AppliedFix($"{provider.FixId}: applied Roslyn fix", newSourceStr);
        }
        catch
        {
            return null;
        }
    }
}
