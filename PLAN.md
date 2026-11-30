# wtf-desktop-ui-audit → Ultimate Headless UI Testing Framework

## Vision

Сделать **универсальный headless UI testing framework для .NET**, который:
1. Валидирует **layout, accessibility, визуальную регрессию, производительность** любого .NET UI фреймворка
2. Начинается с **WinForms** (first-class), расширяется к **WPF, Avalonia, Uno, MAUI**
3. Имеет **композибельную rule engine** систему с плагином пользовательских правил
4. Генерирует **CI/CD-native отчёты** (SARIF, GitHub Actions annotations, JUnit XML)
5. Работает **в полностью headless режиме** — без монитора, без RDP, в Docker

---

## Текущее состояние

| Компонент | Статус |
|-----------|--------|
| Headless WinForms checker (STA thread) | ✅ Работает |
| 23 runtime rules (L001–L010, A11y001–010, PERF001–005) | ✅ Все реализованы |
| 5 Roslyn analyzers (WFL001–WFL005) | ✅ Есть |
| CLI tool (check/scan/fix/report/init/rules/profiles/doctor/diff/trend/schema/check-wpf) | ✅ Полная реализация |
| ~128 MSTest тестов | ✅ 1187 Passing (analyzers + CodeFix + WPF rules + Avalonia rules + headless/reporter + RuleEngine + Snapshot + VisualAnalysis + FrameworkIntegration + CLI + ScreenshotCapture + FormExtensions + LayoutExtensions baseline + LayoutChecker async/visual + VisionBackendFactory + VisionAnalysisResult + UiElement + LayoutChecker configured registry + 15 remaining headless rules + CreateConfiguredRegistry + HeuristicAnalyzer edge cases + EmptyAccessibleNameRule + ColorOnlyInfoRule + NoOverlapsRule + NoClippingRule + NoGapsRule + DockHierarchyRule + CheckWithVisual disabled/layer paths + UnparentedWidthCodeFix) |
| JSON/HTML/Console/SARIF/JUnit/GitHub Actions reporters | ✅ Все |
| Autofix | ✅ Roslyn-based (AST) only — legacy text-based removed |
| CI/CD (GitHub Actions) | ✅ SARIF upload, Docker, trend tracking |
| Rule engine (composable: IRule, RuleRegistry, RuleProfile, RuleFilter) | ✅ Полная реализация |
| Accessibility (WCAG 2.2: 10 правил) | ✅ Реализованы |
| Visual regression (ScreenshotCapture + ImageDiff) | ✅ Реализовано |
| Performance metrics (5 PERF правил) | ✅ Реализованы |
| SARIF/JUnit/GitHub Actions reporters | ✅ Реализованы |
| Configuration system (.layoutguard.json v2) | ✅ Реализована |
| Plugin system (RegisterFromAssembly) | ✅ Базовый |
| LintConfig discovery + severity override | ✅ Реализовано |
| WPF/Avalonia support | ✅ WPF + Avalonia реализовано |
| Visual regression (SnapshotTester + ScreenshotCapture) | ✅ Baseline capture, compare, diff overlay |
| GitLab reporter | ✅ GitLab CI JSON format |
| CLI snapshot/watch commands | ✅ snapshot capture|compare|update, watch |
| Test framework integration (MSTest/NUnit/xUnit extensions) | ✅ Fluent API (LayoutExtensions, PassLayout, AssertPass, LayoutAssertException) |
| Phase 14: Visual Screenshot Analysis | ✅ Layer 1 (Heuristic: ImageSharp + 6 анализаторов), Layer 2 (ExternalVisionBackend + HTTP/LLM), Layer 2 ONNX удалён, SnapshotTester реализован |

---

## Архитектурная цель

```
┌─────────────────────────────────────────────────────────────┐
│                    Universal Inspector API                   │
│                                                             │
│  Inspect<T>(T root) → InspectionReport {                   │
│    Snapshots[]          // UI-agnostic control snapshots    │
│    Issues[]             // From all applicable rules        │
│    Metrics              // Render time, control count       │
│    Screenshot?          // Optional baseline image          │
│  }                                                           │
│                                                             │
│  ┌──────────────┐  ┌──────────────┐  ┌──────────────────┐ │
│  │ WinForms     │  │ WPF          │  │ Avalonia         │ │
│  │ Inspector    │  │ Inspector    │  │ Inspector        │ │
│  └──────┬───────┘  └──────┬───────┘  └────────┬─────────┘ │
│         │                 │                    │           │
│         └─────────────────┼────────────────────┘           │
│                           ▼                                │
│                 ┌─────────────────┐                        │
│                 │ ControlSnapshot │ (abstract base)       │
│                 │  + Name, Type   │                        │
│                 │  + Bounds       │                        │
│                 │  + Properties   │                        │
│                 │  + A11y         │                        │
│                 │  + Style        │                        │
│                 └─────────────────┘                        │
│                           ▼                                │
│  ┌──────────────────────────────────────────────────┐      │
│  │              Rule Engine                          │      │
│  │                                                   │      │
│  │  IRule<ControlSnapshot> {                        │      │
│  │    Check(snapshot) → Issue[]                     │      │
│  │  }                                                │      │
│  │                                                   │      │
│  │  Categories:                                      │      │
│  │  ├── Layout (L001-L010 → L001-L025)             │      │
│  │  ├── Accessibility (A11y001-A11y010)            │      │
│  │  ├── Performance (PERF001-PERF005)              │      │
│  │  ├── WPF (WPF001-WPF003)                        │      │
│  │  ├── Visual Regression (VIS001)                  │      │
│  │  └── User-defined (custom rules)                 │      │
│  │                                                   │      │
│  │  Composition:                                    │      │
│  │  ├── RuleRegistry                                │      │
│  │  ├── RuleProfile (strict, relaxed, a11y)         │      │
│  │  └── RuleFilter (include/exclude by pattern)     │      │
│  └──────────────────────────────────────────────────┘      │
│                           ▼                                │
│  ┌──────────────────────────────────────────────────┐      │
│  │              Reporter Pipeline                    │      │
│  │                                                   │      │
│  │  ConsoleReporter                                  │      │
│  │  JsonReporter                                     │      │
│  │  HtmlReporter                                     │      │
│  │  SarifReporter         ← Static analysis standard│      │
│  │  JUnitXmlReporter      ← CI test format          │      │
│  │  GitHubActionsReporter ← ::warning:: annotations │      │
│  │  GitLabReporter        ← MR comments             │      │
│  │  TrendReporter         ← Diff vs last run        │      │
│  └──────────────────────────────────────────────────┘      │
└─────────────────────────────────────────────────────────────┘
```

---

## Фазы реализации

### Phase 0: Stabilize (DONE) ✅
- [x] 28 MSTest тестов
- [x] L001–L010 rules
- [x] WFL001–WFL005 analyzers
- [x] CLI check/scan/fix/report/init
- [x] CI/CD GitHub Actions

---

### Phase 1: Rule Engine Foundation (DONE) ✅

**Цель:** Убрать hardcoded rules из `LayoutChecker`, сделать rule engine extensible.

#### Изменения в коде

**Новые файлы:**
```
src/Wtf.DesktopUiAudit/
├── Rules/
│   ├── IRule.cs                  ← new: public interface
│   ├── RuleContext.cs            ← new: context passed to rules
│   ├── RuleResult.cs             ← rename from LayoutIssue? or alias
│   ├── RuleRegistry.cs           ← new: registration + filtering
│   ├── RuleProfile.cs            ← new: strict/relaxed/a11y presets
│   └── RuleFilter.cs             ← new: Include/Exclude patterns
└── InspectionReport.cs           ← new: replacement for LayoutReport
```

**Изменённые файлы:**
```
src/Wtf.DesktopUiAudit/
├── LayoutChecker.cs              ← refactor: use RuleEngine
├── LayoutReport.cs               ← add alias: InspectionReport = LayoutReport
├── LayoutIssue.cs                ← add alias/interface implementation
└── Headless/Rules/*.cs           ← implement IRule interface
```

**API Design:**
```csharp
// Rule interface
public interface IRule
{
    string RuleId { get; }
    string RuleName { get; }
    Severity DefaultSeverity { get; }
    bool IsEnabled { get; set; }
    
    IReadOnlyList<LayoutIssue> Check(RuleContext context);
}

// Rule context — richer than ControlRect
public class RuleContext
{
    public IReadOnlyList<ControlRect> Controls { get; }
    public Size FormSize { get; }
    public float DpiX { get; }
    public float DpiY { get; }
    public int RenderTimeMs { get; }
    public IReadOnlyDictionary<string, object?> Extensions { get; }
    public RuleRegistry Registry { get; }
}

// Rule registry — registration + execution
public class RuleRegistry
{
    public void Register(IRule rule);
    public void RegisterFromAssembly(Assembly assembly);
    public void RegisterProfile(RuleProfile profile);
    public void FilterByPattern(string includePattern, string? excludePattern);
    public IReadOnlyList<IRule> All { get; }
    public IReadOnlyList<IRule> Enabled { get; }
    public void Clear();
}

// Rule profiles
public enum RuleProfile
{
    Strict,      // All rules, all as errors
    Relaxed,     // Info-level rules as warnings
    Accessibility, // + WCAG rules
    Performance, // + PERF rules
    Custom       // User-defined
}

// Usage
var registry = new RuleRegistry();
registry.Register<NoOverlapsRule>();
registry.Register<NoClippingRule>();
registry.RegisterProfile(RuleProfile.Accessibility);
registry.FilterByPattern("L*", excludePattern: "L006"); // exclude AutoSizeCorrect

var context = new RuleContext(controls, form.Size, dpiX, dpiY, renderTimeMs);
var issues = registry.Enabled.SelectMany(r => r.Check(context)).ToList();
```

