# WinForms Layout Inspector — Architecture

> Generated from GitNexus knowledge graph index (2026-11-07)
> 143 files | 2,453 nodes | 6,107 edges | 114 clusters | 199 execution flows

---

## 1. Overview

**WinForms Layout Inspector** (`WinFormsLayoutInspector`) is a .NET 8 static + runtime analysis toolkit that validates the layout correctness of UI forms across WinForms, WPF, and Avalonia. It operates at three layers:

| Layer | What it does | Where |
|-------|-------------|-------|
| **Headless runtime rules** (IRule) | Executes real forms off-screen and checks layouts at runtime | `src/WinFormsLayoutInspector/Headless/Rules/` |
| **Roslyn analyzers** (DiagnosticAnalyzer) | Static code analysis before the app runs | `src/WinFormsLayoutInspector.Analyzers/` |
| **Visual analysis** (IVisionBackend) | Screenshot-based visual heuristics via external AI vision backend | `src/WinFormsLayoutInspector/VisualAnalysis/` |

The project is split into **six** packages:

| Project | Target | Package ID | Role |
|---------|--------|------------|------|
| `src/WinFormsLayoutInspector/` | `net8.0-windows` | `WinFormsLayoutInspector` | Core: headless rules, models, reporters, CodeFix engine |
| `src/WinFormsLayoutInspector.Analyzers/` | `netstandard2.0` | `WinFormsLayoutInspector.Analyzers` | Roslyn analyzers (WFL001–WFL005) |
| `src/WinFormsLayoutInspector.Wpf/` | `net8.0-windows` | `WinFormsLayoutInspector.Wpf` | WPF-specific walker + inspector |
| `src/WinFormsLayoutInspector.Avalonia/` | `net8.0-windows` | `WinFormsLayoutInspector.Avalonia` | Avalonia-specific walker + inspector |
| `cli/WinFormsLayoutInspector.Cli/` | `net8.0-windows` | `WinFormsLayoutInspector.Cli` | CLI tool (distributed via GitHub Releases), commands: check, fix, report, diff, trend, etc. |
| `tests/WinFormsLayoutInspector.Tests/` | `net8.0-windows` | — | MSTest test suite (625 tests) |

---

## 2. Functional Areas

### 2.1 Rules Engine

The rules engine is the core of the library. Every check implements `IRule`:

```
IRule (interface)
├── RuleId        : string
├── RuleName      : string
├── DefaultSeverity : Severity
├── IsEnabled     : bool
├── OverrideSeverity : Severity?
└── Check(ctx: RuleContext) : Task<RuleResult>
```

`RuleRegistry` manages registration, filtering, profiles, and severity overrides:

```
RuleRegistry
├── All        : IReadOnlyList<IRule>
├── Enabled    : IReadOnlyList<IRule>
├── Register(rule) / Register(rule, severity)
├── RegisterFromAssembly(assembly)
├── ApplyProfile(profile)        // LayoutOnly, Accessibility, Performance, Strict, Relaxed
├── IncludeOnly(filter) / ExcludeRules(filter)
├── SetSeverity(id, severity)
└── Execute(context) : Task<IList<LayoutIssue>>
```

**Headless rules** (`Headless/Rules/`) — 32 rules total:

| Category | Rules |
|----------|-------|
| **Layout correctness** | NoOverlapsRule, NoClippingRule, NoGapsRule, ScrollAccessibleRule |
| **AutoSize / Dock** | AutoSizeCorrectRule, DockHierarchyRule, TlpAutoSizeConflictRule, TlpDockConflictRule, TlpOverflowRule |
| **Size constraints** | MinimumSizeRule, FontTooSmallRule, SmallInteractiveTargetRule, LargeControlCountRule, ControlCountLimitRule |
| **Accessibility (A11y)** | EmptyAccessibleNameRule, MissingFormLabelRule, MissingLabelRule, TabOrderAlignmentRule, TabStopOnDisabledRule, LowContrastColorRule, ColorOnlyInfoRule |
| **Performance (PERF)** | DeepNestingRule, HiddenControlWasteRule, RenderTimeLimitRule |
| **Visual heuristics (VIS)** | ZoomDistortionRule |

**Roslyn analyzers** (`Analyzers/Static/Rules/`) — 5 static analyzers:

