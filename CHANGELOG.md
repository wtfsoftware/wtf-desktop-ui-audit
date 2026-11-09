# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Fixed
- Resolved 8 CVE vulnerabilities in SixLabors.ImageSharp (3.1.5 → 4.1.3)
- Fixed STA thread hangs in `LayoutChecker.CheckAsync` for pre-created forms
- Removed duplicate `ProjectReference` in WPF project
- Fixed Docker `docker-test` job to use cross-platform image
- Removed dead `ExternalVisionBackend.py` file

### Added
- Code coverage collection via `coverlet.msbuild`
- `.editorconfig` with coding standards and analyzer rules
- `Directory.Build.props` with `EnableNETAnalyzers` and `TreatWarningsAsErrors`
- Package metadata: Authors, Tags, ProjectUrl on all packable projects
- WPF and Avalonia projects now include full NuGet packaging metadata

## [1.0.0] — 2025-xx-xx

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

[Unreleased]: https://github.com/ProxyBridgeApp/WinFormsLayoutInspector/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/ProxyBridgeApp/WinFormsLayoutInspector/releases/tag/v1.0.0
