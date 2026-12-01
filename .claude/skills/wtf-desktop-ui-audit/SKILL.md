---
name: wtf-desktop-ui-audit
description: Use when checking WinForms (or WPF XAML) layouts for overlaps, clipping, gaps, accessibility, UX conventions, or visual regressions with the wtf-desktop-ui-audit framework or wtf-desktop-ui-audit CLI — running check/fix/diff in a code-edit loop, wiring CI gates, or when commands like wtf-desktop-ui-audit check don't exist or fail.
---

# wtf-desktop-ui-audit

wtf-desktop-ui-audit validates WinForms layout at runtime (it instantiates real Forms headlessly),
WPF XAML statically, and optionally pixels (`--visual`). It ships as a .NET library,
Roslyn analyzers (build-time WFL001–WFL005), and the `wtf-desktop-ui-audit` CLI.

## When to use

- After editing `*Form*.cs`, `*.Designer.cs`, or `*.xaml` in a WinForms/WPF app.
- Before committing layout work: gate with `check --baseline` (only ADDED issues fail).
- When a human asks to "check the layout", "find overlapping controls", "why is text clipped".

When NOT to use: non-layout code changes; apps without compiled output (build first —
runtime checks need a DLL with public Forms and parameterless ctors or a
`public static Form CreateForLayoutCheck()` factory).

## Locate the CLI

`wtf-desktop-ui-audit` comes from GitHub Releases (not a dotnet tool). Try `wtf-desktop-ui-audit` on PATH;
else look for `wtf-desktop-ui-audit.exe` (2.1.1+; older releases: `Wtf.DesktopUiAudit.Cli.exe`) under the repo's `cli/Wtf.DesktopUiAudit.Cli/bin/*/net8.0-windows/`
or a `tools/` folder. If missing, tell the human to install it — do not build the world.

## The loop

```bash
wtf-desktop-ui-audit check <app.dll> --format summary              # quick, grouped by rule
wtf-desktop-ui-audit check <app.dll> --form Login,Settings         # scope to changed forms
wtf-desktop-ui-audit check <app.dll> --changed                     # forms touched in git diff
wtf-desktop-ui-audit check <app.dll> --profile layout --fail-on error   # geometry only, error gate
wtf-desktop-ui-audit check <app.dll> --format json --output report.json # machine-readable
wtf-desktop-ui-audit check-wpf <window.xaml> --format summary      # WPF XAML (x:Class/handlers stripped automatically)
wtf-desktop-ui-audit check <app.dll> --baseline .layoutguard/baseline.json  # gate: exit 1 only on ADDED issues (first run captures)
wtf-desktop-ui-audit check <app.dll> --baseline .layoutguard/baseline.json --update-baseline --note "<why>" # re-take after fixes; show the diff first
wtf-desktop-ui-audit diff <baseline.json> <report.json>            # standalone two-file diff (exit 1 on regressions)
wtf-desktop-ui-audit fix <file.cs|dir> --diff                       # unified diff preview; --apply writes
wtf-desktop-ui-audit fix <file.cs|dir>                             # apply (show the human the diff first)
```

- Exit codes: 0 clean/gate passed, 1 issues or usage error. `--fail-on error` keeps CI
  green over warnings; default fails on any issue.
- `--format json`'s `report.json` also carries an **agent-contract v1** block: stable
  `findingKey` per finding (same sha256 scheme as the web sibling wtf-web-ui-audit),
  normalized `severity`, `fixable`, `counts`, `nextActions`. With `GITHUB_STEP_SUMMARY`
  set, the same table + contract JSON is appended to the CI job summary.
- A re-take (`--update-baseline`) always journals timestamp+note+sha256 to `baseline.log`
  next to the baseline; pass `--note "<why>"` so the justification is reviewable.
- Profiles: `strict`, `relaxed`, `a11y`, `performance`, `layout-only`, `ux`; named profiles
  in `.layoutguard.json`.
- `wtf-desktop-ui-audit rules` — all rule IDs with descriptions (the prescription source);
  `wtf-desktop-ui-audit doctor` — environment problems; `wtf-desktop-ui-audit schema` — config schema URL.

## Render matrix and pixels

```bash
wtf-desktop-ui-audit check app.dll --dpi 96,120,144 --pseudo-locale   # scaling + localization overflow
wtf-desktop-ui-audit check app.dll --screenshot shots/                # PNGs for visual review
wtf-desktop-ui-audit check app.dll --visual                           # OCR/pixel pass (needs "visual" in .layoutguard.json)
wtf-desktop-ui-audit snapshot capture MainForm app.dll                # pixel baselines (.layoutguard/baselines)
wtf-desktop-ui-audit snapshot compare MainForm app.dll --tolerance 0.01
```

`--screenshot` PNGs are readable by multimodal agents — look at them when geometry rules
are silent but the human says "it looks wrong".

## Fixing issues

1. Read the issue's `ruleId` + `FIX:` suggestion in the report.
2. Mechanical patterns (fixed widths in flow panels, manual Location in TLP) — `fix --diff`
   then `fix`. The fixer rewrites real source via Roslyn; still show the diff.
3. Anything else — edit by hand per the rule's prescription, then re-run `check`.
4. Never mark an issue as ignored by deleting a rule from the config without the human's OK.

## Gotchas

- `check` needs a built DLL whose Forms have parameterless ctors (or the factory convention);
  DI-constructed Forms are skipped with a stderr note — that is expected, not a bug.
- DPI is emulated via font scale (headless CI cannot set process DPI).
- `--visual` runs once per form and only when every variant is error-free; it is slow.
- Old serialized snapshots without `TabIndex` make tab-order rules (A11y001, UX001)
  silently skip — recapture the snapshot after upgrading.
- `check-wpf` materializes inactive tabs by switching `TabItem`s (the app's
  `SelectionChanged` handlers run during the check); pass `--no-tab-expansion` to
  check only the active tab.