#### Тесты (新增)
- `RuleRegistryTests.cs` — registration, filtering, profiles
- `RuleContextTests.cs` — DPI, extensions
- Migrate all existing rule tests to use `IRule` interface

#### Файлы для создания
| Файл | Строк | Описание |
|------|-------|----------|
| `Rules/IRule.cs` | ~25 | Interface definition |
| `Rules/RuleContext.cs` | ~50 | Context for rule execution |
| `Rules/RuleRegistry.cs` | ~100 | Registration + execution |
| `Rules/RuleProfile.cs` | ~40 | Profile presets |
| `Rules/RuleFilter.cs` | ~60 | Pattern matching filter |
| `InspectionReport.cs` | ~30 | New report type (or alias) |

#### Файлы для изменения
| Файл | Изменение |
|------|-----------|
| `LayoutChecker.cs` | Встроить RuleEngine |
| `Headless/Rules/*.cs` (10 файлов) | Реализовать `IRule` |
| `LayoutReport.cs` | Добавить `InspectionReport` alias |

**Оценка:** 2-3 дня

---

### Phase 2: Accessibility Rules (WCAG 2.2) (DONE) ✅

**Цель:** Добавить 10+ правил для accessibility валидации.

#### Новые правила

| RuleId | Название | Severity | Описание |
|--------|----------|----------|----------|
| A11y001 | TabOrderAlignment | Warning | Tab order != visual left-to-right order |
| A11y002 | EmptyAccessibleName | Warning | Control has empty AccessibleName/AccessibleDescription |
| A11y003 | LowContrastColor | Error | Text contrast < 4.5:1 (WCAG AA) |
| A11y004 | SmallInteractiveTarget | Warning | Button/Click target < 24x24px |
| A11y005 | MissingLabel | Error | Input control without associated Label |
| A11y006 | FontTooSmall | Warning | Font size < 9pt for body text |
| A11y007 | ColorOnlyInfo | Warning | Information conveyed by color only |
| A11y008 | MissingFormLabel | Warning | Form/container without accessible label |
| A11y009 | TabStopOnDisabled | Info | Control has TabStop=true but Enabled=false |
| A11y010 | ZoomDistortion | Warning | Layout breaks at 200% zoom (simulate) |

#### Архитектура правил

```csharp
// Color contrast helper (утилитный класс, не правило)
public static class ColorContrast
{
    public static float ComputeContrast(Color foreground, Color background);
    public static bool PassesWCAGAA(float contrast, bool largeText);
    public static bool PassesAAA(float contrast, bool largeText);
}

// Tab order helper
public static class TabOrder
{
    public static int[] GetTabOrder(Control parent);
    public static bool IsLeftToRightAligned(int[] tabOrder, ControlRect[] controls);
}

// Target size helper
public static class TouchTargetSize
{
    public const int MinWidth = 24; // dp
    public const int MinHeight = 24; // dp
    public static bool IsAdequate(Size size, float dpi);
}
```

#### Реализация

**Новые файлы:**
```
src/Wtf.DesktopUiAudit/Headless/Rules/
├── TabOrderAlignmentRule.cs
├── EmptyAccessibleNameRule.cs
├── LowContrastColorRule.cs
├── SmallInteractiveTargetRule.cs
├── MissingLabelRule.cs
├── FontTooSmallRule.cs
├── ColorOnlyInfoRule.cs
├── MissingFormLabelRule.cs
├── TabStopOnDisabledRule.cs
└── ZoomDistortionRule.cs
```

**Новые утилиты:**
```
src/Wtf.DesktopUiAudit/
└── ColorContrast.cs
└── TabOrder.cs
└── TouchTargetSize.cs
```

#### Сложность правил

| Правило | Сложность | Заметки |
|---------|-----------|---------|
| TabOrderAlignment | 🟡 Средне | Нужно сопоставить TabIndex с визуальным порядком |
| EmptyAccessibleName | 🟢 Просто | Прямая проверка свойств |
| LowContrastColor | 🟡 Средне | Нужен ColorContrast utility + понимание Background/ForeColor |
| SmallInteractiveTarget | 🟢 Просто | Проверка Size против порога |
| MissingLabel | 🟡 Средне | Нужно сопоставить Label с Target через Name |
| FontTooSmall | 🟢 Просто | Проверка Font.Size |
| ColorOnlyInfo | 🔴 Сложно | Нужно анализировать текст + цвет (эвристика) |
| MissingFormLabel | 🟢 Просто | Проверка AccessibleName контейнера |
| TabStopOnDisabled | 🟢 Просто | Прямая проверка свойств |
| ZoomDistortion | 🟡 Средне | Симуляция 200% масштаба |

#### Тесты
- `AccessibilityRulesTests.cs` — fixture с нарушениями a11y
- `ColorContrastTests.cs` — unit тесты для формул WCAG
- `TabOrderTests.cs` — unit тесты для tab order

#### Файлы для создания
| Файл | Строк |
|------|-------|
| `ColorContrast.cs` | ~80 |
| `TabOrder.cs` | ~60 |
| `TouchTargetSize.cs` | ~30 |
| `Headless/Rules/A11y001-010` | ~400 (10 * 40 строк) |

**Оценка:** 3-4 дня

---

### Phase 3: Performance Rules (DONE) ✅

**Цель:** Добавить метрики производительности рендеринга.

#### Новые правила

| RuleId | Название | Severity | Описание |
|--------|----------|----------|----------|
| PERF001 | ControlCountLimit | Warning | > 100 controls on single form |
| PERF002 | RenderTimeLimit | Warning | > 500ms to render form |
| PERF003 | DeepNestingWarning | Warning | > 8 levels of control nesting |
| PERF004 | LargeControlCount | Error | > 50 controls of same type |
| PERF005 | HiddenControlWaste | Info | Visible=false controls that still consume layout space |

#### Изменения в `LayoutChecker`

```csharp
// Добавить timing
var stopwatch = Stopwatch.StartNew();
form.CreateControl();
Thread.Sleep(startupDelayMs);
Application.DoEvents();
var controls = ControlWalker.Walk(form);
var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;
```

#### Тесты
- `PerformanceRulesTests.cs`
- `LayoutCheckerTimingTests.cs`

**Оценка:** 1-2 дня

---

### Phase 14a: Visual Analysis Rules (VIS001–VIS006)

**Цель:** Анализ скриншота формы через ImageSharp + OCR для обнаружения визуальных проблем, которые не видны в дереве контролов.

#### Правила

| Rule | Name | Severity | Description |
|------|------|----------|-------------|
| VIS001 | EmptyArea | Warning | Значимые пустые области (>15% площади формы) |
| VIS002 | TextOverflow | Warning | Текст выходит за границы контрола |
| VIS003 | Misalignment | Info | Контролы не выровнены по сетке (разница > 4px) |
| VIS004 | ColorContrast | Warning | Низкий контраст foreground/background |
| VIS005 | VisualClipping | Error | Контент обрезан за пределами видимой области |
| VIS006 | DensityAnomaly | Info | Необычная плотность контролов (cluster > 30px gap) |

#### Архитектура

```
ScreenshotCapture → Raw byte[]
    ↓
VisualAnalysisHeuristic (ImageSharp)
    ├── EmptyAreaAnalyzer (threshold: 15%)
    ├── ColorContrastAnalyzer (WCAG AA: 4.5:1)
    ├── TextOverflowDetector (OCR + bounds check)
    ├── AlignmentChecker (grid snap: 4px)
    ├── DensityAnalyzer (cluster detection)
    └── VisualClippingDetector (form bounds check)
    ↓
List<VisualIssue> (VIS001-VIS006)
    ↓
Reporters (Console, Json, Html, Sarif, GitLab, GitHub Actions)
```

#### Тесты
- `VisualAnalysisTests.cs` — unit-тесты для каждого анализатора
- `VisualAnalysisIntegrationTests.cs` — end-to-end с BrokenDemoForm

**Оценка:** 3-4 дня

---

### Phase 4: Visual Regression (DONE) ✅

**Цель:** Скриншотное тестирование — baseline vs current, pixel-diff detection.

#### Архитектура

```csharp
// Screenshot capture in headless mode
public static class ScreenshotCapture
{
    public static byte[] CaptureForm(Form form);
    public static byte[] CaptureControl(Control control);
    public static byte[] CaptureRect(Rectangle bounds, Form form);
}

// Image diff engine
public static class ImageDiff
{
    public static DiffResult Compare(byte[] baseline, byte[] current);
    public static double ComputePixelDiff(byte[] a, byte[] b);
    public static Rectangle[] FindDiffRegions(byte[] a, byte[] b, double threshold);
}

// Snapshot testing API
public static class SnapshotTester
{
    public static void Capture(string name, Form form, string baselinePath);
    public static void Compare(string name, Form form, string baselinePath, double tolerance = 0.01);
    public static void Compare<T>(Form form, string baselinePath, double tolerance = 0.01);
}
```

#### Хранение baseline

```
<project>/
└── .layoutguard/
    ├── baselines/
    │   ├── MainForm.png
    │   ├── SettingsForm.png
    │   └── DashboardForm.png
    └── diffs/                  ← generated on failure
        ├── SettingsForm_20261106.png
        └── DashboardForm_20261106.png
```

#### CLI команды

```bash
# Capture baseline
wtf-desktop-ui-audit snapshot capture MainForm.dll --baseline-dir .layoutguard/baselines

# Compare against baseline
wtf-desktop-ui-audit snapshot compare MainForm.dll --baseline-dir .layoutguard/baselines --tolerance 0.02

# Update baseline
wtf-desktop-ui-audit snapshot update MainForm.dll --baseline-dir .layoutguard/baselines
```

#### Реализация

**Новые файлы:**
```
src/Wtf.DesktopUiAudit/
├── ScreenshotCapture.cs        ← Graphics.CopyFromScreen alternative for headless
├── ImageDiff.cs                ← System.Drawing.Common pixel comparison
├── SnapshotTester.cs           ← Public API
└── SnapshotReport.cs           ← Report with diff results
```

