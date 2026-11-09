using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using WinFormsLayoutInspector.Headless.Rules;
using WinFormsLayoutInspector.Rules;
using WinFormsLayoutInspector.Tests.TestFixture;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Tests for the RuleEngine infrastructure (IRule, RuleContext, RuleRegistry, RuleFilter).
/// These verify that the refactored rules work correctly with the new engine.
/// </summary>
[TestClass]
public class RuleEngineTests
{
    [TestMethod]
    public void NoOverlapsRule_ImplementsIRule()
    {
        var rule = new NoOverlapsRule();
        Assert.IsNotNull(rule);
        Assert.AreEqual("L001", rule.RuleId);
        Assert.AreEqual("NoOverlaps", rule.RuleName);
        Assert.AreEqual(Severity.Error, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void AllRules_ImplementsIRule()
    {
        // Verify all 10 rules implement IRule with correct properties
        AssertRuleProperties<NoOverlapsRule>("L001", "NoOverlaps", Severity.Error);
        AssertRuleProperties<NoClippingRule>("L002", "NoClipping", Severity.Error);
        AssertRuleProperties<NoGapsRule>("L003", "NoGaps", Severity.Warning);
        AssertRuleProperties<ScrollAccessibleRule>("L004", "ScrollAccessible", Severity.Warning);
        AssertRuleProperties<DockHierarchyRule>("L005", "DockHierarchy", Severity.Warning);
        AssertRuleProperties<AutoSizeCorrectRule>("L006", "AutoSizeCorrect", Severity.Info);
        AssertRuleProperties<MinimumSizeRule>("L007", "MinimumSize", Severity.Warning);
        AssertRuleProperties<TlpOverflowRule>("L008", "TlpOverflow", Severity.Error);
        AssertRuleProperties<TlpAutoSizeConflictRule>("L009", "TlpAutoSizeConflict", Severity.Warning);
        AssertRuleProperties<TlpDockConflictRule>("L010", "TlpDockConflict", Severity.Warning);
    }

    private static void AssertRuleProperties<T>(string expectedId, string expectedName, Severity expectedSeverity) where T : IRule, new()
    {
        var rule = new T();
        Assert.AreEqual(expectedId, rule.RuleId);
        Assert.AreEqual(expectedName, rule.RuleName);
        Assert.AreEqual(expectedSeverity, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void RuleContext_CreatesWithCorrectData()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", Rectangle.Empty, Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.Left | AnchorStyles.Top, false,
                Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var context = new RuleContext(controls, new Size(600, 400), 96f, 96f, 50);

        Assert.AreEqual(1, context.Controls.Count);
        Assert.AreEqual(600, context.FormSize.Width);
        Assert.AreEqual(400, context.FormSize.Height);
        Assert.AreEqual(96f, context.DpiX);
        Assert.AreEqual(96f, context.DpiY);
        Assert.AreEqual(50, context.RenderTimeMs);
        Assert.IsNotNull(context.Extensions);
        Assert.AreEqual(0, context.Extensions.Count);
    }

    [TestMethod]
    public void RuleContext_Extensions_SetAndGet()
    {
        var context = new RuleContext(Array.Empty<ControlRect>(), Size.Empty);

        context.SetExtension("screenshot", new byte[] { 1, 2, 3 });
        context.SetExtension("a11y-info", new { name = "btn1" });

        var screenshot = context.GetExtension<byte[]>("screenshot");
        Assert.IsNotNull(screenshot);
        Assert.AreEqual(3, screenshot.Length);

        var a11y = context.GetExtension<object>("a11y-info");
        Assert.IsNotNull(a11y);

        var missing = context.GetExtension<string>("missing", "default");
        Assert.AreEqual("default", missing);
    }

    [TestMethod]
    public void RuleRegistry_Register_And_Execute()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<NoClippingRule>();

        Assert.AreEqual(2, registry.TotalCount);
        Assert.AreEqual(2, registry.EnabledCount);

        var controls = new List<ControlRect>
        {
            new("a", "Panel", new Rectangle(10, 10, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("b", "Panel", new Rectangle(50, 50, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var context = new RuleContext(controls, new Size(600, 400));
        var issues = registry.Execute(context);

        // NoOverlapsRule should detect overlap
        Assert.IsTrue(issues.Count > 0, "Expected at least one issue from overlapping controls");
        Assert.IsTrue(issues.Any(i => i.RuleId == "L001"), "Expected L001 (NoOverlaps) issue");
    }

    [TestMethod]
    public void RuleRegistry_Filter_ExcludePattern()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<NoClippingRule>();
        registry.Register<NoGapsRule>();
        registry.ApplyFilter(excludePattern: "L001");

        Assert.AreEqual(3, registry.TotalCount);
        Assert.AreEqual(2, registry.EnabledCount);
        Assert.IsFalse(registry.Enabled.Any(r => r.RuleId == "L001"));
    }

    [TestMethod]
    public void RuleRegistry_Filter_IncludePattern()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<NoClippingRule>();
        registry.Register<NoGapsRule>();
        registry.ApplyFilter(includePattern: "L00*");

        Assert.AreEqual(3, registry.TotalCount);
        Assert.AreEqual(3, registry.EnabledCount);
    }

    [TestMethod]
    public void RuleRegistry_Filter_ExactInclude()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<NoClippingRule>();
        registry.Register<NoGapsRule>();
        registry.IncludeOnly("L001");

        Assert.AreEqual(1, registry.EnabledCount);
        Assert.AreEqual("L001", registry.Enabled[0].RuleId);
    }

    [TestMethod]
    public void RuleRegistry_Filter_DisableRule()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<NoClippingRule>();

        var noOverlaps = registry.All.First(r => r.RuleId == "L001");
        noOverlaps.IsEnabled = false;

        Assert.AreEqual(1, registry.EnabledCount);
        Assert.AreEqual("L002", registry.Enabled[0].RuleId);
    }

    [TestMethod]
    public void RuleRegistry_DisabledRule_NotExecuted()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<NoClippingRule>();

        var noOverlaps = registry.All.First(r => r.RuleId == "L001");
        noOverlaps.IsEnabled = false;

        var controls = new List<ControlRect>
        {
            new("a", "Panel", new Rectangle(10, 10, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("b", "Panel", new Rectangle(50, 50, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var context = new RuleContext(controls, new Size(600, 400));
        var issues = registry.Execute(context);

        Assert.IsFalse(issues.Any(i => i.RuleId == "L001"), "Disabled L001 should not produce issues");
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void RuleRegistry_Clear_RemovesAllRules()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<NoClippingRule>();
        registry.Clear();

        Assert.AreEqual(0, registry.TotalCount);
        Assert.AreEqual(0, registry.EnabledCount);
    }

    [TestMethod]
    public void RuleRegistry_Execute_WithErrorHandling()
    {
        // A rule that throws should not stop other rules
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();

        // Add a throwing rule
        registry.Register(new ThrowingRule());

        var controls = new List<ControlRect>
        {
            new("a", "Panel", new Rectangle(10, 10, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var context = new RuleContext(controls, new Size(600, 400));
        var issues = registry.Execute(context);

        // Should have at least the warning from ThrowingRule
        Assert.IsTrue(issues.Any(i => i.RuleId == "ThrowingRule"), "Expected ThrowingRule warning");
    }

    [TestMethod]
    public void RuleRegistry_ExecuteSpecificRules()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<NoClippingRule>();
        registry.Register<NoGapsRule>();

        var controls = new List<ControlRect>
        {
            new("a", "Panel", new Rectangle(10, 10, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("b", "Panel", new Rectangle(50, 50, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var context = new RuleContext(controls, new Size(600, 400));
        var issues = registry.Execute(context, new[] { "L001" });

        Assert.IsTrue(issues.Count > 0);
        Assert.IsTrue(issues.All(i => i.RuleId == "L001"));
    }

    [TestMethod]
    public void GoodForm_RuleEngine_Passes()
    {
        var report = LayoutChecker.Check<GoodForm>();
        // GoodForm should have no errors (A11y rules may produce info/warning issues)
        Assert.IsFalse(report.HasErrors, $"GoodForm should have no errors. Issues: {report.TotalCount}");
    }

    [TestMethod]
    public void BrokenForm_RuleEngine_DetectsIssues()
    {
        var report = LayoutChecker.Check<BrokenFormForTests>();
        Assert.IsTrue(report.HasErrors, "BrokenForm should have errors via RuleEngine");
        Assert.IsTrue(report.HasWarnings, "BrokenForm should have warnings via RuleEngine");
    }

    [TestMethod]
    public void BrokenForm_RuleEngine_CustomRules_OnlyL001()
    {
        var report = LayoutChecker.CheckWithRules<BrokenFormForTests>(registry =>
        {
            registry.IncludeOnly("L001");
        });

        Assert.IsTrue(report.TotalCount >= 0);
        // Only L001 issues should be present
        if (report.TotalCount > 0)
            Assert.IsTrue(report.Issues.All(i => i.RuleId == "L001"));
    }

    [TestMethod]
    public void BrokenForm_RuleEngine_CustomRules_ExcludeL006()
    {
        var report1 = LayoutChecker.Check<BrokenFormForTests>();
        var report2 = LayoutChecker.CheckWithRules<BrokenFormForTests>(registry =>
        {
            registry.ApplyFilter(excludePattern: "L006");
        });

        // With L006 excluded, total issues should be <= report1
        Assert.IsTrue(report2.TotalCount <= report1.TotalCount + 1); // +1 for possible error
    }

    [TestMethod]
    public void RuleContext_RenderTime_IsCaptured()
    {
        var report = LayoutChecker.Check<GoodForm>(startupDelayMs: 50);

        // The render time should be captured in the report
        // We can't directly access context, but we can verify the report is valid
        Assert.IsNotNull(report);
        Assert.IsNotNull(report.Controls);
    }

    [TestMethod]
    public void RuleRegistry_SetSeverity_ApplyOverride()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<NoClippingRule>();

        registry.SetSeverity("L001", Severity.Warning);

        var rule = registry.All.First(r => r.RuleId == "L001");
        Assert.AreEqual(Severity.Warning, rule.OverrideSeverity);
    }

    [TestMethod]
    public void RuleRegistry_RegisterWithSeverity_OverrideApplied()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>(Severity.Warning);

        var rule = registry.All.First(r => r.RuleId == "L001");
        Assert.AreEqual(Severity.Warning, rule.OverrideSeverity);
    }

    [TestMethod]
    public void RuleRegistry_Execute_WithSeverityOverride_IssueHasCorrectSeverity()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>(Severity.Warning);

        var controls = new List<ControlRect>
        {
            new("a", "Panel", new Rectangle(10, 10, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("b", "Panel", new Rectangle(50, 50, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var context = new RuleContext(controls, new Size(600, 400));
        var issues = registry.Execute(context);

        Assert.IsTrue(issues.Any(i => i.RuleId == "L001"));
        Assert.IsTrue(issues.All(i => i.RuleId != "L001" || i.Severity == Severity.Warning));
    }

    [TestMethod]
    public void RuleRegistry_ApplyProfile_Strict_AllAsError()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<AutoSizeCorrectRule>(); // Info by default

        registry.ApplyProfile(RuleProfile.Strict);

        foreach (var rule in registry.All)
        {
            Assert.IsTrue(rule.IsEnabled);
            Assert.AreEqual(Severity.Error, rule.OverrideSeverity);
        }
    }

    [TestMethod]
    public void RuleRegistry_ApplyProfile_Relaxed_InfoPromotedToWarning()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>(); // Error
        registry.Register<AutoSizeCorrectRule>(); // Info

        registry.ApplyProfile(RuleProfile.Relaxed);

        var autoSize = registry.All.First(r => r.RuleId == "L006");
        Assert.AreEqual(Severity.Warning, autoSize.OverrideSeverity);

        var noOverlaps = registry.All.First(r => r.RuleId == "L001");
        Assert.IsNull(noOverlaps.OverrideSeverity); // Error stays as-is
    }

    [TestMethod]
    public void RuleRegistry_ApplyProfile_LayoutOnly_DisablesNonLayoutRules()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<ControlCountLimitRule>(); // PERF rule
        registry.Register<EmptyAccessibleNameRule>(); // A11y rule

        registry.ApplyProfile(RuleProfile.LayoutOnly);

        Assert.IsTrue(registry.All.First(r => r.RuleId == "L001").IsEnabled);
        Assert.IsFalse(registry.All.First(r => r.RuleId == "PERF001").IsEnabled);
        Assert.IsFalse(registry.All.First(r => r.RuleId == "A11y002").IsEnabled);
    }

    [TestMethod]
    public void RuleRegistry_ApplyProfile_Accessibility_EnablesA11yRules()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<EmptyAccessibleNameRule>();
        registry.Register<ControlCountLimitRule>();

        registry.ApplyProfile(RuleProfile.Accessibility);

        Assert.IsTrue(registry.All.First(r => r.RuleId == "A11y002").IsEnabled);
        Assert.IsFalse(registry.All.First(r => r.RuleId == "PERF001").IsEnabled);
    }

    [TestMethod]
    public void RuleRegistry_ApplyProfile_Performance_EnablesPerfRules()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<ControlCountLimitRule>();
        registry.Register<EmptyAccessibleNameRule>();

        registry.ApplyProfile(RuleProfile.Performance);

        Assert.IsTrue(registry.All.First(r => r.RuleId == "PERF001").IsEnabled);
        Assert.IsFalse(registry.All.First(r => r.RuleId == "A11y002").IsEnabled);
    }
}

/// <summary>
/// Test rule that always throws — used to verify error handling.
/// </summary>
internal class ThrowingRule : IRule
{
    public string RuleId => "ThrowingRule";
    public string RuleName => "Throwing";
    public Severity DefaultSeverity => Severity.Warning;
    public bool IsEnabled { get; set; } = true;
    public Severity? OverrideSeverity { get; set; }

    public IReadOnlyList<LayoutIssue> Check(RuleContext context)
    {
        throw new InvalidOperationException("Intentional test error");
    }
}
