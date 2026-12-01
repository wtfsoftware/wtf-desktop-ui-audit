# wtf-desktop-ui-audit

[![Build, Test & Layout Check](https://github.com/wtfsoftware/wtf-desktop-ui-audit/actions/workflows/ci.yml/badge.svg)](https://github.com/wtfsoftware/wtf-desktop-ui-audit/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-blue.svg)](https://dotnet.microsoft.com/download/dotnet/8.0)

Universal headless UI testing framework for .NET that validates layout correctness, accessibility, visual regression, and performance — starting with WinForms, extending to WPF and Avalonia. Web UIs are gated by its sibling [wtf-web-ui-audit](https://github.com/wtfsoftware/wtf-web-ui-audit); both report the same way, for the same kind of gate.

## Features

- **Headless validation** — No monitor, no RDP, no Docker required. Runs on CI/CD agents.
- **7 runtime rules** — Overlaps, clipping, gaps, scroll accessibility, auto-size correctness, dock hierarchy, minimum size.
- **6 Roslyn analyzers** — Catch layout bugs at build time (WFL001–WFL006).
- **Roslyn CodeFix** — AST-based automatic fixes with full source rewriting.
- **Accessibility** — 10 WCAG 2.2 rules (color contrast, labels, focus).
- **Checks every tab** — TabControls are swept page by page; every page is rendered, checked and screenshotted
- **Visual analysis** — 6 heuristic rules (empty areas, text overflow, alignment, color, clipping, density) + `--visual` vision QA: a local VLM (llama.cpp / Ollama) reviews a screenshot of every tab
- **Render matrix** — `--dpi 96,120,144 --font-scale 1.0,1.5` re-renders each form per variant; `--pseudo-locale` / `--rtl` surface localization overflow
- **Multi-framework** — WinForms (GA), WPF and Avalonia (preview) support with unified API; the preview
  frameworks cover the core layout and accessibility rules with a smaller rule set and test surface than WinForms.
- **CI/CD-ready** — SARIF, JUnit XML, GitHub Actions, GitLab JSON reporters, version-stamped reports.
- **CLI tool** — `check`, `fix`, `report`, `init`, `rules`, `profiles`, `snapshot`, `doctor`, `schema`, `check-wpf`, `diff`, `trend`, `mcp`.
- **Configuration** — `.layoutguard.json` v2 with profiles, ignores, severity overrides.
- **Plugin system** — Register custom rules via `RegisterFromAssembly`.

## Quick Start

### Install CLI

The CLI targets `net8.0-windows` (it hosts WinForms), so it is distributed as a
self-contained build from GitHub Releases rather than a NuGet dotnet tool:

```bash
# Option 1: download wtf-desktop-ui-audit-<version>-win-x64.zip from GitHub Releases,
# extract it and add the folder to PATH.

# Option 2: build from source and run the CLI dll directly
dotnet build cli/Wtf.DesktopUiAudit.Cli
dotnet cli/Wtf.DesktopUiAudit.Cli/bin/Debug/net8.0-windows/Wtf.DesktopUiAudit.Cli.dll check MyApp.dll
```

### Check a WinForms Assembly

```bash
wtf-desktop-ui-audit check MyApp.dll
```

### Check with SARIF Output (for CI code scanning)

```bash
wtf-desktop-ui-audit check MyApp.dll --format sarif --output results.sarif
```

### Auto-Fix Layout Issues (source files)

```bash
wtf-desktop-ui-audit fix ./src --diff
wtf-desktop-ui-audit fix Form1.cs
```

Fixable mechanically: WFL001–WFL005, UX001 (TabIndex renumber among siblings),
A11y009 (disabled control `TabStop` flip). Deliberately not auto-fixable: rules whose fix
needs runtime context — e.g. A11y002 (the WinForms label↔control association exists only
as runtime z-order/tab order, not in source).

### Snapshot & Compare

```bash
wtf-desktop-ui-audit snapshot capture MyForm MyApp.dll
wtf-desktop-ui-audit snapshot compare MyForm MyApp.dll
```

Baselines live in `.layoutguard/baselines` under the current directory. Every tab page is
captured too: `MyForm.png` plus `MyForm.<page>.png` per TabPage. Options:
`--baseline-dir <project-root>`, `--tolerance <ratio>`.

### Every Tab, Every Render Variant

`wtf-desktop-ui-audit check` sweeps all TabPages by default — controls are keyed per instance, so
same-named controls on different tabs don't collide. Add a render matrix and optional vision pass:

```bash
wtf-desktop-ui-audit check MyApp.dll --dpi 96,120,144 --font-scale 1.0,1.5
wtf-desktop-ui-audit check MyApp.dll --pseudo-locale --rtl
wtf-desktop-ui-audit check MyApp.dll --visual
wtf-desktop-ui-audit check MyApp.dll --profile ux            # UX conventions + a11y + layout
wtf-desktop-ui-audit check MyApp.dll --fail-on error         # exit 1 only on errors (CI gate)
```

`--fail-on any|warning|error` chooses which severities fail the run; the default (`any`) exits
1 when there is at least one issue, matching earlier versions.

`--visual` is a final pass: it runs only for variants that passed the geometry rules and *adds*
vision findings (tagged with the page, e.g. `[tab:Advanced]`). Every `overlap`/`clipping` finding
is then checked against the measured control rectangles — claims the geometry refutes, and claims
naming a control no visible control matches (names resolve by Name/Text/AccessibleName and by
shared tokens), are dropped (`[Vision] Dropped …`), so a vision model can
never contradict the control tree. The visual layer
is configured in
`.layoutguard.json` under `visual` (see Configuration): `layer: "heuristic"` needs nothing else,
`layer: "vision"` asks a local OpenAI-compatible VLM — the **full** chat-completions URL, e.g.
llama.cpp `http://127.0.0.1:12345/v1/chat/completions` or Ollama `http://127.0.0.1:11434/v1/chat/completions`
— one screenshot per tab page. What the model must satisfy: [docs/VISION-REQUIREMENTS.md](docs/VISION-REQUIREMENTS.md).

## Programmatic API

```csharp
using Wtf.DesktopUiAudit;

var report = await LayoutChecker.CheckAsync<MyForm>();

if (report.ErrorCount > 0)
{
    Console.WriteLine($"Found {report.ErrorCount} layout issues.");
    foreach (var issue in report.Issues)
        Console.WriteLine($"  [{issue.RuleId}] {issue.Detail}");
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

## AI Agents (Agentic Coding)

wtf-desktop-ui-audit plugs into coding agents (OpenCode, Hermes, Claude Code, Cursor):

```bash
wtf-desktop-ui-audit init --agents
```

- Writes a managed `<!-- wtf-desktop-ui-audit:start --> … <!-- wtf-desktop-ui-audit:end -->` instructions
  block into `AGENTS.md` (everything outside the markers is never touched);
- installs the skill (`SKILL.md`, source: `skill/SKILL.md`, shipped with the CLI) into the
  three known project-level skills directories — `.claude/skills/wtf-desktop-ui-audit/`,
  `.opencode/skills/wtf-desktop-ui-audit/`, `.hermes/skills/wtf-desktop-ui-audit/`. Harnesses without skill
  support (Cursor, Codex) still read the AGENTS.md block — it is the universal layer.

The block teaches the loop: build → `check --format summary` (scope with `--form` /
`--changed`) → `fix --diff` → `fix --apply` → `diff` against the baseline report. Everything
an agent consumes is machine-readable: exit codes gated by `--fail-on any|warning|error`,
`--format json|sarif|summary` (json carries the agent-contract v1 block: stable finding
keys, counts, nextActions), `rules` for per-rule prescriptions, `--screenshot`
PNGs for multimodal review.

### MCP server

```bash
wtf-desktop-ui-audit mcp        # stdio JSON-RPC server: check / fix / diff / rules / doctor tools
wtf-desktop-ui-audit init --mcp # register it in .mcp.json (Claude Code standard; prints the
                       # command for OpenCode/Hermes configs)
```

The `fix` tool shows a unified diff and writes nothing unless `apply: true` (the same diff
gate the CLI enforces with `fix --diff`). `check` carries the agent-contract block in
`format: "json"`, and `updateBaseline` requires a `note` — journaled to `baseline.log`.

## Configuration

Create `.layoutguard.json` in your project root:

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
  },
  "visual": {
    "layer": "vision",
    "vision": {
      "endpoint": "http://127.0.0.1:12345/v1/chat/completions",
      "model": "qwen2.5vl:7b"
    }
  },
  "suppress": [
    { "rule": "A11y002", "form": "MainForm", "control": "iconToolBar", "why": "icons are self-explanatory here" }
  ]
}
```

`suppress` entries hide issues whose rule id matches (globs allowed), optionally narrowed by
`form` (Form type name) and `control` (control name); `why` is documentation for humans.
Suppressed issues never reach reports, baselines or the exit code — use it for accepted
noise; `--exclude-rules` is the same-day equivalent for a single run.

`visual.layer` selects `heuristic` (pixel heuristics, no model) or `vision` (asks the configured
OpenAI-compatible VLM the questions in `visual.vision.questions`, one screenshot per tab page).

Unsure which model to point `visual.vision.model` at? `scripts/vision-bench.ps1` lists the server's
models via `/v1/models`, probes which ones take images, benchmarks them against known screenshots
(one with overlaps/clipping that must be found, a clean one that must return `"issues":[]`) and
recommends the fastest full-quality pick:

```powershell
powershell -File scripts/vision-bench.ps1 -BaseUrl http://127.0.0.1:12345
```

## Projects

| Project | Target | Package | Description |
|---------|--------|---------|-------------|
| `wtf-desktop-ui-audit` | `net8.0-windows` | `wtf-desktop-ui-audit` | Core library: headless checker, rules, reporters, CodeFix |
| `Wtf.DesktopUiAudit.Analyzers` | `netstandard2.0` | `Wtf.DesktopUiAudit.Analyzers` | Roslyn analyzers (WFL001–WFL005) |
| `Wtf.DesktopUiAudit.Wpf` | `net8.0-windows` | `Wtf.DesktopUiAudit.Wpf` | WPF inspector and layout rules |
| `Wtf.DesktopUiAudit.Avalonia` | `net8.0-windows` | `Wtf.DesktopUiAudit.Avalonia` | Avalonia inspector and layout rules |
| `Wtf.DesktopUiAudit.Cli` | `net8.0-windows` | `Wtf.DesktopUiAudit.Cli` | CLI tool (`wtf-desktop-ui-audit`); not packable as a dotnet tool — distributed via GitHub Releases |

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

### UX Convention Rules (UX001–UX009)

Objectively checkable desktop conventions — no vision, no scoring:

| ID | Name | Severity | Description |
|----|------|----------|-------------|
| UX001 | TabIndexDuplicates | Warning | Tabbable siblings share a TabIndex |
| UX002 | MnemonicDuplicates | Warning | Same Alt+key twice in one container |
| UX003 | InteractiveTabStopOff | Warning | Visible input excluded from the tab chain |
| UX004 | DialogDefaultButtons | Warning | OK/Cancel buttons without AcceptButton/CancelButton |
| UX005 | DialogButtonPlacement | Warning | Dialog buttons off the Windows convention |
| UX006 | FontFamilyMixing | Warning | Siblings of one type mix font families |
| UX007 | FontSizeOutlier | Info | Font size deviates > 1 pt from siblings |
| UX008 | EmptyGroupBox | Info | GroupBox without visible children |
| UX009 | LabelFarFromInput | Info | Nearest Label > 60 px from the input |

### Visual Heuristic Rules (VIS001–VIS006, VIS009)

| ID | Name | Description |
|----|------|-------------|
| VIS001 | EmptyAreaWarning | Large empty areas in UI |
| VIS002 | TextOverflowDetection | Text overflowing control bounds |
| VIS003 | VisualAlignmentIssue | Misaligned controls |
| VIS004 | ColorAnomaly | Unusual color combinations |
| VIS005 | ControlClipping | Visual clipping detection |
| VIS006 | LowVisualDensity | Sparse UI areas |
| VIS009 | TextTruncated | OCR proves text is cut at the control edge |

### Roslyn Analyzers (WFL001–WFL005)

| ID | Name | Description |
|----|------|-------------|
| WFL001 | UnparentedWidth | Width set without parent control |
| WFL002 | AutoSizeConflict | Conflicting AutoSize settings |
| WFL003 | DockConflict | Conflicting Dock settings |
| WFL004 | FixedSizeInFlow | Fixed size in flow layout |
| WFL005 | ManualLocationInFlow | Manual location in flow layout |

## CI/CD Integration

### GitHub Action (one step, PR regression comment)

The repo ships a composite action (root [`action.yml`](action.yml)) that installs the CLI, builds,
checks, and posts/updates a PR comment comparing against a baseline — only **new** issues fail the job:

```yaml
jobs:
  wtf-desktop-ui-audit:
    runs-on: windows-latest
    permissions:
      contents: read
      pull-requests: write
    steps:
      - uses: actions/checkout@v4
      - uses: wtfsoftware/wtf-desktop-ui-audit@v2.0.0  # this repository
        with:
          target: ./bin/Release/net8.0-windows/MyApp.dll
          build-command: dotnet build -c Release
          baseline: .layoutguard/baseline.sarif   # commit it; promote from artifacts on merge
```

### Manual workflow

```yaml
- name: Run layout check
  run: wtf-desktop-ui-audit check ./build/MyApp.dll --format sarif --output layout-results.sarif

- name: Upload SARIF
  uses: github/codeql-action/upload-sarif@v3
  with:
    sarif_file: layout-results.sarif

- name: Fail on regressions
  run: wtf-desktop-ui-audit diff --against .layoutguard/baseline.sarif layout-results.sarif
```

`--format github-actions` prints `::error::`/`::warning::` annotations inline instead (write them to
`$GITHUB_STEP_SUMMARY` with `--output`); `--format gitlab` writes a `gl-code-quality-report.json`.

### Reports and exit codes

Exit codes: `0` — no issues at the gating severity; `1` — issues found, or the command could not
run. `--fail-on any|warning|error` picks the gate (default `any`); `diff` exits `1` only for issues
added against the baseline.

Formats: `console`, `summary`, `json`, `html`, `sarif`, `junit`, `github-actions`, `gitlab`.
Machine-readable reports carry the identity of the tool that wrote them — `tool` and `toolVersion`
in `report.json`, `tool.driver.name` / `version` / `informationUri` in SARIF, and the tool name in
the GitLab and JUnit outputs — so a stored report can always be traced back to the build that
gated on it.

> AI-assistant users: an agent skill for this framework ships at
> [`skills/wtf-desktop-ui-audit/SKILL.md`](skills/wtf-desktop-ui-audit/SKILL.md) — copy it
> into your agent's skills directory (`~/.claude/skills/`, `~/.opencode/skills/`, …).

### Docker (Windows containers)

Layout checking instantiates real WinForms controls, so the image is a Windows
container — build it with Docker Desktop in Windows-containers mode:

```bash
docker build -t wtf-desktop-ui-audit .
docker run --rm -v C:\path\to\app:C:\app wtf-desktop-ui-audit check C:\app\MyApp.dll --format json
```

## Code Coverage

```bash
dotnet test --collect:"XPlat Code Coverage"
```

Coverage reports are generated in `tests/Wtf.DesktopUiAudit.Tests/coverage/`.

## Versioning and updates

The tool follows semantic versioning: the version is in every project's `<Version>`, in `wtf-desktop-ui-audit --version`, and in every report it writes (see Reports and exit codes). Releases are tagged `vX.Y.Z` on `master` with a GitHub Release carrying the `wtf-desktop-ui-audit-<version>-win-x64.zip` bundle.

Rule sets follow the same rule: a rule added or changed in a minor version can make a previously green project fail — that is the gate working; pin the version if you need reproducibility. Baseline files (`.layoutguard/baselines`, `.layoutguard/baseline.*`) survive upgrades; if a release changes snapshot encoding, the release notes say so.

## License

MIT — See [LICENSE](LICENSE) for details.

## Contributing

1. Fork the repository
2. Create a feature branch
3. Add tests for new rules/features
4. Run `dotnet build Wtf.DesktopUiAudit.slnx` and
   `dotnet test tests/Wtf.DesktopUiAudit.Tests/Wtf.DesktopUiAudit.Tests.csproj`
5. Submit a pull request

## Roadmap

See [PLAN.md](PLAN.md) for the full roadmap including Vision LLM Layer 2, plugin system expansion, and multi-framework support.
