using System.Linq;
using Wtf.DesktopUiAudit;
using Wtf.DesktopUiAudit.Rules;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// Tests for LayoutChecker.ApplyProfileConfig — the shared profile application used by
/// the "default" config profile and by the CLI --profile flag for named profiles.
/// </summary>
[TestClass]
public class ApplyProfileConfigTests
{
    private static RuleRegistry MakeRegistry()
    {
        var registry = new RuleRegistry();
        registry.RegisterFromAssembly(typeof(IRule).Assembly);
        return registry;
    }

    [TestMethod]
    public void ApplyProfileConfig_SeverityOverride_AppliesToAllRules()
    {
        var registry = MakeRegistry();
        LayoutChecker.ApplyProfileConfig(registry, new ProfileConfig { SeverityOverride = "error" });
        Assert.IsTrue(registry.All.Count > 0);
        Assert.IsTrue(registry.All.All(r => r.OverrideSeverity == Severity.Error));
    }

    [TestMethod]
    public void ApplyProfileConfig_InvalidSeverity_DefaultsToWarning()
    {
        var registry = MakeRegistry();
        LayoutChecker.ApplyProfileConfig(registry, new ProfileConfig { SeverityOverride = "banana" });
        Assert.IsTrue(registry.All.All(r => r.OverrideSeverity == Severity.Warning));
    }

    [TestMethod]
    public void ApplyProfileConfig_IncludeRules_KeepsOnlyMatching()
    {
        var registry = MakeRegistry();
        LayoutChecker.ApplyProfileConfig(registry, new ProfileConfig { IncludeRules = new() { "L00*" } });
        Assert.IsTrue(registry.Enabled.Count > 0);
        Assert.IsTrue(registry.Enabled.All(r => r.RuleId.StartsWith("L00")));
    }

    [TestMethod]
    public void ApplyProfileConfig_ExcludeRules_RemovesMatching()
    {
        var registry = MakeRegistry();
        LayoutChecker.ApplyProfileConfig(registry, new ProfileConfig { ExcludeRules = new() { "PERF*" } });
        Assert.IsTrue(registry.Enabled.All(r => !r.RuleId.StartsWith("PERF")));
        Assert.IsTrue(registry.Enabled.Any(r => r.RuleId.StartsWith("L00")));
    }

    [TestMethod]
    public void ApplyProfileConfig_EmptyProfile_LeavesRegistryUntouched()
    {
        var registry = MakeRegistry();
        var before = registry.Enabled.Count;
        LayoutChecker.ApplyProfileConfig(registry, new ProfileConfig());
        Assert.AreEqual(before, registry.Enabled.Count);
        Assert.IsTrue(registry.All.All(r => r.OverrideSeverity == null));
    }
}
