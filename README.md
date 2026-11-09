# WinForms Layout Inspector

[![Build, Test & Layout Check](https://github.com/ProxyBridgeApp/WinFormsLayoutInspector/actions/workflows/ci.yml/badge.svg)](https://github.com/ProxyBridgeApp/WinFormsLayoutInspector/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-blue.svg)](https://dotnet.microsoft.com/download/dotnet/8.0)

Universal headless UI testing framework for .NET that validates layout correctness, accessibility, visual regression, and performance — starting with WinForms, extending to WPF and Avalonia.

## Features

- **Headless validation** — No monitor, no RDP, no Docker required. Runs on CI/CD agents.
- **7 runtime rules** — Overlaps, clipping, gaps, scroll accessibility, auto-size correctness, dock hierarchy, minimum size.
- **5 Roslyn analyzers** — Catch layout bugs at build time (WFL001–WFL005).
- **Roslyn CodeFix** — AST-based automatic fixes with full source rewriting.
- **Accessibility** — 10 WCAG 2.2 rules (color contrast, labels, focus).
- **Visual analysis** — 6 heuristic rules (empty areas, text overflow, alignment, color, clipping, density).
- **Multi-framework** — WinForms, WPF, Avalonia support with unified API.
- **CI/CD-ready** — SARIF, JUnit XML, GitHub Actions, GitLab JSON reporters.
- **CLI tool** — `check`, `fix`, `report`, `init`, `snapshot`, `watch`, `visual`.
- **Configuration** — `.winformslint.json` v2 with profiles, ignores, severity overrides.
- **Plugin system** — Register custom rules via `RegisterFromAssembly`.

## Quick Start

### Install CLI

```bash
dotnet tool install -g WinFormsLayoutInspector.Cli
```

### Check a WinForms Assembly

```bash
winformslint check MyApp.dll
```

### Run All Rules (incl. WPF, Avalonia)

```bash
winformslint scan ./build --format sarif --report-file results.sarif
```

### Auto-Fix Layout Issues

```bash
winformslint fix MyApp.dll --auto
```

### Snapshot & Compare

```bash
winformslint snapshot capture MyApp.dll
winformslint snapshot compare --baseline .winformslint/baselines/
```

## Programmatic API

```csharp
using WinFormsLayoutInspector;

var report = await LayoutChecker.CheckAsync<MyForm>();

if (report.ErrorCount > 0)
{
    Console.WriteLine($"Found {report.ErrorCount} layout issues.");
    foreach (var issue in report.Issues)
        Console.WriteLine($"  [{issue.RuleId}] {issue.Description}");
}
```

## Test Framework Integration

```csharp
[TestClass]
public class MyFormTests
{
    [TestMethod]
    public void MyForm_ShouldHaveNoLayoutErrors()
    {
        LayoutChecker.Check<MyForm>().AssertPass();
    }
}
```

## Configuration

Create `.winformslint.json` in your project root:

```json
{
  "version": "2.0",
  "rules": {
    "L001": { "severity": "error" },
    "L002": { "severity": "warning" },
    "A11y001": { "enabled": false }
  },
  "ignores": {
    "controls": ["toolStrip1", "statusStrip1"],
    "rules": []
  },
  "reporting": {
    "format": "sarif",
    "outputPath": "reports/layout-results.sarif"
  }
}
```

## Projects

| Project | Target | Package | Description |
|---------|--------|---------|-------------|
| `WinFormsLayoutInspector` | `net8.0-windows` | `WinFormsLayoutInspector` | Core library: headless checker, rules, reporters, CodeFix |
| `WinFormsLayoutInspector.Analyzers` | `netstandard2.0` | `WinFormsLayoutInspector.Analyzers` | Roslyn analyzers (WFL001–WFL005) |
| `WinFormsLayoutInspector.Wpf` | `net8.0-windows` | `WinFormsLayoutInspector.Wpf` | WPF inspector and layout rules |
| `WinFormsLayoutInspector.Avalonia` | `net8.0-windows` | `WinFormsLayoutInspector.Avalonia` | Avalonia inspector and layout rules |
| `WinFormsLayoutInspector.Cli` | `net8.0` | `WinFormsLayoutInspector.Cli` | CLI tool (dotnet tool) |

## Rule Reference

### Runtime Rules (L001–L007)

| ID | Name | Severity | Description |
|----|------|----------|-------------|
| L001 | NoOverlaps | Error | Controls must not overlap |
| L002 | NoClipping | Error | Controls must not clip each other |
| L003 | NoGaps | Warning | No unintentional gaps in layout |
| L004 | ScrollAccessible | Warning | Content must be scroll-accessible |
| L005 | AutoSizeCorrect | Warning | AutoSize property must be consistent |
| L006 | DockHierarchy | Warning | Dock hierarchy must be logical |
| L007 | MinimumSize | Warning | Controls must have reasonable minimum sizes |

### Accessibility Rules (A11y001–A11y010)

Based on WCAG 2.2 guidelines. Covers color contrast, labels, focus management, and keyboard navigation.

### Visual Heuristic Rules (VIS001–VIS006)

| ID | Name | Description |
|----|------|-------------|
| VIS001 | EmptyAreaWarning | Large empty areas in UI |
| VIS002 | TextOverflowDetection | Text overflowing control bounds |
| VIS003 | VisualAlignmentIssue | Misaligned controls |
| VIS004 | ColorAnomaly | Unusual color combinations |
| VIS005 | ControlClipping | Visual clipping detection |
| VIS006 | LowVisualDensity | Sparse UI areas |

### Roslyn Analyzers (WFL001–WFL005)

| ID | Name | Description |
|----|------|-------------|
| WFL001 | UnparentedWidth | Width set without parent control |
| WFL002 | AutoSizeConflict | Conflicting AutoSize settings |
| WFL003 | DockConflict | Conflicting Dock settings |
| WFL004 | FixedSizeInFlow | Fixed size in flow layout |
| WFL005 | ManualLocationInFlow | Manual location in flow layout |

## CI/CD Integration

### GitHub Actions

```yaml
- name: Run layout check
  run: winformslint scan ./build --format sarif --report-file layout-results.sarif

- name: Upload SARIF
  uses: github/codeql-action/upload-sarif@v3
  with:
    sarif_file: layout-results.sarif
```

### Docker

```bash
docker build -t winformslint:test .
docker run --rm winformslint:test winformslint check app.dll --format json
```

## Code Coverage

```bash
dotnet test --collect:"XPlat Code Coverage"
```

Coverage reports are generated in `tests/WinFormsLayoutInspector.Tests/coverage/`.

## License

MIT — See [LICENSE](LICENSE) for details.

## Contributing

1. Fork the repository
2. Create a feature branch
3. Add tests for new rules/features
4. Run `dotnet build WinFormsLayoutInspector.slnx` and `dotnet test`
5. Submit a pull request

## Roadmap

See [PLAN.md](PLAN.md) for the full roadmap including Vision LLM Layer 2, plugin system expansion, and multi-framework support.
