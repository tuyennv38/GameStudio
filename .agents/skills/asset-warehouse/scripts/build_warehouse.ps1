# Branch B in one command: env check -> extract -> (decompile || rip+index) -> GAME_PROFILE + LEVEL_CANDIDATES.
# Verbose tool output goes to <out>/logs/*.log; the console only prints a short summary (token-friendly).
# Re-running skips finished stages unless -Force.
param(
    [Parameter(Mandatory=$true)][string]$XapkPath,
    [string]$GameSlug = "",
    [string]$WorkspaceRoot = "workspace_output",
    [string]$ProjectName = "",
    [switch]$SkipEnvCheck,
    [switch]$Force
)
$ErrorActionPreference = "Stop"
$here = $PSScriptRoot

function To-Slug([string]$s) { ($s.ToLowerInvariant() -replace '[^a-z0-9]+', '_').Trim('_') }
function To-Pascal([string]$s) {
    $w = ($s -replace '[^a-zA-Z0-9]+', ' ').Split(' ', [StringSplitOptions]::RemoveEmptyEntries)
    ($w | ForEach-Object { $_.Substring(0,1).ToUpperInvariant() + $_.Substring(1) }) -join ''
}
function Run-Stage([string]$name, [string]$script, [string[]]$scriptArgs, [string]$log) {
    $all = @('-NoProfile','-ExecutionPolicy','Bypass','-File', ('"' + (Join-Path $here $script) + '"')) + $scriptArgs
    $p = Start-Process -FilePath 'powershell.exe' -ArgumentList $all -NoNewWindow -PassThru `
        -RedirectStandardOutput $log -RedirectStandardError ($log + '.err')
    $null = $p.Handle   # cache handle so ExitCode is available later
    return $p
}
function Wait-Stage($p, [string]$name, [string]$log) {
    $p.WaitForExit()
    $code = $p.ExitCode
    $tail = @(Get-Content ($log + '.err') -ErrorAction SilentlyContinue | Where-Object { $_.Trim() } | Select-Object -Last 3)
    if ($code -ne 0 -or $tail.Count -gt 0) {
        Write-Host "  [$name] exit=$code (log: $log)"
        $tail | ForEach-Object { Write-Host "    ! $_" }
    } else { Write-Host "  [$name] OK (log: $log)" }
    return $code
}

if (-not (Test-Path -LiteralPath $XapkPath)) { throw "Input not found: $XapkPath" }
$XapkPath = (Resolve-Path -LiteralPath $XapkPath).Path
if (-not $GameSlug) { $GameSlug = To-Slug ([IO.Path]::GetFileNameWithoutExtension($XapkPath)) }
if (-not $ProjectName) { $ProjectName = To-Pascal $GameSlug }
$out = Join-Path $WorkspaceRoot $GameSlug
$logs = Join-Path $out 'logs'
New-Item -ItemType Directory -Force -Path $logs | Out-Null
$out = (Resolve-Path $out).Path
$logs = Join-Path $out 'logs'
$ext = Join-Path $out '01_extracted'
$dec = Join-Path $out '02_decompiled'
$rip = Join-Path $out '03_unity_project'
Write-Host "[warehouse] game=$GameSlug project=$ProjectName out=$out"

# 0. Env
if (-not $SkipEnvCheck) {
    $p = Run-Stage 'env' 'check_and_install.ps1' @() (Join-Path $logs 'env.log')
    [void](Wait-Stage $p 'env' (Join-Path $logs 'env.log'))
}

# 1. Extract
$extSummary = Join-Path $ext 'extraction_summary.json'
if ($Force -or -not (Test-Path $extSummary)) {
    $p = Run-Stage 'extract' 'extract_xapk.ps1' @('-XapkPath', "`"$XapkPath`"", '-OutputDir', "`"$ext`"") (Join-Path $logs 'extract.log')
    [void](Wait-Stage $p 'extract' (Join-Path $logs 'extract.log'))
} else { Write-Host "  [extract] skip (exists)" }
if (-not (Test-Path $extSummary)) { throw "Extraction failed: missing $extSummary. See $logs\extract.log" }
$merged = Join-Path $ext 'merged_payload'

