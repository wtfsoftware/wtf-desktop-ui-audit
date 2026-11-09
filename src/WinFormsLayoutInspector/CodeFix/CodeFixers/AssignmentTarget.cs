using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace WinFormsLayoutInspector.CodeFix.CodeFixers;

/// <summary>
/// Gets the assigned member name from member-access targets (b.Width)
/// and object-initializer members (new Button { Width = ... }).
/// </summary>
internal static class AssignmentTarget
{
    public static string? Name(ExpressionSyntax left) => left switch
    {
        MemberAccessExpressionSyntax ma => ma.Name.Identifier.Text,
        IdentifierNameSyntax id => id.Identifier.Text,
        _ => null
    };
}
