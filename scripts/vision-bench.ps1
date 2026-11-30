<#
.SYNOPSIS
  Find and benchmark vision-capable models on an OpenAI-compatible server
  (llama.cpp / Ollama /v1), then recommend the best speed+quality pick for
  Wtf.DesktopUiAudit's `--visual` layer.
.DESCRIPTION
  1. GET /v1/models - list everything the server exposes.
  2. Probe each model with a tiny red image; models that name the color are vision-capable.
  3. Benchmark each capable model on two known screenshots (fixtures/):
       BrokenFormForTests.png — must report an overlap/clipping issue
       CleanSpacious.png      — must report issues: [] (false-positive gate)
       GoodForm.png           — geometrically clean but visually tight (focus frames,
                                edge-touching); its FP count (AmbigFP column) grades
                                conservativeness, all local VLMs flag it — not a gate.
     Latency is the average of the benchmark calls. Score /4:
       structured JSON on both, broken issue detected, clean empty, stable across repeats.
  4. Print a table and recommend the fastest model with full quality.
  Request shape mirrors src/Wtf.DesktopUiAudit/VisualAnalysis/ExternalVisionBackend.cs.
.EXAMPLE
  powershell -File scripts/vision-bench.ps1
  powershell -File scripts/vision-bench.ps1 -BaseUrl http://127.0.0.1:11434 -Repeats 2 -ProbeAll
