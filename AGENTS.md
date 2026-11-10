# LayoutGuard — Agent Instructions

## Project identity
- .NET 8 tool that validates WinForms layout correctness (overlaps, clipping, gaps, etc.)
- `LayoutGuard.slnx` contains all 6 projects; build via `dotnet build LayoutGuard.slnx`
- Six projects:

| Project | Target | Package ID | What it is |
|---------|--------|------------|------------|
| `src/LayoutGuard/` | `net8.0-windows` | `LayoutGuard` | Headless checker, models, reporters, CodeFix engine |
| `src/LayoutGuard.Analyzers/` | `netstandard2.0` | `LayoutGuard.Analyzers` | Roslyn analyzers (WFL001–WFL005) |
| `src/LayoutGuard.Wpf/` | `net8.0-windows` | `LayoutGuard.Wpf` | WPF inspector, walker, rules (WPF001–WPF003) |
| `src/LayoutGuard.Avalonia/` | `net8.0-windows` | `LayoutGuard.Avalonia` | Avalonia inspector and rules (AVAL00x) |
| `cli/LayoutGuard.Cli/` | `net8.0-windows` | `LayoutGuard.Cli` | Command `layoutguard`; not packable as dotnet tool (NETSDK1146) — distribute via GitHub Releases |
| `tests/LayoutGuard.Tests/` | `net8.0-windows` | — | MSTest — 1290 tests, ~41s |
| `tests/LayoutGuard.Wpf.Tests/` | `net8.0-windows` | — | MSTest — 18 tests |
| `tests/LayoutGuard.Avalonia.Tests/` | `net8.0-windows` | — | MSTest — 15 tests |

## Commands

```bash
# Build via solution
dotnet build LayoutGuard.slnx

# Build individual projects
dotnet build src/LayoutGuard/LayoutGuard.csproj
dotnet build src/LayoutGuard.Analyzers/LayoutGuard.Analyzers.csproj
dotnet build cli/LayoutGuard.Cli/LayoutGuard.Cli.csproj

# Pack (produces .nupkg in project output dir)
dotnet pack src/LayoutGuard/LayoutGuard.csproj -c Release
dotnet pack src/LayoutGuard.Analyzers/LayoutGuard.Analyzers.csproj -c Release

# CLI tool install (from pack output)
dotnet tool install -g --add-source ./src/LayoutGuard/bin/Release ./src/LayoutGuard/bin/Release/LayoutGuard.1.0.0.nupkg

# Run tests
dotnet test tests/LayoutGuard.Tests/LayoutGuard.Tests.csproj
```

The repo relies on `dotnet build` only — no separate lint/typecheck/formatter config.

## Architecture

```
LayoutChecker.Check<Form>()          ← public entry point
  └─ STA thread → CreateControl() → 100ms delay → Application.DoEvents()
  └─ ControlWalker.Walk(form)       ← recursive snapshot of all visible controls
  └─ 7 Headless rules (L001–L007)   ← check ControlRect snapshots at runtime
  └─ CodeFixEngine.TryFix()          ← Roslyn-based source code rewriting
```

**Rule numbering:**
- `L00x` — headless/runtime rules (NoOverlaps, NoClipping, NoGaps, ScrollAccessible, AutoSizeCorrect, DockHierarchy, MinimumSize)
- `WFL00x` — Roslyn static analyzers (UnparentedWidth, AutoSizeConflict, DockConflict, FixedSizeInFlow, ManualLocationInFlow)
- `A11y00x` — accessibility rules (WCAG 2.2)
- `PERF00x` — performance rules
- `VIS00x` — visual heuristic analysis rules
- `WPF00x` — WPF-specific layout rules
- `AVAL00x` — Avalonia-specific layout rules

### Key files
| File | Purpose |
|------|---------|
| `src/LayoutGuard/LayoutChecker.cs` | STA thread, timeout, public API |
| `src/LayoutGuard/ControlWalker.cs` | Recursive control tree → `ControlRect` list |
| `src/LayoutGuard/Headless/Rules/*.cs` | 7 runtime rules |
| `src/LayoutGuard/CodeFix/*.cs` | Roslyn-based source code fixers (AST manipulation) |
| `src/LayoutGuard/Reporters/*.cs` | Console/Json/Html output |
| `src/LayoutGuard.Analyzers/Static/Rules/*.cs` | 5 Roslyn `DiagnosticAnalyzer` implementations |
| `cli/LayoutGuard.Cli/Program.cs` | CLI commands: `check`, `fix`, `report`, `init`, `rules`, `profiles`, `snapshot`, `doctor`, `schema`, `check-wpf`, `diff`, `trend` |

## Gotchas

1. **Headless checker spins up a real WinForms message loop.** `Application.DoEvents()` is called; `Application.Run()` follows. Never call `LayoutChecker.Check()` from an existing STA thread — it creates its own.
2. **`AutofixResult`** is a POCO class in the root namespace. The legacy text-based autofix engine has been removed; all fixes now go through Roslyn AST manipulation via `CodeFixEngine`.
3. **Analyzers project copies its own DLL into `analyzers/dotnet/cs/` via a post-build target.** The DLL appears in `bin/Release/netstandard2.0/analyzers/dotnet/cs/` after build — do not delete it.
4. **`Reporters.JsonReporter.Save()` and `HtmlReporter.Save()` write to disk; `ConsoleReporter.Report()` writes to stdout.** Do not confuse the three.
5. **`LayoutChecker.Check<T>()` uses `Activator.CreateInstance` and expects a parameterless public constructor.** Generic type parameter must be a concrete `Form` subclass.
6. **`LayoutChecker.CheckAsync` prevents STA hangs.** If the form is already created (`IsHandleCreated`), it spawns a fresh STA thread and instantiates a new form via `Activator.CreateInstance`. All generic `CheckAsync<T>()` variants set `form.Visible = true` before `CreateControl()`.
7. **1290 MSTest tests exist and pass** (main suite; plus 18 WPF + 15 Avalonia). Layer 1 (heuristic) tests use real PNG images via System.Drawing; Layer 2 (vision backend) tests mock HTTP responses via HttpMessageHandler.
8. **`BrokenDemoForm.cs` in `samples/` is deliberately broken** — it is a test fixture that should trigger all detected rules.
9. **OCR runs on real Tesseract 5** (`TesseractOcr`). `eng.traineddata` auto-downloads once to `%LOCALAPPDATA%\LayoutGuard\tessdata`; offline the methods degrade to empty results. The netstandard Tesseract build has no `Pix.FromImage` — bitmaps round-trip through PNG. A fresh page iterator is already at the first element (do-while, not while-Next).
10. **`WpfInspector` checks run on the object's own dispatcher thread** (WPF thread affinity — walking from a foreign thread always throws). WPF trees must be created on an STA thread; layout (Measure/Arrange) does not work on MTA.

## Planning

See `PLAN.md` for the full phase plan, severity classifications, and usage examples. It is the authoritative roadmap — follow it when implementing new rules, CLI commands, or autofixers.
