<#
.SYNOPSIS
  Tao khung thu muc chuan cho mot game (skill clone-game-orchestrator): 00_input .. 05_unity, README, pipeline_state.json, .gitignore.
.DESCRIPTION
  Hai cach dung:
    1) TAI CHO (khuyen dung):  -Root "Food Run 2"
       Thu muc goc la thu muc ban dua vao (o bat ky dau, ten bat ky). Cac thu muc 01_design, 02_assets, ... duoc tao BEN TRONG no.
       Video (.mp4/.mov/.mkv/.webm) va .xapk/.apk duoc tu tim trong <Root>\00_input (de trong thi tim tiep o goc va thu muc con cap 1,
       tru cac thu muc cua pipeline). Slug va Name duoc suy ra tu ten thu muc ("Food Run 2" -> food_run_2 / FoodRun2).
    2) Kieu cu:  -Slug food_run [-WorkspaceRoot workspace_output]  -> tao <WorkspaceRoot>\<slug>.
  Khong ghi de file da co. Khong chay Unity, khong dung MCP. Khong di chuyen file nang (chi ghi duong dan tuong doi vao INPUT.md va
  pipeline_state.json) tru khi dung -AdoptInputs (chuyen video/xapk tim thay vao 00_input).
.PARAMETER Root          thu muc goc cua game (cach 1)
.PARAMETER Slug          ten thu muc game [a-z0-9_] (cach 2); o cach 1 chi dung de ghi de slug suy ra
.PARAMETER Name          ten game PascalCase (namespace C#, thu muc asset); mac dinh suy ra
.PARAMETER WorkspaceRoot thu muc cha cho cach 2 (mac dinh workspace_output)
.PARAMETER Video         duong dan video (tuy chon, de ghi nhan neu khong nam trong 00_input)
.PARAMETER Xapk          duong dan .xapk/.apk (tuy chon)
.PARAMETER AdoptInputs   chuyen video/xapk tim thay (o goc/thu muc con) vao 00_input
.PARAMETER CopyInputs    chep -Video/-Xapk vao 00_input
.PARAMETER GitInit       git init trong thu muc game
#>
[CmdletBinding()]
param(
    [string]$Root,
    [string]$Slug,
    [string]$Name,
    [string]$WorkspaceRoot = 'workspace_output',
    [string]$Video = '',
    [string]$Xapk = '',
    [switch]$AdoptInputs,
    [switch]$CopyInputs,
    [switch]$GitInit
)
$ErrorActionPreference = 'Stop'
if (-not $Root -and -not $Slug) { throw 'Can -Root "<thu muc game>" (khuyen dung) hoac -Slug <ten>.' }

function To-Slug([string]$s) { ($s.ToLowerInvariant() -replace '[^a-z0-9]+', '_').Trim('_') }
function To-Pascal([string]$s) { (($s -split '[^a-zA-Z0-9]+' | Where-Object { $_ } | ForEach-Object { $_.Substring(0, 1).ToUpperInvariant() + $_.Substring(1) }) -join '') }

if ($Root) {
    New-Item -ItemType Directory -Force -Path $Root | Out-Null
    $root = (Resolve-Path -LiteralPath $Root).Path
    $leaf = Split-Path -Leaf $root
    if (-not $Slug) { $Slug = To-Slug $leaf }
    if (-not $Name) { $Name = To-Pascal $leaf }
} else {
    if ($Slug -notmatch '^[a-z0-9_]+$') { throw "Slug phai la chu thuong/so/gach duoi: '$Slug'" }
    if (-not $Name) { $Name = To-Pascal $Slug }
    New-Item -ItemType Directory -Force -Path (Join-Path $WorkspaceRoot $Slug) | Out-Null
    $root = (Resolve-Path -LiteralPath (Join-Path $WorkspaceRoot $Slug)).Path
}
if ($Name -match '^\d') { $Name = 'Game' + $Name }   # namespace C# khong bat dau bang so
$skill = Split-Path -Parent $PSScriptRoot
$tpl = Join-Path $skill 'template'
$date = (Get-Date).ToString('yyyy-MM-dd')

foreach ($d in '00_input', '01_design', '02_assets\gameplay', '02_assets\raw', '03_threejs', '04_review\screens', '05_unity', 'logs') {
    New-Item -ItemType Directory -Force -Path (Join-Path $root $d) | Out-Null
}

# ---- find the inputs ----
$vidExt = '.mp4', '.mov', '.mkv', '.webm', '.avi'; $apkExt = '.xapk', '.apk'
$ours = '^(00_input|01_design|02_assets|03_threejs|04_review|05_unity|logs|node_modules)$'
function Find-Inputs([string]$dir, [bool]$recurse) {
    if (-not (Test-Path -LiteralPath $dir)) { return @() }
    $opt = @{ LiteralPath = $dir; File = $true; ErrorAction = 'SilentlyContinue' }
    if ($recurse) { $opt.Recurse = $true }
    Get-ChildItem @opt | Where-Object { ($vidExt + $apkExt) -contains $_.Extension.ToLowerInvariant() }
}
$inDir = Join-Path $root '00_input'
$found = @(Find-Inputs $inDir $true)
$loose = @()
if ($found.Count -eq 0) {
    $loose = @(Find-Inputs $root $false)
    foreach ($sub in Get-ChildItem -LiteralPath $root -Directory | Where-Object { $_.Name -notmatch $ours }) { $loose += @(Find-Inputs $sub.FullName $false) }
    $found = $loose
}
if ($Video) { $found += Get-Item -LiteralPath $Video }
if ($Xapk) { $found += Get-Item -LiteralPath $Xapk }
if ($AdoptInputs -or $CopyInputs) {
    $moved = @()
    foreach ($f in $found) {
        if ($f.DirectoryName -like "$inDir*") { $moved += $f; continue }
        $dst = Join-Path $inDir $f.Name
        if ($AdoptInputs -and $f.FullName.StartsWith($root)) { Move-Item -LiteralPath $f.FullName -Destination $dst -Force; Write-Host "  chuyen: $($f.Name) -> 00_input" }
        else { Copy-Item -LiteralPath $f.FullName -Destination $dst -Force; Write-Host "  chep: $($f.Name) -> 00_input" }
        $moved += Get-Item -LiteralPath $dst
    }
    $found = $moved
}
function Rel([string]$p) { if ($p.StartsWith($root)) { $p.Substring($root.Length).TrimStart('\', '/').Replace('\', '/') } else { $p.Replace('\', '/') } }
$vid = ($found | Where-Object { $vidExt -contains $_.Extension.ToLowerInvariant() } | Select-Object -First 1)
$apk = ($found | Where-Object { $apkExt -contains $_.Extension.ToLowerInvariant() } | Select-Object -First 1)
$videoRel = if ($vid) { Rel $vid.FullName } else { '' }
$xapkRel = if ($apk) { Rel $apk.FullName } else { '' }
Write-Host ("  video: " + $(if ($videoRel) { $videoRel } else { '(chua thay: dat vao 00_input)' }))
Write-Host ("  xapk:  " + $(if ($xapkRel) { $xapkRel } else { '(khong co)' }))

function Put([string]$src, [string]$dst) {
    if (Test-Path -LiteralPath $dst) { Write-Host "  giu nguyen: $(Rel $dst)"; return }
    $t = [IO.File]::ReadAllText($src).Replace('{{SLUG}}', $Slug).Replace('{{NAME}}', $Name).Replace('{{DATE}}', $date).Replace('{{VIDEO}}', $(if ($videoRel) { $videoRel } else { '(chua co)' })).Replace('{{XAPK}}', $(if ($xapkRel) { $xapkRel } else { '(khong co)' }))
    [IO.File]::WriteAllText($dst, $t, (New-Object System.Text.UTF8Encoding($false)))
    Write-Host "  tao: $(Rel $dst)"
}
Put (Join-Path $tpl 'README.md') (Join-Path $root 'README.md')
Put (Join-Path $tpl 'pipeline_state.json') (Join-Path $root 'pipeline_state.json')
Put (Join-Path $tpl 'gitignore.txt') (Join-Path $root '.gitignore')
Put (Join-Path $tpl 'INPUT.md') (Join-Path $root '00_input\INPUT.md')
Put (Join-Path $tpl 'REVIEW_LOG.md') (Join-Path $root '04_review\REVIEW_LOG.md')

# re-run after the inputs moved/appeared: keep state and INPUT.md pointing at the real files
$stateFile = Join-Path $root 'pipeline_state.json'
if ((Test-Path -LiteralPath $stateFile) -and ($videoRel -or $xapkRel)) {
    $txt = [IO.File]::ReadAllText($stateFile); $new = $txt
    if ($videoRel) { $new = [regex]::Replace($new, '("video"\s*:\s*")[^"]*(")', { param($m) $m.Groups[1].Value + $videoRel.Replace('\', '\\') + $m.Groups[2].Value }) }
    if ($xapkRel) { $new = [regex]::Replace($new, '("xapk"\s*:\s*")[^"]*(")', { param($m) $m.Groups[1].Value + $xapkRel.Replace('\', '\\') + $m.Groups[2].Value }) }
    if ($new -ne $txt) { [IO.File]::WriteAllText($stateFile, $new, (New-Object System.Text.UTF8Encoding($false))); Write-Host '  cap nhat: pipeline_state.json (duong dan dau vao)' }
    $inputMd = Join-Path $root '00_input\INPUT.md'
    if (Test-Path -LiteralPath $inputMd) {
        $t = [IO.File]::ReadAllText($inputMd); $n = $t
        if ($videoRel) { $n = [regex]::Replace($n, '(\| Video gameplay \| )[^|]*( \|)', { param($m) $m.Groups[1].Value + $videoRel + $m.Groups[2].Value }) }
        if ($xapkRel) { $n = [regex]::Replace($n, '(\| XAPK/APK \| )[^|]*( \|)', { param($m) $m.Groups[1].Value + $xapkRel + $m.Groups[2].Value }) }
        if ($n -ne $t) { [IO.File]::WriteAllText($inputMd, $n, (New-Object System.Text.UTF8Encoding($false))); Write-Host '  cap nhat: 00_input/INPUT.md' }
    }
}

if ($GitInit -and -not (Test-Path (Join-Path $root '.git'))) { git -C $root init -q; Write-Host "  git init: $root" }
Write-Host "XONG: $root  (game '$Name', slug '$Slug'). Buoc tiep: bao cao cho nguoi dung, chay buoc 1 (phan tich video)."
