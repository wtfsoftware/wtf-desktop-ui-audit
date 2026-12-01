# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [2.1.2] - 2026-12-01

### Fixed
- **Release zip size** back to ~23 MB (v2.1.1 shipped 54 MB): Avalonia 12 pulled native
  debug symbols (`libSkiaSharp.pdb`, `libHarfBuzzSharp.pdb`, ~100 MB uncompressed) into the
  publish output and `Compress-Archive` took everything. The Zip step now drops `lib*.pdb`
  (native unix-prefixed symbols); managed PDBs stay so stack traces keep line numbers.
  No behavior change in the tool itself.

## [2.1.1] - 2026-12-01

### Changed
- **CLI binary renamed** to `wtf-desktop-ui-audit.exe`/`.dll` (`<AssemblyName>`), matching the
  command name in PATH, the winget alias and the `ToolInfo.Name` brand. The namespace
  (`Wtf.DesktopUiAudit.Cli`), package id and project layout are unchanged. Composite action,
  CI, Dockerfile, README and skills updated; the action's install step still finds the old
  exe name for pins on pre-2.1.1 releases.

## [2.1.0] - 2026-12-01

### Added
- **agent-contract v1** (shared with the web sibling `wtfsoftware/wtf-web-ui-audit`; design:
  web repo `docs/plans/2026-12-01-agent-contract-design.md`). `--format json` reports now carry
  a `contract` block: every finding gets a stable `findingKey` (sha256 of
  `rule|locIdentity|stabilized-message`, cross-language vector pinned in both suites),
  normalized severity, `fixable` flag from `CodeFixEngine.FixableRuleIds`, per-file
  `nextActions`, and an overall `outcome`. Additive: existing report fields are untouched.
  The same block lands in `$GITHUB_STEP_SUMMARY` as a markdown table + fenced JSON
  (capped at 50 table rows, full list stays in report.json).
- `fix --diff` — unified diff preview that never writes; `fix --apply` writes after showing
  the same diff. Legacy no-flag apply and `--dry-run` text preview keep working.
- Every baseline create/re-take is journaled as a JSONL line (timestamp, note, sha256 of the
  baseline bytes) to `baseline.log` next to the baseline file; `--update-baseline` accepts
  `--note "<why>"` (absent note records `<none>`).

### Changed
- MCP `fix` tool: the documented-but-broken `dryRun` option (an omitted flag actually applied)
  is replaced by `apply` (default `false`) — a call now previews a unified diff and writes
  only on explicit `apply: true`. MCP `check` gained `baseline`, `updateBaseline` and `note`;
  `updateBaseline` without `note` is rejected server-side.

### Vendored
- `contract/` — the agent-contract JSON schema (pinned by sha256 test) and cross-repo example
  fixtures from the web repo; `contract/examples/desktop-contract-example.json` is authored
  here with real computed keys and mirrored upstream.

## [2.0.0] - 2026-11-30

### Changed
- **Renamed: LayoutGuard -> wtf-desktop-ui-audit**, one line with the web sibling
  `wtfsoftware/wtf-web-ui-audit`. Namespaces/projects/packages `LayoutGuard*` ->
  `Wtf.DesktopUiAudit*`; CLI command `layoutguard` -> `wtf-desktop-ui-audit`; MCP server
  name and `.mcp.json` key renamed; report identity (SARIF driver, GitLab tool, JUnit
  classname, console/HTML titles) is the kebab brand.
- Every machine-readable report now stamps the tool identity: `tool` + `toolVersion` in
  `report.json`, `tool.driver.name`/`version`/`informationUri` in SARIF, version in the
  GitLab `tools` object — all from one source (`Reporters.ToolInfo`), the version taken
  from the assembly that wrote the report.
- `init --agents` also recognises legacy `<!-- layoutguard:start/end -->` markers and
  replaces such a block in place instead of appending a second one.

