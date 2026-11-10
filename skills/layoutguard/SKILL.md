---
name: layoutguard
description: Use when checking WinForms (or WPF XAML) layouts for overlaps, clipping, gaps, accessibility and minimum-size problems with the LayoutGuard framework or its layoutguard CLI — running checks in CI/CD (GitHub Actions/GitLab), gating builds on layout regressions against a baseline, using the LayoutChecker API or test framework, auto-fixing with CodeFix, capturing visual snapshots, or when commands like scan/report-file/dotnet tool install for layoutguard are expected but don't exist.
---

# LayoutGuard (layoutguard)

Headless layout validation: instantiates real WinForms controls on an STA thread,
walks the control tree, and applies rules — runtime `L00x`/`A11y00x`/`PERF00x`/`VIS00x`
(dll), Roslyn `WFL00x` (build-time analyzers), `WPF00x`, `AVAL00x`.

## Install — it is NOT a dotnet global tool

The CLI targets `net8.0-windows` and cannot be packed as a NuGet dotnet tool (NETSDK1146).
`dotnet tool install -g LayoutGuard.Cli` **fails — never suggest it.**

```powershell
# CI: download layoutguard-<version>-win-x64.zip from GitHub Releases (asset name
# includes the version tag, e.g. layoutguard-1.1.0-win-x64.zip), extract, add to PATH.
# From source:
dotnet cli/LayoutGuard.Cli/bin/Debug/net8.0-windows/LayoutGuard.Cli.dll check MyApp.dll
```

## Exit codes (the CI trap)

| Command | 0 | 1 |
|---|---|---|
| `check` | no issues at all | **any issue found** (even warnings) |
| `check-wpf` | no errors | any **Error**-severity issue |
| `diff <before> <after>` | no issues added | issues were added |

Because `check` exits 1 on pre-existing issues, a baseline-gated pipeline must let
`check` pass and gate on `diff`:

```yaml
- name: Layout check
  run: layoutguard check bin/Release/net8.0-windows/MyApp.dll --format sarif --output layout-results.sarif
  continue-on-error: true          # existing issues must not fail here
- uses: github/codeql-action/upload-sarif@v3
  with: { sarif_file: layout-results.sarif }
- name: Fail on regressions
  run: layoutguard diff --against .layoutguard/baseline.sarif layout-results.sarif
```

Requires a `windows-latest` runner (real controls, WPF/WinForms). Commit the baseline
before enabling the diff step — a missing baseline file is an error, not an empty diff.

## Commands (all verified; there is NO `scan`, NO `--report-file` — it's `--output`)

| Command | What it does |
|---|---|
| `check <dll> [--format console\|json\|html\|sarif\|junit\|github-actions\|gitlab] [--output p] [--visual]` | check every public Form in the assembly |
| `check-wpf <xaml> [--format console\|summary\|json\|sarif] [--exclude-rules <ids>] [--no-tab-expansion]` | parse XAML (STA; `x:Class`/event handlers stripped automatically) and run WPF rules |
| `diff <before> <after>` \| `diff --against <baseline> <current>` | issue-level diff, input JSON or SARIF (auto-detected by content), keyed by RuleId+ControlName (multiset) |
| `trend [--runs N]` | history table from `.layoutguard/metrics.json` |
| `fix <file.cs\|dir> [--dry-run]` | Roslyn CodeFix for WFL001–WFL005, UX001, A11y009 on **source files** |
| `report <json> --output <html>` | HTML report from a saved JSON report |
| `snapshot capture\|compare\|update <name> <dll>` | pixel baselines in `.layoutguard/baselines` |
| `init` / `rules` / `profiles` / `doctor` / `schema` / `--version` | config, rule list, diagnostics |

`check` auto-appends a per-form record (errors/warnings/controls/renderTimeMs) to
`.layoutguard/metrics.json` (next to `.layoutguard.json` if found, else cwd) —
that is what `trend` reads. No flag needed to enable it.

## Programmatic API

```csharp
var report = LayoutChecker.Check<MyForm>();      // or await CheckAsync<T>()
report.AssertPass();                             // throws on Error/Warning
foreach (var i in report.Issues)
    Console.WriteLine($"[{i.RuleId}] {i.Detail}");   // property is Detail, not Description
```

Never call `LayoutChecker.Check()` from an existing STA thread — it spawns its own
message loop. The generic `Check<T>()` needs a public parameterless-ctor Form subclass.

## Configuration — `.layoutguard.json`

```json
{ "version": "2.0",
  "rules": { "L001": { "severity": "error" }, "A11y001": { "enabled": false } },
  "ignores": { "controls": ["statusStrip1"] } }
```

Discovered upward from cwd. Analyzers ship as a NuGet package
(`LayoutGuard.Analyzers`) — reference it and WFL001–WFL005 fire at build time.

## Common mistakes

- Suggesting `dotnet tool install` or `scan` — neither exists.
- Using `--report-file` — the flag is `--output`.
- Letting `check` fail the job when a baseline gate is used — add `continue-on-error`
  on check, gate on `diff`.
- Diffing SARIF produced by another tool — `SarifReporter.Parse` round-trips *this*
  tool's SARIF; other producers may not map annotations back to control names.
- Reading WPF control state from a foreign thread — thread affinity; the inspectors
  already run on the owning dispatcher, don't wrap them in your own STA hop.