| Analyzer | Detects |
|----------|---------|
| `UnparentedWidthAnalyzer` | Controls with width set but no parent layout |
| `AutoSizeConflictAnalyzer` | Conflicting AutoSize + manual sizing |
| `DockConflictAnalyzer` | Incompatible Dock property combinations |
| `FixedSizeInFlowAnalyzer` | Fixed-size controls in flow layouts (FlowLayoutPanel) |
| `ManualLocationInFlowAnalyzer` | Manually set Location inside flow containers |

**Visual analysis** (`VisualAnalysis/`) — screenshot-based checks:

```
IVisionBackend (interface)
├── AnalyzeAsync(form, options) : Task<VisualAnalysisResult>

ExternalVisionBackend  ← implements IVisionBackend
AlignmentAnalyzer      ← checks control alignment
ClippingAnalyzer       ← visual clipping detection
ColorAnalyzer          ← contrast & color issues
DensityAnalyzer        ← control density / whitespace
EmptyAreaAnalyzer      ← unused visual space
HeuristicAnalyzer      ← layout quality heuristics
TextOverflowAnalyzer   ← text clipped in controls
VisionAnswerParser     ← parses AI vision JSON answers
VisionBackendFactory   ← creates backends by type
```

### 2.2 CodeFix Engine

Roslyn-based source code rewriting for automatic fixes:

```
ICodeFixProvider (interface)
└── Fix(diagnostic, codeFixContext)

CodeFixEngine
├── Register(provider)
├── Fix(result) : Task<FixResult>
└── TryRoslynFix(issue) : bool

CodeFixers:
├── UnparentedWidthCodeFix
├── AutoSizeConflictCodeFix
├── DockConflictCodeFix
├── FixedSizeInFlowCodeFix
└── ManualLocationInFlowCodeFix
```

### 2.3 Reporters

Eight output formats for lint results:

```
ConsoleReporter  — human-readable terminal output
JsonReporter     — JSON structured report
HtmlReporter     — HTML report with visual layout
SarifReporter    — SARIF for VS Code / GitHub
JUnitXmlReporter — JUnit XML for CI/CD pipelines
GitLabReporter   — GitLab Flavored Annotation
GitHubActionsReporter — GitHub Actions workflow commands
TrendReporter    — CLI trend tracking over time
```

### 2.4 Model Layer

Core data types shared across all layers:

| Model | File | Purpose |
|-------|------|---------|
| `ControlRect` | `ControlRect.cs` | Snapshot of a control's geometry |
| `WpfControlRect` | `WpfControlRect.cs` | WPF-specific geometry |
| `AvaloniaControlRect` | `AvaloniaControlRect.cs` | Avalonia-specific geometry |
| `LayoutIssue` | `LayoutIssue.cs` | A single detected problem |
| `AutofixResult` | `AutofixResult.cs` | Result of a code fix attempt |
| `VisualIssue` | `VisualIssue.cs` | Visual analysis finding |
| `VisualAnalysisResult` | `VisualAnalysisResult.cs` | Full visual analysis output |

### 2.5 Multi-Framework Support

The library supports **three UI frameworks** through a shared core + framework-specific adapters:

```
WinFormsLayoutInspector (core)
├── ControlWalker.Walk(Form/Control)        ← WinForms walker
├── LayoutChecker.Check<T>()                ← WinForms entry point
└── RuleRegistry.Execute(context)           ← unified rule execution

WinFormsLayoutInspector.Wpf
├── WpfControlRect
├── WpfInspector.CheckWithRulesAsync<T>()
├── WpfWalker                               ← WPF control tree walker
└── WpfRules/  (AlignmentConflict, CanvasDetachment, MarginOverflow)

WinFormsLayoutInspector.Avalonia
├── AvaloniaControlRect
├── AvaloniaInspector.CheckWithRulesAsync<T>()
├── AvaloniaWalker                           ← Avalonia control tree walker
└── AvaloniaRules/  (AlignmentConflict, CanvasDetachment, MarginOverflow)
```

### 2.6 CLI

The CLI project (`cli/WinFormsLayoutInspector.Cli/`) exposes commands:

```
Program.cs — CLI entry point
├── check    — Run layout analysis
├── fix      — Attempt automatic fixes via CodeFixEngine
├── report   — Generate formatted reports
├── init     — Initialize configuration
├── snapshot — Capture control tree snapshots
├── watch    — File watcher mode
└── visual   — Visual analysis mode
```

---

## 3. Key Execution Flows

### Flow 1: `LayoutChecker.Check<T>()` — Primary Entry Point

