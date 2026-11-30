using System.Windows.Forms;

namespace Wtf.DesktopUiAudit;

/// <summary>
/// Recursively walks a control tree and collects geometry snapshots.
/// </summary>
public static class ControlWalker
{
    /// <summary>
    /// Per-snapshot identity scope: gives every control a unique name key even when
    /// Name is empty or duplicated. Rules group siblings by name, so unnamed controls
    /// sharing a type name would otherwise merge into phantom siblings across containers.
    /// Share one scope across every Walk call that builds a single snapshot.
    /// </summary>
    public sealed class NameScope
    {
        internal readonly Dictionary<Control, string> Assigned = new();
        internal readonly HashSet<string> Used = new();
    }

    /// <summary>
    /// Walks all visible controls in a form and returns their geometry snapshots.
    /// Skips the form itself; starts from direct children.
    /// </summary>
    public static List<ControlRect> Walk(Form form)
    {
        var results = new List<ControlRect>();
        WalkInto(form, new NameScope(), results);
        return results;
    }

    /// <summary>
    /// Walks all visible controls in a container and returns their geometry snapshots.
    /// </summary>
    public static List<ControlRect> Walk(Control container, NameScope? scope = null)
    {
        var results = new List<ControlRect>();
        WalkInto(container, scope ?? new NameScope(), results);
        return results;
    }

    /// <summary>Walks a container into an existing results list under a shared scope
    /// (used to merge several walks — e.g. every tab page — into one snapshot).</summary>
    public static void WalkInto(Control container, NameScope scope, List<ControlRect> results)
    {
        KeyFor(container, scope); // reserve so children get a unique ParentName
        // Container's offset in form client coords = walk up the parent chain.
        var origin = new Point(0, 0);
        for (var c = container; c?.Parent != null; c = c.Parent)
        {
            origin.X += c.Bounds.X;
            origin.Y += c.Bounds.Y;
        }
        WalkRecursive(container, results, 0, scope, origin);
    }

    /// <summary>Unique name key for a control instance ("Name", or type name when
    /// unnamed; duplicates get "#2", "#3", ...).</summary>
    private static string KeyFor(Control c, NameScope scope)
    {
        if (scope.Assigned.TryGetValue(c, out var existing))
            return existing;
        string baseName = string.IsNullOrEmpty(c.Name) ? c.GetType().Name : c.Name;
        string name = baseName;
        for (int i = 2; !scope.Used.Add(name); i++)
            name = $"{baseName}#{i}";
        scope.Assigned[c] = name;
        return name;
    }

    private static void WalkRecursive(Control parent, List<ControlRect> results, int depth, NameScope scope, Point origin)
    {
        string parentName = scope.Assigned.TryGetValue(parent, out var pk) ? pk
            : string.IsNullOrEmpty(parent.Name) ? parent.GetType().Name : parent.Name;

        foreach (Control child in parent.Controls)
        {
            if (!child.Visible)
                continue;

            string name = KeyFor(child, scope);
            var absolute = new Rectangle(origin.X + child.Bounds.X, origin.Y + child.Bounds.Y,
                child.Bounds.Width, child.Bounds.Height);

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
                tabStop: child.TabStop,
                absoluteBounds: absolute,
                tabIndex: child.TabIndex,
                fontFamily: child.Font.Name));

            WalkRecursive(child, results, depth + 1, scope, absolute.Location);
        }
    }
}
