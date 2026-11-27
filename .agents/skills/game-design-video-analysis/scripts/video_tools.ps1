# Token-friendly video tooling for gameplay analysis (all images carry burned-in timestamps).
#   overview : metadata + scene-cut list + timestamped storyboard sheets (auto interval, <= MaxSheets)
#   burst    : 1 sheet of consecutive frames (e.g. 1.5s @ 10fps) around an event -> motion/timing visible in ONE image
#   grid     : 1 full frame with a 10% grid + labels -> measure positions/sizes in % of screen
#   clip     : cut a segment (for human reference)
#   compare  : side-by-side reference keyframe vs Unity capture, both with grid (developer self-check)
# Examples:
#   video_tools.ps1 -Mode overview -Video v.mp4 -Out <study>\raw_media
#   video_tools.ps1 -Mode burst -Video v.mp4 -At 12.4 -Duration 1.5 -Fps 10 -Name impact -Out <M01>\screens
#   video_tools.ps1 -Mode burst ... -Crop "0.25,0.4,0.5,0.3"      (x,y,w,h as fractions: zoom a small effect)
#   video_tools.ps1 -Mode burst ... -Fps 0                         (NATIVE fps of the video: slow-motion frame by frame, e.g. 24.17 fps = 41.4 ms per frame)
#   video_tools.ps1 -Mode clip ... -Slow 4                         (slow-motion mp4, 4x slower, no audio; for a person to watch)
#   video_tools.ps1 -Mode grid -Video v.mp4 -At 3.0 -Name layout -Out <M01>\screens
#   video_tools.ps1 -Mode clip -Video v.mp4 -At 5 -To 31 -Name segment_m01 -Out <M01>\clips
#   video_tools.ps1 -Mode compare -Reference ref.jpg -Capture unity.png -Name layout -Out <dev>\compare
param(
    [Parameter(Mandatory=$true)][ValidateSet('overview','burst','grid','clip','compare')][string]$Mode,
    [string]$Video = "",
    [Parameter(Mandatory=$true)][string]$Out,
    [string]$At = "0",
    [string]$To = "",
    [double]$Duration = 1.5,
    [double]$Fps = 10,            # burst: frames per second; 0 = the video's NATIVE fps (slow-motion at full time resolution)
    [double]$Slow = 1,            # clip: slow-motion factor (4 = four times slower, no audio)
    [string]$Crop = "",
    [string]$Name = "",
    [double]$Interval = 0,        # overview: seconds between tiles (0 = auto)
    [int]$MaxSheets = 4,
    [double]$SceneThreshold = 0.35,
    [int]$Columns = 0,
    [string]$Reference = "",
    [string]$Capture = ""
)
$ErrorActionPreference = "Stop"
$inv = [Globalization.CultureInfo]::InvariantCulture