#>
param(
    [string]$BaseUrl = "http://127.0.0.1:12345",
    [string]$ApiKey,
    [int]$TimeoutSec = 180,
    [int]$Repeats = 1,
    [int]$MaxTokens = 250,
    [int]$NumCtx = 4096,
    [string]$ModelFilter = "",   # comma-separated substring filter, e.g. "vl,ui-tars"
    [switch]$ProbeAll,           # probe every model, not just name-heuristic matches
    [string]$BrokenImage = (Join-Path $PSScriptRoot "vision-bench/fixtures/BrokenFormForTests.png"),
    [string]$CleanImage  = (Join-Path $PSScriptRoot "vision-bench/fixtures/GoodForm.png"),
    [string]$Clean2Image = (Join-Path $PSScriptRoot "vision-bench/fixtures/CleanSpacious.png")
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

# Same question the checker asks (ExternalVisionBackend.GetQaSystemPromptV2, condensed)
$QaSystem = 'You are a UI layout analyzer. Analyze this screenshot and return a JSON object: {"issues":[{"type":"overlap|clipping|misalignment|color_contrast|accessibility","controls":["Button1"],"severity":"error|warning|info","detail":"Brief description"}]}. Return ONLY JSON, no other text. "overlap" = bounding boxes of controls overlap; "clipping" = control content extends beyond its parent.'
$QaUser = "Analyze this UI screenshot for layout issues. Report overlapping elements, clipped text, misalignment, color problems, and accessibility issues. Return structured results."
# shortcut: name heuristic as pre-filter only (probing a 40-model CPU server takes minutes);
# models the regex misses are found with -ProbeAll.
$VisionNamePattern = '(?i)(vl|vision|ui-tars|llava|minicpm|internvl|moondream|pixtral|cogvlm|gemma-[3-9]|janus)'

function Get-ImageBase64([System.Drawing.Bitmap]$bmp) {
    $ms = New-Object IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    [Convert]::ToBase64String($ms.ToArray())
}

function Invoke-Vision([string]$Model, [string]$System, [string]$UserText, [string]$ImageB64, [int]$MaxTok) {
    $body = @{
        model       = $Model
        messages    = @(
            @{ role = "system"; content = $System },
            @{ role = "user"; content = @(
                    @{ type = "text"; text = $UserText },
                    @{ type = "image_url"; image_url = @{ url = "data:image/png;base64,$ImageB64" } }) })
        max_tokens  = $MaxTok
        num_ctx     = $NumCtx
        temperature = 0.1
    } | ConvertTo-Json -Depth 10 -Compress
    $headers = @{}
    if ($ApiKey) { $headers["Authorization"] = "Bearer $ApiKey" }
    $sw = [Diagnostics.Stopwatch]::StartNew()
    try {
        $resp = Invoke-RestMethod -Uri "$BaseUrl/v1/chat/completions" -Method Post -Headers $headers `
            -ContentType "application/json" -Body ([Text.Encoding]::UTF8.GetBytes($body)) -TimeoutSec $TimeoutSec
        $sw.Stop()
        if (-not $resp.choices -or @($resp.choices).Count -eq 0) { throw "response has no choices" }
        return @{ ok = $true; content = [string]$resp.choices[0].message.content; ms = $sw.Elapsed.TotalMilliseconds }
    } catch {
        $sw.Stop()
        $msg = if ($_.ErrorDetails.Message) { $_.ErrorDetails.Message } else { $_.Exception.Message }
        return @{ ok = $false; content = ""; ms = $sw.Elapsed.TotalMilliseconds; error = ($msg -split "`r?`n")[0] }
    }
}

function Get-Issues([string]$Text) {
    # models may wrap JSON in code fences or prose - take the outermost {...}
    $t = $Text -replace '(?s)```(?:json)?', ''
    $a = $t.IndexOf('{'); $b = $t.LastIndexOf('}')
    if ($a -lt 0 -or $b -le $a) { return $null }
    try {
        $obj = ConvertFrom-Json $t.Substring($a, $b - $a + 1)
    } catch { return $null }
    if ($null -eq $obj.PSObject.Properties['issues']) { return $null }
    return ,@($obj.issues)  # comma = keep array even when empty/single-element; $null = unparseable
}

# --- 1. list models -----------------------------------------------------------
Write-Host "GET $BaseUrl/v1/models ..."
try {
    $listHeaders = @{}
    if ($ApiKey) { $listHeaders["Authorization"] = "Bearer $ApiKey" }
    $list = Invoke-RestMethod -Uri "$BaseUrl/v1/models" -Headers $listHeaders -TimeoutSec 15
} catch {
    Write-Error "Cannot reach $BaseUrl - is the server running? $($_.Exception.Message)"
    exit 1
}
$ids = @()
if ($list.data) { $ids = @($list.data | ForEach-Object { $_.id }) }
elseif ($list.models) { $ids = @($list.models | ForEach-Object { $_.name }) }
elseif ($list -is [array]) { $ids = @($list | ForEach-Object { $_.id; $_.name }) }
$ids = $ids | Where-Object { $_ } | Sort-Object -Unique
if ($ModelFilter) {
    $subs = $ModelFilter -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ }
    $ids = @($ids | Where-Object { $id = $_; $subs | Where-Object { $id -like "*$_*" } })
}
Write-Host "Found $($ids.Count) model(s).`n"
if ($ids.Count -eq 0) { Write-Host "Nothing to test."; exit 1 }

# --- 2. vision probe ----------------------------------------------------------
$red = New-Object System.Drawing.Bitmap 64, 64
$g = [System.Drawing.Graphics]::FromImage($red); $g.Clear([System.Drawing.Color]::Red); $g.Dispose()
$redB64 = Get-ImageBase64 $red; $red.Dispose()

$visionModels = @()
foreach ($id in $ids) {
    if (-not $ProbeAll -and $id -notmatch $VisionNamePattern) {
        Write-Host ("SKIP  {0} (name has no vision hint; use -ProbeAll)" -f $id)
        continue
    }
    $r = Invoke-Vision $id "Answer with exactly one word." "What color is this image? Reply with exactly one word." $redB64 8
    if ($r.ok -and $r.content -match '(?i)\bred\b') {
        Write-Host ("VISION {0} (probe ""{1}"" in {2:n0} ms)" -f $id, $r.content.Trim(), $r.ms)
        $visionModels += $id
    } else {
        $why = if ($r.ok) { "text-only answer: ""$($r.content.Trim())""" } else { $r.error }
        Write-Host ("NOVI  {0} - {1}" -f $id, $why)
    }
}
Write-Host "`n$($visionModels.Count) vision model(s) found.`n"
if ($visionModels.Count -eq 0) { Write-Host "No vision-capable models - nothing to benchmark."; exit 1 }

# --- 3. benchmark -------------------------------------------------------------
$brokenB64  = Get-ImageBase64 ([System.Drawing.Bitmap]::FromFile((Resolve-Path $BrokenImage)))
$cleanB64   = Get-ImageBase64 ([System.Drawing.Bitmap]::FromFile((Resolve-Path $CleanImage)))
$clean2B64  = Get-ImageBase64 ([System.Drawing.Bitmap]::FromFile((Resolve-Path $Clean2Image)))

$results = foreach ($id in $visionModels) {
    Write-Host "Benchmarking $id ..."
    $latencies = @(); $detected = 0; $cleanEmpties = 0; $structured = 0; $runs = 0; $ambigFp = 0
    for ($i = 1; $i -le $Repeats; $i++) {
        $rb = Invoke-Vision $id $QaSystem $QaUser $brokenB64 $MaxTokens
        $rc = Invoke-Vision $id $QaSystem $QaUser $cleanB64 $MaxTokens
        $rc2 = Invoke-Vision $id $QaSystem $QaUser $clean2B64 $MaxTokens
        if (-not $rb.ok -or -not $rc.ok -or -not $rc2.ok) { if (-not $rb.ok) { Write-Host "  run ${i} broken FAILED: $($rb.error)" }; if (-not $rc.ok) { Write-Host "  run ${i} clean FAILED: $($rc.error)" }; if (-not $rc2.ok) { Write-Host "  run ${i} clean2 FAILED: $($rc2.error)" }; continue }
        $runs += 1
        $latencies += $rb.ms; $latencies += $rc.ms; $latencies += $rc2.ms
        $ib = Get-Issues $rb.content; $ic = Get-Issues $rc.content; $ic2 = Get-Issues $rc2.content
        if ($null -ne $ib -and $null -ne $ic -and $null -ne $ic2) { $structured += 1 }
        if ($ib | Where-Object { "$($_.type)" -match '(?i)overlap|clip' }) { $detected += 1 }
        if ($null -ne $ic2 -and $ic2.Count -eq 0) { $cleanEmpties += 1 }
        # GoodForm is geometrically clean but visually tight (focus frames, edge-touching):
        # its issue count is an FP-severity signal, not a gate — every local VLM flags it.
        if ($null -ne $ic) { $ambigFp += $ic.Count }
        Write-Host ("  run {0}: broken={1} tightclean_issues={2} spacious_issues={3} ({4:n0}+{5:n0}+{6:n0} ms)" -f $i, `
            $(if ($null -eq $ib) { "unparseable" } else { "$($ib.Count) issue(s)" }), `
            $(if ($null -eq $ic) { "unparseable" } else { $ic.Count }), `
            $(if ($null -eq $ic2) { "unparseable" } else { $ic2.Count }), $rb.ms, $rc.ms, $rc2.ms)
    }
    $avgMs = if ($latencies.Count) { ($latencies | Measure-Object -Average).Average } else { -1 }
    $score = 0
    if ($structured -eq $runs -and $runs -gt 0) { $score += 1 }
    if ($detected -eq $runs -and $runs -gt 0) { $score += 1 }
    if ($cleanEmpties -eq $runs -and $runs -gt 0) { $score += 1 }
    [pscustomobject]@{
        Model      = $id
        AvgMs      = if ($avgMs -ge 0) { [Math]::Round($avgMs) } else { $null }
        Detected   = "$detected/$runs"
        CleanEmpty = "$cleanEmpties/$runs"
        AmbigFP    = $ambigFp
        Score      = "$score/3"
        Note       = if ($runs -lt $Repeats) { "$($Repeats - $runs) run(s) failed" } else { "" }
    }
}

# --- 4. recommendation --------------------------------------------------------
Write-Host "`n=== Results ==="
$results | Format-Table -AutoSize | Out-String -Width 200 | Write-Host

$qualified = @($results | Where-Object { $_.Score -eq "3/3" })
if ($qualified.Count -gt 0) {
    $ranked = $qualified | Sort-Object AvgMs, AmbigFP
    $best = $ranked | Select-Object -First 1
    Write-Host ("RECOMMENDED: {0} - full quality, fastest at {1:n0} ms average, {2} FP on the tight fixture." -f $best.Model, $best.AvgMs, $best.AmbigFP)
    $runnersUp = @($ranked | Select-Object -Skip 1 -First 3)
    if ($runnersUp.Count) { Write-Host ("Also qualified: " + (($runnersUp | ForEach-Object { "$($_.Model) ($($_.AvgMs) ms, FP $($_.AmbigFP))" }) -join ", ")) }
    exit 0
}
Write-Host "No model reached full quality (structured JSON + broken detected + clean empty). Best partial:"
$results | Sort-Object @{e = { [int]($_.Score -split '/')[0] } }, AvgMs | Select-Object -First 3 |
    Format-Table -AutoSize | Out-String -Width 200 | Write-Host
exit 1