**Steps:**
1. `LayoutChecker.Check<FormT>()` — public sync entry
2. Spawns STA thread → `CreateControl()` → 100ms delay → `Application.DoEvents()`
3. `ControlWalker.Walk(form)` — recursive snapshot of all visible controls into `ControlRect[]`
4. `RuleRegistry.CreateDefaultRegistry()` — registers all headless rules
5. `RuleRegistry.Execute(context)` — runs each rule against control rects
6. Collects `LayoutIssue[]` → returns `AutofixResult`

```
Check<T>
  └─ STA thread → CreateControl() → 100ms delay → Application.DoEvents()
  └─ ControlWalker.Walk(form)  → ControlRect[]
  └─ RuleRegistry.CreateDefaultRegistry()
  └─ RuleRegistry.Execute(context)
        ├─ NoOverlapsRule.Check(ctx)
        ├─ NoClippingRule.Check(ctx)
        ├─ NoGapsRule.Check(ctx)
        ├─ ScrollAccessibleRule.Check(ctx)
        ├─ AutoSizeCorrectRule.Check(ctx)
        ├─ DockHierarchyRule.Check(ctx)
        ├─ MinimumSizeRule.Check(ctx)
        ├─ (and 25+ more rules)
        └─ Returns IList<LayoutIssue>
```

### Flow 2: `LayoutChecker.CheckWithRules<T>()` — Custom Rules

Similar to Flow 1 but accepts a custom `IRule[]` or rule filter, allowing selective rule execution (e.g., only layout rules, only accessibility).

### Flow 3: `LayoutChecker.CheckWithVisual()` — Visual AI Analysis

**Steps:**
1. `LayoutChecker.CheckWithVisual(form)` — takes a screenshot
2. `ScreenshotImage.Capture(form)` — captures window image
3. `ExternalVisionBackend.AnalyzeAsync()` — sends screenshot to AI backend
4. `VisionAnswerParser.ParseAnswers()` — parses JSON from AI
5. Returns `VisualAnalysisResult` with `VisualIssue[]`

```
CheckWithVisual
  └─ ScreenshotImage.Capture()
  └─ ExternalVisionBackend.AnalyzeAsync()
        ├─ AlignmentAnalyzer.Analyze()
        ├─ ClippingAnalyzer.Analyze()
        ├─ ColorAnalyzer.Analyze()
        ├─ DensityAnalyzer.Analyze()
        ├─ EmptyAreaAnalyzer.Analyze()
        └─ HeuristicAnalyzer.Analyze()
  └─ VisionAnswerParser.ParseAnswers()
        └─ Returns VisualAnalysisResult { VisualIssue[] }
```

### Flow 4: CLI `Main()` — Command Dispatch

**Steps:**
1. `Program.Main(args)` — parses CLI arguments
2. Dispatches to subcommand (`check`, `fix`, `report`, `snapshot`, etc.)
3. `check` → `LayoutChecker.Check<T>()` → collect issues
4. `fix` → `CodeFixEngine.TryRoslynFix(issue)` → rewrite source
5. `report` → `ConsoleReporter.Report()` / `JsonReporter.Save()` / etc.

```
Main(args)
  └─ ParseArguments(args)
  └─ Dispatch(command)
        ├─ check → LayoutChecker.Check<T>() → AutofixResult
        ├─ fix   → CodeFixEngine.Fix(result) → source rewrites
        ├─ report → ConsoleReporter.Report() / JsonReporter.Save() / HtmlReporter.Save()
        ├─ snapshot → SnapshotTester.Capture()
        └─ trend → TrendReporter.Track()
```

### Flow 5: Roslyn Analyzer Execution

**Steps:**
1. User opens project in Visual Studio / builds
2. `WinFormsLayoutInspector.Analyzers` DLL loaded by Roslyn host
3. `DiagnosticAnalyzer.Initialize(context)` — registers syntax/semantic actions
4. On compilation, each analyzer inspects the AST:
   - `UnparentedWidthAnalyzer` — finds width on unparented controls
   - `AutoSizeConflictAnalyzer` — finds AutoSize + manual size conflicts
   - `DockConflictAnalyzer` — finds incompatible Dock values
   - `FixedSizeInFlowAnalyzer` — finds FixedSize in FlowLayoutPanel children
   - `ManualLocationInFlowAnalyzer` — finds manual Location in flow containers
