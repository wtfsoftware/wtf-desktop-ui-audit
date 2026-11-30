# Proof Points

Real-world runs of wtf-desktop-ui-audit, to be cited in README/blog posts. Each entry: version, target, command, findings.

## 2026-11-10 — ProxyBridgeApp 1.2.0 (production WinForms app)

Target: `ProxyBridge.App` (net8.0-windows, WinForms, zh/en localized proxy-client GUI), Release build.

```
wtf-desktop-ui-audit check ProxyBridgeApp.dll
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
wtf-desktop-ui-audit check ProxyBridgeApp.dll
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
`wtf-desktop-ui-audit check ProxyBridgeApp.dll --visual` prints
`Visual pass skipped for LogViewerForm: fix 1 error(s) first.` /
`...for SettingsForm: fix 86 error(s) first.` and runs screenshot analysis on the clean
MainForm (which produced zero VIS findings — no phantoms from the fixed capture path).

## 2026-11-10 — vision layer with a real local VLM (llama.cpp + Qwen2.5-VL)

Endpoint: local llama.cpp server (`127.0.0.1:12345`), model `qwen2.5-vl-3b-ui-grounding@q4_k_s`.

Raw API check with a real snapshot baseline (per-tab capture from the snapshot suite): the model
returned *"The image shows the 'General' tab of an application … displays the title 'General
settings.'"* — reads the actual pixels, not a placeholder.

CLI end-to-end (`check --visual`, fixture form geometrically clean, layer=vision): the model's
structured JSON parsed into real findings —

```
VIS007 [error] Save: The 'Save' button overlaps with the text 'Settings'.   → exit 1
```

(a judgement call on two controls 13px apart — exactly the polish-level noise the final-pass
policy exists to quarantine). PERF render time jumped to ~3.4s = 5 question round-trips inside
the check loop. Broken forms in the same assembly printed `Visual pass skipped for …: fix N
error(s) first.` — final-pass semantics confirmed live.

Found and fixed during the demo: a misconfigured endpoint (`…/v1` instead of the full
`…/v1/chat/completions`) failed **silently** — `AnalyzeAsync` swallowed HTTP errors into a
string the parser read as "no issues", and a 200-without-`choices` response was treated as an
answer. Both now surface as `[Vision] Request failed — endpoint must be the full
chat-completions URL`. README corrected to document the full URL.


## Vision model benchmark (scripts/vision-bench.ps1) - 2026-11-10

Live run against the llama.cpp server at :12345 (39 models): 9 vision-capable found by red-image
probe (12 in the re-run below; all Qwen2.5-VL / UI-Tars builds - qwen2-vl-7b-grounding fails its
chat template with image input, ui-tars 2b/7b-sft ignored the image entirely on the old config).
Every model answers the structured-JSON QA format and finds the planted overlap+clipping on
BrokenFormForTests.png. Speed leader: qwen2.5-vl-3b-ui-grounding@q4_k_s at 1.7 s/request average.

False positives are systematic, not per-model: even qwen2.5-vl-3b @f16 (zero quantization loss)
and 7b @q8_0 claim "Save overlaps Cancel" on a fixture where the buttons are 70 px apart, while
reading every button label correctly. Hypothesis 1 was encoder downscaling (`--image-min-tokens`
below the 1024 Qwen-VL needs) - refuted by re-run: with `--image-min-tokens 1024` on every model
the spatial FPs persist unchanged (0/12 models pass the clean-form gate), so precise spatial
relations are an inherent weakness of these VLMs, not a server config issue. The restart did fix
one thing: ui-tars 2b/7b-sft now process the image at all (before they answered text-only).

Conclusion after three full runs: overlap findings from any local VLM on clean forms are noise -
which is exactly why the vision layer is an additive final pass whose findings are quarantined,
never a hard gate. Best speed+quality pick among the 12: `ui-tars-7b-sft` (2.4 s/request, found
the planted issues in every run, lowest FP severity); `qwen2.5-vl-3b-ui-grounding@q4_k_s` is the
fastest robust-JSON option (2.1 s) with more FPs. `qwen2-vl-7b-grounding` aliases still fail to
tokenize image prompts - server log pins it precisely: `mtmd_tokenize: media markers in text (0)
does not match bitmaps (1)`, i.e. the image decodes fine but the GGUF's embedded chat template has
no vision placeholders (typical of merged Qwen2-VL grounding finetunes); fix is
`--chat-template qwen2-vl` on those server aliases.


## UX00x calibration on a real app - 2026-11-10

Method (same as VIS009): thresholds are chosen so the rule stays quiet on production code, then the
findings on ProxyBridgeApp (2 forms, 190 controls, 87 pre-existing geometry errors) are hand-checked.

| Rule | Findings on ProxyBridgeApp | Verdict |
|------|---------------------------|---------|
| UX001-UX003, UX005-UX008 | 0 | quiet by design or app complies; direction of error = silence, not noise |
| UX004 DialogDefaultButtons | 2 | TRUE: SettingsForm has Apply/Cancel with `AcceptButton`/`CancelButton` never assigned - Enter/Esc dead |
| UX009 LabelFarFromInput | 1 | TRUE: a NumericUpDown's nearest Label is ~223 px away |

Total issue delta: 347 -> 350 (errors unchanged at 87: every UX rule is Warning/Info, so adding the
family cannot flip an existing clean CI that gates with `--fail-on error`). Exit-code semantics were
measured on a warning-only app: default -> 1, `--fail-on warning` -> 1, `--fail-on error` -> 0.

A11y001 was also fixed here: it had compared array (Z-)order, not `TabIndex` - a false signal. With
the real property wired through the snapshot it goes silent on old snapshots (`TabIndex` unknown)
and fires only on genuine focus-order/visual-order mismatch.


## Marginal value of the visual layers on a real app - 2026-11-10

Question: after geometry rules, what does `--visual` actually add on production code? Measured on
ProxyBridgeApp (Release, 2 forms, 190 controls, 87 geometry errors already found by L00x/A11y).

1. The CLI gate (`--visual` runs only for variants with zero errors) skipped the visual pass for
   both forms - a real app with layout errors gets no visual findings at all. By design.
2. Bypassing the gate via `LayoutChecker.CheckWithVisual` (heuristic layer): 12 extra findings
   total - 9 VIS001 empty-area bands (e.g. an 800x49 px strip under the toolbar, 8%) and 3 VIS003
   alignment warnings (button X-stddev 199.9 px). All real but cosmetic; VIS003 is rectangle math
   and belongs in geometry, not the visual layer.
3. The OCR rule (VIS002 TextOverflow) found zero. OCR is alive (Tesseract extracted the tab
   captions "Groups | Settings | System" from the screenshot) but recall on 9 pt UI text is poor:
   32 chars out of a text-dense form. Zero overflow findings are therefore "nothing provable",
   not "everything verified".
4. OCR's unique capability is confirmed but unimplemented: a fixed-width label with a 41-char
   string renders 19 visible chars, and OCR returns exactly those 19 - pixel truth vs expected
   text (truncation under real/fallback fonts) is the one check neither rectangles nor VLMs do.

Verdict: the reliable product is geometry + A11y rules; the heuristic layer adds polish warnings
worth ~9 info items per app; the VLM layer added zero on real code and stays an opt-in experiment
behind the geometry verifier.

## VIS009 evidence model - what pixels can and cannot prove - 2026-11-10

Implemented `TextTruncationDetector` (VIS009): expected `Text` vs Tesseract output inside the
control bounds. Measured on hand-built STA forms (Segoe UI 12 pt), production render state
(`SetCompatibleTextRenderingDefault(false)`, the same LayoutChecker's thread forces).

1. Horizontal slice (one unbreakable word, 90 px label): GDI renders the word up to the clip and
   drops the tail whole, leaving the last OCR box ending at x=84 with the control edge at 95 - an
   11 px gap. "Last line ends within ~one line height of the right edge" is the reliable evidence.
   Fires in the unit tests and end-to-end via `CheckWithVisual`.
2. Vertical clip (wrapped label, 120x30 px, 7-word text): row map y=58..75 shows ink only for line 1
   (ends ~y=60); the second wrapped line is emitted nowhere - GDI discards a wrapped line that does
   not fit entirely rather than drawing it cut at the bottom edge. So `HasInkAtBottomEdge` never
   fires under production GDI, and the blank band below line 1 is indistinguishable from OCR recall
   loss. VIS009 stays silent on pure vertical clipping. This is a boundary of the pixel-evidence
   method, not a bug: proving it would require reporting on missing words alone, which the poor-recall
   policy forbids (item 3 above). The bottom-edge path is retained for GDI+ compatible rendering and
   externally supplied screenshots, both covered by unit tests.
2b. Same form re-measured with `Label.UseCompatibleTextRendering = true`: GDI+ DOES draw the second
   line clipped (sporadic stem ink at y=67..69, control bottom 69) and the OCR box grows over it
   (H=25, right=109, gap 16 <= max(12, lineHeight)), so VIS009 fires end-to-end via the CLI on the
   GDI+ form while the production-GDI twin stays silent. The bottom-edge evidence is therefore live
   for real GDI+ rendering, not only synthetic bitmaps.
3. `--dpi 96,120 --pseudo-locale` (inflates text ~40 %) and `--rtl` on the truncated form: VIS009
   fires normally (once per form), no crash - the OCR pass is variant-independent, so a cut that
   shows at 96 px also shows inflated. No false positives reintroduced on ProxyBridgeApp (0).