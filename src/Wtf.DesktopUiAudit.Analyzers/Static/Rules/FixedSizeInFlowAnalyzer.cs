using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Wtf.DesktopUiAudit.Analyzers.Static.Rules;

/// <summary>
/// Detects controls with explicit Width inside a TopDown FlowLayoutPanel, where the width is ignored.
/// </summary>
/// <remarks>
/// Diagnostic ID: WFL004
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class FixedSizeInFlowAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Rule = new(
        id: "WFL004",
        title: "Fixed width in TopDown FlowLayoutPanel",
        messageFormat: "Control with explicit Width inside a TopDown FlowLayoutPanel",
        category: "Layout",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A control with fixed Width inside a TopDown FlowLayoutPanel will have its Width ignored.",
        helpLinkUri: "https://github.com/wtfsoftware/wtf-desktop-ui-audit/wiki/WFL004");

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
        if (SyntaxHelpers.GetTypeName(creation) == "FlowLayoutPanel")
        {
            if (!SyntaxHelpers.HasInitializerMember(creation, "FlowDirection", "TopDown"))
                return;
            foreach (var child in FindChildControls(creation))
                CheckForFixedWidth(ctx, child);
            return;
        }

        // variable-based or inline child: X.Controls.Add(child) where X is a TopDown
        // FlowLayoutPanel — receiver resolved by symbol (local in any method, field, property).
        if (creation.Initializer == null)
            return;
        var childSymbol = creation.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax decl }
            ? ctx.SemanticModel.GetDeclaredSymbol(decl, ctx.CancellationToken)
            : null;
        foreach (var receiver in SyntaxHelpers.FindControlsAddReceiversFor(ctx, childSymbol, creation))
        {
            if (SyntaxHelpers.IsTopDownFlowReceiver(ctx, receiver))
            {
                CheckForFixedWidth(ctx, creation);
                return;
            }
        }
    }

    private void CheckForFixedWidth(SyntaxNodeAnalysisContext ctx, ObjectCreationExpressionSyntax child)
    {
        if (child.Initializer == null)
            return;
        foreach (var expr in child.Initializer.Expressions)
        {
            if (expr is AssignmentExpressionSyntax assign &&
                SyntaxHelpers.TargetName(assign.Left) == "Width" &&
                assign.Right.ToString().Contains(".") == false)
            {
                ctx.ReportDiagnostic(Diagnostic.Create(Rule, assign.Left.GetLocation()));
                return;
            }
        }
    }

    // shortcut: inline `Controls = { child }` nesting is found syntactically; nested initializers
    // beyond this shape are not tracked — upgrade when such real-world code reports false negatives.
    private static List<ObjectCreationExpressionSyntax> FindChildControls(ObjectCreationExpressionSyntax parent)
    {
        var children = new List<ObjectCreationExpressionSyntax>();
        if (parent.Initializer == null)
            return children;
        foreach (var expr in parent.Initializer.Expressions)
        {
            if (expr is AssignmentExpressionSyntax assign &&
                SyntaxHelpers.TargetName(assign.Left) == "Controls" &&
                assign.Right is InitializerExpressionSyntax collection)
            {
                foreach (var element in collection.Expressions)
                    if (element is ObjectCreationExpressionSyntax childCreation)
                        children.Add(childCreation);
            }
        }
        return children;
    }
}
