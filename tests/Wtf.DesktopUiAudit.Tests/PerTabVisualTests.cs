using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wtf.DesktopUiAudit;
using Wtf.DesktopUiAudit.VisualAnalysis;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// Per-tab vision: screenshots are real DrawToBitmap renders, controls carry absolute
/// (client-area) coordinates, and every TabControl page gets its own visual unit —
/// findings on hidden pages are found and tagged "tab=&lt;page&gt;".
/// </summary>
[TestClass]
public class PerTabVisualTests
{
    private static T RunInStaThread<T>(Func<T> func)
    {
        var result = default(T);
        var exception = default(Exception);
        var t = new Thread(() =>
        {
            try { result = func(); }
            catch (Exception ex) { exception = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (exception != null) throw exception;
        return result!;
    }

    [TestMethod]
    public void CaptureForm_RendersRealPixels_InClientCoordinates()
    {
        var captured = RunInStaThread(() =>
        {
            using var form = new Form { ClientSize = new Size(200, 150), StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000) };
            form.Controls.Add(new Panel { Location = new Point(20, 30), Size = new Size(100, 50), BackColor = Color.Red });
            form.Show();
            Application.DoEvents();
            return ScreenshotCapture.CaptureForm(form);
        });

        using var bmp = new Bitmap(new MemoryStream(captured));
        Assert.AreEqual(200, bmp.Width, "client-area crop expected");
        Assert.AreEqual(150, bmp.Height);
        var inside = bmp.GetPixel(60, 50);
        Assert.IsTrue(inside.R > 150 && inside.G < 100 && inside.B < 100, $"panel pixel should be red, got {inside}");
        var outside = bmp.GetPixel(150, 120);
        Assert.IsFalse(outside.R > 150 && outside.G < 100, $"non-panel pixel should not be red, got {outside}");
    }

    [TestMethod]
    public void Walk_NestedControl_GetsAbsoluteClientBounds()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form { ClientSize = new Size(300, 200) };
            var panel = new Panel { Location = new Point(10, 20), Size = new Size(200, 100) };
            panel.Controls.Add(new Button { Name = "nestedBtn", Location = new Point(5, 5), Size = new Size(50, 20) });
            form.Controls.Add(panel);
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });

        var btn = rects.Single(r => r.Name == "nestedBtn");
        Assert.AreEqual(new Rectangle(15, 25, 50, 20), btn.AbsoluteBounds);
        Assert.AreEqual(new Rectangle(5, 5, 50, 20), btn.Bounds, "relative bounds must stay parent-relative");
    }

    [TestMethod]
    public void CheckWithVisual_FindsIssueOnHiddenTab_Tagged()
    {
        // A big uniform light-gray box on the SECOND (hidden) tab: invisible to a
        // single screenshot, must produce a VIS001 finding tagged with the tab name.
        using var form = new VisualTabbedFormForTests();
        var report = LayoutChecker.CheckWithVisual(form, new VisualAnalysisConfig { Enabled = true });

        var tagged = report.Issues
            .Where(i => i.RuleId == "VIS001" && i.Detail.Contains("tabBig"))
            .ToList();
        Assert.IsTrue(tagged.Count > 0,
            $"expected a VIS001 tagged tabBig, got: {string.Join(" | ", report.Issues.Where(i => i.RuleId.StartsWith("VIS")).Select(i => i.Detail))}");
    }

    /// <summary>Tab 1 blank (active, white); tab 2 holds a 250x150 uniform empty box.</summary>
    public class VisualTabbedFormForTests : Form
    {
        public VisualTabbedFormForTests()
        {
            ClientSize = new Size(300, 200);
            var tabs = new TabControl { Name = "tabs", Dock = DockStyle.Fill };
            var blank = new TabPage("Blank") { Name = "tabBlank" };
            var big = new TabPage("Big") { Name = "tabBig" };
            big.Controls.Add(new GroupBox
            {
                Name = "vgEmptyBox",
                Location = new Point(10, 10),
                Size = new Size(250, 150),
                BackColor = Color.FromArgb(230, 230, 230)
            });
            tabs.TabPages.Add(blank);
            tabs.TabPages.Add(big);
            Controls.Add(tabs);
        }
    }
}