**Изменения:**
```
src/Wtf.DesktopUiAudit/Reporters/HtmlReporter.cs  ← add diff visualization
cli/Wtf.DesktopUiAudit.Cli/Program.cs              ← add snapshot command
```

#### Сложность

Скриншоты в headless режиме — самая сложная часть. Варианты:
1. **Graphics.CopyFromScreen()** — требует desktop session (работает в Windows CI с virtual display)
2. **HwndSource.Render** — render to bitmap without showing window (чисто headless)
3. **WriteableBitmap** — WPF-only, но может рендерить WinForms через host control

**Рекомендуемый подход:**
```csharp
// Вариант 1: Render control to bitmap via double-buffered Graphics
public static byte[] RenderToBitmap(Control control)
{
    var bmp = new Bitmap(control.Width, control.Height, PixelFormat.Format32bppArgb);
    using var g = Graphics.FromImage(bmp);
    g.Clear(control.BackColor);
    control.DrawFormToGraphics(g, control.ClientRectangle);
    return bmp.ToByteArray();
}
```

Это работает без монитора, так как использует off-screen bitmap.

#### Тесты
- `ScreenshotCaptureTests.cs`
- `ImageDiffTests.cs`
- `SnapshotTests.cs`

**Оценка:** 4-5 дней

---

### Phase 5: Configuration System (DONE) ✅

**Цель:** Расширенная конфигурация — профили, ignore patterns, CI/CD presets.

#### Формат config

```json
{
  "$schema": "https://raw.githubusercontent.com/wtfsoftware/wtf-desktop-ui-audit/main/schema.json",
  
  "version": "2.0",
  
  "profiles": {
    "strict": {
      "severityOverride": "error"
    },
    "relaxed": {
      "autoSizeCorrect": "info",
      "noGaps": "info"
    },
    "accessibility": {
      "includeRules": ["L*", "A11y*"],
      "severityOverride": "warning"
    },
    "ci": {
      "exitOn": "error",
      "outputFormat": "sarif"
    }
  },
  
  "rules": {
    "L001": "error",
    "L002": "error",
    "L003": "warning",
    "L004": "warning",
    "L005": "warning",
    "L006": "info",
    "L007": "warning",
    "L008": "error",
    "L009": "warning",
    "L010": "warning",
    "A11y001": "warning",
    "A11y002": "warning",
    "A11y003": "error",
    "A11y004": "warning",
    "A11y005": "error",
    "PERF001": "info",
    "PERF002": "warning",
    "WFL001": "error",
    "WFL002": "error",
    "WFL003": "warning",
    "WFL004": "warning",
    "WFL005": "warning"
  },
  
  "headless": {
    "gapThreshold": 100,
    "startupDelayMs": 200,
    "timeoutSeconds": 30,
    "controls": {
      "maxControlCount": 100,
      "maxDepth": 12
    },
    "accessibility": {
      "contrastRatioAA": 4.5,
      "contrastRatioAAA": 7.0,
      "minFontSizePt": 9,
      "minTouchTargetPx": 24
    },
    "screenshot": {
      "baselineDir": ".layoutguard/baselines",
      "defaultTolerance": 0.01,
      "captureOnFail": true
    }
  },
  
  "ignores": {
    "controlNames": ["pictureBox1", "toolStrip1", "statusStrip1", "ErrorProvider*"],
    "controlTypes": ["PictureBox", "ErrorProvider", "ToolTip", "Component"],
    "rulePatterns": ["L006"],
    "filePatterns": ["**/Designer.cs", "**/Properties/*"]
  },
  
  "reporting": {
    "format": "console",
    "outputFile": "layout-report.json",
    "sarif": {
      "enabled": true,
      "outputFile": "layout-report.sarif"
    },
    "junit": {
      "enabled": true,
      "outputFile": "test-results.xml"
    },
    "githubActions": {
      "enabled": true,
      "annotationMode": "warning"
    }
  },
  
  "autofix": {
    "enabled": true,
    "includeRules": ["WFL001", "WFL002"],
    "dryRun": false
  }
}
```

#### Файлы

**Новые:**
```
src/Wtf.DesktopUiAudit/
├── Config/
│   ├── LintConfig.cs           ← root config model
│   ├── RuleSeverityConfig.cs   ← per-rule severity
│   ├── HeadlessConfig.cs       ← headless settings
│   ├── IgnoreConfig.cs         ← ignore patterns
│   ├── ReportingConfig.cs      ← reporter settings
│   ├── AutofixConfig.cs        ← autofix settings
│   └── ConfigLoader.cs         ← JSON loading + validation
└── Schema/
    └── layoutguard.schema.json← JSON Schema for IntelliSense
```

#### Тесты
- `ConfigLoaderTests.cs` — loading, validation, defaults
- `IgnoreConfigTests.cs` — pattern matching

**Оценка:** 2-3 дня

---

### Phase 6: Advanced Reporters (DONE) ✅

**Цель:** SARIF, JUnit XML, GitHub Actions annotations.

#### SARIF Reporter

```csharp
public static class SarifReporter
{
    public static string Serialize(LayoutReport report, string toolName = "wtf-desktop-ui-audit");
    public static void Save(LayoutReport report, string filePath, string toolName = "wtf-desktop-ui-audit");
}
```

SARIF (Static Analysis Results Interchange Format) — стандарт Microsoft, поддерживается GitHub Code Scanning, Azure DevOps, GitLab.

Каждый issue → SARIF `result` + `rule`:
```json
{
  "$schema": "https://json.schemastore.org/sarif-2.1.0.json",
  "version": "2.1.0",
  "runs": [{
    "tool": {
      "driver": {
        "name": "wtf-desktop-ui-audit",
        "version": "2.0.0",
        "rules": [
          {
            "id": "L001",
            "name": "NoOverlaps",
            "shortDescription": {"text": "Visible controls overlap"},
            "defaultConfiguration": {"level": "error"},
            "fullDescription": {"text": "..."}
          }
        ]
      },
      "extensions": [{
        "name": "wtf-desktop-ui-audit",
        "version": "2.0.0"
      }]
    },
    "results": [
      {
        "ruleId": "L001",
        "level": "error",
        "message": {"text": "panel1 (100x100+10+10) overlaps panel2 (100x100+50+50)"},
        "locations": [{
          "physicalLocation": {
            "artifactLocation": {"uri": "MainForm.Designer.cs"},
            "region": {"startLine": 42}
          }
        }]
      }
    ]
  }]
}
```

#### JUnit XML Reporter

```xml
<testsuite name="wtf-desktop-ui-audit" tests="5" failures="2" errors="0">
  <testcase name="MainForm_Check" classname="wtf-desktop-ui-audit" time="0.523">
    <failure message="L001: panel1 overlaps panel2">...</failure>
  </testcase>
  <testcase name="SettingsForm_Check" classname="wtf-desktop-ui-audit" time="0.312">
    <failure message="L002: button1 clipped by panel1">...</failure>
  </testcase>
  <testcase name="DashboardForm_Check" classname="wtf-desktop-ui-audit" time="0.445"/>
</testsuite>
```

#### GitHub Actions Reporter

```
// Выводит в stdout в формате, который GitHub Actions парсит автоматически
::warning file=MainForm.Designer.cs,line=42,title=L001 NoOverlaps::panel1 overlaps panel2
::error file=SettingsForm.Designer.cs,line=55,title=L002 NoClipping::button1 clipped by panel1
```

#### Файлы

**Новые:**
```
src/Wtf.DesktopUiAudit/Reporters/
├── SarifReporter.cs        ← new
├── JUnitXmlReporter.cs     ← new
└── GitHubActionsReporter.cs ← new
```

**Оценка:** 2 дня

---

### Phase 7: Test Framework Integration (DONE) ✅

**Цель:** Fluent API для тестирования — MSTest, NUnit, xUnit.

#### Fluent API

```csharp
// MSTest
[TestMethod]
public void MainForm_ShouldHaveValidLayout()
{
    using var form = new MainForm();
    form.Should().PassLayout();        // AssertPass() — no errors/warnings
    form.Should().PassLayout()
        .WithoutErrors();               // Allow warnings
    form.Should().PassLayout()
        .WithRules("L*", "A11y*");     // Only check specific rules
    form.Should().PassLayout()
        .ExcludeRules("L006");         // Exclude specific rules
}

[TestMethod]
public void SettingsForm_ShouldNotHaveAccessibilityIssues()
{
    using var form = new SettingsForm();
    form.Should().PassAccessibility(); // Only A11y rules
}

[TestMethod]
public void DashboardForm_ShouldMatchBaseline()
{
    using var form = new DashboardForm();
    form.Should().MatchBaseline("DashboardForm");
}

// NUnit
[Test]
public void MainForm_Layout_IsValid()
{
    var form = new MainForm();
    form.CheckLayout();  // NUnit-compatible
}

// xUnit
[Fact]
public void MainForm_Layout_ShouldBeValid()
{
    LayoutChecker.Check<MainForm>().IsPass.Should().BeTrue();
}
```

#### Реализация

**Новые файлы:**
```
src/Wtf.DesktopUiAudit/
├── Testing/
│   ├── LayoutAssertions.cs     ← MSTest extensions
│   ├── LayoutExtensions.cs     ← NUnit extensions
│   └── XUnitExtensions.cs      ← xUnit extensions
```

**Изменения:**
```
tests/Wtf.DesktopUiAudit.Tests/
└── FluentApiTests.cs           ← tests for fluent API
```

#### Тесты
- `FluentApiTests.cs` — каждый метод API

**Оценка:** 2 дня

---

### Phase 8: Autofix 2.0 (Roslyn-based)

**Цель:** Заменить text-based autofix на Roslyn AST manipulation.

#### Текущая проблема
Text-based replacement (`string.Replace`, regex) — хрупкий, ломается на whitespace, reordering, comments.

