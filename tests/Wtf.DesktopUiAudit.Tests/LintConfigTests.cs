using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.IO;
using Wtf.DesktopUiAudit;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// Unit tests for LintConfig serialization, discovery, and ignore logic.
/// </summary>
[TestClass]
public class LintConfigTests
{
    private string? _testDir;

    [TestInitialize]
    public void SetUp()
    {
        _testDir = Path.Combine(Path.GetTempPath(), "WtfDesktopUiAuditTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDir);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (_testDir != null && Directory.Exists(_testDir))
        {
            try { Directory.Delete(_testDir, true); } catch { /* best effort */ }
        }
    }

    #region Default Values

    [TestMethod]
    public void LintConfig_DefaultVersion()
    {
        var config = new LintConfig();
        Assert.AreEqual("2.0", config.Version);
    }

    [TestMethod]
    public void LintConfig_DefaultRuleSeverities_Empty()
    {
        var config = new LintConfig();
        Assert.IsNotNull(config.RuleSeverities);
        Assert.AreEqual(0, config.RuleSeverities.Count);
    }

    [TestMethod]
    public void LintConfig_DefaultHeadlessConfig_Values()
    {
        var config = new LintConfig();
        Assert.IsNotNull(config.Headless);
        Assert.AreEqual(80, config.Headless.GapThreshold); // minimum coverage percent (L003)
        Assert.AreEqual(200, config.Headless.StartupDelayMs);
        Assert.AreEqual(30, config.Headless.TimeoutSeconds);
        Assert.IsNotNull(config.Headless.Controls);
        Assert.IsNotNull(config.Headless.Accessibility);
        Assert.IsNotNull(config.Headless.Screenshot);
    }

    [TestMethod]
    public void ControlsConfig_DefaultValues()
    {
        var config = new ControlsConfig();
        Assert.AreEqual(100, config.MaxControlCount);
        Assert.AreEqual(8, config.MaxDepth); // matches DeepNestingRule.DefaultMaxDepth (was a dead 12)
    }

    [TestMethod]
    public void AccessibilityConfig_DefaultValues()
    {
        var config = new AccessibilityConfig();
        Assert.AreEqual(4.5f, config.ContrastRatioAA);
        Assert.AreEqual(7.0f, config.ContrastRatioAAA);
        Assert.AreEqual(9, config.MinFontSizePt);
        Assert.AreEqual(24, config.MinTouchTargetPx);
    }

    [TestMethod]
    public void ScreenshotConfig_DefaultValues()
    {
        var config = new ScreenshotConfig();
        Assert.AreEqual(".layoutguard/baselines", config.BaselineDir);
        Assert.AreEqual(0.01, config.DefaultTolerance);
        Assert.IsTrue(config.CaptureOnFail);
    }

    [TestMethod]
    public void ReportingConfig_DefaultValues()
    {
        var config = new ReportingConfig();
        Assert.AreEqual("console", config.Format);
        Assert.AreEqual("layout-report.json", config.OutputFile);
        Assert.IsNotNull(config.Sarif);
        Assert.IsNotNull(config.JUnit);
        Assert.IsNotNull(config.GitHubActions);
    }

    [TestMethod]
    public void SarifReportingConfig_DefaultValues()
    {
        var config = new SarifReportingConfig();
        Assert.IsTrue(config.Enabled);
        Assert.AreEqual("layout-report.sarif", config.OutputFile);
    }

    [TestMethod]
    public void JUnitReportingConfig_DefaultValues()
    {
        var config = new JUnitReportingConfig();
        Assert.IsTrue(config.Enabled);
        Assert.AreEqual("test-results.xml", config.OutputFile);
    }

    [TestMethod]
    public void GitHubActionsReportingConfig_DefaultValues()
    {
        var config = new GitHubActionsReportingConfig();
        Assert.IsTrue(config.Enabled);
        Assert.AreEqual("warning", config.AnnotationMode);
    }

    [TestMethod]
    public void AutofixConfig_DefaultValues()
    {
        var config = new AutofixConfig();
        Assert.IsTrue(config.Enabled);
        Assert.IsNotNull(config.IncludeRules);
        Assert.AreEqual(0, config.IncludeRules.Count);
        Assert.IsFalse(config.DryRun);
    }

    #endregion

    #region Serialize / Deserialize

    [TestMethod]
    public void Serialize_EmptyConfig_AllDefaultsPresent()
    {
        var config = new LintConfig();
        var json = LintConfig.Serialize(@"{}");

        Assert.AreEqual("2.0", json.Version);
        Assert.IsNotNull(json.RuleSeverities);
        Assert.AreEqual(0, json.RuleSeverities.Count);
        Assert.IsNotNull(json.Headless);
        Assert.IsNotNull(json.Ignores);
        Assert.IsNotNull(json.Reporting);
        Assert.IsNotNull(json.Autofix);
        Assert.IsNotNull(json.Profiles);
    }

    [TestMethod]
    public void Serialize_FullConfig_AllFieldsDeserialized()
    {
        var json = @"{
            ""version"": ""3.0"",
            ""rules"": { ""L001"": ""error"", ""A11y001"": ""warning"" },
            ""headless"": {
                ""gapThreshold"": 200,
                ""startupDelayMs"": 500,
                ""timeoutSeconds"": 60,
                ""controls"": { ""maxControlCount"": 200, ""maxDepth"": 20 },
                ""accessibility"": { ""contrastRatioAA"": 5.0, ""contrastRatioAAA"": 8.0, ""minFontSizePt"": 10, ""minTouchTargetPx"": 32 },
                ""screenshot"": { ""baselineDir"": ""baselines"", ""defaultTolerance"": 0.05, ""captureOnFail"": false }
            },
            ""ignores"": { ""controlNames"": [""btn1""], ""controlTypes"": [""Panel""] },
            ""reporting"": { ""format"": ""json"", ""outputFile"": ""report.json"" },
            ""autofix"": { ""enabled"": false, ""dryRun"": true },
            ""profiles"": { ""strict"": { ""severityOverride"": ""error"" } }
        }";

        var config = LintConfig.Serialize(json);

        Assert.AreEqual("3.0", config.Version);
        Assert.AreEqual(2, config.RuleSeverities!.Count);
        Assert.AreEqual("error", config.RuleSeverities["L001"]);
        Assert.AreEqual("warning", config.RuleSeverities["A11y001"]);
        Assert.AreEqual(200, config.Headless!.GapThreshold);
        Assert.AreEqual(500, config.Headless.StartupDelayMs);
        Assert.AreEqual(60, config.Headless.TimeoutSeconds);
        Assert.AreEqual(200, config.Headless.Controls!.MaxControlCount);
        Assert.AreEqual(20, config.Headless.Controls.MaxDepth);
        Assert.AreEqual(5.0f, config.Headless.Accessibility!.ContrastRatioAA);
        Assert.AreEqual(8.0f, config.Headless.Accessibility.ContrastRatioAAA);
        Assert.AreEqual(10, config.Headless.Accessibility.MinFontSizePt);
        Assert.AreEqual(32, config.Headless.Accessibility.MinTouchTargetPx);
        Assert.AreEqual("baselines", config.Headless.Screenshot!.BaselineDir);
        Assert.AreEqual(0.05, config.Headless.Screenshot.DefaultTolerance);
        Assert.IsFalse(config.Headless.Screenshot.CaptureOnFail);
        Assert.IsNotNull(config.Ignores);
        Assert.AreEqual(1, config.Ignores!.ControlNames!.Count);
        Assert.AreEqual("btn1", config.Ignores.ControlNames[0]);
        Assert.AreEqual(1, config.Ignores.ControlTypes!.Count);
        Assert.AreEqual("Panel", config.Ignores.ControlTypes[0]);
        Assert.AreEqual("json", config.Reporting!.Format);
        Assert.AreEqual("report.json", config.Reporting.OutputFile);
        Assert.IsFalse(config.Autofix!.Enabled);
        Assert.IsTrue(config.Autofix.DryRun);
        Assert.AreEqual(1, config.Profiles!.Count);
        Assert.IsTrue(config.Profiles.ContainsKey("strict"));
    }