# 2. Decompile and rip in parallel
$jobs = @()
if ($Force -or -not (Test-Path (Join-Path $dec 'decompile_summary.json'))) {
    $jobs += ,@('decompile', (Run-Stage 'decompile' 'run_il2cpp_decompile.ps1' @('-ExtractedDir', "`"$ext`"", '-OutputDir', "`"$dec`"") (Join-Path $logs 'decompile.log')), (Join-Path $logs 'decompile.log'))
} else { Write-Host "  [decompile] skip (exists)" }
if ($Force -or -not (Test-Path (Join-Path $rip 'ASSET_INDEX.txt'))) {
    $ripArgs = @('-InputDir', "`"$merged`"", '-OutputDir', "`"$rip`"", '-ProjectName', $ProjectName)
    if ($Force -or (Test-Path $rip)) { $ripArgs += '-Force' }
    $jobs += ,@('rip', (Run-Stage 'rip' 'run_asset_ripper.ps1' $ripArgs (Join-Path $logs 'rip.log')), (Join-Path $logs 'rip.log'))
} else { Write-Host "  [rip] skip (exists)" }
foreach ($j in $jobs) { [void](Wait-Stage $j[1] $j[0] $j[2]) }

$index = Join-Path $rip 'ASSET_INDEX.txt'
if (-not (Test-Path $index)) { throw "Rip failed: missing $index. See $logs\rip.log" }

# 3. GAME_PROFILE.json
# Warehouse = folder recorded by run_asset_ripper (never guess: a user project may sit next to it)
$pd = $null
$ripSummary = Join-Path $rip 'asset_ripper_summary.json'
if (Test-Path $ripSummary) { $pd = (Get-Content $ripSummary -Raw | ConvertFrom-Json).warehouse_project_dir }
if (-not $pd -or -not (Test-Path (Join-Path $pd 'Assets'))) {
    $byName = Join-Path $rip $ProjectName
    if (Test-Path (Join-Path $byName 'Assets')) { $pd = $byName }
    else {
        $proj = Get-ChildItem -LiteralPath $rip -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'Assets') } |
            Sort-Object { -(@(Get-ChildItem -LiteralPath (Join-Path $_.FullName 'Assets') -Recurse -File -ErrorAction SilentlyContinue).Count) } | Select-Object -First 1
        if (-not $proj) { throw "No exported project with Assets/ under $rip" }
        $pd = $proj.FullName
    }
}
$others = @(Get-ChildItem -LiteralPath $rip -Directory | Where-Object { (Test-Path (Join-Path $_.FullName 'Assets')) -and $_.FullName -ne $pd })
if ($others.Count) { Write-Host "  [WARN] Extra Unity project(s) inside the warehouse folder: $(($others | ForEach-Object Name) -join ', '). The target project must live outside 03_unity_project." }
$ver = 'Unknown'
$vf = Join-Path $pd 'ProjectSettings\ProjectVersion.txt'
if (Test-Path $vf) { $m = Select-String -Path $vf -Pattern 'm_EditorVersion:\s*(\S+)' | Select-Object -First 1; if ($m) { $ver = $m.Matches[0].Groups[1].Value } }

$indexLines = [IO.File]::ReadAllLines($index)
$cat = @{}
foreach ($l in $indexLines) { $c = $l.Split('|')[0].Trim(); if ($cat.ContainsKey($c)) { $cat[$c]++ } else { $cat[$c] = 1 } }

$asmDirs = @()
$scriptsRoot = Join-Path $pd 'Assets\Scripts'
if (Test-Path $scriptsRoot) { $asmDirs = @(Get-ChildItem -LiteralPath $scriptsRoot -Directory | ForEach-Object Name) }
$asmText = ($asmDirs -join ' ')
$pipeline = 'Built-in'
if ($asmText -match 'RenderPipelines\.Universal') { $pipeline = 'URP' }
elseif ($asmText -match 'RenderPipelines\.HighDefinition') { $pipeline = 'HDRP' }
# Authoritative: GraphicsSettings custom render pipeline asset (assembly folders may be missing in the rip)
$gsFile = Join-Path $pd 'ProjectSettings\GraphicsSettings.asset'
if (Test-Path $gsFile) {
    $gm = [regex]::Match([IO.File]::ReadAllText($gsFile), 'm_CustomRenderPipeline: \{fileID: -?\d+, guid: ([0-9a-f]{32})')
    if ($gm.Success) {
        $rpLine = $indexLines | Where-Object { $_ -match $gm.Groups[1].Value } | Select-Object -First 1
        $rpText = "$rpLine"
        if ($rpText -match '(?i)hdrp|highdefinition') { $pipeline = 'HDRP' } else { $pipeline = 'URP' }
        if ($rpText) { $pipeline += ' (RP asset: ' + ($rpText.Split('|')[2].Trim()) + ')' }
        $r2d = $indexLines | Where-Object { $_ -match '(?i)Renderer2D' } | Select-Object -First 1
        if ($r2d) { $pipeline += ' + 2D Renderer' }
    }
}
$features = @()
$known = [ordered]@{ 'DOTween'='DOTween'; 'Spine'='Spine'; 'TextMeshPro'='TextMeshPro'; 'Cinemachine'='Cinemachine'; 'InputSystem'='InputSystem'; 'Timeline'='Timeline';
    'RenderPipelines.Universal.2D'='URP-2D'; 'Obi'='Obi'; 'Lean'='LeanTouch/LeanTween'; 'Odin|Sirenix'='Odin'; 'UniTask'='UniTask'; 'Feel|MoreMountains'='Feel(MoreMountains)';
    'ParticleImage'='ParticleImage'; 'Coffee|UIEffect'='UIEffect'; 'Physics2D|Box2D'='Physics2D' }
foreach ($k in $known.Keys) { if ($asmText -match $k) { $features += $known[$k] } }
$gameAsm = @($asmDirs | Where-Object { $_ -notmatch '^(Unity\.|UnityEngine|UnityEditor|System|Mono\.|mscorlib|netstandard|Microsoft|Newtonsoft|Google|Firebase|AppsFlyer|MaxSdk|GoogleMobileAds|Facebook|IronSource|Applovin|Purchasing|DOTween|DemiLib)' })

$ps = Join-Path $pd 'ProjectSettings\ProjectSettings.asset'
$orient = 'Unknown'; $w = $null; $h = $null
if (Test-Path $ps) {
    $t = [IO.File]::ReadAllText($ps)
    $om = [regex]::Match($t, 'defaultScreenOrientation:\s*(\d+)')
    if ($om.Success) { $orient = @('Portrait','PortraitUpsideDown','LandscapeRight','LandscapeLeft','AutoRotation')[[int]$om.Groups[1].Value] }
}
$sprites = 0; $meshes = 0
if ($cat.ContainsKey('Texture')) { $sprites = $cat['Texture'] }
if ($cat.ContainsKey('Mesh')) { $meshes = $cat['Mesh'] }
$dimHint = if ($meshes -gt ($sprites / 3)) { '3D (mesh-heavy)' } else { '2D (sprite-heavy)' }

$profile = [ordered]@{
    game_slug = $GameSlug; project_name = $ProjectName
    unity_version = $ver; render_pipeline_hint = $pipeline; dimension_hint = $dimHint
    orientation_hint = $orient; detected_plugins = $features; game_assemblies = $gameAsm
    asset_counts = $cat; warehouse_project = $pd; asset_index = $index
    code_warehouse = $dec
    note = 'Hints come from ripped data; confirm orientation/resolution with video_metadata.json.'
}
$profile | ConvertTo-Json -Depth 4 | Set-Content -Path (Join-Path $out 'GAME_PROFILE.json') -Encoding UTF8

# 4. LEVEL_CANDIDATES.txt (scenes + prefabs/assets whose name looks like a level), with size hint
$re = '(?i)(level|stage|lvl|lv_?\d|map|round|mission|chapter|world|gameplay|game_?scene|main)'
$cands = New-Object System.Collections.Generic.List[string]
foreach ($l in $indexLines) {
    $parts = $l.Split('|'); if ($parts.Count -lt 3) { continue }
    $c = $parts[0].Trim(); $rel = $parts[2].Trim()
    $isScene = $c -eq 'Scene'
    $nameHit = ([IO.Path]::GetFileName($rel)) -match $re
    if ($isScene -or (($c -in 'Prefab','Asset') -and $nameHit)) {
        $fp = Join-Path $pd ($rel -replace '/', '\')
        $kb = 0; if (Test-Path -LiteralPath $fp) { $kb = [math]::Round((Get-Item -LiteralPath $fp).Length / 1KB) }
        $cands.Add(("{0,-7}| {1,6} KB | {2} | {3}" -f $c, $kb, $parts[1].Trim(), $rel))
    }
}
$candPath = Join-Path $out 'LEVEL_CANDIDATES.txt'
$sorted = @($cands | Sort-Object { if ($_ -like 'Scene*') { 0 } else { 1 } }, { $_ })
[IO.File]::WriteAllLines($candPath, [string[]]$sorted)

Write-Host "[warehouse] DONE unity=$ver pipeline~$pipeline $dimHint orientation~$orient"
Write-Host "  index=$index ($($indexLines.Count) entries)"
Write-Host "  profile=$(Join-Path $out 'GAME_PROFILE.json')"
Write-Host "  level_candidates=$candPath ($($sorted.Count) lines)"
Write-Host "  code=$dec"
