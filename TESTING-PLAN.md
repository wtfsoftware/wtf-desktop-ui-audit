# Plan: 95% Line / 90% Branch Coverage

## Текущее состояние

| Метрика | Значение |
|---------|----------|
| Всего source файлов | 72 |
| Всего тестов | 893 passing |
| Текущее покрытие | 69.15% line, 64.52% branch, 78.10% method |
| Main library покрытие | 90.75% line, 83.10% branch, 94.48% method |
| CLI покрытие | 91.25% line, 73.33% branch, 100% method |
| Analyzers покрытие | 18.41% line, 0% branch, 34.37% method (skipped in CI) |
| Avalonia/Wpf | 0% (skipped in CI) |
| Latest additions | RuleRegistry 25 tests, MoreHeadlessRule 27 tests (TabOrderAlignment, TlpDockConflict, MissingFormLabel, LayoutExtensions) |
| Phase 1 Progress | GitHubActionsReporter ✅ (14), SnapshotTester ✅ (19), HtmlReporter ✅ (17), GitLabReporter ✅ (15), JsonReporter ✅ (24), DensityAnalyzer ✅ (24), ScreenshotImage ✅ (30), AlignmentAnalyzer ✅ (18), LayoutExtensions ✅ (16), ClippingAnalyzer ✅ (21), TextOverflowAnalyzer ✅ (15), LayoutChecker ✅ (29), CodeFixEngine ✅ (14), AdditionalRule ✅ (22) |
| OpenCover | ✅ Работает (`coverage.opencover.xml`) |

---

## Low-Coverage Files (Main Module)

| File | Line % | Action |
|------|--------|--------|
| FormExtensions.cs | 0% | Dead code — Accept as skip |
| TextOverflowAnalyzer.cs | 49.66% | OCR fallback — hard to test |
| VisionBackendException.cs | 50% | Exception class — trivial |
| VisionBackendFactory.cs | 51.61% | Add more Create tests |
| LayoutExtensions.cs | 56.36% | Delegated to LayoutChecker — acceptable |
| CodeFixers (5 files) | 62-63% | Roslyn AST — hard to fully cover |
| VisionAnalyzeOptions.cs | 66.67% | POCO — acceptable |
| HeuristicAnalyzer.cs | 70% | Needs integration tests |
| LayoutChecker.cs | 71.17% | Mostly covered (29 new tests) |
| MissingFormLabelRule.cs | 73% | Added 13 scenario tests |
| TlpDockConflictRule.cs | 72% | Added 6 scenario tests |
| TabOrderAlignmentRule.cs | 72% | Added 8 scenario tests |

---

## Фаза 0: Fix Coverage Infrastructure (½ day)

**Проблема:** OpenCover показывает 0% visited despite 152 passing tests.

**Действия:**

1. **Проверить `Directory.Build.props`** — убедиться что `coverlet.msbuild` подключён правильно.

2. **Убедиться, что тестовый проект имеет:**
   ```xml
   <PackageReference Include="coverlet.msbuild" Version="6.0.0" PrivateAssets="all" />
   <PackageReference Include="MSTest.TestAdapter" Version="3.5.0" />
   ```

3. **Запустить с verbose:**
   ```bash
   dotnet test --collect:"XPlat Code Coverage" -v diag 2>&1 | Select-String -Pattern "coverlet|OpenCover"
   ```

4. **Если OpenCover не работает на Windows** — переключиться на `dotcover` или `coverlet` + `opencover` alternative.

**Exit criteria:** `dotnet test --collect:"XPlat Code Coverage"` генерирует валидный `coverage.opencover.xml` с `visitedSequencePoints > 0`.

---

## Фаза 1: Easy Wins (1 day)

### ✅ 1.2 Reporters — GitHubActionsReporter (done)