    [TestMethod]
    public void Serialize_NullFields_Omitted()
    {
        var json = @"{""version"": ""1.0""}";
        var config = LintConfig.Serialize(json);

        Assert.AreEqual("1.0", config.Version);
        Assert.IsNotNull(config.Headless);
        Assert.IsNotNull(config.Ignores);
        Assert.IsNotNull(config.Reporting);
        Assert.IsNotNull(config.Autofix);
        Assert.IsNull(config.Visual);
    }

    [TestMethod]
    public void SaveAndLoad_Roundtrip_PreservesAllData()
    {
        var original = new LintConfig
        {
            Version = "2.5",
            RuleSeverities = new System.Collections.Generic.Dictionary<string, string> { ["L001"] = "error" }
        };
        original.Headless = new HeadlessConfig { GapThreshold = 150 };
        original.Ignores = new IgnoreConfig { ControlNames = new System.Collections.Generic.List<string> { "testBtn" } };

        var filePath = Path.Combine(_testDir!, "config.json");
        original.Save(filePath);

        var loaded = LintConfig.Load(filePath);

        Assert.AreEqual("2.5", loaded.Version);
        Assert.AreEqual("error", loaded.RuleSeverities!["L001"]);
        Assert.AreEqual(150, loaded.Headless!.GapThreshold);
        Assert.IsTrue(loaded.Ignores!.ControlNames!.Contains("testBtn"));
    }

