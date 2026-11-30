---
name: vision-model-benchmark
description: "Use when the user wants to find, test, or pick a vision-capable LLM for wtf-desktop-ui-audit's --visual layer, benchmark vision models on a llama.cpp/Ollama server, or asks which vision model is fastest/most accurate. Examples: \"Which vision model should I use?\", \"Test the models on my server\", \"Benchmark --visual\"."
---

# Vision Model Benchmark

`scripts/vision-bench.ps1` discovers models via `/v1/models`, probes which are vision-capable,
benchmarks them against known screenshots, and recommends the best speed+quality pick for
`visual.layer: "vision"` (see docs/VISION-REQUIREMENTS.md).

## Run

```powershell
# default: llama.cpp at http://127.0.0.1:12345, probe only name-matching models (vl, ui-tars, llava, …)
powershell -File scripts/vision-bench.ps1

# Ollama, every model probed, 2 timed repeats per image
powershell -File scripts/vision-bench.ps1 -BaseUrl http://127.0.0.1:11434 -ProbeAll -Repeats 2

# narrow the set / auth
powershell -File scripts/vision-bench.ps1 -ModelFilter "vl,ui-tars" -ApiKey sk-…
```

## How it decides

1. **List** — GET `/v1/models`.
2. **Probe** — each candidate answers "what color is this image?" for a red 64×64 PNG
   (8 tokens). Names the color → vision. Non-vision models error or answer blind.
   Name regex is only a pre-filter; `-ProbeAll` bypasses it.
3. **Benchmark** — the QA prompt from `ExternalVisionBackend` against three fixtures with known truth:
   - `vision-bench/fixtures/BrokenFormForTests.png` — must report an `overlap`/`clipping` issue
   - `vision-bench/fixtures/CleanSpacious.png` — must return `"issues":[]` (false-positive gate)
   - `vision-bench/fixtures/GoodForm.png` — geometrically clean but visually tight (focus frames,
     controls touching edges); its FP count grades conservativeness (AmbigFP column), it is not a gate
   Score /3: structured JSON on all three · broken issue detected · spacious clean returns empty.
   AvgMs = mean request latency. Re-run with `-Repeats 2` for a stable speed ranking.
4. **Recommend** — among score 3/3 models: lowest AvgMs, ties broken by fewer AmbigFP
   (quality is a gate, speed ranks). Exit code 0 only when a full-quality model was found.

The pass costs `questions × tab states` requests in real use, so budget < 1 s/question —
see docs/VISION-REQUIREMENTS.md "Latency".

Expect every local VLM to fail the clean-form gate on `spacious_issues`: precise spatial judgment
is an inherent weakness (measured: "overlap" at a 70 px gap on all 12 tested models, independent
of quantization and of `--image-min-tokens`). Rank on Detected + speed + AmbigFP severity, and
remember the layer's findings are quarantined final-pass leads, never hard errors.

## Regenerating fixtures

```powershell
cli/Wtf.DesktopUiAudit.Cli/bin/Debug/net8.0-windows/Wtf.DesktopUiAudit.Cli.exe snapshot capture BrokenFormForTests tests/Wtf.DesktopUiAudit.Tests/bin/Debug/net8.0-windows/Wtf.DesktopUiAudit.Tests.dll --baseline-dir <tmp>
# then copy <tmp>/.layoutguard/baselines/{BrokenFormForTests,GoodForm}.png to scripts/vision-bench/fixtures/
```
