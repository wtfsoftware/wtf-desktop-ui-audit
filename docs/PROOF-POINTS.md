# Proof Points

Real-world runs of LayoutGuard, to be cited in README/blog posts. Each entry: version, target, command, findings.

## 2026-11-10 — ProxyBridgeApp 1.2.0 (production WinForms app)

Target: `ProxyBridge.App` (net8.0-windows, WinForms, zh/en localized proxy-client GUI), Release build.

```
layoutguard check ProxyBridgeApp.dll
Skipped SettingsForm: no parameterless constructor.

Total: 4 | Errors: 1 | Warnings: 3 | Controls: 6
[X] A11y005 MissingLabel   — TextBox has no associated Label (screen-reader cannot name it)
[W] A11y001 TabOrderAlignment — Button visually after Button with lower TabIndex
[W] A11y002 EmptyAccessibleName — FlowLayoutPanel has no AccessibleName/Text
[W] A11y008 MissingFormLabel   — FlowLayoutPanel container unnamed

exit 1
```

Also run with the F1 matrix: `check --dpi 96,120` → 4 issues at each DPI, no scale-induced
overlaps (form uses Fill/Bottom docking — the matrix correctly confirmed clean scaling).

Notes:
- All findings are actionable in a real shipping app; none were fixture-style fabrications.
- `SettingsForm` needs constructor args (DI) → skipped with a one-line message (added as a result of this run).
- Roslyn analyzers (WFL001–WFL005) wired into the app's build via ProjectReference — 0 build-time violations.

## 2026-11-10 — same app, full coverage: every tab + DI-built form

Added: checker now realizes every TabControl page (recursively) during the walk — no flags;
`public static Form CreateForLayoutCheck()` convention lets the CLI instantiate DI-constructed
forms (`SettingsForm` added one with an inert config store).

The run also exposed a real false-positive source: unnamed sibling containers merge under one
name key, so rules saw ~1000 phantom cross-container overlaps. Fixed with per-instance unique
name keys (`ControlWalker.NameScope`).

```
layoutguard check ProxyBridgeApp.dll
Total: 347 | Errors: 87 | Warnings: 255 | Info: 5 | Controls: 190   → exit 1
real examples: Label#14 clipped bottom (115>100) in fixed TLP row; Button overlaps Label;
8pt fonts; 23px-tall TextBoxes below touch target; disabled buttons keep TabStop; PERF001 184 controls.
```

## 2026-11-10 — vision sees every tab (per-tab screenshot units)

The visual layer used one screenshot of the initial state: hidden TabPages were invisible
to it, and the old hand-drawn renderer stacked every page into one image (phantom "100% empty"
findings). Now: real `DrawToBitmap` capture of the client area per visible state — initial
plus one capture per selected TabPage (recursive) — with controls reported in client-area
(`AbsoluteBounds`) coordinates matching screenshot pixels.

Demo (`PerTabVisualTests`, MSTest): tab 2 of a fixture form holds a 250x150 uniform empty
box — invisible while tab 1 is active. Heuristic vision run finds it as `VIS001` tagged
`[tab:tabBig]`, i.e. reported per-tab and attributable.

`--visual` policy: final pass only for variants with zero geometry errors —
`layoutguard check ProxyBridgeApp.dll --visual` prints
`Visual pass skipped for LogViewerForm: fix 1 error(s) first.` /
`...for SettingsForm: fix 86 error(s) first.` and runs screenshot analysis on the clean
MainForm (which produced zero VIS findings — no phantoms from the fixed capture path).