#### Архитектура

```csharp
public interface ICodeFixProvider
{
    string FixId { get; }
    Task<string?> FixAsync(SyntaxTree syntaxTree, Diagnostic diagnostic, 
        TextLoader textLoader, CancellationToken cancellationToken);
}

// Roslyn-based fixer (пример)
public class UnparentedWidthFixer : ICodeFixProvider
{
    public string FixId => "WFL001";
    
    public async Task<string?> FixAsync(SyntaxTree tree, Diagnostic diagnostic,
        TextLoader textLoader, CancellationToken ct)
    {
        var root = await tree.GetRootAsync(ct);
        var diagnosticSpan = diagnostic.Location.SourceSpan;
        
        // Find the Width assignment
        var assignment = root.FindNode(diagnosticSpan)
            .AncestorsAndSelf<AssignmentExpressionSyntax>()
            .First(a => a.Left is MemberAccessExpressionSyntax mae 
                     && mae.Name.Identifier.Text == "Width");
        
        // Replace with Anchor pattern
        var newAssignment = assignment.WithLeft(
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                assignment.Left,
                SyntaxFactory.IdentifierName("Anchor")));
        
        // ... build new tree
    }
}
```

#### CLI команды

```bash
# Roslyn-based autofix
wtf-desktop-ui-audit fix src --roslyn --dry-run
wtf-desktop-ui-audit fix src --roslyn --include-warnings

# Review changes
wtf-desktop-ui-audit fix review <diff-file.patch>
```

#### Файлы

**Новые:**
```
src/Wtf.DesktopUiAudit/
└── CodeFix/
    ├── CodeFixProvider.cs        ← interface + base
    ├── CodeFixEngine.cs          ← Roslyn engine
    └── CodeFixers/
        ├── UnparentedWidthFixer.cs    ← Roslyn version
        ├── AutoSizeConflictFixer.cs   ← Roslyn version
        ├── ManualLocationInFlowFixer.cs
        └── FixedSizeInFlowFixer.cs
```

**Удалённое (deprecated → removed):**
```
src/Wtf.DesktopUiAudit/AutoFix/        ← removed, replaced by CodeFix/ (Roslyn AST)
```

**Оценка:** 4-5 дней

---

### Phase 9: CLI Enhancement

**Цель:** Улучшенный CLI — новые команды, улучшенный UX.

#### Новые команды

```bash
# New commands
wtf-desktop-ui-audit doctor               # Diagnose environment, dependencies
wtf-desktop-ui-audit rules                # List all rules with descriptions
wtf-desktop-ui-audit profiles             # List available rule profiles
wtf-desktop-ui-audit diff                 # Compare current run vs last run
wtf-desktop-ui-audit trend                # Show trend over last N runs
wtf-desktop-ui-audit schema               # Output JSON schema for config
wtf-desktop-ui-audit snapshot capture     # Capture screenshot baseline
wtf-desktop-ui-audit snapshot compare     # Compare against baseline
wtf-desktop-ui-audit snapshot update      # Update baseline
```

#### Улучшения UX

```bash
# Interactive mode (TUI)
wtf-desktop-ui-audit check app.dll --interactive
  # Показывает issues в стиле fzf/skim — фильтрация, навигация, подсветка

# Watch mode (dev)
wtf-desktop-ui-audit watch src/*.cs --interval 5000
  # Перезапуск при изменении файлов, diff против предыдущего результата

# Parallel mode (scan)
wtf-desktop-ui-audit scan build/ --parallel 4
  # Проверка форм параллельно (N потоков)
```

#### Файлы

**Изменения:**
```
cli/Wtf.DesktopUiAudit.Cli/Program.cs  ← extensive rewrite
cli/Wtf.DesktopUiAudit.Cli/            ← new commands
```

**Оценка:** 3-4 дня

---

### Phase 10: CI/CD Integration

**Цель:** Глубокая интеграция с CI/CD платформами.

#### GitHub Actions (Enhanced)

```yaml
name: UI Layout Check

on:
  pull_request:
    paths:
      - '*.cs'
      - '*.Designer.cs'

permissions:
  contents: read
  security-events: write  # For SARIF upload

jobs:
  layout-check:
    runs-on: windows-latest
    steps:
      - uses: actions/checkout@v4
      
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '8.0.x'
      
      - name: Build
        run: dotnet build -c Release
      
      - name: Layout check (SARIF)
        run: |
          dotnet tool install -g Wtf.DesktopUiAudit.Cli
          wtf-desktop-ui-audit scan bin/Release/net8.0-windows/ \
            --format sarif \
            --report-file layout-results.sarif \
            --github-actions
      
      - name: Upload SARIF
        uses: github/codeql-action/upload-sarif@v3
        with:
          sarif_file: layout-results.sarif
          category: layout
      
      - name: Check for regressions
        run: |
          wtf-desktop-ui-audit diff --against .layoutguard/baseline.sarif
          # Fails if error count increased
```

#### GitLab CI

```yaml
layout-check:
  stage: test
  image: mcr.microsoft.com/dotnet/sdk:8.0
  script:
    - dotnet build -c Release
    - dotnet tool install -g Wtf.DesktopUiAudit.Cli
    - wtf-desktop-ui-audit scan bin/Release/net8.0-windows/ --format sarif --report-file results.sarif
  artifacts:
    reports:
      codequality: results.sarif
```

#### Docker

```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:8.0 as build
WORKDIR /src
COPY . .
RUN dotnet build -c Release

FROM mcr.microsoft.com/dotnet/runtime:8.0
WORKDIR /app
COPY --from=build /src/bin/Release/net8.0-windows/ .
COPY --from=build /src/cli/Wtf.DesktopUiAudit.Cli/bin/Release/net8.0/publish/ /usr/local/bin/
ENTRYPOINT ["wtf-desktop-ui-audit", "scan", "."]
```

#### Тренды

```bash
# Записывает метрики после каждого запуска
# .layoutguard/metrics.json
{
  "runs": [
    { "timestamp": "2026-11-06T15:00:00Z", "errors": 5, "warnings": 12, "forms": 8, "controls": 234, "renderTimeMs": 450 },
    { "timestamp": "2026-11-06T16:00:00Z", "errors": 3, "warnings": 10, "forms": 8, "controls": 240, "renderTimeMs": 480 }
  ]
}
```

**Оценка:** 2-3 дня

---

### Phase 11: Multi-Framework Support (WPF) (DONE) ✅

**Цель:** Добавить поддержку WPF.

#### Архитектура — РЕАЛИЗОВАНО

```
src/Wtf.DesktopUiAudit.Wpf/
├── WpfInspector.cs          ✅ IInspector<Window>
├── WpfControlRect.cs        ✅ ControlSnapshot (WPF-specific)
├── WpfWalker.cs             ✅ Recursive walk of VisualTree
└── Headless/WpfRules/
    ├── AlignmentConflictRule.cs ✅ WPF001
    ├── MarginOverflowRule.cs    ✅ WPF002
    └── CanvasDetachmentRule.cs  ✅ WPF003
```

#### Abstraction

```csharp
// Базовый класс для snapshot
public abstract class ControlSnapshot
{
    public string Name { get; }
    public string Type { get; }
    public Rect Bounds { get; }
    public abstract Dictionary<string, object?> Properties { get; }
    public abstract AccessibilityInfo? Accessibility { get; }
}

// WinForms версия
public class WinFormsSnapshot : ControlSnapshot
{
    public DockStyle Dock { get; }
    public AnchorStyles Anchor { get; }
    public override Dictionary<string, object?> Properties => new() {
        { "Dock", Dock },
        { "Anchor", Anchor },
        { "AutoSize", AutoSize }
    };
}

// WPF версия
public class WpfSnapshot : ControlSnapshot
{
    public HorizontalAlignment HorizontalAlignment { get; }
    public VerticalAlignment VerticalAlignment { get; }
    public double Margin { get; }
    public override Dictionary<string, object?> Properties => new() {
        { "HorizontalAlignment", HorizontalAlignment },
        { "VerticalAlignment", VerticalAlignment },
        { "Margin", Margin }
    };
}
```

#### Reuse

Общие правила (Layout, A11y) работают поверх абстрактного `ControlSnapshot`:
```csharp
// Generic rules work on any snapshot type
public class NoOverlapsRule<T> : IRule<T> where T : ControlSnapshot
{
    public IReadOnlyList<LayoutIssue> Check(RuleContext<T> context)
    {
        var bounds = context.Snapshots.Select(s => s.Bounds);
        // Layout logic is framework-agnostic
    }
}
```

#### Оценка: WPF
- **WpfInspector + WpfSnapshot + WpfWalker**: 3-4 дня
- **Port rules (10 layout + 10 a11y)**: 3-4 дня (многое reusable)
- **WPF tests + integration**: 2 дня
- **Итого: 8-10 дней**

#### Оценка: Avalonia/Uno/MAUI
- Каждый: ~10-15 дней (зависит от сложности UI фреймворка)
- **Рекомендация:** Avalonia второй, Uno/MAUI по запросу

---

## Итоговый roadmap