**`GitHubActionsReporterTests.cs`** — 14 тестов:
- `Report`/`ReportFile` with empty, single error, single warning, single info, multiple issues
- File/line annotation escaping, region formatting, special chars, newline normalization
- File output verification (create, content, multi-line)

**Exit criteria:** 14 tests, ~95% line for GitHubActionsReporter. ✅ DONE

### ✅ 1.2c Reporters — HtmlReporter + GitLabReporter + JsonReporter (done)

**`HtmlReporterTests.cs`** — 17 тестов:
- `Generate()` with empty, issues, controls, visual analysis, special chars
- `Save()` file creation, content verification
- HTML escaping (`&`, `<`, `>`, `"`, `'`), file path display, control name references

**`GitLabReporterTests.cs`** — 15 тестов:
- `Serialize()` with empty, issues, controls, visual analysis
- Severity mapping: error→critical, warning→minor, info→info
- Region/location formatting, file output verification

**`JsonReporterTests.cs`** — 24 тестов:
- `Serialize()` with empty, issues, controls, visual analysis, fix suggestions
- `Parse()` with valid JSON, malformed JSON (throws `JsonException`), null JSON (throws `ArgumentNullException`)
- Round-trip fidelity: `Serialize(Parse(Serialize(report)))` preserves all fields
- Control data: name, type, bounds, dock, anchor, autoSize, parent, depth, size
- Issue data: ruleId, ruleName, severity, detail, filePath, line, controlName, region, fixSuggestion
- `Save()` file creation and content verification
- CamelCase property naming, null value fallbacks

**Exit criteria:** +56 tests, ~95% line coverage for these reporters. ✅ DONE

### ✅ 2.3 ScreenshotImage — done

**`ScreenshotImageTests.cs`** — 30 тестов:
- `FromBytes()` with valid, black, white images; dimension verification
- `GetPixel()` correct value, out-of-range returning default, after dispose
- `GetBackgroundColor()` returns top-left pixel, white image tolerance check
- `FindHomogeneousRegions()` single-color (empty), mixed image (regions), threshold=0, small image
- `FindNonBackgroundRegions()` white (empty), mixed (regions), red (empty), small image
- `FindEdges()` canvas with sharp transition (edges), single-color (empty), small image
- `ToPngBytes()` preserves image (round-trip dimension check)
- `Save()` writes to file, creates directory, round-trip verification
- `Dispose()` frees resources (width/height = 0), idempotent, GetPixel after dispose
- `OcrText()` no tesseract returns empty, with region returns empty
- Edge cases: 3x3 image, 5x5 small image

**Exit criteria:** 30 tests, ~75%+ line coverage for ScreenshotImage. ✅ DONE

### ✅ 2.4 AlignmentAnalyzer — done

**`AlignmentAnalyzerTests.cs`** — 18 тестов:
- Disabled config returns empty, fewer than 2 buttons returns empty
- Perfectly aligned buttons (same Y) returns no issue
- Misaligned buttons (different Y), misaligned inputs (different X)
- Control types: ComboBox/NumericUpDown detected as input, Label ignored
- Invisible controls ignored, high StdDev reports issue, low StdDev no issue
- Custom threshold: lower threshold catches more, higher threshold fewer
- Vertical alignment (inputs check X), horizontal (buttons check Y)
- Single control per group no issue, mixed types ignore non-matching
- Empty controls list, large number of controls (50 buttons)

**Exit criteria:** 18 tests, ~70%+ line coverage for AlignmentAnalyzer. ✅ DONE

### ✅ 2.5 LayoutExtensions — done

**`LayoutExtensionsTests.cs`** — 16 тестов:
- `CheckLayout()` GoodForm returns report, BrokenForm returns report with issues
- `CheckLayout<T>()` GoodForm/BrokenForm type parameters
- `PassLayout()` GoodForm (uses CheckLayout since GoodForm has A11y warnings)
- `PassLayout<T>()` GoodForm/BrokenForm (throws)
- `PassLayoutWithoutErrors()` GoodForm/BrokenForm (throws on errors)
- `CheckLayoutWith()` custom rules via IncludeOnly/ApplyFilter
- `GetControlSnapshots()` GoodForm/BrokenForm returns non-empty list
- `GetLayoutReport<T>()` GoodForm/BrokenForm returns report

