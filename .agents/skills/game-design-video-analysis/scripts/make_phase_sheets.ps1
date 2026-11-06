# make_phase_sheets.ps1 - phase-by-phase comparison sheets: reference VIDEO vs recorded PLAYABLE, same frame count, same 100 ms grid.
#
# Input : - a recording made with unity-gameplay-dev/scripts/FrameRecorder.cs  (-FramesDir with f_00000.jpg ..., optional rec_log.txt beside it or in -RecLog)
#         - the reference video, and a phase table (-PhaseTable).
# Output (in -OutDir):
#   playthrough.mp4                 all frames glued at -Fps (built once; -Force rebuilds)
#   phases/NN_<phase>_video.jpg     burst sheet of the video   (video_tools.ps1 -Mode burst: -At <video start> -Duration <len> -Fps 10, 6 columns, timestamp+frame label on each tile)
#   phases/NN_<phase>_game.jpg      burst sheet of playthrough.mp4 with the SAME call (-At <game start frame / fps>), so tile k of both sheets is the same k*100 ms step
#   PHASE_MAP.md                    table of phases + rec_log events that fall inside each game window
#
# Phase table (-PhaseTable), CSV (comma/semicolon/tab) or Markdown table, one phase per row, in order:
#     name , video_start_s , duration_s , game_start_frame          (header row optional; name is turned into a file-name slug, e.g. drag_C_to_A)
#   The legacy PHASE_MAP.md layout is accepted as is:  | NN | name | 1.0 s, 2.4 s | 0.0 s, 2.4 s | events |   (video "start, len", then game "rec t, len"; frame = rec t * Fps)
#   A row without game column gets only the video sheet. An optional leading NN column keeps your own numbering, otherwise 01.. in row order.
#
# Examples:
#   powershell -NoProfile -ExecutionPolicy Bypass -File make_phase_sheets.ps1 -PhaseTable <dev>\record\phase_table.csv `
#       -Video <video.mp4> -FramesDir <dev>\record\frames -OutDir <dev>\record
#   ... -DryRun            (parse the table, print the plan, write nothing)
#   ... -Crop "0.25,0.4,0.5,0.3"   (zoom into a region on both sheets; x,y,w,h fractions - same as video_tools.ps1)
param(
    [Parameter(Mandatory=$true)][string]$PhaseTable,
    [Parameter(Mandatory=$true)][string]$Video,
    [Parameter(Mandatory=$true)][string]$FramesDir,
    [Parameter(Mandatory=$true)][string]$OutDir,
    [int]$Fps = 10,
    [string]$RecLog = "",       # default: rec_log.txt in -FramesDir, or its parent
    [string]$Crop = "",
    [switch]$Force,             # rebuild playthrough.mp4 and overwrite sheets
    [switch]$DryRun
)
$ErrorActionPreference = "Stop"
$inv = [Globalization.CultureInfo]::InvariantCulture
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$vt = Join-Path $here 'video_tools.ps1'
if (-not (Test-Path -LiteralPath $vt)) { throw "video_tools.ps1 not found next to this script: $vt" }
foreach ($p in $PhaseTable, $Video, $FramesDir) { if (-not (Test-Path -LiteralPath $p)) { throw "Not found: $p" } }