```
Phase 0: Stabilize ✅
  └─ 28 tests, L001-L010, WFL001-WFL005, CLI, CI/CD

Phase 1: Rule Engine Foundation ✅ DONE
  └─ IRule, RuleRegistry, RuleProfile, RuleFilter

Phase 2: Accessibility Rules ✅ DONE
  └─ 10 WCAG 2.2 rules, ColorContrast utility

Phase 3: Performance Rules ✅ DONE
  └─ 5 PERF rules (control count, render time, nesting)

Phase 4: Visual Regression ✅ DONE
  └─ Screenshot capture, image diff, baseline management

Phase 5: Configuration System ✅ DONE
  └─ .layoutguard.json v2, profiles, ignores, reporting config

Phase 6: Advanced Reporters ✅ DONE
  └─ SARIF, JUnit XML, GitHub Actions annotations

Phase 7: Test Framework Integration ✅ DONE (Enhanced)
  └─ Fluent API: CheckLayout(), PassLayout(), AssertPass(), LayoutAssertException

Phase 8: Autofix 2.0 (Roslyn) ✅ DONE
  └─ AST-based code fix provider (WFL001-WFL005), legacy text-based removed

Phase 9: CLI Enhancement ✅ DONE
  └─ doctor, rules, profiles, diff, trend, schema, snapshot (partial)

Phase 10: CI/CD Integration ✅ DONE
  └─ SARIF upload, Docker image, trend tracking, multi-job workflow

Phase 11: WPF Support ✅ DONE
  └─ WpfInspector ✅, WpfWalker ✅, WpfControlRect ✅
  └─ 3 WPF rules: WPF001 (Alignment), WPF002 (Margin), WPF003 (Canvas)
  └─ CLI: check-wpf command

Phase 12: Avalonia Support ✅ DONE
  └─ AvaloniaInspector ✅, AvaloniaWalker ✅, AvaloniaControlRect ✅
  └─ 3 Avalonia rules: AVAL001 (Alignment), AVAL002 (Margin), AVAL003 (Canvas)
  └─ CLI: check-avalonia command
  └─ 15 MSTest unit tests — all passing

Phase 13: Visual Regression + GitLab Reporter + Watch Mode ✅ DONE
  └─ SnapshotTester ✅ (capture/compare/update with diff overlay)
  └─ GitLabReporter ✅ (CI JSON format compatible with GitLab Code Quality)
  └─ CLI: snapshot capture|compare|update, watch
  └─ ScreenshotCapture improved (FindDiffRegions with flood-fill)
  └─ Baseline management: .layoutguard/baselines/, .layoutguard/diffs/

Phase 14: Visual Screenshot Analysis (Heuristic + External Vision) ✅ DONE
  └─ ScreenshotImage ✅ (ImageSharp wrapper)
  └─ HeuristicAnalyzer ✅ (orchestrator for 6 visual rules)
  └─ VIS001 EmptyAreaWarning ✅
  └─ VIS002 TextOverflowDetection ✅
  └─ VIS003 VisualAlignmentIssue ✅
  └─ VIS004 ColorAnomaly ✅
  └─ VIS005 ControlClipping ✅
  └─ VIS006 LowVisualDensity ✅
  └─ IVisionBackend + ExternalVisionBackend ✅ (HTTP/LLM, NO ONNX)
  └─ CLI: visual analyze command ✅
  └─ Layer 2: External APIs (OpenAI-compatible, Ollama, Groq) ✅
  └─ Layer 2: ONNX/Moondream2 ❌ НЕ реализуем — используем ExternalVisionBackend

────────────────────────────────────────
TODO (All tests written — remaining: coverage increase)
  └─ Layer 1: EmptyAreaAnalyzerTests ✅
  └─ Layer 1: TextOverflowAnalyzerTests ✅
  └─ Layer 1: AlignmentAnalyzerTests ✅
  └─ Layer 1: ClippingAnalyzerTests ✅
  └─ Layer 1: ColorAnalyzerTests ✅
  └─ Layer 1: DensityAnalyzerTests ✅
  └─ Layer 1: HeuristicAnalyzerIntegrationTests ✅
  └─ Layer 2: ExternalVisionBackendTests ✅
  └─ Layer 2: VisionAnswerParserTests ✅
  └─ Layer 2: VisionQaJsonParserTests ✅
  └─ Coverage threshold (coverlet.msbuild) ✅ (Threshold=50, ThresholdType=line, ThresholdStat=minimum)
  └─ test.runsettings ✅
  └─ Layer 3: FormExtensionsTests ✅
  └─ Layer 3: LayoutExtensionsBaselineTests ✅
  └─ Layer 3: LayoutCheckerAsyncTests ✅
  └─ Layer 3: LayoutCheckerVisualTests ✅
  └─ Layer 3: LayoutCheckerConfigTests ✅
  └─ Layer 3: VisionBackendFactoryTests ✅
  └─ Layer 3: VisionAnalysisResultTests ✅
  └─ Layer 3: UiElementTests ✅
  └─ Layer 3: ScreenshotCaptureTests ✅
  └─ Layer 4: RemainingHeadlessRuleTests ✅ (15 rules: ZoomDistortion, RenderTimeLimit, LargeControlCount, DeepNesting, LowContrastColor, SmallInteractiveTarget, FontTooSmall, TabStopOnDisabled, MissingLabel, ScrollAccessible, AutoSizeCorrect, MinimumSize, TlpOverflow, TlpAutoSizeConflict, ControlCountLimit)

────────────────────────────────────────
TOTAL (core + WPF + Avalonia + Visual Regression + Visual Analysis): ~50+ days (all implemented ✅)
PROJECTS: 6 (Core, Analyzers, Cli, Wpf, Avalonia, Tests)
REPORTERS: 7 (Console, JSON, HTML, SARIF, JUnit XML, GitHub Actions, GitLab)
TESTS: 1187 all passing
```

---

## Итоговая архитектура

```
┌─────────────────────────────────────────────────────────────┐
│                    Ultimate Headless UI Testing             │
│                                                             │
│  CLI Layer                                                  │
│  ┌─────────────────────────────────────────────────────┐   │
│  │ wtf-desktop-ui-audit check | scan | fix | report | init    │   │
│  │ wtf-desktop-ui-audit snapshot capture | compare | update   │   │
│  │ wtf-desktop-ui-audit diff | trend | rules | profiles       │   │
│  │ wtf-desktop-ui-audit doctor | watch                        │   │
│  └─────────────────────────────────────────────────────┘   │
│                                                             │
│  Library Layer (NuGet)                                      │
│  ┌──────────┐ ┌──────────┐ ┌──────────┐ ┌──────────────┐  │
│  │WinForms  │ │ WPF      │ │ Avalonia │ │ Custom ...   │  │
│  │Inspector │ │Inspector │ │ Inspector│ │ Inspector    │  │
│  └────┬─────┘ └────┬─────┘ └────┬─────┘ └──────┬───────┘  │
│       └─────────────┴─────────────┴──────────────┘         │
│                          ▼                                  │
│              ┌─────────────────────┐                        │
│              │   Rule Engine       │                        │
│              │                     │                        │
│              │ Categories:         │                        │
│              │ • Layout (L001-L025)│                        │
│              │ • Accessibility    │                        │
│              │ • Performance      │                        │
│              │ • Visual Regression│                        │
│              │ • User-defined     │                        │
│              └─────────────────────┘                        │
│                          ▼                                  │
│              ┌─────────────────────┐                        │
│              │  Reporter Pipeline  │                        │
│              │ • Console           │                        │
│              │ • JSON              │                        │
│              │ • HTML              │                        │
│              │ • SARIF             │                        │
│              │ • JUnit XML         │                        │
│              │ • GitHub Actions    │                        │
│              │ • GitLab            │                        │
│              │ • Trend             │                        │
│              └─────────────────────┘                        │
│                                                             │
│  Test Framework Integration                                 │
│  ┌──────────┐ ┌──────────┐ ┌──────────┐                    │
│  │ MSTest   │ │ NUnit    │ │ xUnit    │                    │
│  │.Should() │ │.Check()  │ │.Check()  │                    │
│  └──────────┘ └──────────┘ └──────────┘                    │
│                                                             │
│  Autofix Layer                                              │
│  ┌─────────────────────────────────────────────────────┐   │
│  │ Roslyn AST-based code fix provider                   │   │
│  │ • UnparentedWidth → Anchor pattern                   │   │
│  │ • AutoSizeConflict → Remove conflict                 │   │
│  │ • ManualLocationInFlow → Auto-arrange                │   │
│  └─────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────┘
```

---

## Risk Analysis

| Risk | Impact | Mitigation |
|------|--------|------------|
| Headless screenshot on Linux/macOS | Visual regression won't work | Use Wine/Docker/CI with virtual display |
| WPF headless rendering complexity | Phase 11 задержка | Start with WinForms-only, add WPF later |
| Color contrast calculation accuracy | False positives on a11y | Use official WCAG formulas, allow threshold config |
| SARIF schema complexity | Reporter bugs | Copy reference from Microsoft's SARIF samples |
| Roslyn autofix breaking changes | Code corruption | Always --dry-run first, generate patch file |
| Large control trees (1000+ controls) | Performance | Timeout + parallel rules |

---

## Decision Log

| Date | Decision | Rationale |
|------|----------|-----------|
| 2026-11-06 | Start with WinForms, not WPF | WinForms проще для headless, больше legacy проектов с layout багами |
| 2026-11-06 | Rule engine before visual regression | Rules — core value, visual regression — nice-to-have |
| 2026-11-06 | SARIF over custom format | Industry standard, GitHub/GitLab/Azure DevOps native support |
| 2026-11-06 | Text-based autofix deprecated in favor of Roslyn | Text replacement is fragile; AST manipulation is safe |
| 2026-11-06 | Keep STA-threaded approach over FlaUI | FlaUI requires interactive desktop; STA works in CI |
| 2026-11-06 | Control snapshot extends to `ControlRect` | Backward compatible — current `ControlRect` stays, adds abstract base |
| 2026-11-10 | MAUI — нет (с тригером), Uno — spike 1 день, не обязательство | MAUI/WinUI3 без headless в CI = дорого/хрупко; у Uno есть официальный Skia headless host, но ноль сигнала спроса — решение зафиксировано, чтобы не переспоривать каждые полгода |
| 2026-11-10 | Продуктовый приоритет: F3 Action → F1 DPI-матрица → F2 RTL → F4 init --tests → F5 структурный baseline | UVP = headless-проверка layout в CI; сначала упаковка в минимальную внешнюю ценность, потом расширение матриц |
| 2026-11-10 | F5 (структурный baseline) отменена; F1–F4 реализованы (a7a0c0e, 3037cc8, 13e5a7f) | Собственное условие F5 «делать только при боли от ложных пиксельных различий» не наступило: диф-regрессия уже покрыта `diff`/`diff --json` + Action; 3-4 дня на дублирование не оправданы. Возврат — по запросу пользователя |
| 2026-11-10 | Uno spike выполнен — headless работает; experimental-модуль НЕ строится | `Uno.WinUI.Runtime.Headless` (только preview 7.x) даёт реальные bounds без дисплея, overlaps-правило отработало — recipe в `samples/uno-headless-spike/`. Модуль ждёт спроса (сигнал = 0); при старте учитывать native `WithDpi()` host'а как эталон для F1-эмyляции |