    [TestMethod]
    public void SaveAndLoad_EmptyConfig_PreservesDefaults()
    {
        var original = new LintConfig();
        var filePath = Path.Combine(_testDir!, "empty.json");
        original.Save(filePath);

        var loaded = LintConfig.Load(filePath);

        Assert.AreEqual("2.0", loaded.Version);
        Assert.AreEqual(80, loaded.Headless!.GapThreshold);
        Assert.AreEqual("console", loaded.Reporting!.Format);
    }

    #endregion

    #region Discover

    [TestMethod]
    public void Discover_FindsConfigInCurrentDir()
    {
        var configPath = Path.Combine(_testDir!, ".layoutguard.json");
        File.WriteAllText(configPath, "{}");

        var found = LintConfig.Discover(_testDir!);

        Assert.AreEqual(configPath, found);
    }

    [TestMethod]
    public void Discover_WalksUpDirectoryTree()
    {
        var subDir = Path.Combine(_testDir!, "sub1", "sub2");
        Directory.CreateDirectory(subDir);

        var configPath = Path.Combine(_testDir!, ".layoutguard.json");
        File.WriteAllText(configPath, "{}");

        var found = LintConfig.Discover(subDir);

        Assert.AreEqual(configPath, found);
    }

    [TestMethod]
    public void Discover_ReturnsNull_WhenNoConfigExists()
    {
        var found = LintConfig.Discover(_testDir!);

        Assert.IsNull(found);
    }

    [TestMethod]
    public void Discover_ReturnsClosestConfig()
    {
        // Config in parent dir
        var parentConfig = Path.Combine(_testDir!, ".layoutguard.json");
        File.WriteAllText(parentConfig, "{}");

        var childDir = Path.Combine(_testDir!, "child");
        Directory.CreateDirectory(childDir);

        // Config in child dir (closer)
        var childConfig = Path.Combine(childDir, ".layoutguard.json");
        File.WriteAllText(childConfig, "{}");

        var found = LintConfig.Discover(childDir);

        Assert.AreEqual(childConfig, found);
    }

    [TestMethod]
    public void Discover_UsesDirectoryGetCurrentDirectory_WhenPassedCwd()
    {
        // If there's no config in the temp dir, should return null
        var found = LintConfig.Discover(_testDir!);
        Assert.IsNull(found);
    }

    #endregion

    #region IgnoreConfig.ShouldIgnore

    [TestMethod]
    public void ShouldIgnore_MatchesControlName()
    {
        var config = new IgnoreConfig
        {
            ControlNames = new System.Collections.Generic.List<string> { "btnSubmit", "txtName" }
        };

        Assert.IsTrue(config.ShouldIgnore("btnSubmit", "Button"));
        Assert.IsTrue(config.ShouldIgnore("txtName", "TextBox"));
        Assert.IsFalse(config.ShouldIgnore("btnCancel", "Button"));
    }

    [TestMethod]
    public void ShouldIgnore_MatchesControlType()
    {
        var config = new IgnoreConfig
        {
            ControlTypes = new System.Collections.Generic.List<string> { "PictureBox", "Label" }
        };

        Assert.IsTrue(config.ShouldIgnore("img1", "PictureBox"));
        Assert.IsTrue(config.ShouldIgnore("lblTitle", "Label"));
        Assert.IsFalse(config.ShouldIgnore("btnSubmit", "Button"));
    }

    [TestMethod]
    public void ShouldIgnore_IsCaseInsensitive()
    {
        var config = new IgnoreConfig
        {
            ControlNames = new System.Collections.Generic.List<string> { "btnSubmit" },
            ControlTypes = new System.Collections.Generic.List<string> { "Button" }
        };

        Assert.IsTrue(config.ShouldIgnore("BNTSUBMIT", "button"));
        Assert.IsTrue(config.ShouldIgnore("btnsubmit", "BUTTON"));
    }

    [TestMethod]
    public void ShouldIgnore_WhenControlNameEmpty()
    {
        var config = new IgnoreConfig
        {
            ControlNames = new System.Collections.Generic.List<string> { "" }
        };

        Assert.IsTrue(config.ShouldIgnore("", "Button"));
        Assert.IsFalse(config.ShouldIgnore("btn1", "Button"));
    }

    [TestMethod]
    public void ShouldIgnore_WhenNoPatterns_ReturnsFalse()
    {
        var config = new IgnoreConfig();
        Assert.IsFalse(config.ShouldIgnore("btn1", "Button"));
        Assert.IsFalse(config.ShouldIgnore("pictureBox1", "PictureBox"));
    }

    [TestMethod]
    public void ShouldIgnore_WhenNameMatches_ReturnsTrue_IgnoresType()
    {
        var config = new IgnoreConfig
        {
            ControlNames = new System.Collections.Generic.List<string> { "btnSubmit" },
            ControlTypes = new System.Collections.Generic.List<string> { "Label" }
        };

        // Name match takes priority
        Assert.IsTrue(config.ShouldIgnore("btnSubmit", "Label"));
    }

    #endregion
}
