namespace WinFormsLayoutInspector;

/// <summary>
/// Represents a single layout issue found by a checker rule.
/// </summary>
public sealed class LayoutIssue
{
    public string RuleId { get; internal set; } = "";
    public string RuleName { get; internal set; } = "";
    public Severity Severity { get; internal set; }
    public string? FilePath { get; internal set; }
    public int? Line { get; internal set; }
    public string? ControlName { get; internal set; }
    public string? ControlType { get; internal set; }
    public string Detail { get; internal set; } = "";
    public string? FixSuggestion { get; internal set; }
    public Rect? Region { get; internal set; }

    public LayoutIssue() { }

    /// <summary>
    /// Creates an issue with named parameters (for headless rules).
    /// </summary>
    public static LayoutIssue Create(
        string ruleId,
        string ruleName,
        Severity severity,
        string? controlName = null,
        string? controlType = null,
        string detail = "",
        string? fixSuggestion = null)
    {
        return new LayoutIssue
        {
            RuleId = ruleId,
            RuleName = ruleName,
            Severity = severity,
            ControlName = controlName,
            ControlType = controlType,
            Detail = detail,
            FixSuggestion = fixSuggestion
        };
    }

    /// <summary>
    /// Creates an issue with file/line info (for static analyzer rules).
    /// </summary>
    public static LayoutIssue CreateForSource(
        string ruleId,
        string ruleName,
        Severity severity,
        string filePath,
        int? line,
        string? controlName = null,
        string? controlType = null,
        string detail = "",
        string? fixSuggestion = null)
    {
        return new LayoutIssue
        {
            RuleId = ruleId,
            RuleName = ruleName,
            Severity = severity,
            FilePath = filePath,
            Line = line,
            ControlName = controlName,
            ControlType = controlType,
            Detail = detail,
            FixSuggestion = fixSuggestion
        };
    }

    /// <summary>
    /// Creates an issue with region info (for visual analysis).
    /// </summary>
    public static LayoutIssue CreateWithRegion(
        string ruleId,
        string ruleName,
        Severity severity,
        Rect region,
        string? controlName = null,
        string? controlType = null,
        string detail = "",
        string? fixSuggestion = null)
    {
        return new LayoutIssue
        {
            RuleId = ruleId,
            RuleName = ruleName,
            Severity = severity,
            ControlName = controlName,
            ControlType = controlType,
            Detail = detail,
            FixSuggestion = fixSuggestion,
            Region = region
        };
    }
}

/// <summary>
/// Bounding rectangle for visual analysis (int-based).
/// </summary>
public readonly struct Rect
{
    public int X { get; }
    public int Y { get; }
    public int Width { get; }
    public int Height { get; }

    public Rect(int x, int y, int width, int height)
    {
        X = x; Y = y; Width = width; Height = height;
    }

    public bool IsEmpty => Width <= 0 || Height <= 0;

    public int GetArea() => Width * Height;

    public bool Contains(int x, int y) => x >= X && x < X + Width && y >= Y && y < Y + Height;

    public bool Overlaps(Rect other) =>
        X < other.X + other.Width && X + Width > other.X &&
        Y < other.Y + other.Height && Y + Height > other.Y;

    public Rect Intersection(Rect other)
    {
        int x1 = Math.Max(X, other.X);
        int y1 = Math.Max(Y, other.Y);
        int x2 = Math.Min(X + Width, other.X + other.Width);
        int y2 = Math.Min(Y + Height, other.Y + other.Height);
        return new Rect(x1, y1, Math.Max(0, x2 - x1), Math.Max(0, y2 - y1));
    }

    public Rect Union(Rect other)
    {
        int x1 = Math.Min(X, other.X);
        int y1 = Math.Min(Y, other.Y);
        int x2 = Math.Max(X + Width, other.X + other.Width);
        int y2 = Math.Max(Y + Height, other.Y + other.Height);
        return new Rect(x1, y1, x2 - x1, y2 - y1);
    }

    public override string ToString() => $"Rect({X},{Y},{Width}x{Height})";
}