---

## Migration Guide (from v1 to v2)

```bash
# Old v1 config
wtf-desktop-ui-audit init  # → .layoutguard.json (v1 format)

# Auto-migrate to v2
wtf-desktop-ui-audit doctor  # detects v1 config, offers migration

# New v2 config
{
  "version": "2.0",
  "rules": { ... },
  "headless": { ... },
  "ignores": { ... },
  "reporting": { ... }
}
```

**Breaking changes:**
- `LayoutReport.AssertPass()` stays (backward compatible)
- `RuleRegistry` replaces hardcoded rule list in `LayoutChecker`
- `ControlRect` adds `Accessibility` property (new field, optional)
- CLI `fix` command uses Roslyn AST only (legacy text-based removed)

---

## Production-Readiness Audit

### 🔴 Critical (блокируют релиз)

| # | Проблема | Что делать |
|---|----------|------------|
| C1 | **8 CVE в SixLabors.ImageSharp 3.1.5** (5 High) | Поднять до `4.1.3` |
| C2 | **Нет покрытия кода тестами** — `coverlet.msbuild` отсутствует | Добавить пакет + порог покрытия |
| C3 | **CI пропускает ExtendedTests** (722 строки) — фильтр `--filter "!~ExtendedTests"` | Убрать фильтр из `.github/workflows/ci.yml` |

### 🟡 High

| # | Проблема |
|---|----------|
| H1 | Нет `.editorconfig` — нет единого стиля кода |
| H2 | Нет `<TreatWarningsAsErrors>` — 16 warnings в билде проходят |
| H3 | Docker `docker-test` job сломан — Dockerfile использует Windows Nano Server, CI запускает на `ubuntu-latest` |

### 🟠 Medium

| # | Проблема |
|---|----------|
| M1 | Нет `<Authors>` в 4 packable-проектах |
| M2 | WPF проект: дублирующийся `<ProjectReference>` на строке 15 |
| M3 | `ExternalVisionBackend.py` — это C# код (мертвый файл рядом с настоящим `.cs`) |
| M4 | WPF/Avalonia проекты без `<PackageTags>`, `<Description>`, `<PackageLicenseExpression>` |

### 🟢 Low

| # | Проблема | Статус |
|---|----------|--------|
| L1 | Нет `CHANGELOG.md` | ✅ Добавлен |
| L2 | Нет корневого `README.md` | ✅ Добавлен |
| L3 | Нет XML-документации в Analyzers и CLI | ✅ Заполнена для всех 5 analyzers, Program.cs, TrendReporter.cs |
| L4 | Нет структурированного логирования (везде `Console.WriteLine`) | ⏳ Отложено (CLI утилита, не библиотека) |
| L5 | Нет `<PackageReadmeFile>` / `<PackageIcon>` в пакетах | ⏳ Отложено (требует создания icon.png) |
| L6 | Docker-образ только для Windows | ✅ Исправлен — multi-stage с Linux `sdk:8.0` и `runtime:8.0` |

### Порядок выполнения

1. **Quick wins:** ✅ M2 (дубликат ProjectReference), ✅ M3 (удалён ExternalVisionBackend.py)
2. **Critical:** ✅ C1 (ImageSharp 4.1.3), ✅ C2 (coverlet.msbuild + CollectCoverage=true + threshold), ✅ C3 (убран фильтр ExtendedTests)
3. **High:** ✅ H1 (.editorconfig), ✅ H2 (TreatWarningsAsErrors в Directory.Build.props), ✅ H3 (Dockerfile → Linux)
4. **Medium:** ✅ M1 (убран выдуманный Authors), ✅ M4 (PackageTags/Description добавлены)
5. **Low:** ✅ L1-L2-L6 (docs + Docker fix), ✅ L3 (XML-доки), ⏳ L4-L5 (отложено)

### Тестовое покрытие: Дорожная карта → ≥95% line / ≥90% branch

> **Статус 2026-11-10: план закрыт (все чекбоксы ниже отмечены по факту).** Покрытые пункты:
> CodeFix — `CodeFixEngineTests`/`CodeFixProviderTests`; heuristic-анализаторы — реальные PNG
> (`TestImageHelper`, `VisualAnalysisTests`/`VisualAnalysisUnitTests`); vision-бэкенды — моки HTTP
> (`VisionBackendFactoryTests`, парсер-тесты); `SnapshotTesterTests`, `ScreenshotImageTests`,
> `CliFunctionalTests` (exit codes/stdout/temp), `LayoutCheckerTests`+async/visual/config,
> `ControlWalkerTests`, edge-cases headless-правил, `RuleRegistryTests` (RegisterFromAssembly),
> `LintConfigTests`/`ConfigurationTests`; WPF/Avalonia — отдельные suites (гейты ≥70/≥30).
> Оставшийся пробел до ≥95% line — не «задачи», а длинный хвост веток; дальше только по метрике,
> этот список более не авторитетен.

**Текущее:** 72% line, 67.49% branch, 82.43% method (2026-11-09, 1268 тестов, 0 failures).
**Целевое:** ≥95% line, ≥90% branch.
**Метрика:** `dotnet test --collect:"XPlat Code Coverage" --settings test.runsettings` → OpenCover формат.
**Все тесты написаны (~1187+):** Phase 0-8 полностью покрыты + новые тесты для CLI, FormExtensions, LayoutExtensions baseline, LayoutChecker async/visual, VisionBackendFactory, VisionAnalysisResult, UiElement, LayoutChecker configured registry, 15 headless rules (ZoomDistortion, RenderTimeLimit, LargeControlCount, DeepNesting, LowContrastColor, SmallInteractiveTarget, FontTooSmall, TabStopOnDisabled, MissingLabel, ScrollAccessible, AutoSizeCorrect, MinimumSize, TlpOverflow, TlpAutoSizeConflict, ControlCountLimit), CreateConfiguredRegistry, HeuristicAnalyzer edge cases, EmptyAccessibleNameRule, ColorOnlyInfoRule, NoOverlapsRule, NoClippingRule, NoGapsRule, DockHierarchyRule, CheckWithVisual disabled/layer paths, UnparentedWidthCodeFix.
**Осталось:** WPF (70% гейт), Avalonia (30% гейт) и Analyzers (85%) закрыты с тех пор; точный
процент см. в свежем прогоне с coverage.

---

### Фаза 0: Fix Coverage Infrastructure ✅

**Цель:** Заставить `coverlet.msbuild` корректно собирать метрики для MSTest v3.

#### Задачи
- [x] Проверить `Directory.Build.props`: `<CollectCoverage>true</CollectCoverage>`, `<CoverletOutputFormat>opencover</CoverletOutputFormat>`, `<CoverletOutput>./coverage/coverage.opencover.xml</CoverletOutput>`
- [x] Проверить `coverlet.source MSTest` compatibility: `dotnet test` + `MSTest v3` + `coverlet.msbuild` — работают корректно
- [x] Убедиться, что `coverage.opencover.xml` содержит `visitedSequencePoints > 0`
- [x] Добавить `ExcludeByAttribute` и `ExcludeByFile` в `Wtf.DesktopUiAudit.Tests.csproj`
- [x] Coverage report генерируется в `tests/Wtf.DesktopUiAudit.Tests/coverage/coverage.opencover.xml`
- [x] Добавить `CoverletReportThreshold=50` для enforcement минимального покрытия
- [x] Добавить `test.runsettings` с `<RunSettings><CodeCoverage><ModulePaths><exclude>...</exclude></ModulePaths></CodeCoverage></RunSettings>`

#### Файлы
| Файл | Описание |
|------|----------|
| `tests/Wtf.DesktopUiAudit.Tests/Wtf.DesktopUiAudit.Tests.csproj` | Coverlet настройки |

**Оценка:** 0.5 дня
**Статус:** ✅ DONE — CollectCoverage=true, threshold=50, все настройки в .csproj

---

### Фаза 1: Easy Wins (Pure Logic & Helpers)

**Цель:** Быстрое покрытие чистых методов без UI/AST/Zависимостей.
**Ожидаемый прирост:** +15-20% line.

#### 1.1 reporters — HtmlReporter, JsonReporter, TrendReporter

**Файлы:**
| Файл | Строк | Ожидаемый % |
|------|-------|-------------|
| `Reporters/HtmlReporter.cs` | ~250 | 0 → 95 |
| `Reporters/JsonReporter.cs` | ~100 | 0 → 95 |
| `Reporters/TrendReporter.cs` | ~150 | 0 → 90 |

**Подход:**
- `HtmlReporter.Save()` — создать `HtmlReporterTests.cs` с `LayoutReport`-моками, проверить генерацию HTML-строк и сохранение файлов (`Path.GetTempPath()`)
- `JsonReporter.Save()` — аналогично, проверка JSON-сериализации
- `TrendReporter.RecordRun()` + `LoadTrend()` / `ComputeTrendDelta()` — моки JSON-файлов, проверка diff-логики

#### 1.2 helpers — ColorContrast, TabOrder, TouchTargetSize

**Файлы:**
| Файл | Строк | Ожидаемый % |
|------|-------|-------------|
| `ColorContrast.cs` | ~80 | 0 → 100 |
| `TabOrder.cs` | ~60 | 0 → 100 |
| `TouchTargetSize.cs` | ~30 | 0 → 100 |

