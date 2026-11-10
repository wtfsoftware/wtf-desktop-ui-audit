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
