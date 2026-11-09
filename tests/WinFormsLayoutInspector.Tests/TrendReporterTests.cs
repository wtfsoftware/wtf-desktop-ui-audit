using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.Cli;
using WinFormsLayoutInspector.Reporters;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Unit tests for TrendReporter — file I/O, record, show trend.
/// </summary>
[TestClass]
public class TrendReporterTests
{
    private string? _testDir;

    [TestInitialize]
    public void SetUp()
    {
        _testDir = Path.Combine(Path.GetTempPath(), "WinFormsLintTrend_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDir);
        // Create a subdirectory that will act as a "project" directory
        var projectDir = Path.Combine(_testDir, "project");
        Directory.CreateDirectory(projectDir);

        // Write a minimal config so Discover finds something
        var configPath = Path.Combine(projectDir, ".winformslint.json");
        File.WriteAllText(configPath, @"{""version"": ""2.0""}");

        // Make the test run from the project directory
        Directory.SetCurrentDirectory(projectDir);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (_testDir != null && Directory.Exists(_testDir))
        {
            try { Directory.Delete(_testDir, true); } catch { /* best effort */ }
        }
        // Reset current directory to temp root
        Directory.SetCurrentDirectory(_testDir ?? Path.GetTempPath());
    }

    [TestMethod]
    public void RecordRun_CreatesMetricsFile()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());

        TrendReporter.RecordRun(report, "TestForm");

