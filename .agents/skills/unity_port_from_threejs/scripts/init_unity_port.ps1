<#
.SYNOPSIS
  Dua phan chung cua template/unity vao project Unity (da tao bang create_unity_project.ps1) de bat dau port tu ban three.js.
.DESCRIPTION
  - Chep Core/View/UI/Input/Config/Gameplay/Editor/Shaders/Tests/Bootstrap vao Assets/<Namespace>/... (khong ghi de file da co, tru khi -Force).
  - Thay token __NS__ (namespace C#) va __GAME__ (ten game).
  - Chep Art (PNG), Data/level.json va Tests/trace_seed1.txt tu project three.js (-ThreeJsProject) neu co.
  - Khong mo Unity va khong dung MCP. Sau khi chay: mo project, bat MCP (Stdio, 6400), chay menu <Namespace> > Setup Project.
.PARAMETER UnityProject    Duong dan project Unity (thu muc co Assets/)
.PARAMETER Namespace       Namespace C# va ten thu muc, vi du FoodRun
.PARAMETER GameName        Ten hien thi, mac dinh = Namespace
.PARAMETER ThreeJsProject  Thu muc 06_threejs (de chep Art, level.json, trace). Co the bo trong.
.PARAMETER Force           Ghi de file da co
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$UnityProject,
    [Parameter(Mandatory = $true)][string]$Namespace,
    [string]$GameName,
    [string]$ThreeJsProject,
    [switch]$Force
)
$ErrorActionPreference = 'Stop'
if (-not $GameName) { $GameName = $Namespace }
$skill = Split-Path -Parent $PSScriptRoot
$tpl = Join-Path $skill 'template'
if (-not (Test-Path -LiteralPath (Join-Path $UnityProject 'Assets'))) { throw "Khong thay Assets/ trong $UnityProject" }
$root = Join-Path $UnityProject "Assets\$Namespace"

# thu muc mau -> thu muc dich trong Assets/<Namespace>
$map = @{ 'Core' = 'Scripts\Core'; 'Config' = 'Scripts\Config'; 'Gameplay' = 'Scripts\Gameplay'; 'Input' = 'Scripts\Input'; 'View' = 'Scripts\View';
          'UI' = 'Scripts\UI'; 'Editor' = 'Scripts\Editor'; 'Shaders' = 'Shaders'; 'Tests' = 'Tests' }
$copied = 0; $skipped = 0
Get-ChildItem -LiteralPath $tpl -Recurse -File | ForEach-Object {
    $rel = $_.FullName.Substring($tpl.Length).TrimStart('\', '/')
    $top = $rel.Split([char[]]@('\', '/'))[0]
    if ($map.ContainsKey($top)) { $rel = (Join-Path $map[$top] ($rel.Substring($top.Length).TrimStart('\', '/'))) }
    else { $rel = Join-Path 'Scripts' $rel }   # Bootstrap.cs
    $target = Join-Path $root $rel
    if ((Test-Path -LiteralPath $target) -and -not $Force) { $skipped++; return }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
    $text = [IO.File]::ReadAllText($_.FullName).Replace('__NS__', $Namespace).Replace('__GAME__', $GameName)
    [IO.File]::WriteAllText($target, $text, (New-Object System.Text.UTF8Encoding($false)))
    $copied++
}
Write-Host "Template Unity: $copied file moi, $skipped file da co (giu nguyen) -> $root"

if ($ThreeJsProject) {
    $assets = Get-ChildItem -LiteralPath (Join-Path $ThreeJsProject 'public\assets') -Directory -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($assets) {
        $artSrc = Join-Path $assets.FullName 'Art'; $artDst = Join-Path $root 'Art'
        if (Test-Path -LiteralPath $artSrc) { New-Item -ItemType Directory -Force -Path $artDst | Out-Null; Copy-Item -Path (Join-Path $artSrc '*') -Destination $artDst -Recurse -Force -Exclude 'MANIFEST.tsv'; Write-Host "Art -> $artDst" }
        $lv = Join-Path $assets.FullName 'Data\level.json'
        if (Test-Path -LiteralPath $lv) { New-Item -ItemType Directory -Force -Path (Join-Path $root 'Data') | Out-Null; Copy-Item -LiteralPath $lv -Destination (Join-Path $root 'Data\level.json') -Force; Write-Host "Data/level.json copied" }
    }
    $tr = Join-Path $ThreeJsProject 'tools\trace_seed1.txt'
    if (Test-Path -LiteralPath $tr) { New-Item -ItemType Directory -Force -Path (Join-Path $root 'Tests') | Out-Null; Copy-Item -LiteralPath $tr -Destination (Join-Path $root 'Tests\trace_seed1.txt') -Force; Write-Host "Tests/trace_seed1.txt copied" }
}
Write-Host "XONG. Buoc tiep (nguoi dung): mo project, bat MCP for Unity (Stdio, 6400). Sau do: menu $Namespace > Setup Project, port gameplay/ + view/ + ui/, chay ParityTest."