### Kept for consumers
- Config file `.layoutguard.json`, state dir `.layoutguard/` (baselines, metrics.json),
  OCR cache `%LOCALAPPDATA%\LayoutGuard\tessdata`, every rule ID
  (L00x/WFL00x/WPF00x/AVAL00x/A11y00x/PERF00x/VIS00x/UX00x) and the public type names
  (`LayoutChecker`, `LayoutIssue`, `LayoutReport`, `ControlRect`).

### Added
- MCP server: `check_wpf` tool — WPF XAML checks are now reachable from MCP-connected
  agent harnesses (`xaml`, `format`, `excludeRules`, `noTabExpansion`), code-behind
  markup included
- `WpfInspector.ParseXaml(xaml, baseUri)` and `check-wpf` now accept real app XAML: `x:Class`
  and event-handler attributes are stripped automatically (handlers are discovered from the
  parser's own errors one per retry), and a `baseUri` lets merged dictionaries with relative
  `Source` resolve — previously any window with code-behind failed to parse
- `check-wpf --no-tab-expansion` (and `expandTabs: false` on every `WpfInspector` entry point) —
  check only the active tab when the app's `SelectionChanged` handlers must not run; during a
  normal check a handler that throws leaves only its tab unchecked instead of failing the run
- WPF rules WPF004 `ControlOverlap` (two interactive controls from one parent intersect —
  the later one steals clicks; text/image overlays stay legal) and WPF005
  `MissingAutomationName` (interactive control with no AutomationProperties.Name, no text
  content and no ToolTip; narrower than A11y002, which ignores the WPF tooltip fallback)
- `fix` engine: two more mechanical fixers — UX001 TabIndex renumbering among siblings
  (first occurrence keeps its value, duplicates get max+1…; only controls with an explicit
  `Controls.Add` in the same file) and A11y009 disabled-control `TabStop` flip (unconditional
  designer assignments only). A11y002 is deliberately NOT auto-fixable: the WinForms
  label↔control association exists only at runtime (z-order/tab order), not in source
- `.layoutguard.json` `"suppress"` section — persistent per-rule triage
  (`[{ "rule": "A11y002", "form": "...", "control": "...", "why": "..." }]`, globs allowed):
  filtered before reporters, diff and exit-code, so baselines never see suppressed issues;
  human-readable formats print a `suppressed: N` count line
- `check`/`check-wpf --exclude-rules <ids>` — disable rules for a single run (comma-separated,
  globs ok, composes with `--profile`); triage without editing `.layoutguard.json`
- MCP `check` tool takes `format` (`summary` default, also `console`/`json`) — agents no longer
  receive the full console report by default
- CLI stdout is UTF-8 (no BOM) regardless of the console code page — redirected reports are
  readable by CI and agents on non-UTF locales (e.g. cp866); summary framing is ASCII-only
- `layoutguard mcp` — minimal MCP (Model Context Protocol) stdio server: JSON-RPC 2.0 subset
  (`initialize`/`ping`/`tools`) exposing `check`/`fix`/`diff`/`rules`/`doctor` as tools with the
  existing in-proc handlers behind captured stdout; `fix` defaults to `dryRun: true` (the agent
  must show the diff before applying). `init --mcp` registers the server in `.mcp.json`
  (Claude Code standard, merge-preserving) and prints the command for other harnesses
- `check --screenshot <dir>` — writes a PNG per form (rendered right after the check, in the
  same session; with a render matrix named `<Form>@dpi=<d>;fs=<s>.png`) so multimodal agents
  can actually look at the form; a failed screenshot never fails the check
- `check`/`check-wpf --format summary` — compact per-rule output (`RULE Name [Severity] xN`
  + up to 3 sample locations, details collapsed to one line): an agent re-running the check
  after every edit pays a dozen lines instead of hundreds (`SummaryReporter`)
- `layoutguard check --form A,B` / `--changed` — scope the check to named Form types or the
  forms whose `.cs`/`.Designer.cs` files changed in `git diff` (tracked files), so agents and
  CI loops re-check only what was touched instead of the whole assembly
- `layoutguard init --agents` — writes the managed `<!-- layoutguard:start/end -->` instructions
  block into `AGENTS.md` (user text outside the markers untouched, idempotent) and installs
  `SKILL.md` into the project-level skills dirs of all supported harnesses (`.claude/skills`,
  `.opencode/skills`, `.hermes/skills`; source: `skill/SKILL.md`) — the entry point for agentic
  coding harnesses (OpenCode, Hermes, Claude Code; Cursor/Codex read the AGENTS.md block)
- **UX convention rules UX001–UX009** (headless, deterministic, no vision): TabIndexDuplicates,
  MnemonicDuplicates (per container, `&&`-escaped skipped), InteractiveTabStopOff (PictureBox and
  ProgressBar exempt — their `TabStop=false` default is correct), DialogDefaultButtons (OK/Apply/
  Save/Yes without `AcceptButton`, Cancel/Close/No without `CancelButton`), DialogButtonPlacement
  (accept left of cancel, bottom band, right-aligned — fixed-border dialogs, ≤6 buttons),
  FontFamilyMixing, FontSizeOutlier (>1 pt from the sibling modal, Info), EmptyGroupBox (Info),
  LabelFarFromInput (>60 px to the nearest Label, Info). Measured +3 true findings on a real app,
  0 false positives (docs/PROOF-POINTS.md); fixture `samples/DemoApp/UxBrokenForm.cs`
- Snapshot fields `TabIndex` and `FontFamily` on `ControlRect` (optional trailing ctor params;
  `-1`/`null` = unknown in older serialized snapshots) and on the JSON `controls` output
- `FormInfo` record shared with rules via the `"formInfo"` context extension (border style,
  Accept/CancelButton names, box flags, client size); `RuleRegistry.Execute(context, ruleIds)`
  now copies context extensions (it previously dropped them)
- `RuleProfile.Ux` (`layoutguard check --profile ux`): layout + accessibility + UX rules; UX rules
  stay out of the `a11y` and `layout-only` profiles
- `layoutguard check --fail-on any|warning|error` — selects which severities fail the run; the
  default (`any`) keeps the old "exit 1 on any issue" behavior
- **VIS009 TextTruncated** (`--visual`): OCR compares each fixed-size text control's expected
  `Text` with what Tesseract actually reads inside its bounds; an Error fires only when the read
  text anchors on the expected first word (or a ≥3-char slice of it), stops short of the expected
  last word, and there is cut evidence — the last OCR line runs to within ~one line height of the
  control's right edge, or clipped glyph ink touches the bottom edge (only possible under
  GDI+ compatible text rendering — production GDI skips a wrapped line that does not fit
  entirely, so vertically clipped wrapped Labels stay silent). Tesseract recall on 9 pt
  UI text is partial (docs/PROOF-POINTS.md), so missing
  words alone never report; measured 0 false positives on a real app. Rides the same OCR pass as
  VIS002 (`TextTruncationDetector`)