function Find-Bin([string]$exe) {
    $c = Get-Command $exe -ErrorAction SilentlyContinue; if ($c) { return $c.Source }
    foreach ($root in @((Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Packages'), (Join-Path $env:USERPROFILE '.local\share\rea\tools\ffmpeg'))) {
        if (Test-Path $root) { $f = Get-ChildItem -Path $root -Filter "$exe.exe" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1; if ($f) { return $f.FullName } }
    }
    throw "$exe not found. Run .agents/skills/asset-warehouse/scripts/check_and_install.ps1"
}
$ffmpeg = Find-Bin 'ffmpeg'; $ffprobe = Find-Bin 'ffprobe'
function Sec([string]$t) {
    if (-not $t) { return 0.0 }
    $p = $t.Split(':'); $s = 0.0
    foreach ($x in $p) { $s = $s * 60 + [double]::Parse($x, $inv) }
    return $s
}
function F([double]$x) { return $x.ToString('0.###', $inv) }
function Hms([double]$s) { $ts = [TimeSpan]::FromSeconds($s); return ('{0:D2}:{1:D2}.{2:D1}' -f [int][math]::Floor($ts.TotalMinutes), $ts.Seconds, [int]($ts.Milliseconds / 100)) }
function Run-FF([string[]]$a) {
    $ErrorActionPreference = "Continue"
    $all = @('-hide_banner','-loglevel','error','-y') + $a
    $o = & $ffmpeg @all 2>&1
    if ($LASTEXITCODE -ne 0) { throw "ffmpeg failed: $($o | Select-Object -Last 5 | Out-String)" }
}
$font = "fontfile='C\:/Windows/Fonts/arial.ttf'"
function Label([string]$text, [int]$size) { return "drawtext=$($font):text='$text':x=4:y=4:fontsize=$($size):fontcolor=white:box=1:boxcolor=black@0.65:boxborderw=3" }
function GridFilter {
    $g = @("drawgrid=w=iw/10:h=ih/10:t=1:c=yellow@0.45", "drawgrid=w=iw/2:h=ih/2:t=2:c=red@0.7")
    for ($i = 1; $i -lt 10; $i++) {
        $g += "drawtext=$($font):text='$($i*10)':x=w*$($i/10.0)+2:y=2:fontsize=h/60:fontcolor=yellow:box=1:boxcolor=black@0.5"
        $g += "drawtext=$($font):text='$($i*10)':x=2:y=h*$($i/10.0)+2:fontsize=h/60:fontcolor=yellow:box=1:boxcolor=black@0.5"
    }
    return ($g -join ',')
}
function Probe([string]$v) {
    $j = & $ffprobe -v error -select_streams v:0 -show_entries stream=width,height,r_frame_rate:stream_side_data=rotation:format=duration -of json "$v" | Out-String | ConvertFrom-Json
    $s = $j.streams[0]; $w = [int]$s.width; $h = [int]$s.height
    $rot = 0; if ($s.side_data_list) { foreach ($sd in $s.side_data_list) { if ($sd.rotation) { $rot = [int]$sd.rotation } } }
    if ([math]::Abs($rot) -eq 90) { $t = $w; $w = $h; $h = $t }
    $fr = $s.r_frame_rate.Split('/'); $fps = if ([double]$fr[1] -ne 0) { [math]::Round([double]$fr[0] / [double]$fr[1], 2) } else { 0 }
    return [ordered]@{ width = $w; height = $h; fps = $fps; duration = [math]::Round([double]::Parse($j.format.duration, $inv), 2); orientation = $(if ($h -gt $w) { 'portrait' } else { 'landscape' }) }
}
New-Item -ItemType Directory -Force -Path $Out | Out-Null
if ($Mode -ne 'compare') { if (-not (Test-Path -LiteralPath $Video)) { throw "Video not found: $Video" }; $meta = Probe $Video; $portrait = $meta.orientation -eq 'portrait' }

switch ($Mode) {
'overview' {
    $cols = if ($Columns) { $Columns } elseif ($portrait) { 6 } else { 4 }
    $rows = if ($portrait) { 3 } else { 4 }
    $tw = if ($portrait) { 200 } else { 320 }
    $tiles = $cols * $rows
    if ($Interval -le 0) { $Interval = [math]::Max(1, [math]::Ceiling($meta.duration / ($tiles * $MaxSheets))) }
    $sheetDir = Join-Path $Out 'storyboards'; New-Item -ItemType Directory -Force -Path $sheetDir | Out-Null
    Get-ChildItem $sheetDir -Filter 'storyboard_*.jpg' -ErrorAction SilentlyContinue | Remove-Item
    $vf = "fps=1/$(F $Interval),scale=$($tw):-2,$(Label '%{pts\:hms}' 16),tile=$($cols)x$($rows):padding=4:margin=4"
    Run-FF @('-i', $Video, '-vf', $vf, '-q:v', '4', (Join-Path $sheetDir 'storyboard_%02d.jpg'))
    $sheets = @(Get-ChildItem $sheetDir -Filter 'storyboard_*.jpg' | Sort-Object Name | ForEach-Object FullName)
    # scene cuts (level transitions, popups, ads)
    $ErrorActionPreference = "Continue"
    $log = & $ffmpeg -hide_banner -i "$Video" -vf "scale=160:-2,select='gt(scene,$(F $SceneThreshold))',showinfo" -f null - 2>&1 | Out-String
    $cuts = New-Object System.Collections.Generic.List[double]
    foreach ($m in [regex]::Matches($log, 'pts_time:([\d.]+)')) { $t = [double]::Parse($m.Groups[1].Value, $inv); if ($cuts.Count -eq 0 -or ($t - $cuts[$cuts.Count-1]) -gt 0.5) { $cuts.Add($t) } }
    $cutLines = @($cuts | ForEach-Object { "$(Hms $_)  ($(F $_)s)" })
    [IO.File]::WriteAllLines((Join-Path $Out 'scene_cuts.txt'), [string[]]$cutLines)
    $meta['video'] = (Resolve-Path $Video).Path; $meta['interval_seconds'] = $Interval; $meta['grid'] = "$($cols)x$($rows)"
    $meta['storyboards'] = $sheets; $meta['scene_cuts_count'] = $cuts.Count
    $meta | ConvertTo-Json -Depth 3 | Set-Content -Path (Join-Path (Split-Path $Out -Parent) 'video_metadata.json') -Encoding UTF8
    Write-Output "overview: $($meta.width)x$($meta.height) $($meta.orientation) $($meta.fps)fps $($meta.duration)s | interval=$($Interval)s | sheets=$($sheets.Count) (each $($tiles) tiles = $($tiles*$Interval)s)"
    Write-Output "sheets: $sheetDir"
    Write-Output "scene cuts ($($cuts.Count)): $(($cutLines | Select-Object -First 40) -join ' | ')"
}
'burst' {
    if ($Fps -le 0) { $Fps = [double]$meta.fps }
    $start = Sec $At; $n = [math]::Ceiling($Duration * $Fps)
    $cols = if ($Columns) { $Columns } elseif ($portrait) { 6 } else { 4 }
    $rows = [math]::Ceiling($n / $cols)
    $tw = if ($Crop) { if ($portrait) { 260 } else { 360 } } elseif ($portrait) { 200 } else { 320 }
    $chain = @("fps=$(F $Fps)")
    if ($Crop) { $c = $Crop.Split(',') | ForEach-Object { [double]::Parse($_.Trim(), $inv) }; $chain += "crop=iw*$(F $c[2]):ih*$(F $c[3]):iw*$(F $c[0]):ih*$(F $c[1])" }
    $chain += "scale=$($tw):-2"; $chain += (Label "%{pts\:hms\:$(F $start)} f%{n}" 14); $chain += "tile=$($cols)x$($rows):padding=3:margin=3"
    if (-not $Name) { $Name = 'burst_' + ((F $start) -replace '\.', 'p') }
    $file = Join-Path $Out "$Name.jpg"
    Run-FF @('-ss', (F $start), '-t', (F $Duration), '-i', $Video, '-vf', ($chain -join ','), '-frames:v', '1', '-q:v', '3', $file)
    Write-Output "burst: $file | $(Hms $start) +$(F $Duration)s @ $(F $Fps)fps = $n frames ($($cols)x$($rows)), 1 frame = $(F (1000.0/$Fps))ms$(if ($Crop) { " crop=$Crop" })"
}
'grid' {
    $t = Sec $At; if (-not $Name) { $Name = 'grid_' + ((F $t) -replace '\.', 'p') }
    $clean = Join-Path $Out "$($Name)_frame.jpg"; $grid = Join-Path $Out "$($Name)_grid.jpg"
    Run-FF @('-ss', (F $t), '-i', $Video, '-frames:v', '1', '-q:v', '2', $clean)
    $scale = if ($portrait) { 'scale=-2:1280' } else { 'scale=1280:-2' }
    Run-FF @('-i', $clean, '-vf', "$scale,$(GridFilter),$(Label (Hms $t).Replace(':','\:') 20)", '-q:v', '3', $grid)
    Write-Output "grid: $grid (clean: $clean) | $(Hms $t) | grid lines every 10% (red = 50%)"
}
'clip' {
    $s = Sec $At; $e = Sec $To; if ($e -le $s) { throw "-To must be > -At" }
    if (-not $Name) { $Name = 'clip_' + ((F $s) -replace '\.', 'p') }
    $file = Join-Path $Out "$Name.mp4"
    if ($Slow -gt 1) {   # slow-motion copy for a human to watch (every source frame is kept, shown $Slow times longer)
        if (-not $PSBoundParameters.ContainsKey('Name')) { $Name = $Name + '_slow' } else { $Name = $Name + '_x' + (F $Slow) }
        $file = Join-Path $Out "$Name.mp4"
        Run-FF @('-ss', (F $s), '-to', (F $e), '-i', $Video, '-vf', "setpts=$(F $Slow)*PTS", '-an', '-c:v', 'libx264', '-crf', '20', '-preset', 'fast', $file)
        Write-Output "clip (slow x$(F $Slow)): $file | $(Hms $s) -> $(Hms $e)"
    } else {
    Run-FF @('-ss', (F $s), '-to', (F $e), '-i', $Video, '-c:v', 'libx264', '-crf', '20', '-preset', 'fast', '-c:a', 'aac', $file)
    Write-Output "clip: $file | $(Hms $s) -> $(Hms $e)"
    }
}
'compare' {
    if (-not (Test-Path $Reference) -or -not (Test-Path $Capture)) { throw "Need -Reference and -Capture images" }
    if (-not $Name) { $Name = 'compare' }
    $file = Join-Path $Out "$Name.jpg"; $g = GridFilter
    $fc = "[0:v]scale=-2:960,$g,$(Label 'VIDEO' 22)[a];[1:v]scale=-2:960,$g,$(Label 'UNITY' 22)[b];[a][b]hstack=inputs=2"
    Run-FF @('-i', $Reference, '-i', $Capture, '-filter_complex', $fc, '-frames:v', '1', '-q:v', '3', $file)
    Write-Output "compare: $file (left VIDEO, right UNITY, same 10% grid)"
}
}