**Подход:** Чистые математические методы → trivially testable unit tests.

#### 1.3 config — LintConfig, ConfigLoader

**Файлы:**
| Файл | Строк | Ожидаемый % |
|------|-------|-------------|
| `Config/LintConfig.cs` | ~100 | 0 → 90 |
| `Config/ConfigLoader.cs` | ~150 | 0 → 85 |

**Подход:** JSON-сериализация/deser с `System.Text.Json`, моки файлов, проверка default-значений и валидации.

#### 1.4 RuleEngine — RuleRegistry, RuleFilter, RuleProfile

**Файлы:**
| Файл | Строк | Ожидаемый % |
|------|-------|-------------|
| `Rules/RuleRegistry.cs` | ~100 | 0 → 95 |
| `Rules/RuleFilter.cs` | ~60 | 0 → 90 |
| `Rules/RuleProfile.cs` | ~40 | 0 → 100 |

**Подход:** Моки `IRule` + `RuleContext`, проверка регистрации, фильтрации, профилей.

**Оценка:** 2-3 дня

---

### Фаза 2: CodeFix Engine (Roslyn AST)

**Цель:** Покрывать `CodeFixEngine` и конкретные `ICodeFixProvider`-реализации.

#### Задачи
- [x] `CodeFixEngine.cs` — моки Roslyn `Solution`, `Document`, `SyntaxTree`, `Diagnostic`
- [x] `CodeFixers/UnparentedWidthFixer.cs` — тестовые `.cs`-фрагменты, парсинг AST, применение fix, валидация результата
- [x] `CodeFixers/AutoSizeConflictFixer.cs` — аналогично
- [x] `CodeFixers/ManualLocationInFlowFixer.cs` — аналогично
- [x] `CodeFixers/FixedSizeInFlowFixer.cs` — аналогично

#### Подход
Создать `CodeFixIntegrationTests.cs` с inline-строками C#-кода:
```csharp
[TestMethod]
public async Task UnparentedWidthFixer_Fix_RemovesStandaloneWidth()
{
    const string source = "this.button1.Width = 100;";
    var fix = new UnparentedWidthFixer();
    var result = await fix.FixAsync(source, diagnosticSpan);
    Assert.IsFalse(result.Contains(".Width ="));
    Assert.IsTrue(result.Contains("Anchor"));
}
```

**Оценка:** 3-4 дня

---

### Фаза 3: VisualAnalysis Bitmap Analyzers

**Цель:** Покрывать `HeuristicAnalyzer`, `EmptyAreaAnalyzer`, `ColorAnalyzer`, `TextOverflowAnalyzer`, `AlignmentAnalyzer`, `DensityAnalyzer`, `ClippingAnalyzer`.

#### Задачи
- [x] Создать тестовые PNG-байты (100x100, 500x500) для каждого анализатора
- [x] `EmptyAreaAnalyzer` — flood-fill алгоритм, пустые области (>15%)
- [x] `ColorAnalyzer` — контраст, аномалии цветов
- [x] `TextOverflowDetector` — OCR-эмуляция (без реального OCR, проверять bounds-логику)
- [x] `AlignmentChecker` — grid snap (4px)
- [x] `DensityAnalyzer` — cluster detection (>30px gap)
- [x] `VisualClippingDetector` — form bounds check
- [x] `HeuristicAnalyzer` — оркестратор, вызывающий все анализаторы

#### Подход
`ImageSharp` для генерации/загрузки тестовых изображений:
```csharp
[TestMethod]
public void EmptyAreaAnalyzer_DetectsLargeEmptyRegion()
{
    // Создать 200x200 изображение: 50% пустое (white), 50% заполнено (black)
    using var image = new Image<Rgba32>(200, 200);
    image.Mutate(x => x.Fill(Color.White));
    image.Mutate(x => x.Fill(Color.Black, new Rectangle(100, 0, 100, 200)));
    
    var analyzer = new EmptyAreaAnalyzer();
    var result = analyzer.Analyze(image.Bytes);
    
    Assert.AreEqual(1, result.Count); // Одна пустая область
    Assert.IsTrue(result[0].Percentage > 0.4); // >40%
}
```

#### ExternalVisionBackend + ScreenshotCapture.CaptureForm()
- [x] `ExternalVisionBackend.AnalyzeAsync()` — моки `IScreenshotCapture`, проверка вызова `HeuristicAnalyzer`
- [x] `ScreenshotCapture.CaptureForm()` — tricky headless, тестить через `RenderToBitmap` mock

**Оценка:** 3-4 дня

---

### Фаза 4: HTTP Reporter + Snapshot Integration

**Цель:** Покрывать `HttpReporter` (если есть) и `SnapshotTester` интеграции.

#### Задачи
- [x] Если есть HTTP-отправитель отчетов — тесты с `HttpListener` или `WireMock`
- [x] `SnapshotTester.cs` — capture/compare/update baseline, моки файловых систем (`Path.GetTempPath()`)
- [x] `ImageDiff.cs` — `Compare()`, `ComputePixelDiff()`, `FindDiffRegions()` — pixel-level тесты

**Оценка:** 1-2 дня

---

### Фаза 5: CLI Commands

**Цель:** Покрывать CLI-команды через моки `Console` + `File`.

#### Задачи
- [x] `Program.cs` — `check`, `fix`, `report`, `init`, `snapshot`, `watch`, `visual`, `doctor`, `rules`, `profiles`, `diff`, `trend`, `schema`
- [x] Моки `Console.Out` через `StringWriter`
- [x] Моки файловой системы через `TempPath`
- [x] Проверка exit codes и stdout-вывода

```csharp
[TestMethod]
public void Program_CheckCommand_OutputsReport()
{
    var output = new StringWriter();
    Console.SetOut(output);
    
    var args = new[] { "check", "path/to/dll" };
    Program.Main(args);
    
    var result = output.ToString();
    Assert.IsTrue(result.Contains("Issues found:"));
}
```

**Оценка:** 2-3 дня

---

### Фаза 6: Integration + Edge Cases

**Цель:** Покрывать оставшиеся branch-покрытие через edge cases и интеграционные тесты.

#### Задачи
- [x] `LayoutChecker.Check<T>()` + `CheckAsync()` — STA-threaded запуск, timeout, exception handling
- [x] `ControlWalker.Walk()` — глубокая вложенность, циклические ссылки, null-контролы
- [x] Headless rules — edge cases (0 controls, 1 control, all hidden, all disabled)
- [x] WPF/Avalonia inspectors — edge cases
- [x] Plugin system — `RegisterFromAssembly()`
- [x] Configuration — edge cases config-файлов (invalid JSON, missing fields)

**Оценка:** 2-3 дня

---

### Итоговая оценка

| Фаза | Тип | Статус | Тестов |
|------|-----|--------|--------|
| 0 | Infrastructure | ✅ DONE | — |
| 1 | Easy Wins (reporters, helpers, config, rule engine) | ✅ DONE | ~150+ |
| 2 | CodeFix Engine (Roslyn AST) | ✅ DONE | ~50+ |
| 3 | VisualAnalysis Bitmap Analyzers | ✅ DONE | ~130+ |
| 4 | HTTP Reporter + Snapshot Integration | ✅ DONE | ~20+ |
| 5 | CLI Commands | ✅ DONE | ~100+ |
| 6 | Integration + Edge Cases | ✅ DONE | ~100+ |
| 7 | Additional Coverage (FormExtensions, LayoutExtensions baseline, LayoutChecker async/visual, VisionBackendFactory, VisionAnalysisResult, UiElement, ScreenshotCapture) | ✅ DONE | ~50+ |
| 8 | Remaining Headless Rules (15 rules: ZoomDistortion, RenderTimeLimit, LargeControlCount, DeepNesting, LowContrastColor, SmallInteractiveTarget, FontTooSmall, TabStopOnDisabled, MissingLabel, ScrollAccessible, AutoSizeCorrect, MinimumSize, TlpOverflow, TlpAutoSizeConflict, ControlCountLimit) | ✅ DONE | ~90+ |
| **Итого** | | **1268 tests** | |

**Все фазы плана реализованы.** Финальные метрики (2026-11-09): `dotnet test` — 1268 passed / 0 failed; покрытие 72% line / 67.49% branch (порог coverlet: 50%, `ThresholdStat=total`). Осталось:
- Увеличить покрытие до целевых ≥95% line / ≥90% branch
- Добавить тесты для оставшихся uncovered веток (Avalonia/Wpf модули — 0%, Analyzers ~18%)

---

### Приоритизация по критичности

1. 🔴 **Фаза 0** — без покрытия метрики бессмысленны
2. 🟢 **Фаза 1** — Easy Wins, максимальный ROI за минимальное время
3. 🔵 **Фаза 2** — CodeFix (ключевая фича продукта)
4. 🟣 **Фаза 3** — VisualAnalysis (главное USP проекта)
5. 🟡 **Фаза 4-5** — HTTP/Snapshot + CLI (интеграция)
6. 🟠 **Фаза 6** — Integration edge cases (полировка)

---

## Production-Readiness v2 (2026-11-09)

### 🔴 Блокирующие релиз

| # | Проблема | Решение | Статус |
|---|----------|---------|--------|
| P1 | Ноль коммитов в git | .gitignore + initial commit | ✅ |
| P2 | Release-сборка заблокирована лицензией SixLabors ImageSharp 4.1.3 | Перевести `ColorAnalyzer` + `SnapshotTester` на System.Drawing, удалить пакет | ✅ |
| P3 | CI сломан: триггеры на `main` (ветка `master`), тесты запускаются с `--no-build` без сборки тестового проекта, шаг SARIF зовёт несуществующую команду `wtf-desktop-ui-audit scan`, samples-fallback без `UseWindowsForms` | Переписать `ci.yml` | ✅ |
| P4 | Нет релизного конвейера; версия 1.0.0 «сожжена», CHANGELOG с датой `2025-xx-xx` | `publish.yml` по тегу + версия 1.1.0 | ✅ |