- `LayoutChecker.ApplyProfileConfig(registry, profile)` — public, shared by the `default` config
  profile and the CLI `--profile` flag

### Fixed
- MCP `tools/call` no longer swallows handler failures: handlers report errors on stderr and
  `RunCaptured` swapped only stdout, so a check that failed to load its input reached the
  client as empty output plus an exit code, with the reason lost (red test: unloadable XAML
  now surfaces the parse error)
- `init --agents --mcp` ran only the first flag (each branch returned early); both installs
  now run when combined
- WPF `check-wpf`/`WpfInspector.Check*` now run WPF001–WPF005 in the default rule set — they
  were implemented but never registered, so plain runs silently skipped them
- WPF walker: controls without `x:Name` are reported by type name instead of an empty string;
  content of unselected `TabItem`s is now walked (each tab is temporarily selected, laid out
  and restored; `SelectionChanged` handlers run during the check); tab contents get per-tab
  parent tags so sibling-overlap rules never compare controls from different tabs
- **A11y001 TabOrderAlignment checked the wrong signal**: it compared control array order
  (Z-order/creation order) against visual order, so it reported tab-order problems that do not
  exist and missed real ones. It now sorts by the real `TabIndex`; snapshots without `TabIndex`
  data (-1) stay silent
- CLI `--visual` with the render matrix (`--dpi`/`--font-scale`/`--pseudo-locale`): the visual pass
  re-ran once per zero-error variant (duplicating every VIS finding, N× the slow OCR pass) and
  **replaced** that variant's geometry report with the base-rendering report, so variant findings
  vanished from the output. It now runs once per form, only when every variant was error-free, and
  replaces just the base variant's report (or appends, with the matrix on) — variant-tagged
  findings survive
