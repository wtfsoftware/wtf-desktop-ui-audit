using System.Windows.Forms;

namespace WinFormsLayoutInspector;

/// <summary>
/// Recursively walks a control tree and collects geometry snapshots.
/// </summary>
public static class ControlWalker
{
    /// <summary>
    /// Walks all visible controls in a form and returns their geometry snapshots.
    /// Skips the form itself; starts from direct children.
    /// </summary>
    public static List<ControlRect> Walk(Form form)
    {
        var results = new List<ControlRect>();
        WalkRecursive(form, results, 0);
        return results;
    }

    /// <summary>
    /// Walks all visible controls in a container and returns their geometry snapshots.
    /// </summary>
    public static List<ControlRect> Walk(Control container)
    {
        var results = new List<ControlRect>();
        WalkRecursive(container, results, 0);
        return results;
    }

    private static void WalkRecursive(Control parent, List<ControlRect> results, int depth)
    {
        foreach (Control child in parent.Controls)
        {
            if (!child.Visible)
                continue;

            string name = string.IsNullOrEmpty(child.Name) ? child.GetType().Name : child.Name;
            string parentName = string.IsNullOrEmpty(parent.Name) ? parent.GetType().Name : parent.Name;

            results.Add(new ControlRect(
                name,
                child.GetType().Name,
                child.Bounds,
                child.Location,
                child.Size,
                child.Dock,
                child.Anchor,
                child.AutoSize,
                child.Padding,
                child.Margin.Left,
                child.Margin.Top,
                child.Margin.Right,
                child.Margin.Bottom,
                child.Visible,
                child.Enabled,
                parentName,
                parent.GetType().Name,
                depth,
                text: child.Text,
                fontSize: child.Font.SizeInPoints,
                accessibleName: child.AccessibleName,
                foreColor: child.ForeColor,
                backColor: child.BackColor,
                accessibleDescription: child.AccessibleDescription,
                tabStop: child.TabStop));

            WalkRecursive(child, results, depth + 1);
        }
    }
}
