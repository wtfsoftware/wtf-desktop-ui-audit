using System.Text.Json;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.Reporters;

namespace WinFormsLayoutInspector.Cli;

/// <summary>
/// Tracks layout check results over time and writes them to a metrics file.
/// Supports trend analysis for CI/CD pipelines.
/// </summary>
static class TrendReporter
{
    private static string MetricsPath => Path.Combine(
        Path.GetDirectoryName(LintConfig.Discover(Directory.GetCurrentDirectory())) ?? Directory.GetCurrentDirectory(),
        ".winformslint", "metrics.json");

    /// <summary>
    /// Records one check run's summary to <c>metrics.json</c> as a single
    /// entry containing error/warning/info counts, form name, and timestamp.
    /// Appends to the existing JSON array or creates the file if it does not exist.
    /// </summary>
    public static void RecordRun(LayoutReport report, string formName, int renderTimeMs = 0)
    {
        var dir = Path.GetDirectoryName(MetricsPath);
        if (dir != null && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        var entry = new
        {
            timestamp = DateTime.UtcNow.ToString("o"),
            form = formName,
            errors = report.ErrorCount,
            warnings = report.WarningCount,
            info = report.InfoCount,
            total = report.TotalCount,
            controls = report.Controls?.Count ?? 0,
            renderTimeMs = renderTimeMs
        };

        string json;
        if (File.Exists(MetricsPath))
        {
            var existing = File.ReadAllText(MetricsPath);
            try
            {
                var existingList = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(existing);
                if (existingList != null)
                {
                    var entryDict = new Dictionary<string, object>
                    {
                        { "timestamp", entry.timestamp },
                        { "form", entry.form },
                        { "errors", entry.errors },
                        { "warnings", entry.warnings },
                        { "info", entry.info },
                        { "total", entry.total },
                        { "controls", entry.controls },
                        { "renderTimeMs", entry.renderTimeMs }
                    };
                    existingList.Add(entryDict);
                    json = JsonSerializer.Serialize(existingList, new JsonSerializerOptions { WriteIndented = false });
                }
                else
                {
                    json = $"[{JsonSerializer.Serialize(entry)}]";
                }
            }
            catch
            {
                json = $"[{JsonSerializer.Serialize(entry)}]";
            }
        }
        else
        {
            json = $"[{JsonSerializer.Serialize(entry)}]";
        }

        File.WriteAllText(MetricsPath, json);
    }

    /// <summary>
    /// Prints the last <paramref name="last"/> runs from <c>metrics.json</c>
    /// as a formatted table. Returns silently if no trend data exists.
    /// </summary>
    public static void ShowTrend(int last = 5)
    {
        if (!File.Exists(MetricsPath))
        {
            Console.WriteLine("No trend data found. Run 'winformslint check' or 'scan' first.");
            return;
        }

        var json = File.ReadAllText(MetricsPath);
        using var doc = JsonDocument.Parse(json);
        var runs = doc.RootElement.EnumerateArray().ToList();
        var recent = runs.Count > last ? runs.GetRange(runs.Count - last, last) : runs;

        if (recent.Count == 0)
        {
            Console.WriteLine("No runs recorded.");
            return;
        }

        Console.WriteLine("Trend (last " + recent.Count + " runs):");
        Console.WriteLine(new string('=', 60));
        Console.WriteLine("  {0,-15} {1,6} {2,9} {3,7} {4,12}", "Form", "Errors", "Warnings", "Total", "Time");
        Console.WriteLine(new string('-', 60));

        foreach (var run in recent)
        {
            var form = run.TryGetProperty("form", out var f) ? f.GetString() ?? "?" : "?";
            var errors = run.TryGetProperty("errors", out var e) ? e.GetInt32().ToString() : "0";
            var warnings = run.TryGetProperty("warnings", out var w) ? w.GetInt32().ToString() : "0";
            var total = run.TryGetProperty("total", out var t) ? t.GetInt32().ToString() : "0";
            Console.WriteLine($"  {form,-15} {errors,6} {warnings,9} {total,7}");
        }

        Console.WriteLine(new string('=', 60));
    }
}
