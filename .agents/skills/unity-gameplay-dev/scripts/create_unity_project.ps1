<#
.SYNOPSIS
  Tao project Unity moi (batchmode) theo dung phien ban nguoi dung chi dinh, roi cai goi MCP for Unity (+ package khac) vao Packages/manifest.json.
.DESCRIPTION
  - Phien ban Unity do NGUOI DUNG chi dinh (-UnityVersion), khong tu chon. Phai co san trong Unity Hub (-EditorRoot).
  - Project dich KHONG duoc nam trong kho rip (01_extracted, 02_decompiled, 03_unity_project).
  - Project da co san (co Assets/): khong tao lai, chi them package con thieu. Phien ban project phai trung -UnityVersion.
  - Khong xoa, khong ghi de gi cua project cu. Khong mo Unity tru khi co -Open.
  - Viec con lai la cua nguoi dung: mo project (hoac dung -Open), bat bridge MCP for Unity (Transport = Stdio, port 6400).
  - Dat hoat dong, huong man hinh, do phan giai, render pipeline cu the: developer lam qua MCP sau khi ket noi.
.PARAMETER UnityVersion   Vi du 6000.0.59f2 hoac 2022.3.62f3.
.PARAMETER W              workspace_output/<game_slug> (de dat project mac dinh va ghi log).
.PARAMETER ProjectName    Ten project, mac dinh dat tai <W>/05_unity_playable/<ProjectName>.
.PARAMETER ProjectPath    Duong dan project cu the (thay cho W + ProjectName).
.PARAMETER Packages       Danh sach "ten=phien_ban" lay tu BUILD_SPEC, vi du "com.unity.render-pipelines.universal=17.0.4".
.PARAMETER DryRun         Chi in ra se lam gi.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$UnityVersion,
    [string]$W,
    [string]$ProjectName,
    [string]$ProjectPath,
    [string]$EditorRoot = "C:\Program Files\Unity\Hub\Editor",
    [string]$McpPackageName = "com.coplaydev.unity-mcp",
    [string]$McpPackageUrl = "https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#main",
    [switch]$SkipMcpPackage,
    [string[]]$Packages = @(),
    [switch]$Open,
    [switch]$DryRun,
    [int]$TimeoutMinutes = 15
)

$ErrorActionPreference = 'Stop'

function Say([string]$m) { Write-Host $m; if ($script:LogFile) { Add-Content -LiteralPath $script:LogFile -Value ("[{0}] {1}" -f (Get-Date -Format s), $m) -Encoding UTF8 } }
function Fail([int]$code, [string]$m) { Say ("LOI: " + $m); exit $code }

# ---- 1. kiem tra tham so ----
if ($UnityVersion -notmatch '^\d{4}\.\d+\.\d+[abfp]\d+$') { Fail 1 "UnityVersion '$UnityVersion' khong dung dang (vi du 6000.0.59f2)." }

if ([string]::IsNullOrWhiteSpace($ProjectPath)) {
    if ([string]::IsNullOrWhiteSpace($W) -or [string]::IsNullOrWhiteSpace($ProjectName)) { Fail 1 "Can -ProjectPath, hoac ca -W va -ProjectName." }
    $ProjectPath = Join-Path $W ("05_unity_playable\" + $ProjectName)
}
if (-not [System.IO.Path]::IsPathRooted($ProjectPath)) { $ProjectPath = Join-Path (Get-Location).Path $ProjectPath }
$ProjectPath = [System.IO.Path]::GetFullPath($ProjectPath)

if (-not [string]::IsNullOrWhiteSpace($W)) {
    $logDir = Join-Path $W 'logs'
    if (-not $DryRun) { New-Item -ItemType Directory -Force -Path $logDir | Out-Null }
    $script:LogFile = Join-Path $logDir 'create_unity_project.log'
    if ($DryRun) { $script:LogFile = $null }
}

foreach ($bad in @('01_extracted', '02_decompiled', '03_unity_project')) {
    if ($ProjectPath -match [regex]::Escape($bad)) { Fail 1 "Project dich khong duoc nam trong kho rip ($bad): $ProjectPath" }
}

# ---- 2. tim Unity.exe ----
$unityExe = Join-Path $EditorRoot ("{0}\Editor\Unity.exe" -f $UnityVersion)
if (-not (Test-Path -LiteralPath $unityExe)) {
    $installed = @()
    if (Test-Path -LiteralPath $EditorRoot) { $installed = Get-ChildItem -LiteralPath $EditorRoot -Directory | Select-Object -ExpandProperty Name }
    Fail 2 ("Chua cai Unity {0} tai {1}. Da cai: {2}. Hay cai qua Unity Hub hoac chon phien ban khac." -f $UnityVersion, $EditorRoot, ($installed -join ', '))
}

# ---- 3. git cho goi UPM tu URL ----
if (-not $SkipMcpPackage -and $McpPackageUrl -match '^https?://|^git') {
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) { Fail 3 "Thieu git trong PATH: Unity khong tai duoc goi MCP tu URL. Cai git hoac dung -SkipMcpPackage." }
}