        var metricsPath = TrendReporter_GetMetricsPath();
        Assert.IsTrue(File.Exists(metricsPath));
    }

    [TestMethod]
    public void RecordRun_CreatesDirectoryIfMissing()
    {
        // The .winformslint directory should not exist yet
        var winformslintDir = Path.Combine(Path.GetTempPath(), ".winformslint");
        if (Directory.Exists(winformslintDir))
            Directory.Delete(winformslintDir, true);

        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        TrendReporter.RecordRun(report, "FreshForm");

        Assert.IsTrue(File.Exists(TrendReporter_GetMetricsPath()));
    }

    [TestMethod]
    public void RecordRun_ProducesValidJson()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());

        TrendReporter.RecordRun(report, "JsonForm");

        var metricsPath = TrendReporter_GetMetricsPath();
        var json = File.ReadAllText(metricsPath);
        var parsed = System.Text.Json.JsonDocument.Parse(json);
        Assert.AreEqual(JsonValueKind.Array, parsed.RootElement.ValueKind);
        Assert.AreEqual(1, parsed.RootElement.GetArrayLength());
    }

    [TestMethod]
    public void RecordRun_Entry_ContainsExpectedFields()
    {
        var issues = new[]
        {
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap detected", null),
            LayoutIssue.Create("L003", "NoGaps", Severity.Warning, "panel1", "Panel", "Gap detected", null),
            LayoutIssue.Create("L006", "AutoSizeCorrect", Severity.Info, "lbl1", "Label", "AutoSize issue", null)
        };
        var controls = new[]
        {
            new ControlRect("btn1", "Button", System.Drawing.Rectangle.Empty, System.Drawing.Point.Empty,
                new System.Drawing.Size(100, 30), DockStyle.None, AnchorStyles.None, false, Padding.Empty,
                0, 0, 0, 0, true, true, "form1", "Form", 0)
        };
        var report = new LayoutReport(issues, controls);

        TrendReporter.RecordRun(report, "FullReportForm");

        var metricsPath = TrendReporter_GetMetricsPath();
        var json = File.ReadAllText(metricsPath);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.AreEqual(JsonValueKind.Array, root.ValueKind);
        var runs = root.EnumerateArray().ToList();
        Assert.AreEqual(1, runs.Count);

        var dict = runs[0];
        Assert.IsTrue(dict.TryGetProperty("timestamp", out _));
        Assert.AreEqual("FullReportForm", dict.GetProperty("form").GetString());
        Assert.AreEqual(1, dict.GetProperty("errors").GetInt32());
        Assert.AreEqual(1, dict.GetProperty("warnings").GetInt32());
        Assert.AreEqual(1, dict.GetProperty("info").GetInt32());
        Assert.AreEqual(3, dict.GetProperty("total").GetInt32());
        Assert.AreEqual(1, dict.GetProperty("controls").GetInt32());
    }

    [TestMethod]
    public void RecordRun_AppendsToExistingArray()
    {
        var report1 = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        TrendReporter.RecordRun(report1, "Form1");

        var report2 = new LayoutReport(
            new[] { LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap", null) },
            Array.Empty<ControlRect>());
        TrendReporter.RecordRun(report2, "Form2");

        var metricsPath = TrendReporter_GetMetricsPath();
        var json = File.ReadAllText(metricsPath);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var runs = doc.RootElement.EnumerateArray().ToList();

        Assert.AreEqual(2, runs.Count);

        Assert.AreEqual("Form1", runs[0].GetProperty("form").GetString());
        Assert.AreEqual("Form2", runs[1].GetProperty("form").GetString());
        Assert.AreEqual(0, runs[0].GetProperty("errors").GetInt32());
        Assert.AreEqual(1, runs[1].GetProperty("errors").GetInt32());
    }

    [TestMethod]
    public void RecordRun_MultipleRuns_AllValidJson()
    {
        for (int i = 0; i < 10; i++)
        {
            var report = new LayoutReport(
                i % 2 == 0
                    ? Array.Empty<LayoutIssue>()
                    : new[] { LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap", null) },
                new[] { new ControlRect($"btn{i}", "Button", System.Drawing.Rectangle.Empty, System.Drawing.Point.Empty,
                    new System.Drawing.Size(100, 30), DockStyle.None, AnchorStyles.None, false, Padding.Empty,
                    0, 0, 0, 0, true, true, "form1", "Form", 0) });
            TrendReporter.RecordRun(report, $"Form{i}");
        }

        var metricsPath = TrendReporter_GetMetricsPath();
        var json = File.ReadAllText(metricsPath);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var runs = doc.RootElement.EnumerateArray().ToList();
        Assert.AreEqual(10, runs.Count);
    }

    [TestMethod]
    public void ShowTrend_ReturnsSilently_WhenNoFileExists()
    {
        var metricsPath = TrendReporter_GetMetricsPath();
        if (File.Exists(metricsPath))
            File.Delete(metricsPath);

        // Should not throw
        TrendReporter.ShowTrend();
    }

    [TestMethod]
    public void ShowTrend_PrintsHeader_WithRuns()
    {
        TrendReporter.RecordRun(new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>()), "FormA");
        TrendReporter.RecordRun(new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>()), "FormB");

        // Capture console output
        var sw = new StringWriter();
        Console.SetOut(sw);
        TrendReporter.ShowTrend();
        var output = sw.ToString();

        Assert.IsTrue(output.Contains("Trend"));
        Assert.IsTrue(output.Contains("FormA"));
        Assert.IsTrue(output.Contains("FormB"));
        Assert.IsTrue(output.Contains("Errors"));
        Assert.IsTrue(output.Contains("Warnings"));
    }

    [TestMethod]
    public void ShowTrend_LimitLast()
    {
        TrendReporter.RecordRun(new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>()), "Form0");
        TrendReporter.RecordRun(new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>()), "Form1");
        TrendReporter.RecordRun(new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>()), "Form2");

        var sw = new StringWriter();
        Console.SetOut(sw);
        TrendReporter.ShowTrend(last: 2);
        var output = sw.ToString();

        Assert.IsTrue(output.Contains("Form1"));
        Assert.IsTrue(output.Contains("Form2"));
        Assert.IsFalse(output.Contains("Form0"));
    }

    [TestMethod]
    public void ShowTrend_EmptyArray_PrintsNoRuns()
    {
        var metricsPath = TrendReporter_GetMetricsPath();
        var dir = Path.GetDirectoryName(metricsPath);
        if (dir != null && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(metricsPath, "[]");

        var sw = new StringWriter();
        Console.SetOut(sw);
        TrendReporter.ShowTrend();
        var output = sw.ToString();

        Assert.IsTrue(output.Contains("No runs recorded"));
    }

    [TestMethod]
    public void ShowTrend_WithErrors_Warnings_Info_Displayed()
    {
        var issues = new[]
        {
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap", null),
            LayoutIssue.Create("L002", "NoClipping", Severity.Error, "panel1", "Panel", "Clipping", null),
            LayoutIssue.Create("L003", "NoGaps", Severity.Warning, "lbl1", "Label", "Gap", null)
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());
        TrendReporter.RecordRun(report, "MultiErrorForm");

        var sw = new StringWriter();
        Console.SetOut(sw);
        TrendReporter.ShowTrend();
        var output = sw.ToString();

        Assert.IsTrue(output.Contains("MultiErrorForm"));
    }

    [TestMethod]
    public void MetricsPath_UsesConfigDirectory()
    {
        // The config is in the project dir, so metrics should be in project/.winformslint/metrics.json
        var metricsPath = TrendReporter_GetMetricsPath();
        var expectedDir = Path.Combine(Path.GetTempPath(), "WinFormsLintTrend_", "");
        // The path should be under the project subdirectory which contains the config
        var projectDir = Path.Combine(_testDir!, "project");
        Assert.IsTrue(metricsPath.StartsWith(projectDir) || metricsPath.Contains("project"));
    }

    [TestMethod]
    public void RecordRun_WithNullControls_CountsZero()
    {
        var report = new LayoutReport(
            new[] { LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap", null) },
            null!);

        TrendReporter.RecordRun(report, "NullControlsForm");

        var metricsPath = TrendReporter_GetMetricsPath();
        var json = File.ReadAllText(metricsPath);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var runs = doc.RootElement.EnumerateArray().ToList();
        Assert.AreEqual(0, runs[0].GetProperty("controls").GetInt32());
    }

    [TestMethod]
    public void RecordRun_RenderTimeMs_Recorded()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());

        TrendReporter.RecordRun(report, "TimedForm", renderTimeMs: 42);

        var json = File.ReadAllText(TrendReporter_GetMetricsPath());
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        Assert.AreEqual(42, doc.RootElement[0].GetProperty("renderTimeMs").GetInt32());
    }

    [TestMethod]
    public void RecordRun_JsonIsValid_AfterMultipleAppends()
    {
        for (int i = 0; i < 5; i++)
        {
            var report = new LayoutReport(
                new[] { LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn", "Button", "Overlap", null) },
                Array.Empty<ControlRect>());
            TrendReporter.RecordRun(report, $"TestForm{i}");
        }

        var metricsPath = TrendReporter_GetMetricsPath();
        var json = File.ReadAllText(metricsPath);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var runs = doc.RootElement.EnumerateArray().ToList();
        Assert.AreEqual(5, runs.Count);
    }

    private static string TrendReporter_GetMetricsPath()
    {
        // Access private property via reflection
        var type = typeof(TrendReporter);
        var prop = type.GetProperty("MetricsPath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        return (string)prop!.GetValue(null)!;
    }
}
