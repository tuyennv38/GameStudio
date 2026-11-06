param(
    [Parameter(Mandatory=$true)][string]$InputDir,
    [Parameter(Mandatory=$true)][string]$OutputDir,
    [string]$ProjectName = "",
    [int]$Port = 58765,
    [switch]$Force
)

if ([string]::IsNullOrWhiteSpace($ProjectName)) {
    $parentDir = Split-Path -Parent $OutputDir
    $parentLeaf = Split-Path -Leaf $parentDir
    if (-not [string]::IsNullOrWhiteSpace($parentLeaf) -and $parentLeaf -ne "workspace_output") {
        $clean = $parentLeaf -replace '[^a-zA-Z0-9]+', ' '
        $words = $clean.Split(' ', [System.StringSplitOptions]::RemoveEmptyEntries)
        $pName = ""
        foreach ($w in $words) {
            $pName += $w.Substring(0, 1).ToUpperInvariant() + $w.Substring(1)
        }
        $ProjectName = if ($pName) { $pName } else { $parentLeaf }
    } else {
        $ProjectName = "UnityGame"
    }
}

$ErrorActionPreference = "Stop"

function Write-Step($msg) { Write-Host "`n[UNITY-ASSET-RIP] ==> $msg" -ForegroundColor Cyan }
function Write-Ok($msg)   { Write-Host "  [OK] $msg" -ForegroundColor Green }
function Write-Warn($msg) { Write-Host "  [WARN] $msg" -ForegroundColor Yellow }

$ToolsRoot = Join-Path $env:USERPROFILE ".local\share\rea\tools"
$ripperExe = Get-ChildItem -Path (Join-Path $ToolsRoot "AssetRipper") -Filter "AssetRipper*.exe" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1

if (-not $ripperExe) {
    throw "AssetRipper executable not found in $ToolsRoot\AssetRipper. Run check_and_install.ps1 first."
}

if (-not (Test-Path -LiteralPath $InputDir)) {
    throw "Input directory not found: $InputDir"
}

if ((Test-Path -LiteralPath $OutputDir) -and (Get-ChildItem -LiteralPath $OutputDir -Force | Select-Object -First 1)) {
    if (-not $Force) { throw "OutputDir da co du lieu: $OutputDir. Them -Force neu muon xoa va rip lai." }
    Remove-Item -LiteralPath $OutputDir -Recurse -Force -ErrorAction SilentlyContinue
}
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

