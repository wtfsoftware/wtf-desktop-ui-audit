# LayoutGuard — Agent Instructions

## Project identity
- .NET 8 tool that validates WinForms layout correctness (overlaps, clipping, gaps, etc.)
- `LayoutGuard.slnx` contains all 6 projects; build via `dotnet build LayoutGuard.slnx`
- Six projects:

| Project | Target | Package ID | What it is |
|---------|--------|------------|------------|
| `src/LayoutGuard/` | `net8.0-windows` | `LayoutGuard` | Headless checker, models, reporters, CodeFix engine |
| `src/LayoutGuard.Analyzers/` | `netstandard2.0` | `LayoutGuard.Analyzers` | Roslyn analyzers (WFL001–WFL006) |
| `src/LayoutGuard.Wpf/` | `net8.0-windows` | `LayoutGuard.Wpf` | WPF inspector, walker, rules (WPF001–WPF005) |
| `src/LayoutGuard.Avalonia/` | `net8.0-windows` | `LayoutGuard.Avalonia` | Avalonia inspector and rules (AVAL00x) |
| `cli/LayoutGuard.Cli/` | `net8.0-windows` | `LayoutGuard.Cli` | Command `layoutguard`; not packable as dotnet tool (NETSDK1146) — distribute via GitHub Releases |
| `tests/LayoutGuard.Tests/` | `net8.0-windows` | — | MSTest — 1476 tests, ~90s |
| `tests/LayoutGuard.Wpf.Tests/` | `net8.0-windows` | — | MSTest — 37 tests |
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
- `WFL00x` — Roslyn static analyzers (UnparentedWidth, AutoSizeConflict, DockConflict, FixedSizeInFlow, ManualLocationInFlow, FontReassignLeak)
- `A11y00x` — accessibility rules (WCAG 2.2)
- `PERF00x` — performance rules
- `VIS00x` — visual heuristic analysis rules
- `UX00x` — UX heuristic rules (UX001–UX009: tab-index/mnemonic duplicates, dialog button placement, font mixing, label distance)
- `WPF00x` — WPF-specific layout rules
- `AVAL00x` — Avalonia-specific layout rules

### Key files
| File | Purpose |
|------|---------|
| `src/LayoutGuard/LayoutChecker.cs` | STA thread, timeout, public API |
| `src/LayoutGuard/ControlWalker.cs` | Recursive control tree → `ControlRect` list |
| `src/LayoutGuard/Headless/Rules/*.cs` | 7 runtime rules |
| `src/LayoutGuard/CodeFix/*.cs` | Roslyn-based source code fixers (AST manipulation) |
| `src/LayoutGuard/Reporters/*.cs` | Console/Summary/Json/Html/Sarif/JUnit/GitHub-Actions/GitLab output |
| `src/LayoutGuard.Analyzers/Static/Rules/*.cs` | 6 Roslyn `DiagnosticAnalyzer` implementations |
| `cli/LayoutGuard.Cli/Program.cs` | CLI commands: `check`, `fix`, `report`, `init` (incl. `--agents`, `--mcp`), `rules`, `profiles`, `snapshot`, `doctor`, `schema`, `check-wpf`, `diff`, `trend`, `mcp` |
| `cli/LayoutGuard.Cli/Mcp.cs` | MCP stdio server (JSON-RPC subset) + `.mcp.json` registration |

## Gotchas

1. **Headless checker spins up a real WinForms message loop.** `Application.DoEvents()` is called; `Application.Run()` follows. Never call `LayoutChecker.Check()` from an existing STA thread — it creates its own.
2. **`AutofixResult`** is a POCO class in the root namespace. The legacy text-based autofix engine has been removed; all fixes now go through Roslyn AST manipulation via `CodeFixEngine`.
3. **Analyzers project copies its own DLL into `analyzers/dotnet/cs/` via a post-build target.** The DLL appears in `bin/Release/netstandard2.0/analyzers/dotnet/cs/` after build — do not delete it.
4. **`Reporters.JsonReporter.Save()` and `HtmlReporter.Save()` write to disk; `ConsoleReporter.Report()` writes to stdout.** Do not confuse the three.
5. **`LayoutChecker.Check<T>()` uses `Activator.CreateInstance` and expects a parameterless public constructor.** Generic type parameter must be a concrete `Form` subclass.
6. **`LayoutChecker.CheckAsync` prevents STA hangs.** If the form is already created (`IsHandleCreated`), it spawns a fresh STA thread and instantiates a new form via `Activator.CreateInstance`. All generic `CheckAsync<T>()` variants set `form.Visible = true` before `CreateControl()`.
7. **1476 MSTest tests exist and pass** (main suite; plus 37 WPF + 15 Avalonia). Layer 1 (heuristic) tests use real PNG images via System.Drawing; Layer 2 (vision backend) tests mock HTTP responses via HttpMessageHandler.
8. **`BrokenDemoForm.cs` and `UxBrokenForm.cs` in `samples/DemoApp/` are deliberately broken** — test fixtures that should trigger the detected rules (layout and UX families respectively).
9. **OCR runs on real Tesseract 5** (`TesseractOcr`). `eng.traineddata` auto-downloads once to `%LOCALAPPDATA%\LayoutGuard\tessdata`; offline the methods degrade to empty results. The netstandard Tesseract build has no `Pix.FromImage` — bitmaps round-trip through PNG. A fresh page iterator is already at the first element (do-while, not while-Next).
10. **`WpfInspector` checks run on the object's own dispatcher thread** (WPF thread affinity — walking from a foreign thread always throws). WPF trees must be created on an STA thread; layout (Measure/Arrange) does not work on MTA. The walker temporarily selects every `TabItem` to check inactive tab content (`SelectionChanged` handlers run during the check; selection is restored, a throwing handler skips only its tab) — opt out with `expandTabs: false` / `check-wpf --no-tab-expansion`. Tabs built via `ItemsSource`+`ItemTemplate` realize only their headers headless (WPF behavior: the content host needs explicit `TabItem.Content` or an implicit DataType template).

