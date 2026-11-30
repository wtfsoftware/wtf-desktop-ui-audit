using System.Drawing;
using System.Windows.Forms;

namespace Wtf.DesktopUiAudit.Rules;

/// <summary>
/// Form-level metadata collected by LayoutChecker at snapshot time and shared
/// with rules via <c>RuleContext.GetExtension&lt;FormInfo&gt;("formInfo")</c>.
/// UX dialog rules (UX004/UX005) need data that is not on any child control.
/// </summary>
public sealed record FormInfo(
    FormBorderStyle BorderStyle,
    string? AcceptButtonName,
    string? CancelButtonName,
    bool MaximizeBox,
    bool MinimizeBox,
    Size ClientSize);