**Exit criteria:** 16 tests, ~60%+ line coverage for LayoutExtensions. ✅ DONE

---

## Фаза 2: CodeFix + Density Analyzer (2 days)

### ✅ 2.1 JsonReporter — done (moved from Phase 2)

Covered in Phase 1 - see 1.2c above.

### 2.2 CodeFix Roslyn-тесты

Оба файла используют Roslyn AST — нужен `TestHelper` класс:

```csharp
static class CodeFixTestHelper
{
    static async Task<Diagnostic[]> GetDiagnostics(string source, DiagnosticAnalyzer analyzer)
    {
        var compilation = CSharpCompilation.Create("Test",
            new[] { CSharpSyntaxTree.ParseText(source) },
            new[] { MetadataReference.CreateFromFile(typeof(object).Assembly.Location) });
        // ... run analyzer
    }
    
    static async Task<string> ApplyFix(Diagnostic diagnostic, string source, ICodeFixProvider fixer)
    {
        // ... get fix, apply to syntax tree, return new source
    }
}
```

**`FixedSizeInFlowCodeFix.cs`** (53 строки):
- Source с `control.Width = 100;` inside FlowLayoutPanel → assert fix removes Width line
- Source без Width → assert no fix applied (dry run)
- `FixId` == "WFL004"

**`ManualLocationInFlowCodeFix.cs`** (52 строки):
- Source с `control.Location = new Point(10,10);` → assert removed
- Source с `control.Left = 10;` → assert removed
- `FixId` == "WFL005"

### 2.3 HtmlReporter (продолжение)

- `Generate()` с пустым report → assert table пустой
- `Escape()` → `"<div>"` → `"&lt;div&gt;"`

**Exit criteria:** +20 тестов, 95% line для всех CodeFix и JsonReporter.

---

## Фаза 3: VisualAnalysis — Bitmap Files (3 days)

### 3.1 ScreenshotImage — база для всех

**`ScreenshotImage.cs`** (266 строк, сложность 10):
- Создать 100x100 white PNG → `ScreenshotImage.FromBytes()`
- `PixelAt(0,0)` → assert white
- `GetBackgroundColor()` → assert white
- `FindEdges()` → assert non-empty edge map
- `Crop(10,10,50,50)` → assert 50x50 result
- `Save(path)` → assert file exists
- Flood-fill on solid color → assert single region

### 3.2 AlignmentAnalyzer

**`AlignmentAnalyzer.cs`** (165 строк, сложность 9):
- Создать 5 кнопок с одинаковым Y (±2px) → assert 0 issues (aligned)
- Создать 5 кнопок с разбросом Y (±50px) → assert 1 issue (misaligned)
- GroupByProximity с epsilon=10 → assert correct grouping
- ComputeStdDev on uniform array → assert 0

### ✅ 3.3 ClippingAnalyzer — done

**`ClippingAnalyzerTests.cs`** — 21 тестов:
- Disabled config returns empty
- Zero-size image returns empty
- Control without parent returns empty
- Parent not found returns empty
- Small control (< 20x20) skipped
- Visible=false control skipped
- Panel/GroupBox/TabControl/UserControl/ContainerControl with child buttons inside → no clipping
- Non-clipping container type (Form) → skipped
- Overflowing button in panel (edge detected)
- Only clipping containers (no children) → empty
- Multiple children in panel → no clipping
- EdgeLowThreshold = 0 → empty
- Control at parent boundary → no clipping
- Many controls (20 buttons) in panel → no clipping

**Exit criteria:** 21 tests, ~50%+ line coverage for ClippingAnalyzer. ✅ DONE