## Planning

See `PLAN.md` for the full phase plan, severity classifications, and usage examples. It is the authoritative roadmap — follow it when implementing new rules, CLI commands, or autofixers.

<!-- gitnexus:start -->
# GitNexus — Code Intelligence

This project is indexed by GitNexus as **WinFormsLayoutInspector** (3916 symbols, 11353 relationships, 238 execution flows).

> Index stale? Run `node .gitnexus/run.cjs analyze --index-only` from the project root — it auto-selects an available runner. No `.gitnexus/run.cjs` yet? Bootstrap with `npx`, `bunx`, or `pnpm dlx` — e.g. `bunx gitnexus@latest analyze` (npm 11 npx crash; #1939).

## Always Do

- **MUST run impact before editing.** Use `impact({target: "symbolName", direction: "upstream"})` or `node .gitnexus/run.cjs impact "symbolName" --direction upstream --repo .`; report callers, processes, and risk. Never substitute grep for graph analysis.
- **MUST analyze graph changes before committing.** Use `detect_changes({scope: "all"})` (MCP) or `node .gitnexus/run.cjs detect-changes --scope all --repo .` (CLI fallback). `partial: true` or `truncated: true` is not a clean check — a zero means unseen, not unaffected; re-run it. For regression review: `detect_changes({scope: "compare", base_ref: "main"})` or `node .gitnexus/run.cjs detect-changes --scope compare --base-ref "main" --repo .`.
- MUST warn on HIGH/CRITICAL `risk` pre-edit; never use `riskSharedAxes` to waive a HIGH/CRITICAL `risk` warning. Compare File/symbol: MCP File omits axes; Graph-RAG expands File.
- **MUST treat `risk: UNKNOWN` as unresolved, not as low.** An empty caller set is not evidence the symbol is unused — it can also mean the callers are not resolvable by the index (plain-object property access, dynamic dispatch, cross-language calls). `impact` pairs `UNKNOWN` with a `riskNote` saying so. Confirm with a text search before treating the symbol as safe to change or delete; do not proceed on the strength of a zero.
- **MUST use `query({search_query: "concept"})` for concepts/flows, `context({name: "symbolName"})` for a named symbol, or `impact` for blast radius, on read-only callers, dependencies, imports, or execution flow.** Graph first; text search only for empty/`UNKNOWN`/literals.
- For security review, `explain({target: "fileOrSymbol"})` lists taint findings (source→sink flows; needs `analyze --pdg`).

## Never Do

- NEVER edit a function, class, or method before MCP/CLI impact analysis.
- NEVER ignore HIGH or CRITICAL risk warnings from impact analysis, and never read `UNKNOWN` as an all-clear — it means the walk could not answer, which is the one verdict that requires confirming by other means.
- NEVER rename symbols with find-and-replace — use `rename` which understands the call graph.
- NEVER commit before MCP/CLI graph change analysis.

## Resources

| Resource | Use for |
| --- | --- |
| `gitnexus://repo/WinFormsLayoutInspector/context` | Codebase overview, check index freshness |
| `gitnexus://repo/WinFormsLayoutInspector/clusters` | All functional areas |
| `gitnexus://repo/WinFormsLayoutInspector/processes` | All execution flows |
| `gitnexus://repo/WinFormsLayoutInspector/process/{name}` | Step-by-step execution trace |

## CLI

| Task | Read this skill file |
| --- | --- |
| Understand architecture / "How does X work?" | `.claude/skills/gitnexus-exploring/SKILL.md` |
| Blast radius / "What breaks if I change X?" | `.claude/skills/gitnexus-impact-analysis/SKILL.md` |
| Trace bugs / "Why is X failing?" | `.claude/skills/gitnexus-debugging/SKILL.md` |
| Rename / extract / split / refactor | `.claude/skills/gitnexus-refactoring/SKILL.md` |
| Tools, resources, schema reference | `.claude/skills/gitnexus-guide/SKILL.md` |
| Index, status, clean, wiki CLI commands | `.claude/skills/gitnexus-cli/SKILL.md` |

<!-- gitnexus:end -->

<!-- layoutguard:start -->
## LayoutGuard - layout verification loop

After editing `*Form*.cs`, `*.Designer.cs`, or `*.xaml` in this app:

1. Rebuild the target app (`dotnet build`).
2. `layoutguard check <app.dll> --format summary` - scope with `--form Foo,Bar` or `--changed`.
3. Mechanical fixes: `layoutguard fix <file-or-dir> --dry-run` first; show the human the diff before applying.
4. Before committing: `layoutguard check <app.dll> --baseline .layoutguard/baseline.json`
   - exit 1 only on issues ADDED vs the baseline (first run captures it). With the
   `"baseline"` key in `.layoutguard.json`, a plain `check` gates automatically.
   After fixing errors, show the human the printed diff, then re-take with `--update-baseline`.

Notes: `--fail-on error` gates only on errors (default fails on any issue);
`layoutguard rules` maps every rule ID to its prescription; `layoutguard doctor`
diagnoses environment problems. If `.layoutguard.json` exists here, `layoutguard
check` is this repository's check command (it overrides stack defaults).
<!-- layoutguard:end -->