5. Emits `Diagnostic` with WFL001–WFL005 codes

---

## 4. Dependency Graph

```
┌─────────────────────────────────────────────────────────────────────┐
│                    WinFormsLayoutInspector (core)                   │
│                                                                     │
│  LayoutChecker ─────────────────┐                                   │
│  ControlWalker ─────────────────┼──► ControlRect / LayoutIssue       │
│  RuleRegistry ──► IRule ────────┼──► Headless/Rules/*.cs (32 rules) │
│  CodeFixEngine ─► ICodeFixProvider ──► CodeFixers/*.cs (5 fixers)   │
│  Reporters ─────────────────────┼──► Console / JSON / HTML / SARIF  │
│  VisualAnalysis ─► IVisionBackend ──► Screenshot + AI parsing      │
│  Rules/IRule.cs ────────────────┘                                   │
│  Rules/RuleRegistry.cs ─────────────────────────────────────────────┤
│                                                                     │
├─────────────────────────────────────────────────────────────────────┤
│              WinFormsLayoutInspector.Analyzers                       │
│                                                                     │
│  LayoutAnalyzerGroup ──► 5 DiagnosticAnalyzers (WFL001-WFL005)     │
│  Post-build copies DLL to analyzers/dotnet/cs/                     │
│                                                                     │
├─────────────────────────────────────────────────────────────────────┤
│              WinFormsLayoutInspector.Wpf                            │
│              WinFormsLayoutInspector.Avalonia                       │
│                                                                     │
│  [Framework-specific]                                               │
│  ├─ WpfControlRect / AvaloniaControlRect                           │
│  ├─ WpfWalker / AvaloniaWalker                                     │
│  ├─ WpfInspector / AvaloniaInspector                               │
│  └─ WpfRules/ / AvaloniaRules/ (3 framework-specific rules each)   │
│                                                                     │
├─────────────────────────────────────────────────────────────────────┤
│              WinFormsLayoutInspector.Cli                            │
│                                                                     │
│  Program.cs ──► LayoutChecker / CodeFixEngine / Reporters          │
│  TrendReporter ──► Historical trend tracking                       │
│                                                                     │
├─────────────────────────────────────────────────────────────────────┤
│              WinFormsLayoutInspector.Tests                          │
│                                                                     │
│  MSTest ──► 625 tests covering rules, analyzers, reporters,        │
│              CodeFixEngine, VisualAnalysis, multi-framework support │
└─────────────────────────────────────────────────────────────────────┘
```

---

## 5. Mermaid Architecture Diagram