# ---- 4. tao hoac nhan project co san ----
$exists = Test-Path -LiteralPath (Join-Path $ProjectPath 'Assets')
if ($exists) {
    $pv = Join-Path $ProjectPath 'ProjectSettings\ProjectVersion.txt'
    if (-not (Test-Path -LiteralPath $pv)) { Fail 4 "Thu muc co Assets nhung thieu ProjectVersion.txt, khong phai project Unity hop le: $ProjectPath" }
    $line = (Get-Content -LiteralPath $pv | Where-Object { $_ -match '^m_EditorVersion:' } | Select-Object -First 1)
    $cur = ($line -replace '^m_EditorVersion:\s*', '').Trim()
    if ($cur -ne $UnityVersion) { Fail 4 "Project co san dung Unity $cur, khac $UnityVersion. Khong tu doi phien ban." }
    Say "Project da co san ($cur): chi kiem tra/them package."
}
else {
    if ((Test-Path -LiteralPath $ProjectPath) -and (Get-ChildItem -LiteralPath $ProjectPath -Force | Measure-Object).Count -gt 0) {
        Fail 5 "Thu muc dich khong rong va khong phai project Unity: $ProjectPath"
    }
    $unityLog = if ($script:LogFile) { Join-Path (Split-Path $script:LogFile) 'unity_createProject.log' } else { Join-Path $env:TEMP 'unity_createProject.log' }
    $cmd = '"{0}" -createProject "{1}" -batchmode -quit -nographics -logFile "{2}"' -f $unityExe, $ProjectPath, $unityLog
    if ($DryRun) { Say "[DryRun] Se chay: $cmd" }
    else {
        New-Item -ItemType Directory -Force -Path (Split-Path $ProjectPath) | Out-Null
        Say "Dang tao project Unity $UnityVersion (co the mat vai phut): $ProjectPath"
        $argList = @('-createProject', ('"{0}"' -f $ProjectPath), '-batchmode', '-quit', '-nographics', '-logFile', ('"{0}"' -f $unityLog))
        $p = Start-Process -FilePath $unityExe -ArgumentList $argList -PassThru
        if (-not $p.WaitForExit($TimeoutMinutes * 60000)) {
            try { $p.Kill() } catch { }
            Fail 6 "Het $TimeoutMinutes phut, da dung Unity. Xem log: $unityLog"
        }
        $manifestPath = Join-Path $ProjectPath 'Packages\manifest.json'
        if ($p.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $manifestPath)) {
            Say "--- 30 dong cuoi log Unity ---"
            if (Test-Path -LiteralPath $unityLog) { Get-Content -LiteralPath $unityLog -Tail 30 | ForEach-Object { Say $_ } }
            Fail 7 ("Tao project that bai (exit {0}). Thuong do chua kich hoat licence Unity tren may nay: mo Unity Hub dang nhap truoc." -f $p.ExitCode)
        }
        Say "Da tao project."
    }
}

# ---- 5. them package vao manifest.json ----
$want = [ordered]@{}
if (-not $SkipMcpPackage) { $want[$McpPackageName] = $McpPackageUrl }
foreach ($pk in $Packages) {
    $i = $pk.IndexOf('=')
    if ($i -lt 1) { Fail 1 "Package '$pk' phai co dang ten=phien_ban." }
    $want[$pk.Substring(0, $i).Trim()] = $pk.Substring($i + 1).Trim()
}

if ($DryRun) {
    foreach ($k in $want.Keys) { Say ("[DryRun] Se them vao manifest.json: {0} = {1}" -f $k, $want[$k]) }
}
elseif ($want.Count -gt 0) {
    $mf = Join-Path $ProjectPath 'Packages\manifest.json'
    $json = Get-Content -LiteralPath $mf -Raw | ConvertFrom-Json
    $changed = 0
    foreach ($k in $want.Keys) {
        $prop = $json.dependencies.PSObject.Properties[$k]
        if ($null -eq $prop) {
            $json.dependencies | Add-Member -NotePropertyName $k -NotePropertyValue $want[$k]
            Say ("+ package {0} = {1}" -f $k, $want[$k]); $changed++
        }
        elseif ($prop.Value -ne $want[$k]) {
            Say ("= giu nguyen {0} (dang la '{1}', yeu cau '{2}'): doi bang tay neu can" -f $k, $prop.Value, $want[$k])
        }
    }
    if ($changed -gt 0) {
        # UTF-8 khong BOM
        [System.IO.File]::WriteAllText($mf, ($json | ConvertTo-Json -Depth 20), (New-Object System.Text.UTF8Encoding($false)))
    }
}

# ---- 6. mo Unity (tuy chon) ----
if ($Open -and -not $DryRun) {
    Say "Mo project trong Unity Editor."
    Start-Process -FilePath $unityExe -ArgumentList @('-projectPath', ('"{0}"' -f $ProjectPath))
}

Say ""
Say "XONG. Project: $ProjectPath  (Unity $UnityVersion)"
Say "Nguoi dung can lam: mo project (neu chua), cho import/compile xong, mo cua so MCP for Unity -> Start, Transport = Stdio, port 6400."
