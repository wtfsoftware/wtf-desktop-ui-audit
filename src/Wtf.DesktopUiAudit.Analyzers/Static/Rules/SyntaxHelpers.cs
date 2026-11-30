using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Wtf.DesktopUiAudit.Analyzers.Static.Rules;

/// <summary>
/// Shared syntax helpers for the layout rules.
/// </summary>
internal static class SyntaxHelpers
{
    /// <summary>
    /// Returns the assigned member name. Object-initializer members are bare identifiers
    /// (<c>Width = 100</c>) while regular assignments use member access (<c>btn.Width = 100</c>).
    /// </summary>
    public static string? TargetName(ExpressionSyntax left) => left switch
    {
        IdentifierNameSyntax id => id.Identifier.Text,
        MemberAccessExpressionSyntax ma => ma.Name.Identifier.Text,
        _ => null
    };

    /// <summary>
    /// Returns the created type's simple name: <c>Panel</c>, <c>Forms.Panel</c>, <c>List&lt;T&gt;</c>.
    /// </summary>
    public static string? GetTypeName(ObjectCreationExpressionSyntax creation) => creation.Type switch
    {
        IdentifierNameSyntax id => id.Identifier.Text,
        GenericNameSyntax generic => generic.Identifier.Text,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.Text,
        _ => null
    };

    /// <summary>
    /// Receiver expressions in <c>receiver.Controls.Add(child)</c> calls whose child argument is
    /// <paramref name="childCreation"/> itself (inline) or resolves to the same symbol as
    /// <paramref name="childSymbol"/> — exact symbol match, so the Add call may sit in any method.
    /// </summary>
    public static IEnumerable<ExpressionSyntax> FindControlsAddReceiversFor(
        SyntaxNodeAnalysisContext ctx, ISymbol? childSymbol, ObjectCreationExpressionSyntax childCreation)
    {
        foreach (var invocation in ctx.Node.SyntaxTree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Expression is not MemberAccessExpressionSyntax add ||
                add.Name.Identifier.Text != "Add" ||
                add.Expression is not MemberAccessExpressionSyntax controls ||
                controls.Name.Identifier.Text != "Controls" ||
                invocation.ArgumentList.Arguments.Count == 0)
                continue;

            var arg = invocation.ArgumentList.Arguments[0].Expression;
            if (ReferenceEquals(arg, childCreation))
            {
                yield return controls.Expression;
            }
            else if (childSymbol != null &&
                     SymbolEqualityComparer.Default.Equals(
                         ctx.SemanticModel.GetSymbolInfo(arg, ctx.CancellationToken).Symbol, childSymbol))
            {
                yield return controls.Expression;
            }
        }
    }

    /// <summary>True when the creation's object initializer sets <c>memberName</c> to something
    /// containing <c>value</c> (e.g. <c>FlowDirection = FlowDirection.TopDown</c>).</summary>
    public static bool HasInitializerMember(ObjectCreationExpressionSyntax creation, string memberName, string value)
    {
        if (creation.Initializer is null)
            return false;
        foreach (var expr in creation.Initializer.Expressions)
        {
            if (expr is AssignmentExpressionSyntax assign &&
                TargetName(assign.Left) == memberName &&
                assign.Right.ToString().Contains(value))
                return true;
        }
        return false;
    }

    /// <summary>Resolves a <c>Controls.Add</c> receiver to a TopDown FlowLayoutPanel created anywhere
    /// in this tree — local (any method), field or property.</summary>
    public static bool IsTopDownFlowReceiver(SyntaxNodeAnalysisContext ctx, ExpressionSyntax receiver)
    {
        var symbol = ctx.SemanticModel.GetSymbolInfo(receiver, ctx.CancellationToken).Symbol;
        foreach (var flow in CreationsAssigningTo(ctx, symbol))
        {
            if (GetTypeName(flow) == "FlowLayoutPanel" &&
                HasInitializerMember(flow, "FlowDirection", "TopDown"))
                return true;
        }
        return false;
    }

    // shortcut: assignment scan covers this syntax tree only; `symbol = new ...` in another file
    // (e.g. Form.Designer.cs InitializeComponent) needs a whole-compilation scan — upgrade if hit.
    /// <summary>All <c>new ...</c> expressions initializing a symbol: declaration initializers
    /// (local/field/property, other files included) and <c>symbol = new ...</c> assignments in this tree.</summary>
    public static IEnumerable<ObjectCreationExpressionSyntax> CreationsAssigningTo(
        SyntaxNodeAnalysisContext ctx, ISymbol? symbol)
    {
        if (symbol is null)
            yield break;

        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            var init = reference.GetSyntax(ctx.CancellationToken) switch
            {
                VariableDeclaratorSyntax d => d.Initializer?.Value,
                PropertyDeclarationSyntax p => p.Initializer?.Value,
                _ => null
            };
            if (init is ObjectCreationExpressionSyntax declared)
                yield return declared;
        }

        foreach (var assign in ctx.Node.SyntaxTree.GetRoot().DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (assign.Right is ObjectCreationExpressionSyntax created &&
                SymbolEqualityComparer.Default.Equals(
                    ctx.SemanticModel.GetSymbolInfo(assign.Left, ctx.CancellationToken).Symbol, symbol))
            {
                yield return created;
            }
        }
    }
}