- `layoutguard check --profile <name>` was accepted and silently ignored. It now applies built-in
  profiles (`strict`, `relaxed`, `a11y`, `performance`, `layout-only`) and named profiles from
  `.layoutguard.json` (`severityOverride` + `includeRules`/`excludeRules`); an unknown name fails
  with exit 1 instead of doing nothing
- **WPF walker: parent identity was a type-name string**, so every recorded element under any
  `ContentPresenter`/unnamed `Grid` shared one parent name and sibling-overlap/clipping rules
  (L001/L002/WPF004) compared controls from unrelated subtrees — a real MVVM app reported
  hundreds of phantom overlaps (a `UserControl` "overlapped" its own content). Recorded nodes now
  get per-instance keys like WinForms `ControlWalker.NameScope` (type-name fallback, `#2` dedup),
  and the nearest *recorded* ancestor's key propagates through non-recorded template plumbing
- **L002 compared a child's absolute right against the parent's width** — mixed coordinate spaces
  on WPF (bounds are root-absolute) and false `clipped (452 > 67)` noise from name collisions. It
  now compares child vs parent edges in `AbsoluteBounds` space, with 1px tolerance because edges
  truncate to `int` independently and fractional layouts manufacture 1px clips
- `check-wpf`/`CheckWindow` measured the window content unbounded, so wrapped text reported its
  full natural width and WPF002 flagged content `1471px vs 520px` on fixed-size windows. The walk
  now measures/arranges at the window size (`WpfWalker.Walk` gained an optional `constraint`)
- **WPF: template chrome no longer feeds L001/L002.** Named template parts (`PART_*`, toggle
  tracks, scrollbars, column grippers) are recorded for reporting, and their state layers stack
  at identical rectangles by design — a real app produced 21 phantom L001 overlaps and 2 chrome
  clips through them. Recorded elements now carry `IsTemplateChrome` (set by `TemplatedParent`,
  inherited below a chrome ancestor to cover style-setter content), and sibling-overlap/clipping
  rules skip those. Limit: content generated from user `DataTemplate`s carries `TemplatedParent`
  too and pauses from L001/L002; app-authored markup stays checked (guard test)
- **WPF/Avalonia: template chrome is excluded from every rule input, not just L001/L002.**
  Chrome naming/size/contrast hints were still noise (a real app: 173 A11y002 + 36 L007 +
  20 WPF001 …). `CheckWindow`/`CheckUserControl`/`CheckWithRules` now hand rules the chrome-free
  list while `report.Controls` keeps everything for inspection (red test: two unnamed template
  buttons produced 2 WPF005 findings before the filter)
- **Avalonia walker: same fixes as the WPF walker.** Unnamed containers shared the type-name
  fallback as `ParentName`, merging unrelated subtrees into phantom L001 sibling groups; recorded
  bounds dropped the position-within-parent offset (L002 compared mixed coordinate spaces and
  the fallback collapsed everything to the origin). `AvaloniaWalker` now assigns per-instance
  keys (`WalkScope`/`KeyFor`), accumulates root-absolute `AbsoluteBounds`, and marks template
  chrome via `TemplatedParent` (red tests in `AvaloniaWalkerTests`, behavior proven on the
  pre-fix walker)