$logPath = Join-Path $OutputDir "assetripper.log"
Write-Step "1. Starting AssetRipper Headless Server on port $Port..."
$proc = Start-Process -FilePath $ripperExe.FullName -ArgumentList "--headless", "--port", "$Port", "--log-path", "`"$logPath`"" -PassThru -WindowStyle Hidden

try {
    $baseUrl = "http://127.0.0.1:$Port"
    $ready = $false
    for ($i = 0; $i -lt 30; $i++) {
        Start-Sleep -Seconds 1
        try {
            $resp = Invoke-WebRequest -Uri "$baseUrl/" -UseBasicParsing -TimeoutSec 2 -ErrorAction Stop
            if ($resp.StatusCode -eq 200) { $ready = $true; break }
        } catch {}
    }

    if (-not $ready) {
        throw "AssetRipper local server did not respond within 30 seconds at $baseUrl"
    }
    Write-Ok "AssetRipper Server is ready at $baseUrl"

    Write-Step "2. Loading game payload folder (/LoadFolder): $InputDir"
    $loadBody = @{ path = $InputDir }
    Invoke-WebRequest -Uri "$baseUrl/LoadFolder" -Method Post -Body $loadBody -ContentType "application/x-www-form-urlencoded" -UseBasicParsing -TimeoutSec 600 | Out-Null
    Write-Ok "Loaded all Bundles, Assemblies and IL2CPP into AssetRipper."

    Write-Step "3. Exporting Asset Warehouse (/Export/UnityProject): $OutputDir"
    $exportBody = @{ path = $OutputDir }
    Invoke-WebRequest -Uri "$baseUrl/Export/UnityProject" -Method Post -Body $exportBody -ContentType "application/x-www-form-urlencoded" -UseBasicParsing -TimeoutSec 3600 | Out-Null
    Write-Ok "Exported Asset Warehouse successfully!"
} finally {
    if ($proc -and -not $proc.HasExited) {
        Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    }
}

# 4. Rename ExportedProject to ProjectName (<ProjectName>) dynamically
$rawExported = Join-Path $OutputDir "ExportedProject"
$targetNamed = if (-not [string]::IsNullOrWhiteSpace($ProjectName)) { Join-Path $OutputDir $ProjectName } else { $null }

if ($targetNamed -and (Test-Path $rawExported) -and (-not (Test-Path $targetNamed))) {
    try {
        Write-Step "Renaming warehouse folder '$rawExported' -> '$targetNamed'..."
        Rename-Item -Path $rawExported -NewName $ProjectName -Force -ErrorAction Stop
        Write-Ok "Renamed warehouse directory to '$ProjectName'!"
    } catch {
        Write-Warn "Could not rename '$rawExported' to '$ProjectName': $($_.Exception.Message)"
    }
}

$exportedProj = if ($targetNamed -and (Test-Path $targetNamed)) {
    $targetNamed
} elseif (Test-Path $rawExported) {
    $rawExported
} else {
    $OutputDir
}
Write-Ok "Asset Warehouse folder: $exportedProj"

# 5. Inspect exported assets & Generate ASSET_INDEX.txt (<Category> | <GUID> | <RelativePath>)
$verFile = Join-Path $exportedProj "ProjectSettings\ProjectVersion.txt"
$unityVer = "Unknown"
if (Test-Path $verFile) {
    $verLine = Get-Content $verFile | Select-String "m_EditorVersion:" | Select-Object -First 1
    if ($verLine) { $unityVer = ($verLine.ToString() -split ":")[1].Trim() }
}

$assetsDir = Join-Path $exportedProj "Assets"
$indexPath = Join-Path $OutputDir "ASSET_INDEX.txt"
$indexCount = 0

if (Test-Path $assetsDir) {
    Write-Step "4. Generating Fast Lookup Index (ASSET_INDEX.txt)..."
    $allFiles = [System.IO.Directory]::GetFiles($assetsDir, "*.*", [System.IO.SearchOption]::AllDirectories)
    $indexLines = New-Object System.Collections.Generic.List[string]($allFiles.Length)

    foreach ($fullPath in $allFiles) {
        if ($fullPath.EndsWith(".meta", [System.StringComparison]::OrdinalIgnoreCase)) { continue }
        $rel = "Assets/" + $fullPath.Substring($assetsDir.Length + 1).Replace('\', '/')
        if ($rel.StartsWith("Assets/Plugins/") -or $rel.StartsWith("Assets/Shader/")) { continue }

        $ext = [System.IO.Path]::GetExtension($fullPath).ToLowerInvariant()
        $cat = switch ($ext) {
            ".prefab"     { "Prefab" }
            ".unity"      { "Scene" }
            ".cs"         { "Script" }
            ".mat"        { "Material" }
            ".fbx"        { "Mesh" }
            ".obj"        { "Mesh" }
            ".mesh"       { "Mesh" }
            ".asset"      { "Asset" }
            ".png"        { "Texture" }
            ".jpg"        { "Texture" }
            ".anim"       { "Anim" }
            ".controller" { "Animator" }
            ".wav"        { "Audio" }
            ".mp3"        { "Audio" }
            ".ogg"        { "Audio" }
            default       { "Other" }
        }

        $metaPath = $fullPath + ".meta"
        $guid = "NO_GUID"
        if ([System.IO.File]::Exists($metaPath)) {
            $sr = New-Object System.IO.StreamReader($metaPath)
            $null = $sr.ReadLine()
            $line2 = $sr.ReadLine()
            $sr.Close()
            if ($line2 -and $line2.StartsWith("guid: ")) {
                $guid = $line2.Substring(6).Trim()
            }
        }
        $indexLines.Add("$cat | $guid | $rel")
    }

    [System.IO.File]::WriteAllLines($indexPath, $indexLines, [System.Text.Encoding]::UTF8)
    $indexCount = $indexLines.Count
    Write-Ok "Generated ASSET_INDEX.txt ($indexCount items) at: $indexPath"
}

$stats = [ordered]@{
    unity_version         = $unityVer
    warehouse_project_dir = $exportedProj
    asset_index_path      = $indexPath
    indexed_assets_count  = $indexCount
    scenes_count          = @(Get-ChildItem -Path $assetsDir -Filter "*.unity" -Recurse -ErrorAction SilentlyContinue).Count
    prefabs_count         = @(Get-ChildItem -Path $assetsDir -Filter "*.prefab" -Recurse -ErrorAction SilentlyContinue).Count
    scripts_count         = @(Get-ChildItem -Path $assetsDir -Filter "*.cs" -Recurse -ErrorAction SilentlyContinue).Count
    materials_count       = @(Get-ChildItem -Path $assetsDir -Filter "*.mat" -Recurse -ErrorAction SilentlyContinue).Count
    textures_count        = @(Get-ChildItem -Path $assetsDir -Include "*.png","*.jpg","*.tga","*.psd" -Recurse -ErrorAction SilentlyContinue).Count
    audio_count           = @(Get-ChildItem -Path $assetsDir -Include "*.wav","*.ogg","*.mp3" -Recurse -ErrorAction SilentlyContinue).Count
    meshes_count          = @(Get-ChildItem -Path $assetsDir -Include "*.asset","*.fbx","*.obj" -Recurse -ErrorAction SilentlyContinue).Count
}

$summaryPath = Join-Path $OutputDir "asset_ripper_summary.json"
$stats | ConvertTo-Json -Depth 4 | Set-Content -Path $summaryPath -Encoding UTF8
Write-Ok "Unity Version: $unityVer | Indexed: $indexCount | Scenes: $($stats.scenes_count) | Prefabs: $($stats.prefabs_count) | Scripts: $($stats.scripts_count)"
Write-Ok "Saved summary at: $summaryPath"