function Find-Bin([string]$exe) {   # same lookup as video_tools.ps1
    $c = Get-Command $exe -ErrorAction SilentlyContinue; if ($c) { return $c.Source }
    foreach ($root in @((Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Packages'), (Join-Path $env:USERPROFILE '.local\share\rea\tools\ffmpeg'))) {
        if (Test-Path $root) { $f = Get-ChildItem -Path $root -Filter "$exe.exe" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1; if ($f) { return $f.FullName } }
    }
    throw "$exe not found. Run .agents/skills/asset-warehouse/scripts/check_and_install.ps1"
}
function Num([string]$s) {
    $m = [regex]::Match($s, '^\s*(-?\d+(?:[.,]\d+)?)\s*(?:s|sec|giay)?\s*$'); if (-not $m.Success) { return $null }
    return [double]::Parse($m.Groups[1].Value.Replace(',', '.'), $inv)
}
function Slug([string]$s) {
    $n = $s.Normalize([Text.NormalizationForm]::FormD); $sb = New-Object Text.StringBuilder
    foreach ($ch in $n.ToCharArray()) { if ([Globalization.CharUnicodeInfo]::GetUnicodeCategory($ch) -ne 'NonSpacingMark') { [void]$sb.Append($ch) } }
    $t = $sb.ToString().Replace([string][char]0x0111, 'd').Replace([string][char]0x0110, 'D')
    $t = ($t -replace '[^A-Za-z0-9]+', '_').Trim('_'); if ($t.Length -gt 48) { $t = $t.Substring(0, 48).Trim('_') }
    if (-not $t) { $t = 'phase' }; return $t
}

# ---------- parse phase table ----------
$rows = New-Object System.Collections.Generic.List[object]
$pairRe = '^\s*(-?\d+(?:[.,]\d+)?)\s*s?\s*,\s*(\d+(?:[.,]\d+)?)\s*s?\s*$'
$auto = 0
foreach ($line in [IO.File]::ReadAllLines((Resolve-Path -LiteralPath $PhaseTable).Path, [Text.Encoding]::UTF8)) {
    $l = $line.Trim(); if (-not $l -or $l.StartsWith('#') -or $l -match '^\|?[\s:\-|]+\|?$') { continue }
    $isMd = $l.StartsWith('|')
    if ($isMd) { $cells = @($l.Trim('|').Split('|') | ForEach-Object { $_.Trim() }) }
    else { $sep = if ($l.Contains("`t")) { "`t" } elseif ($l.Contains(';')) { ';' } else { ',' }; $cells = @($l.Split($sep) | ForEach-Object { $_.Trim().Trim('"') }) }
    $nn = $null; $name = $null; $pairs = @(); $nums = @()
    for ($i = 0; $i -lt $cells.Count; $i++) {
        $c = $cells[$i]; if ($c -eq '') { continue }
        if ($isMd -and $c -match $pairRe) { $pairs += ,@([double]::Parse($Matches[1].Replace(',', '.'), $inv), [double]::Parse($Matches[2].Replace(',', '.'), $inv)); continue }
        $v = Num $c
        if ($null -ne $v) { if ($i -eq 0 -and $c -match '^\d+$' -and $cells.Count -gt 3 -and $null -eq (Num $cells[1])) { $nn = [int]$c } else { $nums += $v } ; continue }
        if (-not $name -and $pairs.Count -eq 0 -and $nums.Count -eq 0) { $name = $c }
    }
    if (-not $name) { continue }   # header or comment rows
    $vs = $null; $du = $null; $gf = $null
    if ($pairs.Count -ge 1) {
        $vs = $pairs[0][0]; $du = $pairs[0][1]
        if ($pairs.Count -ge 2) { $gf = [int][math]::Round($pairs[1][0] * $Fps) }
    } elseif ($nums.Count -ge 2) {
        $vs = $nums[0]; $du = $nums[1]; if ($nums.Count -ge 3) { $gf = [int]$nums[2] }
    } else { continue }
    $auto++
    $rows.Add([pscustomobject]@{ Nn = $(if ($null -ne $nn) { $nn } else { $auto }); Name = $name; Slug = (Slug $name); VStart = $vs; Dur = $du; GFrame = $gf })
}
if ($rows.Count -eq 0) { throw "No phase rows parsed from $PhaseTable" }
$nFrames = @(Get-ChildItem -LiteralPath $FramesDir -Filter 'f_*.jpg').Count
Write-Output "phases=$($rows.Count) frames=$nFrames fps=$Fps"
foreach ($r in $rows) { Write-Output ("  {0:D2} {1,-34} video {2,6:0.0}s +{3:0.0}s | game {4}" -f $r.Nn, $r.Slug, $r.VStart, $r.Dur, $(if ($null -ne $r.GFrame) { "frame $($r.GFrame) ($('{0:0.0}' -f ($r.GFrame / $Fps))s)" } else { '-' })) }
if ($DryRun) { return }
if ($nFrames -eq 0) { throw "No f_*.jpg in $FramesDir" }

$ffmpeg = Find-Bin 'ffmpeg'
$phaseDir = Join-Path $OutDir 'phases'
New-Item -ItemType Directory -Force -Path $phaseDir | Out-Null

# ---------- playthrough.mp4 ----------
$play = Join-Path $OutDir 'playthrough.mp4'
if ($Force -or -not (Test-Path -LiteralPath $play)) {
    $ErrorActionPreference = "Continue"
    $o = & $ffmpeg -hide_banner -loglevel error -y -framerate $Fps -i (Join-Path $FramesDir 'f_%05d.jpg') -vf "scale=trunc(iw/2)*2:trunc(ih/2)*2" -c:v libx264 -crf 16 -preset fast -pix_fmt yuv420p $play 2>&1
    if ($LASTEXITCODE -ne 0) { throw "ffmpeg playthrough failed: $($o | Select-Object -Last 3 | Out-String)" }
    $ErrorActionPreference = "Stop"
}
$firstJ = Get-ChildItem -LiteralPath $FramesDir -Filter 'f_00000.jpg' | Select-Object -First 1
$resTxt = ''
$ffprobe = Find-Bin 'ffprobe'
if ($firstJ) { $resTxt = (& $ffprobe -v error -select_streams v:0 -show_entries stream=width,height -of csv=p=0 $firstJ.FullName) -replace ',', 'x' }
$vDur = [double]::Parse((& $ffprobe -v error -show_entries format=duration -of csv=p=0 $Video), $inv)

# ---------- rec_log ----------
if (-not $RecLog) { foreach ($c in @((Join-Path $FramesDir 'rec_log.txt'), (Join-Path (Split-Path $FramesDir -Parent) 'rec_log.txt'))) { if (Test-Path -LiteralPath $c) { $RecLog = $c; break } } }
$events = @()
if ($RecLog -and (Test-Path -LiteralPath $RecLog)) {
    foreach ($l in [IO.File]::ReadAllLines($RecLog)) { $m = [regex]::Match($l, '^f=(\d+) t=([\d.]+) game_t=[\d.]+ (.*)$'); if ($m.Success) { $events += [pscustomobject]@{ F = [int]$m.Groups[1].Value; T = $m.Groups[2].Value; Text = $m.Groups[3].Value } } }
}

# ---------- sheets ----------
function Burst([string]$vid, [double]$at, [double]$dur, [string]$name) {
    $ErrorActionPreference = "Continue"
    $args2 = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $vt, '-Mode', 'burst', '-Video', $vid, '-At', $at.ToString('0.###', $inv), '-Duration', $dur.ToString('0.###', $inv), '-Fps', "$Fps", '-Name', $name, '-Out', $phaseDir)
    if ($Crop) { $args2 += @('-Crop', $Crop) }
    $out = & powershell @args2 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0 -or $out -match 'ffmpeg failed|Exception') { throw "burst failed for ${name}: $out" }
}
$table = New-Object System.Collections.Generic.List[string]
$made = 0; $notes = New-Object System.Collections.Generic.List[string]
foreach ($r in $rows) {
    $base = ('{0:D2}_{1}' -f $r.Nn, $r.Slug)
    $dur = $r.Dur
    if ($r.VStart + $dur -gt $vDur) { $notes.Add("${base}: video window cut at video end ($('{0:0.0}' -f $vDur)s)"); $dur = [math]::Max(0.1, $vDur - $r.VStart) }
    $gdur = $dur
    if ($null -ne $r.GFrame) {
        $avail = ($nFrames - $r.GFrame) / [double]$Fps
        if ($avail -lt $gdur) { $notes.Add("${base}: game window cut to $('{0:0.0}' -f [math]::Max(0.1,$avail))s (recording ends at frame $nFrames)"); $gdur = [math]::Max(0.1, $avail) }
        if ($avail -le 0) { $notes.Add("${base}: game start frame $($r.GFrame) beyond recording"); $r.GFrame = $null }
    }
    # keep both sheets at the same tile count: use the shorter window for both
    if ($null -ne $r.GFrame -and $gdur -lt $dur) { $dur = $gdur }
    $vf = Join-Path $phaseDir "$($base)_video.jpg"; $gf = Join-Path $phaseDir "$($base)_game.jpg"
    if ($Force -or -not (Test-Path -LiteralPath $vf)) { Burst $Video $r.VStart $dur "$($base)_video"; $made++ }
    if ($null -ne $r.GFrame -and ($Force -or -not (Test-Path -LiteralPath $gf))) { Burst $play ($r.GFrame / [double]$Fps) $dur "$($base)_game"; $made++ }
    $ev = ''
    if ($null -ne $r.GFrame) {
        $last = $r.GFrame + [int][math]::Ceiling($dur * $Fps)
        $ev = (@($events | Where-Object { $_.F -ge $r.GFrame -and $_.F -lt $last -and $_.Text -notmatch '^(SCREEN|MOUSE)' } | ForEach-Object { "$($_.T) $($_.Text)" }) -join '; ')
        if ($ev.Length -gt 220) { $ev = $ev.Substring(0, 217) + '...' }
    }
    $gtxt = if ($null -ne $r.GFrame) { "f$($r.GFrame) = {0:0.0} s, {1:0.0} s" -f ($r.GFrame / [double]$Fps), $dur } else { '-' }
    $table.Add(("| {0:D2} | {1} | {2:0.0} s, {3:0.0} s | {4} | {5} |" -f $r.Nn, $r.Name, $r.VStart, $dur, $gtxt, $ev))
}