- **Avalonia walker: dead reflection replaced with typed calls.** All six reflected lookups
  were no-ops: `Measure`/`DesiredSize`/`Arrange` were sought on `StyledElement` (they live on
  `Layoutable`), `FontSize`/`Padding` on `Control` (they live on `TemplatedControl`), `ToolTip`
  doesn't exist as a plain property (it is `ToolTip.Tip` attached), and `TransformToVisual` is
  an extension method that type-bound reflection can never find. Net effect: `Walk` never laid
  unprepared trees out (silent empty reports), fonts always recorded as 12.0, tooltips were
  always lost. Red tests: unmeasured tree now walks, `ToolTip.Tip` and a real `FontSize` are
  recorded (proven on the pre-fix walker). Pins: two end-to-end `CheckControl` tests (real
  overlap found; chrome excluded from rules but kept in `report.Controls`)

### Added
- **Vision findings are now geometry-verified**: `VisionFindingVerifier` drops `overlap`/`clipping`
  claims that the measured control rectangles provably refute (all named controls resolved by
  name/text/AccessibleName, rects pairwise disjoint or fully inside parent). A vision finding can
  no longer contradict the walked control tree — every local VLM reports overlaps at 70 px gaps
  (docs/PROOF-POINTS.md), and those FPs are now rejected deterministically. Control names resolve
  case-insensitively by Name/Text/AccessibleName and, as fallback, by shared tokens (camelCase
  splits), so "the save button" finds the real control; a finding naming a participant no visible
  control can match is dropped as a hallucination. Types geometry cannot judge (misalignment,
  contrast, accessibility) pass through untouched;
  dropped findings are reported on stderr as `[Vision] Dropped …`

### Added
- `scripts/vision-bench.ps1` — discovers models via `/v1/models`, probes vision capability with a
  colored-image quiz, benchmarks candidates against known-truth fixtures (overlap/clipping must be
  found; a clean form must return `issues:[]`) and recommends the fastest full-quality model for
  `visual.layer: "vision"`; skill at `.claude/skills/vision-model-benchmark/`

## [1.2.0] — 2026-11-10

### Fixed
- Roslyn analyzers WFL001–WFL005 never fired on valid C#: object-initializer targets are
  bare identifiers (`Width = 100`) but rules required `MemberAccessExpressionSyntax`;
  shared `SyntaxHelpers.TargetName`/`GetTypeName` now accept both forms (plus qualified type names)
- Test-host deadlock: async analyzer tests deadlocked on the `WindowsFormsSynchronizationContext`
  installed by preceding WinForms tests (`ConfigureAwait(false)`)
- Snapshot baselines were blank: raw `DrawToBitmap` on an un-shown form renders nothing —
  capture now shows the form briefly and crops its client area (per-tab too), and
  capture/compare roundtrip works via one shared path resolver
- Snapshot default directory was `<exe>/.layoutguard/baselines/.layoutguard/baselines` (double
  nesting next to the exe); it is now `<cwd>/.layoutguard/baselines`
- `WpfInspector.CheckWindow`/`CheckUserControl`/`CheckWithRules` (sync) accepted
  `timeoutSeconds` but blocked forever on a stuck dispatcher; they now throw
  `TimeoutException` like the async overloads

### Added
- `AnalyzerDiagnosticTests`: compilation-based positive/negative tests for WFL001–WFL005
  (analyzers module coverage 18% → 85%)
- `release-cli.yml`: on `v*` tags, `dotnet publish` win-x64 zip attached to a GitHub Release
  (CLI cannot ship as a NuGet dotnet-tool due to NETSDK1146)
- `layoutguard diff <before> <after>` / `diff --against <baseline> <current>`: issue-level diff of
  two reports (multiset by RuleId+ControlName), exit 1 when issues were added. Inputs may be JSON
  (`check --format json`) or SARIF (`check --format sarif`) — format detected from content;
  `SarifReporter.Parse` added for the SARIF side
- `layoutguard trend [--runs N]`: reads `.layoutguard/metrics.json`, which `check` now
  appends to after every form check (per-form error/warning/total counts)
- `layoutguard check-wpf <xaml>`: parses XAML on an STA thread and runs WpfInspector
  (`--format console|json|sarif`, exit 1 on errors); `--version` prints the tool version
