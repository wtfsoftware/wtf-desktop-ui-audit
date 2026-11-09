using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using WinFormsLayoutInspector.Rules;
using WinFormsLayoutInspector.Headless.Rules;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// RuleRegistry and RuleContext: Tests for the central rule management system.
/// </summary>
[TestClass]
public class RuleRegistryTests
{
    [TestMethod]
    public void RuleRegistry_Register_DuplicateRule_Throws()
    {
        var registry = new RuleRegistry();
        registry.Register(new NoOverlapsRule());

        Assert.ThrowsException<ArgumentException>(() => registry.Register(new NoOverlapsRule()));
    }

    [TestMethod]
    public void RuleRegistry_Register_NullRule_Throws()
    {
        var registry = new RuleRegistry();
        Assert.ThrowsException<ArgumentNullException>(() => registry.Register((IRule)null!));
    }

    [TestMethod]
    public void RuleRegistry_Register_Generic_CreatesInstance()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();

        Assert.AreEqual(1, registry.TotalCount);
        Assert.IsTrue(registry.All.Any(r => r is NoOverlapsRule));
    }

    [TestMethod]
    public void RuleRegistry_Register_GenericWithSeverity_SetsOverride()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>(Severity.Error);

        var rule = registry.All.OfType<NoOverlapsRule>().Single();
        Assert.AreEqual(Severity.Error, rule.OverrideSeverity);
    }

    [TestMethod]
    public void RuleRegistry_ApplyProfile_Strict_SetsAllToError()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<HiddenControlWasteRule>();

        registry.ApplyProfile(RuleProfile.Strict);

        Assert.AreEqual(2, registry.EnabledCount);
        Assert.IsTrue(registry.All.All(r => r.IsEnabled));
        Assert.IsTrue(registry.All.All(r => r.OverrideSeverity == Severity.Error));
    }

    [TestMethod]
    public void RuleRegistry_ApplyProfile_Relaxed_InfoToWarning()
    {
        var registry = new RuleRegistry();
        registry.Register<HiddenControlWasteRule>();

        registry.ApplyProfile(RuleProfile.Relaxed);

        var rule = registry.All.OfType<HiddenControlWasteRule>().Single();
        Assert.AreEqual(Severity.Warning, rule.OverrideSeverity);
    }

    [TestMethod]
    public void RuleRegistry_ApplyProfile_Accessibility_KeepsA11yAndL()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<HiddenControlWasteRule>();
        registry.Register<TabOrderAlignmentRule>();

        registry.ApplyProfile(RuleProfile.Accessibility);

        Assert.IsTrue(registry.All.Any(r => r.RuleId == "L001" && r.IsEnabled));
        Assert.IsTrue(registry.All.Any(r => r.RuleId == "A11y001" && r.IsEnabled));
        Assert.IsTrue(registry.All.Any(r => r.RuleId == "PERF005" && !r.IsEnabled));
    }

    [TestMethod]
    public void RuleRegistry_ApplyProfile_Performance_KeepsLAndPerf()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<HiddenControlWasteRule>();
        registry.Register<TabOrderAlignmentRule>();

        registry.ApplyProfile(RuleProfile.Performance);

        Assert.IsTrue(registry.All.Any(r => r.RuleId == "L001" && r.IsEnabled));
        Assert.IsTrue(registry.All.Any(r => r.RuleId == "PERF005" && r.IsEnabled));
        Assert.IsTrue(registry.All.Any(r => r.RuleId == "A11y001" && !r.IsEnabled));
    }

    [TestMethod]
    public void RuleRegistry_ApplyProfile_LayoutOnly_OnlyL()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<HiddenControlWasteRule>();
        registry.Register<TabOrderAlignmentRule>();

        registry.ApplyProfile(RuleProfile.LayoutOnly);

        Assert.IsTrue(registry.All.Any(r => r.RuleId == "L001" && r.IsEnabled));
        Assert.IsTrue(registry.All.Any(r => r.RuleId == "PERF005" && !r.IsEnabled));
        Assert.IsTrue(registry.All.Any(r => r.RuleId == "A11y001" && !r.IsEnabled));
    }

    [TestMethod]
    public void RuleRegistry_ApplyFilter_IncludeOnly_MatchesPattern()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<HiddenControlWasteRule>();

        registry.IncludeOnly("L001");

        Assert.AreEqual(1, registry.EnabledCount);
        Assert.IsTrue(registry.All.Any(r => r.RuleId == "L001" && r.IsEnabled));
    }

    [TestMethod]
    public void RuleRegistry_ApplyFilter_ExcludePattern_RemovesRules()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<HiddenControlWasteRule>();

        registry.ExcludeRules("L001");

        Assert.IsTrue(registry.All.Any(r => r.RuleId == "PERF005" && r.IsEnabled));
    }

    [TestMethod]
    public void RuleRegistry_SetSeverity_UpdatesRule()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();

        registry.SetSeverity("L001", Severity.Warning);

        var rule = registry.All.OfType<NoOverlapsRule>().Single();
        Assert.AreEqual(Severity.Warning, rule.OverrideSeverity);
    }

    [TestMethod]
    public void RuleRegistry_SetSeverity_UnknownRule_NoChange()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();

        registry.SetSeverity("NONEXISTENT", Severity.Warning);

        var rule = registry.All.OfType<NoOverlapsRule>().Single();
        Assert.IsNull(rule.OverrideSeverity);
    }

    [TestMethod]
    public void RuleRegistry_Execute_CollectsIssues()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("hidden1", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, false, true, "form1", "Form", 0)
        };
        var context = new RuleContext(controls, new Size(200, 200));
        var registry = new RuleRegistry();
        registry.Register<HiddenControlWasteRule>();

        var issues = registry.Execute(context);
        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void RuleRegistry_Execute_WithSpecificRuleIds_OnlyExecutesSelected()
    {
        var controls = new System.Collections.Generic.List<ControlRect>();
        var context = new RuleContext(controls, new Size(200, 200));
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<HiddenControlWasteRule>();

        var issues = registry.Execute(context, new[] { "L001" });
        Assert.IsTrue(issues.All(i => i.RuleId == "L001" || i.RuleId == "L002" || i.RuleId == "L003" || i.RuleId == "L004" || i.RuleId == "L005" || i.RuleId == "L006"));
    }

    [TestMethod]
    public void RuleRegistry_Clear_RemovesAllRules()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<HiddenControlWasteRule>();
        Assert.AreEqual(2, registry.TotalCount);

        registry.Clear();
        Assert.AreEqual(0, registry.TotalCount);
        Assert.AreEqual(0, registry.EnabledCount);
    }

    [TestMethod]
    public void RuleRegistry_Enabled_ExcludesDisabledRules()
    {
        var registry = new RuleRegistry();
        var rule = new NoOverlapsRule();
        registry.Register(rule);
        rule.IsEnabled = false;

        Assert.AreEqual(1, registry.TotalCount);
        Assert.AreEqual(0, registry.EnabledCount);
    }

    [TestMethod]
    public void RuleContext_GetExtension_DefaultValue_ReturnsDefault()
    {
        var context = new RuleContext(new System.Collections.Generic.List<ControlRect>(), new Size(100, 100));
        var value = context.GetExtension<string>("nonexistent", "default");
        Assert.AreEqual("default", value);
    }

    [TestMethod]
    public void RuleContext_SetAndGetExtension_StoresValue()
    {
        var context = new RuleContext(new System.Collections.Generic.List<ControlRect>(), new Size(100, 100));
        context.SetExtension("key1", "value1");
        var value = context.GetExtension<string>("key1");
        Assert.AreEqual("value1", value);
    }

    [TestMethod]
    public void RuleContext_SetExtension_DictionaryContainsKey()
    {
        var context = new RuleContext(new System.Collections.Generic.List<ControlRect>(), new Size(100, 100));
        context.SetExtension("testKey", 42);

        Assert.IsTrue(context.Extensions.ContainsKey("testKey"));
        Assert.AreEqual(42, context.Extensions["testKey"]);
    }

    [TestMethod]
    public void RuleContext_Properties_SetCorrectly()
    {
        var controls = new System.Collections.Generic.List<ControlRect>();
        var context = new RuleContext(controls, new Size(500, 400), dpiX: 120f, dpiY: 120f, renderTimeMs: 150);

        Assert.AreEqual(500, context.FormSize.Width);
        Assert.AreEqual(400, context.FormSize.Height);
        Assert.AreEqual(120f, context.DpiX);
        Assert.AreEqual(120f, context.DpiY);
        Assert.AreEqual(150, context.RenderTimeMs);
    }

    [TestMethod]
    public void RuleContext_DefaultRegistry_IsNotNull()
    {
        var context = new RuleContext(new System.Collections.Generic.List<ControlRect>(), new Size(100, 100));
        Assert.IsNotNull(context.Registry);
    }

    [TestMethod]
    public void RuleRegistry_Execute_NullContext_ReturnsWarningIssue()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        var issues = registry.Execute(null!);
        // Execute catches exceptions and reports as warning issue
        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("L001", issues[0].RuleId);
        Assert.AreEqual(Severity.Warning, issues[0].Severity);
        Assert.IsTrue(issues[0].Detail.Contains("Rule execution error"));
    }

    [TestMethod]
    public void RuleRegistry_Execute_ExceptionInRule_CatchesAndReports()
    {
        var registry = new RuleRegistry();
        registry.Register(new FailingTestRule());
        var controls = new System.Collections.Generic.List<ControlRect>();
        var context = new RuleContext(controls, new Size(100, 100));

        var issues = registry.Execute(context);
        Assert.IsTrue(issues.Any(i => i.RuleId == "FAIL001" && i.Detail.Contains("Rule execution error")));
    }

    [TestMethod]
    public void RuleRegistry_RegisterFromAssembly_LoadsRules()
    {
        var registry = new RuleRegistry();
        registry.RegisterFromAssembly(typeof(IRule).Assembly);

        Assert.IsTrue(registry.TotalCount > 0);
        Assert.IsTrue(registry.All.Any(r => r.RuleId == "L001"));
    }

    [TestMethod]
    public void RuleContext_Controls_ReturnsReadOnlyList()
    {
        var controls = new System.Collections.Generic.List<ControlRect>();
        var context = new RuleContext(controls, new Size(100, 100));
        Assert.IsInstanceOfType(context.Controls, typeof(IReadOnlyList<ControlRect>));
    }

    [TestMethod]
    public void RuleRegistry_IncludeOnly_UnknownRule_EmptyEnabled()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.IncludeOnly("NONEXISTENT");
        Assert.AreEqual(0, registry.EnabledCount);
    }
}

internal class FailingTestRule : IRule
{
    public string RuleId => "FAIL001";
    public string RuleName => "FailingTest";
    public Severity DefaultSeverity => Severity.Error;
    public bool IsEnabled { get; set; } = true;
    public Severity? OverrideSeverity { get; set; }

    public System.Collections.Generic.IReadOnlyList<LayoutIssue> Check(RuleContext context)
    {
        throw new InvalidOperationException("Intentional failure");
    }
}