# ---------- PHASE_MAP.md ----------
$md = New-Object System.Collections.Generic.List[string]
$md.Add('# PHASE MAP - recorded playable vs reference video (generated by make_phase_sheets.ps1)')
$md.Add('')
$md.Add('Time table only, no pass/fail judgement here.')
$md.Add('')
$md.Add('## How it was recorded')
$md.Add("- Play mode, Time.captureFramerate = $Fps (1 frame = $('{0:0}' -f (1000.0 / $Fps)) ms game time), one screenshot per frame -> ``frames/f_00000..$('{0:D5}' -f ($nFrames - 1)).jpg`` ($nFrames frames, $resTxt). Glued at $Fps fps -> ``playthrough.mp4`` ($('{0:0.0}' -f ($nFrames / $Fps)) s).")
$md.Add("- rec t = frame index x $('{0:0.0}' -f (1.0 / $Fps)) s. Event log by frame: ``$(if ($RecLog) { Split-Path $RecLog -Leaf } else { '(none)' })``.")
$md.Add("- Reference video: ``$(Split-Path $Video -Leaf)`` ($('{0:0.0}' -f $vDur) s); video time = absolute timestamp. Burst: $Fps fps, 1 frame = $('{0:0}' -f (1000.0 / $Fps)) ms, the first label of each sheet is its start.")
$md.Add('- Each phase has 2 sheets in `phases/`: `NN_<phase>_video.jpg` and `NN_<phase>_game.jpg` (same number of tiles, same 6-column grid, tile k = k x 100 ms from the start of the phase).')
$md.Add('')
$md.Add('## Phase table')
$md.Add('| NN | Phase | Video (start, len) | Game (frame = rec t, len) | Game events inside this window (rec_log) |')
$md.Add('|---|---|---|---|---|')
foreach ($t in $table) { $md.Add($t) }
if ($notes.Count) { $md.Add(''); $md.Add('## Notes'); foreach ($n in $notes) { $md.Add("- $n") } }
[IO.File]::WriteAllLines((Join-Path $OutDir 'PHASE_MAP.md'), [string[]]$md, (New-Object Text.UTF8Encoding($false)))
Write-Output "make_phase_sheets: $($rows.Count) phases, $made sheets written, $nFrames frames -> $OutDir (phases/, playthrough.mp4, PHASE_MAP.md)"
if ($notes.Count) { Write-Output ("notes: " + ($notes -join ' | ')) }
