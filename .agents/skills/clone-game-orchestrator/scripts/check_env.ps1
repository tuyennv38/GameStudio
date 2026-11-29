<#
.SYNOPSIS
  Kiem tra (va tuy chon tu cai) cong cu moi skill can. Thieu thi bao, voi -Install thi tu cai nhung gi cai an toan duoc.
.PARAMETER Skill
  analyst   = game-video-analyst   (ffmpeg, ffprobe)
  assets    = asset-warehouse      (node, 7-Zip, Java, dotnet, AssetRipper, Il2CppDumper, jadx)
  threejs   = code-threejs         (node >= 18, npm)
  unity     = threejs-to-unity     (node, dotnet SDK, Unity Editor dung phien ban chi dinh)
  all       = tat ca (mac dinh, dung cho clone-game-orchestrator)
.PARAMETER Install
  Tu cai phan thieu bang winget / script tai tool. KHONG bao gio cai Unity Editor (phien ban do nguoi dung chi dinh).
.PARAMETER UnityVersion
  Vi du 6000.3.26f1. Chi dung khi Skill = unity hoac all; khong dat thi chi liet ke cac Editor dang co.
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File check_env.ps1 -Skill threejs
  powershell -NoProfile -ExecutionPolicy Bypass -File check_env.ps1 -Skill all -Install -UnityVersion 6000.3.26f1