```mermaid
graph TB
    subgraph CLI["WinFormsLayoutInspector.Cli"]
        Main["Program.cs"]
        TrendReporter["TrendReporter"]
    end

    subgraph Core["WinFormsLayoutInspector (core)"]
        LC["LayoutChecker"]
        CW["ControlWalker"]
        RR["RuleRegistry"]
        IRule["IRule (interface)"]
        CFE["CodeFixEngine"]

        subgraph Rules["Headless Rules (32)"]
            L1["NoOverlapsRule"]
            L2["NoClippingRule"]
            L3["NoGapsRule"]
            L4["ScrollAccessibleRule"]
            L5["AutoSizeCorrectRule"]
            L6["DockHierarchyRule"]
            L7["MinimumSizeRule"]
            L8["TlpOverflowRule"]
            A1["EmptyAccessibleNameRule"]
            A2["LowContrastColorRule"]
            A3["TabOrderAlignmentRule"]
            P1["DeepNestingRule"]
            P2["RenderTimeLimitRule"]
        end

        subreporters["Reporters (8)"]
        CR["ConsoleReporter"]
        JR["JsonReporter"]
        HR["HtmlReporter"]
        SR["SarifReporter"]
        JXR["JUnitXmlReporter"]
        GAR["GitHubActionsReporter"]
        GLR["GitLabReporter"]
        TR["TrendReporter"]

        subgraph Visual["Visual Analysis"]
            IVEB["IVisionBackend"]
            EVB["ExternalVisionBackend"]
            AA["AlignmentAnalyzer"]
            CA["ClippingAnalyzer"]
            ColA["ColorAnalyzer"]
            DA["DensityAnalyzer"]
            EAA["EmptyAreaAnalyzer"]
            HA["HeuristicAnalyzer"]
            TOA["TextOverflowAnalyzer"]
            SAP["VisionAnswerParser"]
            SI["ScreenshotImage"]
        end

        subcodefixers["CodeFixers (5)"]
        CF1["UnparentedWidthCodeFix"]
        CF2["AutoSizeConflictCodeFix"]
        CF3["DockConflictCodeFix"]
        CF4["FixedSizeInFlowCodeFix"]
        CF5["ManualLocationInFlowCodeFix"]
    end

    subgraph Analyzers["WinFormsLayoutInspector.Analyzers"]
        LA["LayoutAnalyzerGroup"]
        A10["UnparentedWidthAnalyzer"]
        A11["AutoSizeConflictAnalyzer"]
        A12["DockConflictAnalyzer"]
        A13["FixedSizeInFlowAnalyzer"]
        A14["ManualLocationInFlowAnalyzer"]
    end

    subgraph WPF["WinFormsLayoutInspector.Wpf"]
        WCR["WpfControlRect"]
        WW["WpfWalker"]
        WI["WpfInspector"]
        WR1["WpfRules (3 rules)"]
    end

    subgraph Avalonia["WinFormsLayoutInspector.Avalonia"]
        ACR["AvaloniaControlRect"]
        AW["AvaloniaWalker"]
        AI["AvaloniaInspector"]
        AR1["AvaloniaRules (3 rules)"]
    end

    subgraph Models["Shared Models"]
        CRct["ControlRect"]
        LIssue["LayoutIssue"]
        AResult["AutofixResult"]
        VIssue["VisualIssue"]
    end

    %% CLI to Core
    Main --> LC
    Main --> CFE
    Main --> CR
    Main --> JR
    Main --> SI

    %% Core internal
    LC --> CW
    LC --> RR
    LC --> EVB
    LC --> SAR

    CW --> CRct
    RR --> IRule
    RR --> LIssue

    IRule --> L1
    IRule --> L2
    IRule --> L3
    IRule --> L4
    IRule --> L5
    IRule --> L6
    IRule --> L7
    IRule --> L8
    IRule --> A1
    IRule --> A2
    IRule --> A3
    IRule --> P1
    IRule --> P2

    CFE --> CF1
    CFE --> CF2
    CFE --> CF3
    CFE --> CF4
    CFE --> CF5

    LC --> CR
    LC --> JR
    LC --> HR
    LC --> SR
    LC --> JXR
    LC --> GAR
    LC --> GLR

    EVB -.-> IVEB
    EVB --> AA
    EVB --> CA
    EVB --> ColA
    EVB --> DA
    EVB --> EAA
    EVB --> HA
    EVB --> TOA
    EVB --> SAP

    %% Analyzers
    LA --> A10
    LA --> A11
    LA --> A12
    LA --> A13
    LA --> A14

    %% Framework adapters
    WW --> WCR
    WW --> IRule
    WI --> WW
    WI --> RR
    WR1 --> IRule

    AW --> ACR
    AW --> IRule
    AI --> AW
    AI --> RR
    AR1 --> IRule

    %% Cross-framework
    LC -.-> WI
    LC -.-> AI

    %% Styles
    style Core fill:#e1f5fe
    style Rules fill:#f3e5f5
    style Visual fill:#fff3e0
    style Analyzers fill:#e8f5e9
    style CLI fill:#fce4ec
    style Models fill:#f5f5f5
```

---

## 6. Rule Categorization

Rules are organized into profiles for selective execution:

| Profile | Rules Included | Description |
|---------|---------------|-------------|
| **LayoutOnly** | NoOverlaps, NoClipping, NoGaps, ScrollAccessible, AutoSizeCorrect, DockHierarchy, MinimumSize | Core layout correctness |
| **Accessibility** | All A11y* rules | WCAG 2.2 compliance |
| **Performance** | All PERF* rules | Control count, nesting, rendering |
| **Strict** | All rules, all as ERROR | Maximum severity |
| **Relaxed** | All rules, INFO promoted to WARNING | Soft warnings |
| **Visual** | All VisualAnalysis* rules | Screenshot-based AI checks |
| **Static** | All WFL* analyzers | Roslyn pre-build checks |

Rule ID prefixes:
- `L00x` — Headless/runtime rules (layout)
- `WFL00x` — Roslyn static analyzers
- `A11y00x` — Accessibility (WCAG 2.2)
- `PERF00x` — Performance
- `VIS00x` — Visual heuristics
- `WPF00x` — WPF-specific
- `AVAL00x` — Avalonia-specific