### 🟡 Качество инструмента

| # | Проблема | Решение | Статус |
|---|----------|---------|--------|
| Q1 | `VisionAnswerParser` кладёт сырой JSON модели в VIS007 Info | Маппинг `{"issues":[{type,controls,severity,detail}]}` → типизированные VisualIssue | ✅ |
| Q2 | Таймаут чека (30с) < сумма таймаутов vision-вопросов (N×25с) → визуальный чек с 5 вопросами гарантированно убивается | Масштабировать timeout от числа вопросов | ✅ |
| Q3 | `ScreenshotCapture.RenderControl` не Dispose'ит SolidBrush (текут GDI-ручки) | using-var | ✅ |
| Q4 | `Compare`/`FindDiffRegions` — GetPixel по пикселю (минуты на 4K) | LockBits | ✅ |
| Q5 | `fix` мутирует исходники пользователя — проверить dry-run/backup | Атомарная запись + `--dry-run` | ✅ (команда реализована: `fix <file|dir> [--dry-run]`) |

### 🟢 Доверие и долг

| # | Проблема | Решение | Статус |
|---|----------|---------|--------|
| T1 | Тестовые проекты `Wtf.DesktopUiAudit.Avalonia.Tests` / `Wpf.Tests` существуют, но не входят в прогоны | Запустить, починить, включить в CI | ✅ (7 WPF + 15 Avalonia, в slnx и ci.yml) |
| T2 | Analyzers ~18% покрытия | Roslyn Verifier-тесты для WFL001–WFL005 | ✅ (компиляция-тесты pos/neg ×5; попутно исправлен мёртвый баг: цели присваиваний в object-initializer — `IdentifierNameSyntax` — не распознавались, анализаторы никогда не срабатывали на валидном коде; `SyntaxHelpers.TargetName/GetTypeName`) |
| T3 | Нет сканирования CVE зависимостей | `dotnet list package --vulnerable` шаг в CI + Dependabot | ✅ |
| T4 | Порог покрытия `total=50` маскирует пер-модульную деградацию | Вернуть per-module gate после T1/T2 | ⏳ (гейты в csproj добавлены, пороги финализируются по замерам) |
| T5 | CLI грузит проверяемую DLL в свой процесс (нет изоляции) | Отдельный process / collectible ALC | ✅ (`TargetLoadContext` — collectible ALC с probe по каталогу цели; общие контракты резолвятся в Default ради type identity) |
| T6 | Tesseract — тяжёлая native-зависимость ради OCR-хелпера | Сделать опциональным (plugins) | ✅ (PackageReference удалён — OCR-хелпер грузит Tesseract рефлексией и деградирует в ""; пакет был мёртвым грузом: Bitmap→Pix конвертера в Tesseract 5.x нет) |
| T7 | CLI не пакуется как dotnet-tool: `PackAsTool` не поддерживает windows TFM (NETSDK1146), а WinForms хостить некуда | Выбрать модель дистрибуции: `dotnet publish` + GitHub Releases, или вынести WinForms-хост в windows-подпроцесс | ✅ (`release-cli.yml`: tag v* → publish win-x64 → zip → GitHub Release) |

### Порядок выполнения

① P1 ✅ → ② P3 + T3 (CI) → ③ P2 (ImageSharp) → ④ Q1–Q3 → ⑤ T1 (Avalonia/Wpf тесты) → ⑥ P4 (версии + publish) → ⑦ Q4–Q5, T2 по остатку.

---

## Продуктовый roadmap v3 (2026-11-10)

Позиционирование (гипотеза, без интервью): **CI lint/регрессия для desktop .NET UI**. UVP: единственные, кто проверяет реально отрендеренный layout headless на каждом PR. Приоритет фич — по усилению UVP; всё ниже — candidate для следующей реализации.

### F1: DPI/font-матрица `check --dpi 96,120,144 --font-scale 1.0,1.5,2.0` 🔴 приоритет ① — ✅ сделано (a7a0c0e)

Самая частая боль WinForms в проде (клиенты на 125%/150% масштабе), и то, что невозможно поймать глазами на dev-машине.

- Проход по матрице (DPI × font-scale): рендер формы с `DeviceDpi`/`CurrentFont` variation, прогон L00x/L00x-правил на каждом снапшоте.
- Issue-ы annotate контекстом: `L001 @ dpi=120 fontScale=1.5`.
- SARIF/diff поддерживают контекст как часть rule identity (иначе регрессия не отличит «сломалось на 120» от нового overlap на 96).
- MVP: DPI через `SetThreadDpiAwarenessContext` + пересчёт bounds; font-scale через `Font` scale на форме (WinForms не даёт нативной scale-симуляции — documented shortcut).

**Оценка:** 3-4 дня. **Риск:** DPI-вектор в headless CI (`windows-latest` позволяет per-process awareness).

### F2: Локализация / RTL — pseudo-locale overflow 🔴 приоритет ② — ✅ сделано (a7a0c0e)

«Работает на русском, ломается на немецком/арабском» — второй класс layout-багов, продолжение F1.

- Pseudo-locale: раздувание строк +30-40% (`button1` → `[Btttn1xxxx]`), флаг `--pseudo-locale` + флаг `--rtl` (`RightToLeft.Yes`).
- Правила: overflow/ clipping после раздувания; RTL-специфичный overlap (Floating-point mirroring, Anchor Left/Right инверсия).
- Опирается на тот же механизм повторного рендера, что F1 — делать после/вместе с ним.

**Оценка:** 2-3 дня (поверх F1-инфраструктуры).

### F3: GitHub Action + PR-комментарий о регрессии 🟡 приоритет ③ — ✅ сделано (3037cc8)

Превращает инструмент в «встроенного ревьюера»: диф уже есть (`diff --against`), не хватает упаковки.

- `action.yml` (composite, runs-on windows): checkout → build → `wtf-desktop-ui-audit check` → upload baseline артефактом → `diff` против baseline из последней merge-коммиты → комментарий к PR в стиле «+2 errors, -1 warning».
- Baseline-кэш: GitHub cache по ключу `main`-коммита артефакта SARIF.
- Дистрибутив внутри action: zip из GitHub Releases (T7 уже готов).

**Оценка:** 2-3 дня. **Это главный кандидат на «первую внешнюю ценность»** — минимальный порог входа для пользователя.

### F4: `init --tests` — генератор тестов 🟡 приоритет ④ — ✅ сделано (13e5a7f)

- `wtf-desktop-ui-audit init --tests` скаффолдит `LayoutTests.cs` (по тесту на форму, `form.PassLayout()`), подхваченные из уже найденных форм + CI-workflow сниппет.
- Чистый скаффолд кода поверх существующего LayoutExtensions — дёшево, резко снижает time-to-first-check.

**Оценка:** 1 день.

### F5: Структурный layout baseline 🟢 приоритет ⑤ — ❌ ОТМЕНЕНО (2026-11-10)

- Пиксельный снапшот хрупок (шрифты, GPU, темы). Структурный baseline: снапшот дерева (типы, имена, bounds, Dock/Anchor) → JSON, диф «структура сдвинулась» вместо «пикселы изменились».
- Частично перекрывается SARIF-diff (F3) — делать только если появится боль от ложных пиксельных различий.

**Оценка:** 3-4 дня. **Может быть отменено** как дублирование diff.

Отменено сразу после F3–F4 по собственному условию плана: боли от ложнопиксельных различий нет
(снапшот-правила в CI не используются как гейт), а `diff`/`diff --json` + Action уже закрывают
сценарий «что сдвинулось». Возврат — только при реальном запросе пользователя на структурный
baseline bounds/Dock/Anchor.

### Перспектива: Uno Platform (spike, не обязательство)

У Uno есть официальный **headless Skia host** (полный lifecycle окна без дисплея) — единственный из «новых» фреймворков, где headless-чекер технично реалистичен по образцу Avalonia-модуля.

- [x] **Spike за 1 день:** Uno-приложение на Skia-headless → walk visual tree → реальные bounds элементов → прогнать overlaps-правило.
      **✅ Сделано 2026-11-10 — РАБОТАЕТ.** Официальный host `Uno.WinUI.Runtime.Headless` (`UnoPlatformHostBuilder…UseHeadless()`),
      реальные bounds после render-tick (`TransformToVisual(null).TransformBounds`), overlaps-правило отработало
      (A∩B=True, чистые — False).Recipe сохранён: `samples/uno-headless-spike/` (вне slnx — требует preview Uno 7.x SDK и net10.0;
      headless host существует только в preview-версиях). Бонус: у host нативный `WithDpi()`/`WithScale()` — честная DPI-матрица,
      которой нет в WinForms.
- Работает за день → experimental-модуль/ветка, ждёт спроса. Не работает → вопрос закрыт.
  → Работает; модуль НЕ строится до появления спроса (аудитория Uno мала, сигнал спроса = 0).
- Продуктивного решения не требуется до появления запроса от пользователей (аудитория Uno мала, сигнал спроса = 0).

### MAUI: отложено с явным тригером

MAUI на Windows = WinUI 3, официального headless-раннера в CI нет (тесты требуют реальное активированное окно) — цена входа высокая, хрупкость большая. **Пересмотреть, когда:** у MAUI/WinUI3 появится официальный headless host или зрелый layout/screenshot API без активации окна.

### Порядок

F3 ✅ → F1 ✅ → F2 ✅ → F4 ✅ → F5 ❌ (отменена, см. Decision Log); Uno-spike — в любой момент, 1 день. Параллельно, вне кода: proof-point — прогнать инструмент по открытым WinForms-репозиториям и опубликовать «N реальных багов найдено» (главная слабость продукта — отсутствие доказательств ценности, а не покрытие фреймворков).