Exit code: 0 = du, 1 = con thieu (xem bang).
#>
[CmdletBinding()]
param(
    [ValidateSet('analyst', 'assets', 'threejs', 'unity', 'all')][string]$Skill = 'all',
    [switch]$Install,
    [string]$UnityVersion = '',
    [string]$EditorRoot = 'C:\Program Files\Unity\Hub\Editor'
)
$ErrorActionPreference = 'Continue'
$ProgressPreference = 'SilentlyContinue'
$ToolsRoot = Join-Path $env:USERPROFILE '.local\share\rea\tools'
$rows = New-Object System.Collections.Generic.List[object]
function Row($tool, $need, $status, $info) { $rows.Add([pscustomobject]@{ Tool = $tool; Needed_by = $need; Status = $status; Info = $info }) }
function Has($n) { [bool](Get-Command $n -ErrorAction SilentlyContinue) }
function Refresh-Path { $env:Path = [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('Path', 'User') }
function Winget-Install($id) {
    if (-not (Has winget)) { return $false }
    Write-Host " -> winget install $id" -ForegroundColor Cyan
    winget install $id -e --silent --accept-package-agreements --accept-source-agreements | Out-Null
    Refresh-Path; return $true
}
function Find-Ffmpeg($exe) {
    $c = Get-Command $exe -ErrorAction SilentlyContinue; if ($c) { return $c.Source }
    foreach ($d in @((Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Packages'), (Join-Path $ToolsRoot 'ffmpeg'))) {
        if (Test-Path $d) { $f = Get-ChildItem $d -Filter "$exe.exe" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1; if ($f) { return $f.FullName } }
    }
    return $null
}
function Check-Tool($name, $need, $cmd, $wingetId, $verArgs = '--version') {
    if (-not (Has $cmd) -and $Install -and $wingetId) { [void](Winget-Install $wingetId) }
    if (Has $cmd) {
        $v = (& $cmd $verArgs 2>&1 | Select-Object -First 1) -as [string]
        Row $name $need 'OK' $v
    } else { Row $name $need 'MISSING' $(if ($wingetId) { "winget install $wingetId (hoac chay lai voi -Install)" } else { 'cai thu cong' }) }
}

$want = @{ analyst = ($Skill -in 'analyst', 'all'); assets = ($Skill -in 'assets', 'all'); threejs = ($Skill -in 'threejs', 'all'); unity = ($Skill -in 'unity', 'all') }

# PowerShell 5.1+ (moi skill)
Row 'PowerShell' 'moi skill' $(if ($PSVersionTable.PSVersion.Major -ge 5) { 'OK' } else { 'MISSING' }) "$($PSVersionTable.PSVersion)"

# Node: asset-warehouse (script phu), code-threejs, threejs-to-unity, clone-game-orchestrator scripts
if ($want.assets -or $want.threejs -or $want.unity -or $Skill -eq 'all') {
    Check-Tool 'Node.js' 'code-threejs, threejs-to-unity, orchestrator scripts' node 'OpenJS.NodeJS.LTS'
    if (Has node) {
        $major = [int](((node -v) -replace 'v', '') -split '\.')[0]
        if ($major -lt 18) { Row 'Node >= 18' 'vite/three' 'MISSING' "dang la v$major, can >= 18" }
    }
    Check-Tool 'npm' 'code-threejs (npm install/dev)' npm $null
}

if ($want.analyst) {
    foreach ($e in 'ffmpeg', 'ffprobe') {
        $p = Find-Ffmpeg $e
        if (-not $p -and $Install) { [void](Winget-Install 'Gyan.FFmpeg.Shared'); $p = Find-Ffmpeg $e }
        if ($p) { Row $e 'game-video-analyst' 'OK' $p } else { Row $e 'game-video-analyst' 'MISSING' 'winget install Gyan.FFmpeg.Shared' }
    }
}

if ($want.assets) {
    $sz = 'C:\Program Files\7-Zip\7z.exe'
    if (-not (Test-Path $sz) -and -not (Has 7z) -and $Install) { [void](Winget-Install '7zip.7zip') }
    if ((Test-Path $sz) -or (Has 7z)) { Row '7-Zip' 'asset-warehouse (giai nen xapk)' 'OK' $sz } else { Row '7-Zip' 'asset-warehouse (giai nen xapk)' 'MISSING' 'winget install 7zip.7zip' }
    Check-Tool 'Java (jadx)' 'asset-warehouse (dich nguoc APK)' java 'EclipseAdoptium.Temurin.17.JDK' '-version'
    # dotnet cho Il2CppDumper; SDK cung dung cho threejs-to-unity
    Check-Tool 'dotnet' 'asset-warehouse, threejs-to-unity' dotnet 'Microsoft.DotNet.SDK.8'
    $re = @(
        @{ n = 'AssetRipper'; d = 'assetripper'; f = 'AssetRipper*.exe' },
        @{ n = 'Il2CppDumper'; d = 'il2cppdumper'; f = 'Il2CppDumper.exe' },
        @{ n = 'jadx'; d = 'jadx'; f = 'jadx.bat' })
    function Find-Re($x) { $p = Join-Path $ToolsRoot $x.d; if (Test-Path $p) { Get-ChildItem $p -Filter $x.f -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1 } }
    $missingRe = $re | Where-Object { -not (Find-Re $_) }
    if ($missingRe -and $Install) {
        $ci = Join-Path $PSScriptRoot '..\..\asset-warehouse\scripts\check_and_install.ps1'
        Write-Host " -> tai AssetRipper/Il2CppDumper/jadx qua asset-warehouse/check_and_install.ps1 (cung cai them vai tien ich dung chung cua kho)" -ForegroundColor Cyan
        & powershell -NoProfile -ExecutionPolicy Bypass -File $ci -SkipGhidra | Out-Null
    }
    foreach ($x in $re) { $f = Find-Re $x; if ($f) { Row $x.n 'asset-warehouse' 'OK' $f.FullName } else { Row $x.n 'asset-warehouse' 'MISSING' "chay lai voi -Install (tai ve $ToolsRoot\$($x.d))" } }
}

if ($want.unity) {
    if (-not $want.assets) { Check-Tool 'dotnet SDK' 'threejs-to-unity (offline_parity.mjs)' dotnet 'Microsoft.DotNet.SDK.8' }
    if (Has dotnet) { $sdk = (dotnet --list-sdks 2>&1 | Select-Object -First 1); if (-not $sdk) { Row 'dotnet SDK' 'offline_parity' 'MISSING' 'chi co runtime, can SDK' } }
    $editors = if (Test-Path $EditorRoot) { (Get-ChildItem $EditorRoot -Directory | ForEach-Object Name) -join ', ' } else { '' }
    if ($UnityVersion) {
        $exe = Join-Path $EditorRoot "$UnityVersion\Editor\Unity.exe"
        if (Test-Path $exe) { Row "Unity Editor $UnityVersion" 'threejs-to-unity' 'OK' $exe }
        else { Row "Unity Editor $UnityVersion" 'threejs-to-unity' 'MISSING' "KHONG tu cai. Cai bang Unity Hub. Hien co: $(if ($editors) { $editors } else { '(khong co)' })" }
    } else { Row 'Unity Editor' 'threejs-to-unity' $(if ($editors) { 'INFO' } else { 'MISSING' }) "phien ban do nguoi dung chi dinh. Hien co: $(if ($editors) { $editors } else { '(khong co)' })" }
}

$rows | Format-Table -AutoSize | Out-String -Width 220 | Write-Host
$bad = @($rows | Where-Object { $_.Status -eq 'MISSING' })
if ($bad.Count) { Write-Host "THIEU $($bad.Count) cong cu: $(($bad | ForEach-Object Tool) -join ', ')" -ForegroundColor Yellow; exit 1 }
Write-Host 'MOI TRUONG DU.' -ForegroundColor Green; exit 0
