using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace WinFormsLayoutInspector.Analyzers.Static.Rules;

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

    /// <summary>Name of the local a creation is assigned to: <c>var btn = new Button();</c> → "btn".</summary>
    public static string? LocalVariableName(ObjectCreationExpressionSyntax creation)
        => creation.Parent is EqualsValueClauseSyntax eq && eq.Parent is VariableDeclaratorSyntax decl
            ? decl.Identifier.Text
            : null;

    /// <summary>Method/constructor/field/compilation unit a node lives in — the scope for name lookups.</summary>
    public static SyntaxNode ContainingScope(SyntaxNode node)
        => node.Ancestors().FirstOrDefault(a => a is MemberDeclarationSyntax or CompilationUnitSyntax) ?? node;

    /// <summary>The <c>new ...()</c> a local in scope was initialized with.</summary>
    public static ObjectCreationExpressionSyntax? FindLocalCreation(SyntaxNode scope, string varName)
        => scope.DescendantNodes().OfType<VariableDeclaratorSyntax>()
            .Where(d => d.Identifier.Text == varName && d.Initializer?.Value is ObjectCreationExpressionSyntax)
            .Select(d => (ObjectCreationExpressionSyntax)d.Initializer!.Value)
            .FirstOrDefault();

    // shortcut: resolves `X.Controls.Add(childVar)` by name within one scope (no semantic
    // model); fields and cross-method parents are not tracked — upgrade if requested.
    /// <summary>Receiver names X in <c>X.Controls.Add(childVarName)</c> occurrences within scope.</summary>
    public static IEnumerable<string> FindControlsAddReceivers(SyntaxNode scope, string childVarName)
    {
        foreach (var invocation in scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Expression is MemberAccessExpressionSyntax add &&
                add.Name.Identifier.Text == "Add" &&
                add.Expression is MemberAccessExpressionSyntax controls &&
                controls.Name.Identifier.Text == "Controls" &&
                invocation.ArgumentList.Arguments.Count > 0 &&
                invocation.ArgumentList.Arguments[0].Expression is IdentifierNameSyntax arg &&
                arg.Identifier.Text == childVarName &&
                controls.Expression is IdentifierNameSyntax receiver)
            {
                yield return receiver.Identifier.Text;
            }
        }
    }
}
