namespace Wtf.DesktopUiAudit.VisualAnalysis;

/// <summary>
/// VIS005: Detects controls that are visually clipped by their parent container.
/// Uses edge detection to find control boundaries and checks if they extend past parent bounds.
/// </summary>
public static class ClippingAnalyzer
{
    /// <summary>
    /// Analyze screenshot for visually clipped controls.
    /// A control is "clipped" if its visual content extends beyond its parent container's bounds.
    /// </summary>
    public static List<VisualIssue> Analyze(VisualContext context)
    {
        var issues = new List<VisualIssue>();
        var config = context.Config.Heuristic;

        if (!context.Config.Enabled)
            return issues;

        using var img = context.Screenshot;
        if (img.Width == 0 || img.Height == 0)
            return issues;

        // Find edge regions in the screenshot
        var edgeRegions = img.FindEdges(config.EdgeLowThreshold, config.EdgeHighThreshold);
        if (edgeRegions.Count == 0)
            return issues;

        // For each control, check if its edges extend beyond parent bounds
        foreach (var control in context.Controls)
        {
            if (!control.Visible) continue;
            if (context.ShouldIgnoreControl(control)) continue;
            if (control.ParentName == null) continue;

            var controlRect = control;

            // Skip very small controls
            if (controlRect.AbsoluteBounds.Width < 20 || controlRect.AbsoluteBounds.Height < 20)
                continue;

            // Check if there are edges near or beyond the control's visual bounds
            var edgesNearControl = edgeRegions
                .Where(e => EdgeOverlapsControl(e, controlRect))
                .ToList();

            if (edgesNearControl.Count == 0)
                continue;

            // Check if control has Overflow hidden or similar clipping behavior
            // In WinForms, Panel/GroupBox clip children by default
            var parentControl = context.FindControlByName(control.ParentName)
                ?? context.Controls.FirstOrDefault(c => c.Name == control.ParentName);

            if (parentControl == null)
                continue;

            var parentRect = parentControl;
            var parentType = parentControl.Type;

            // Panels, GroupBoxes, and containers with AutoScroll clip children
            bool parentClips = IsClippingContainer(parentType);
            if (!parentClips)
                continue;

            // Check for clipping: edges that extend beyond parent bounds
            var clippedEdges = edgesNearControl
                .Where(e => EdgeExtendsBeyondParent(e, controlRect, parentRect))
                .ToList();

            if (clippedEdges.Count > 0)
            {
                issues.Add(VisualIssue.Create(
                    ruleId: "VIS005",
                    ruleName: "ControlClipping",
                    severity: Severity.Warning,
                    detail: $"Control '{control.Name}' ({control.Type}) appears visually clipped " +
                            $"by parent '{parentControl.Name}' ({parentType}). " +
                            $"{clippedEdges.Count} edge region(s) extend beyond parent bounds ({parentRect})",
                    controlName: control.Name,
                    controlType: control.Type,
                    region: new Rect(control.AbsoluteBounds.X, control.AbsoluteBounds.Y, control.AbsoluteBounds.Width, control.AbsoluteBounds.Height),
                    fixSuggestion: "Resize parent container, disable parent clipping (set AutoSize/AutoScroll), " +
                                   "or move the control outside the clipping container."));
            }
        }

        return issues;
    }

    private static bool EdgeOverlapsControl(Rect edge, ControlRect control)
    {
        // Check if edge region overlaps with control bounds (with small tolerance)
        var tolerance = 5;
        return edge.X - tolerance < control.AbsoluteBounds.Right &&
               edge.X + edge.Width + tolerance > control.AbsoluteBounds.X &&
               edge.Y - tolerance < control.AbsoluteBounds.Bottom &&
               edge.Y + edge.Height + tolerance > control.AbsoluteBounds.Y;
    }

    private static bool EdgeExtendsBeyondParent(Rect edge, ControlRect control, ControlRect parent)
    {
        // Edge extends beyond parent if it's outside parent bounds
        return edge.X < parent.AbsoluteBounds.X ||
               edge.X + edge.Width > parent.AbsoluteBounds.Right ||
               edge.Y < parent.AbsoluteBounds.Y ||
               edge.Y + edge.Height > parent.AbsoluteBounds.Bottom;
    }

    private static bool IsClippingContainer(string type)
    {
        return type switch
        {
            "Panel" or "GroupBox" or "TabControl" or "UserControl" or "ContainerControl" => true,
            _ => false
        };
    }
}
