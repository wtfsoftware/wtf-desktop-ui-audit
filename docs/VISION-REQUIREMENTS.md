# Requirements for the vision model (`--visual`)

What a model must provide to work with the `layer: "vision"` QA path — derived from
`ExternalVisionBackend` / `VisionAnswerParser` and verified live (2026-11-10,
llama.cpp + `qwen2.5-vl-3b-ui-grounding@q4_k_s`, see PROOF-POINTS.md).

## Hard requirements (without these nothing works)

1. **OpenAI-compatible chat completions at the full URL** — the backend POSTs the configured
   endpoint verbatim: `http://host:port/v1/chat/completions` (`/v1` alone silently misses the
   chat route; the checker now reports it explicitly). Request shape:
   `messages` = system (string) + user `content` array of `{type:"text"}` and
   `{type:"image_url"}` with a `data:image/png;base64,…` URI; extra fields `max_tokens`,
   `num_ctx` (always sent, default 4096), `temperature` (0 — greedy, so the same screenshot
    yields the same verdict every run).
   The response must carry `choices[0].message.content`; any non-200 or a body without
   `choices` is surfaced as `[Vision] Request failed`.
   The readiness probe is a text-only POST (`max_tokens=5`); HTTP 200/400/401 all count as reachable.
2. **Multimodal input**: one full-window PNG per request, no downscaling by us — screenshots are
   the form's client area at real pixels (600–1400 px wide typical, larger with font-scale
   variants), so the vision encoder must handle high-resolution UI images, not thumbnails.
3. **Structured-output instruction following** (default English system prompt, both overridable
   via `visual.vision.system_prompt` / `questions`): return exactly
   `{"issues":[{"type":…,"controls":[…],"severity":…,"detail":…}]}` where
   `type ∈ overlap|clipping|misalignment|color_contrast|accessibility`,
   `severity ∈ error|warning|info`. ```json fences are tolerated. **Must return `"issues":[]`
   on a clean form** — a model that invents findings on every screenshot poisons the final pass.
4. **Context**: system prompt (~250 tok) + question + image tokens within `num_ctx`.
   Verified at the 4096 default with a 720×480 form; raise `visual.vision.num_ctx` for large
   forms / high DPI.

## Practical requirements (what makes results usable)

- **Small-text legibility** — 8–9 pt labels (~11–12 px glyphs) must be readable; below ~3B
  parameters or with a low-res encoder the QA answers become guesses. The tested 3B-Q4 model
  read UI text correctly at 1440 px wide. For **Qwen-VL** the server should allow at least
  **1024 image tokens** (`llama-server --image-min-tokens 1024`) — below that some builds ignore
  the image entirely. Note: raising it does **not** remove spatial false positives — measured,
  every tested Qwen-VL/UI-Tars model still reports buttons 70 px apart as an "overlap"
  (PROOF-POINTS, three runs). Never treat a vision `overlap` finding on a form that passed the
  geometry rules as truth: it is final-pass lead only.
- **Grounded control naming** — entries in `controls` must use visible text ("Save") or
  WinForms type names (Button, TextBox…); findings are attributed by name / center-point
  overlap, hallucinated names degrade to unattributable issues.
- **Conservative bias** — report only issues visible at a glance. Measured false-positive:
  two controls 13 px apart reported as an "overlap"; later measured on 12 models, even 70 px gaps
  are called overlaps and prompt calibration ("only report clearly visible…") does not fix it.
  The pipeline now compensates deterministically: `VisionFindingVerifier` drops `overlap`/
  `clipping` findings that the measured control rectangles refute, and findings naming a
  participant no visible control can match (names resolve by Name/Text/AccessibleName and,
  as fallback, by shared camelCase tokens, so descriptive references still resolve), so model
  FPs of these classes never reach the report.
- **Latency** — the pass costs `questions (5 default) × tab states × clean render variants`
  requests, each bounded by `timeout_seconds` (default 30, max 300). Example: a 3-tab form
  under a 3×2 DPI/font matrix worst-case = 120 requests. Budget < 1 s/question at
  `max_tokens ≈ 250` (the tested model met this on GPU; set `visual.vision.max_tokens` —
  the 2048 default only wastes time here).

## Tested

| Endpoint | Model | Result |
|---|---|---|
| llama.cpp server `:12345` | `qwen2.5-vl-3b-ui-grounding@q4_k_s` | PASS end-to-end (structured findings parsed; PROOF-POINTS) |
| llama.cpp server `:12345` | `qwen2-vl-7b-grounding`, `ui-tars-*` | available, not yet run through the CLI |
| Ollama `:11434` | — | reachable, no vision model installed; untested |

`num_ctx` in every request is accepted by llama.cpp/Ollama; strict `api.openai.com` behavior
against the extra field is unverified.

## Not required

- **Grounding (bbox) mode is optional** (`visual.vision.grounding`) — it needs a UI-detection
  fine-tune (qwen2.5-vl-*-grounding, ui-tars); plain QA works with any instruct VLM.
- **No specific vendor** — there is exactly one backend type, `external`; anything speaking
  OpenAI chat-completions with images qualifies.