- **Render matrix (roadmap v3 F1/F2)**: `check --dpi 96,120,144 --font-scale 1.0,1.5` renders each
  DPI×font variant per form (DPI emulated as font multiplier dpi/96 — per-process DPI is not
  controllable headless); `--pseudo-locale` inflates control texts ~40% to surface localization
  overflow; `--rtl` renders right-to-left. `LayoutChecker.Check(form, options)` applies
  `RenderOptions` on the STA thread before layout settles; `ContextLabel` tags RuleIds
  (`L001@dpi=120;fs=1.5`) so report diffs keep per-variant identity
- **GitHub Action (roadmap v3 F3)**: composite `action.yml` at repo root — installs the CLI from
  GitHub Releases, builds, checks, diffs against a baseline via new `diff --json`
  (machine-readable `{added,removed,unchanged,addedIssues}`), posts/updates a marker PR comment,
  uploads reports as artifacts, and fails only on NEW issues
- **Test scaffold (roadmap v3 F4)**: `init --tests <dll> [--namespace ns] [--output file]` generates
  an MSTest class with one `PassLayout().AssertPass()` test per public parameterless Form
- Forms with neither a parameterless constructor nor a `CreateForLayoutCheck()` factory are
  skipped with a one-line note instead of aborting the whole run
- **Per-tab vision units**: with `--visual`, each TabPage gets its own screenshot unit (page
  selected, real pixels, `AbsoluteBounds`), so the model sees — and reports per-control
  issues on — every tab, tagged `[tab:<page>]`
- Snapshot capture/compare now covers **every tab page**: `<Name>.png` plus
  `<Name>.<page>.png` per TabPage (nested TabControls included)

### Changed
- **Every tab is checked by default** (headless rules + visual units), not just the selected
  page — expect issue counts to rise on tabbed forms; controls are keyed per instance, so
  same-named controls on different tabs no longer collide
- **`--visual` is now a final pass**: it runs only for render variants that passed the
  geometry rules, and *adds* vision findings instead of replacing the geometry result
- **Old snapshot baselines are invalid**: capture changed from whole-window raw
  `DrawToBitmap` to shown-form client-area pixels — run `snapshot capture` (or `update`) again
- WFL003/004/005 resolve `X.Controls.Add(child)` through the **semantic model**: field and
  property parents and Add calls in other methods are now caught, not just same-method locals
- **Renamed the product**: `WinFormsLayoutInspector` → **LayoutGuard** (projects, namespaces, packages,
  CLI command `winformslint` → `layoutguard`, config `.winformslint.json` → `.layoutguard.json`,
  data dir `.winformslint/` → `.layoutguard/`). No backward compatibility — nothing was ever published
- CLI loads target assemblies into a collectible `AssemblyLoadContext` probing the target's
  directory instead of `Assembly.LoadFrom` — wrong-version dependencies next to the target
  can no longer poison the CLI process
- Removed the `Tesseract` package dependency: `TesseractOcr` loads it via reflection and
  degrades to `""` when absent (it never worked end-to-end — no Bitmap→Pix conversion in 5.x)
- Coverage gates: per-module — WPF 15%, Avalonia 30%; main suite gate raised 50% → 70%
  (WPF/Avalonia modules excluded, they gate their own test runs)

## [1.1.0] — 2026-11-09

### Fixed
- Vision analysis end-to-end: `--visual` now loads the `visual` section from `.layoutguard.json`;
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
- `layoutguard fix <file|dir> [--dry-run]` applies WFL001–WFL005 fixes with atomic writes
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
- CLI tool: `check`, `fix`, `report`, `init`, `snapshot`, `doctor`
- 7 reporters: Console, JSON, HTML, SARIF, JUnit XML, GitHub Actions, GitLab
- WPF inspector and rules (WPF001-WPF003)
- Avalonia inspector and rules (AVAL001-AVAL003)
- Visual heuristic analysis (VIS001-VIS006)
- Configuration system (.layoutguard.json v2)
- Plugin system (RegisterFromAssembly)
- SnapshotTester: capture/compare/update with diff overlay
- 152 MSTest unit tests

[1.2.0]: https://github.com/your-username/LayoutGuard/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/your-username/LayoutGuard/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/your-username/LayoutGuard/releases/tag/v1.0.0
