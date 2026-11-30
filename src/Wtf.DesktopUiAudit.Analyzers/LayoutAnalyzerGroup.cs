using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Wtf.DesktopUiAudit.Analyzers.Static.Rules;

namespace Wtf.DesktopUiAudit.Analyzers;

/// <summary>
/// Aggregates all layout analyzer rules (WFL001–WFL006) into a single DiagnosticAnalyzer entry point.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class LayoutAnalyzerGroup : DiagnosticAnalyzer
{
    // Aggregate all analyzer rules into a single entry point
    private static readonly DiagnosticAnalyzer[] _analyzers =
    {
        new UnparentedWidthAnalyzer(),
        new AutoSizeConflictAnalyzer(),
        new DockConflictAnalyzer(),
        new FixedSizeInFlowAnalyzer(),
        new ManualLocationInFlowAnalyzer(),
        new FontReassignLeakAnalyzer(),
    };

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(
            UnparentedWidthAnalyzer.Rule,
            AutoSizeConflictAnalyzer.Rule,
            DockConflictAnalyzer.Rule,
            FixedSizeInFlowAnalyzer.Rule,
            ManualLocationInFlowAnalyzer.Rule,
            FontReassignLeakAnalyzer.Rule
        );

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.None);

        foreach (var analyzer in _analyzers)
            analyzer.Initialize(context);
    }
}
