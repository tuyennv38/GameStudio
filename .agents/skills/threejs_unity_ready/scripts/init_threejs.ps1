<#
.SYNOPSIS
  Tao project three.js moi tu template cua skill threejs_unity_ready.
.DESCRIPTION
  - Chep template/threejs vao -OutDir (khong ghi de file da co, tru khi -Force; khong xoa gi).
  - Thay token: __GAME__ (ten game, dung cho thu muc asset), __GAME_SLUG__ (ten package).
  - Neu co -AssetsDir thi chep vao public/assets/<GameName>/Art/ (giu nguyen thu muc con va MANIFEST neu co).
  - Tao public/assets/<GameName>/Data/level.json rong (dien tu kich ban) neu chua co.
  - Chay npm install (bo qua bang -SkipInstall) roi node tools/check_layers.mjs.
  Khong gia dinh cau truc thu muc cua pipeline: moi duong dan do nguoi dung/prompt cung cap.
.PARAMETER OutDir     Thu muc project three.js se tao (vi du <game>/threejs)
.PARAMETER GameName   Ten game dang PascalCase, vi du FoodRun
.PARAMETER AssetsDir  Thu muc asset da gom (tuy chon)
.PARAMETER GameSlug   Ten package, mac dinh = GameName viet thuong
.PARAMETER Force      Ghi de file da co trong thu muc dich
.PARAMETER SkipInstall  Khong chay npm install
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$OutDir,
    [Parameter(Mandatory = $true)][string]$GameName,
    [string]$AssetsDir,
    [string]$GameSlug,
    [switch]$Force,
    [switch]$SkipInstall
)
$ErrorActionPreference = 'Stop'
if (-not $GameSlug) { $GameSlug = $GameName.ToLower() }
$skill = Split-Path -Parent $PSScriptRoot
$tpl = Join-Path $skill 'template\threejs'
if (-not (Test-Path -LiteralPath $tpl)) { throw "Khong thay template: $tpl" }

$copied = 0; $skipped = 0
Get-ChildItem -LiteralPath $tpl -Recurse -File | ForEach-Object {
    $rel = $_.FullName.Substring($tpl.Length).TrimStart('\', '/').Replace('__GAME__', $GameName)
    $target = Join-Path $OutDir $rel
    if ((Test-Path -LiteralPath $target) -and -not $Force) { $skipped++; return }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
    $text = [IO.File]::ReadAllText($_.FullName).Replace('__GAME_SLUG__', $GameSlug).Replace('__GAME__', $GameName)
    [IO.File]::WriteAllText($target, $text, (New-Object System.Text.UTF8Encoding($false)))
    $copied++
}
Write-Host "Template: $copied file moi, $skipped file da co (giu nguyen) -> $OutDir"

$artDest = Join-Path $OutDir "public\assets\$GameName\Art"
if ($AssetsDir) {
    if (-not (Test-Path -LiteralPath $AssetsDir)) { throw "Khong thay thu muc asset: $AssetsDir" }
    New-Item -ItemType Directory -Force -Path $artDest | Out-Null
    Copy-Item -Path (Join-Path $AssetsDir '*') -Destination $artDest -Recurse -Force
    Write-Host "Asset: $AssetsDir -> $artDest"
} else { Write-Host "Chua co -AssetsDir: chep asset PNG vao $artDest (giu thu muc con Characters/Obstacles/UI/Fx/Util/Font neu co)" }

$lvl = Join-Path $OutDir "public\assets\$GameName\Data\level.json"
if (-not (Test-Path -LiteralPath $lvl)) {
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $lvl) | Out-Null
    [IO.File]::WriteAllText($lvl, "{`n  `"_comment`": `"Every value is OBS/INF/DATA/GAP, see references/SPEC_TO_CODE.md`",`n  `"id`": `"M01`"`n}`n", (New-Object System.Text.UTF8Encoding($false)))
    Write-Host "Tao $lvl (dien tu kich ban)"
}

Push-Location $OutDir
try {
    if (-not $SkipInstall) { npm install --no-audit --no-fund | Out-Host }
    node tools/check_layers.mjs
} finally { Pop-Location }
Write-Host "XONG. Buoc tiep: dien GameConfig.js + level.json tu kich ban, viet gameplay/ (npm run test:sim), roi view/ + ui/."
