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
}
