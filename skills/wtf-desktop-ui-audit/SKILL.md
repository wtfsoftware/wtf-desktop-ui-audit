---
name: wtf-desktop-ui-audit
description: Use when checking WinForms (or WPF XAML) layouts for overlaps, clipping, gaps, accessibility and minimum-size problems with the wtf-desktop-ui-audit framework or its wtf-desktop-ui-audit CLI — running checks in CI/CD (GitHub Actions/GitLab), gating builds on layout regressions against a baseline, using the LayoutChecker API or test framework, auto-fixing with CodeFix, capturing visual snapshots, or when commands like scan/report-file/dotnet tool install for wtf-desktop-ui-audit are expected but don't exist.
---

# wtf-desktop-ui-audit (wtf-desktop-ui-audit)

Headless layout validation: instantiates real WinForms controls on an STA thread,
walks the control tree, and applies rules — runtime `L00x`/`A11y00x`/`PERF00x`/`VIS00x`
(dll), Roslyn `WFL00x` (build-time analyzers), `WPF00x`, `AVAL00x`.

## Install — it is NOT a dotnet global tool

The CLI targets `net8.0-windows` and cannot be packed as a NuGet dotnet tool (NETSDK1146).
`dotnet tool install -g Wtf.DesktopUiAudit.Cli` **fails — never suggest it.**

```powershell
# CI: download wtf-desktop-ui-audit-<version>-win-x64.zip from GitHub Releases (asset name
# includes the version tag, e.g. wtf-desktop-ui-audit-1.1.0-win-x64.zip), extract, add to PATH.
# From source:
dotnet cli/Wtf.DesktopUiAudit.Cli/bin/Debug/net8.0-windows/Wtf.DesktopUiAudit.Cli.dll check MyApp.dll
```

## Exit codes (the CI trap)

| Command | 0 | 1 |
|---|---|---|
| `check` | no issues at all | **any issue found** (even warnings) |
| `check --baseline <p>` | no issues ADDED vs baseline (first run captures it) | issues were added |
| `check-wpf` | no errors | any **Error**-severity issue |
| `diff <before> <after>` | no issues added | issues were added |

Baseline-gated pipelines gate directly on `check --baseline` — no `continue-on-error`
juggling needed; the baseline tolerates pre-existing issues and only regressions fail:

```yaml
- name: Layout gate
  run: wtf-desktop-ui-audit check bin/Release/net8.0-windows/MyApp.dll --baseline .layoutguard/baseline.json
```

A `"baseline"` key in `.layoutguard.json` makes a plain `check` gate the same way.
After fixing errors, review the printed diff, then re-take with `--update-baseline --note "<why>"` (journaled to `baseline.log`)
(full-assembly runs only). `check` exits 1 with 1 instead of gating when you want a
raw run; use `diff <before> <after>` for standalone two-file comparisons (SARIF
uploads still work: `--format sarif --output x.sarif` + codeql action).
Requires a `windows-latest` runner (real controls, WPF/WinForms).

## Commands (all verified; there is NO `scan`, NO `--report-file` — it's `--output`)

| Command | What it does |
|---|---|
| `check <dll> [--format console\|json\|html\|sarif\|junit\|github-actions\|gitlab] [--output p] [--visual] [--baseline p] [--update-baseline] [--note t]` | check every public Form in the assembly; `--baseline` gates on ADDED issues; `json` carries the agent-contract v1 block |
| `check-wpf <xaml> [--format console\|summary\|json\|sarif] [--exclude-rules <ids>] [--no-tab-expansion]` | parse XAML (STA; `x:Class`/event handlers stripped automatically) and run WPF rules |
| `diff <before> <after>` \| `diff --against <baseline> <current>` | issue-level diff, input JSON or SARIF (auto-detected by content), keyed by RuleId+ControlName (multiset) |
| `trend [--runs N]` | history table from `.layoutguard/metrics.json` |
| `fix <file.cs\|dir> [--diff\|--apply\|--dry-run]` | Roslyn CodeFix for WFL001–WFL005, UX001, A11y009 on **source files**; `--diff` previews a unified diff and never writes, `--apply` writes |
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
(`Wtf.DesktopUiAudit.Analyzers`) — reference it and WFL001–WFL005 fire at build time.

## Common mistakes

- Suggesting `dotnet tool install` or `scan` — neither exists.
- Using `--report-file` — the flag is `--output`.
- Hand-rolling check + `continue-on-error` + `diff` for a baseline gate — `check --baseline`
  is the gate; `--update-baseline --note "<why>"` re-takes it after fixes.
- Diffing SARIF produced by another tool — `SarifReporter.Parse` round-trips *this*
  tool's SARIF; other producers may not map annotations back to control names.
- Reading WPF control state from a foreign thread — thread affinity; the inspectors
  already run on the owning dispatcher, don't wrap them in your own STA hop.
