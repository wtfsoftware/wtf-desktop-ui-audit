# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.1.0] — 2026-11-09

### Fixed
- Vision analysis end-to-end: `--visual` now loads the `visual` section from `.winformslint.json`;
  `CheckWithVisual` sets `form.Visible = true`; fixed STA dispose race corrupting `Control.PropertyStore`
- `HeuristicAnalyzer.Analyze` no longer throws on configs without a `heuristic` section
- Check timeout scales with the number of vision questions (was: multi-question checks always killed at 30s)
- GDI handle leak: `ScreenshotCapture.RenderControl` disposed its `SolidBrush`es
- `ScreenshotCapture.Compare`/`FindDiffRegions` use `LockBits` instead of per-pixel `GetPixel`
- `VisualIssue.FromVisionBoxes` reported the wrapper type name instead of the control type
- Resolved 8 CVE vulnerabilities in SixLabors.ImageSharp, then removed the dependency entirely
- Fixed STA thread hangs in `LayoutChecker.CheckAsync` for pre-created forms
- Removed duplicate `ProjectReference` in WPF project
- Fixed Docker `docker-test` job to use cross-platform image
- Removed dead `ExternalVisionBackend.py` file

### Added
- Structured vision answers: `{"issues":[{type,controls,severity,detail}]}` parsed into typed `VisualIssue`s
- `winformslint fix <file|dir> [--dry-run]` applies WFL001–WFL005 fixes with atomic writes
- CI: fixed workflows (solution-wide build/test, real `check` for SARIF), vulnerability audit step, Dependabot
- `publish.yml`: NuGet push of all 5 packages on `v*` tags
- Release pipeline unblocked: no license-gated dependencies remain (`dotnet pack -c Release` works)
- WPF and Avalonia test projects wired into the solution and CI (7 + 15 tests)
- Code coverage collection via `coverlet.msbuild`
- `.editorconfig` with coding standards and analyzer rules
- `Directory.Build.props` with `EnableNETAnalyzers` and `TreatWarningsAsErrors`
- Package metadata: Authors, Tags, ProjectUrl on all packable projects
- 1273 MSTest unit tests, 71% line coverage with enforced threshold

## [1.0.0] — 2026-11-06

### Initial Release
- Headless WinForms layout checker (STA thread, timeout support)
- 7 runtime rules: L001-L007 (overlaps, clipping, gaps, scroll, auto-size, dock, min-size)
- 5 Roslyn static analyzers: WFL001-WFL005
- Roslyn-based CodeFix engine (AST manipulation)
- CLI tool: `check`, `fix`, `report`, `init`, `snapshot`, `watch`, `visual`
- 7 reporters: Console, JSON, HTML, SARIF, JUnit XML, GitHub Actions, GitLab
- WPF inspector and rules (WPF001-WPF003)
- Avalonia inspector and rules (AVAL001-AVAL003)
- Visual heuristic analysis (VIS001-VIS006)
- Configuration system (.winformslint.json v2)
- Plugin system (RegisterFromAssembly)
- SnapshotTester: capture/compare/update with diff overlay
- 152 MSTest unit tests

[1.1.0]: https://github.com/ProxyBridgeApp/WinFormsLayoutInspector/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/ProxyBridgeApp/WinFormsLayoutInspector/releases/tag/v1.0.0