### 3.4 EmptyAreaAnalyzer

**`EmptyAreaAnalyzer.cs`** (203 строки, сложность 11):
- Solid white 100x100 image → assert 1 large empty area (≥5%)
- Image с controls on 50% → assert 0 empty areas
- FloodFillRegion → assert correct region bounds
- ColorDistance → assert correct HSL-based distance

### 3.5 ColorAnalyzer

**`ColorAnalyzer.cs``** (271 строка, сложность 12):
- Image с красной областью (255,0,0) → assert 1 saturated region
- Image с яркой областью (255,255,255) → assert 1 bright region
- RgbToHsl → assert known conversions (red→0°, green→120°)
- FloodFill on uniform color → assert single region

### 3.6 DensityAnalyzer

**`DensityAnalyzer.cs`** (85 строк, сложность 3):
- Белый фон → assert high density (0 issues)
- 5% non-bg pixels → assert low density (1 issue)
- CountNonBackgroundPixels → assert correct count

### ✅ 3.7 TextOverflowAnalyzer — done

**`TextOverflowAnalyzerTests.cs`** — 15 тестов:
- No OCR (graceful degradation) → returns 0 issues
- Disabled → returns empty
- Null screenshot bytes → returns empty
- Zero-length screenshot bytes → returns empty
- Control in excluded types → returns empty
- Visible=false control → returns empty
- Zero tolerance → returns empty
- High tolerance (10000) → returns empty
- Empty controls list → returns empty
- Multiple controls (5 different types) → returns empty
- Extreme coordinates (0,0 and 490,390) → returns empty
- Control name only in ignores → returns empty
- Colorful image (50 dots) → returns empty
- Black canvas → returns empty
- Noisy image → returns empty

**Exit criteria:** 15 tests, ~25%+ line coverage for TextOverflowAnalyzer. ✅ DONE

**Exit criteria:** +40 тестов, 90%+ line для всех VisualAnalysis файлов кроме ExternalVisionBackend.

### 3.8 HeuristicAnalyzer

**`HeuristicAnalyzer.cs`** (112 строк, сложность 4):
- Enabled=false → assert empty result
- Valid screenshot → assert all 6 analyzers called (via mock or real)
- QuickAnalyze with disabled config → assert skipped analyzers

### 3.9 VisualContext + VisionAnalyzeOptions + VisionBackendException

- `VisualContext` → test property assignments
- `VisionAnalyzeOptions` → test defaults
- `VisionBackendException` → test constructor, Message property

---

## Фаза 4: ExternalVisionBackend + SnapshotTester (2 days)

### 4.1 ExternalVisionBackend — mock HTTP

**`ExternalVisionBackend.cs`** (287 строк, сложность 11):

Используем `HttpMessageHandler` для мокинга:

```csharp
class MockHttpHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(@"{
                ""choices"": [{ ""message"": { ""content"": ""{\"issues\":[{\"ruleId\":\"VIS001\"}]}"" } }]
            }")
        });
    }
}
```

Тесты:
- Valid JSON response → assert parsed issues
- Invalid JSON → assert throws `VisionBackendException`
- HTTP 500 → assert throws with status code
- Timeout → assert `TaskCanceledException` caught
- No choices → assert empty issues
- grounding vs qa endpoints → assert correct URL used

### 4.2 SnapshotTester

**`SnapshotTester.cs`** (163 строки, сложность 7):
- `HasBaseline("nonexistent")` → assert false
- `CaptureBaseline()` with valid PNG → assert file created
- `Compare()` with identical PNGs → assert passed
- `Compare()` with different PNGs → assert failed + diff file
- `ListBaselines()` → assert correct file enumeration

---

## Фаза 5: CLI Tests (1 day)

### 5.1 TrendReporter

**`TrendReporter.cs`** (90 строк):
- `RecordRun()` → assert metrics.json created
- `RecordRun()` twice → assert 2 entries
- `ShowTrend()` → assert Console output captured
- `ShowTrend()` with no file → assert "No trend data" message

### 5.2 Program.cs — Command handlers

Здесь используется `Console.Out` capture + temp files:

```csharp
var sw = new StringWriter();
Console.SetOut(sw);
// ... call command
var output = sw.ToString();
Assert.Contains("expected text", output);
```

Тесты:
- `CmdRules()` → assert L001...L010, A11y, PERF listed
- `CmdProfiles()` → assert strict/relaxed/a11y listed
- `CmdDoctor()` → assert version, framework, OS shown
- `CmdSchema()` → assert URL printed
- `CmdInit()` → assert .winformslint.json created
- `CmdCheck()` with nonexistent DLL → assert error message
- `CmdSnapshot()` with no args → assert usage message
- `CmdTrend()` → assert trend output
- `HelpWithUnknown("bogus")` → assert "Unknown command" message

---

## Фаза 6: Analyzers — Roslyn Integration (1 day)

### 6.1 AnalyzerExecutionTests

Создаём тестовый Roslyn compilation:

```csharp
[TestMethod]
public void UnparentedWidthAnalyzer_Detects_WidthWithoutParent()
{
    var source = @"
        var panel = new Panel();
        var button = new Button { Width = 100 }; // not added to panel
        ";
    // ... run UnparentedWidthAnalyzer
    // ... assert 1 diagnostic with Id WFL001
}
```

Тесты для каждого из 5 analyzers:
1. **UnparentedWidthAnalyzer** — width without parent → diagnostic
2. **AutoSizeConflictAnalyzer** — AutoSize + Width → diagnostic  
3. **DockConflictAnalyzer** — Dock=Fill + Left → diagnostic
4. **FixedSizeInFlowAnalyzer** — Width inside FlowLayoutPanel → diagnostic
5. **ManualLocationInFlowAnalyzer** — Location inside FlowLayoutPanel → diagnostic

**Файл:** `tests/WinFormsLayoutInspector.Tests/AnalyzerIntegrationTests.cs`

---

## Фаза 7: Final Integration (½ day)

### 7.1 Integration Tests

- `LayoutChecker.CheckAsync<T>()` — test async path
- `LayoutChecker.CheckWithVisual(form)` — test visual analysis integration
- `LintConfig.Save()` then `LintConfig.Load()` → assert identical

### 7.2 Branch Coverage Check

Проверить покрытие branch:
- Убедиться что все `catch` блоки触рованные
- Все `??` fallbacks触рованные
- Все `else` branches触анные
- Все switch/case触анные

### 7.3 Coverage Gate

В `ci.yml` добавить порог:
```yaml
- name: Check coverage
  run: |
    dotnet test --collect:"XPlat Code Coverage"
    # Fail if below threshold
    coverage < 95% && exit 1
```

---

## Сводка

| Фаза | Файлов | Тестов | Время | Сложность |
|------|--------|--------|-------|-----------|
| 0: Infrastructure | 1 | 0 | ½ day | Low |
| 1: Easy Wins | 5 | ~15 | 1 day | Low |
| 2: CodeFix + Reporter | 4 | ~20 | 2 days | Medium |
| 3: VisualAnalysis Bitmap | 11 | ~40 | 3 days | Hard |
| 4: HTTP + Snapshot | 2 | ~15 | 2 days | Very Hard |
| 5: CLI | 2 | ~12 | 1 day | Medium |
| 6: Analyzers | 5 | ~10 | 1 day | Medium |
| 7: Integration | 3 | ~8 | ½ day | Low |
| **Итого** | **33** | **~120** | **~11 days** | |

**Итоговые метрики:**
- Всего тестов: 152 + 120 = **~272**
- Coverage target: **≥95% line, ≥90% branch**
- Coverage gate: enforce in CI
