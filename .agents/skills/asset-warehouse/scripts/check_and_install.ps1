param(
    [switch]$CheckOnly = $false,
    [switch]$SkipGhidra = $false
)

$ErrorActionPreference = "Continue"
$ProgressPreference = "SilentlyContinue"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$ToolsRoot = Join-Path $env:USERPROFILE ".local\share\rea\tools"
if (-not (Test-Path $ToolsRoot)) {
    New-Item -ItemType Directory -Path $ToolsRoot -Force | Out-Null
}

$SevenZipPath = "C:\Program Files\7-Zip\7z.exe"
if (-not (Test-Path $SevenZipPath)) {
    $cmd7z = Get-Command 7z -ErrorAction SilentlyContinue
    if ($cmd7z) { $SevenZipPath = $cmd7z.Source }
}

$Report = [System.Collections.Generic.List[PSObject]]::new()

function Add-ReportRow($Name, $Category, $Status, $VersionOrInfo, $Path) {
    $Report.Add([PSCustomObject]@{
        Tool     = $Name
        Category = $Category
        Status   = $Status
        Info     = $VersionOrInfo
        Path     = $Path
    })
}

function Find-FFmpegExe {
    $cmd = Get-Command ffmpeg -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }

    $wingetPkgDir = Join-Path $env:LOCALAPPDATA "Microsoft\WinGet\Packages"
    if (Test-Path $wingetPkgDir) {
        $found = Get-ChildItem -Path $wingetPkgDir -Filter "ffmpeg.exe" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($found) { return $found.FullName }
    }

    $portableDir = Join-Path $ToolsRoot "ffmpeg"
    if (Test-Path $portableDir) {
        $found = Get-ChildItem -Path $portableDir -Filter "ffmpeg.exe" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($found) { return $found.FullName }
    }
    return $null
}

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " [Sub-Agent #1] REA & XAPK ENVIRONMENT CHECK AND INSTALL" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

# ---------------------------------------------------------
# 1. CHECK BASE RUNTIMES & UTILITIES
# ---------------------------------------------------------
Write-Host "`n[1/4] Checking base runtimes & utilities..." -ForegroundColor Yellow

# Node.js
$nodeCmd = Get-Command node -ErrorAction SilentlyContinue
if (-not $nodeCmd -and -not $CheckOnly) {
    Write-Host " -> Installing Node.js LTS via winget..."
    winget install OpenJS.NodeJS.LTS -e --silent --accept-package-agreements --accept-source-agreements
    $nodeCmd = Get-Command node -ErrorAction SilentlyContinue
}
if ($nodeCmd) {
    $nodeVer = (& node -v) 2>&1
    Add-ReportRow "Node.js" "Runtime" "READY" "$nodeVer" $nodeCmd.Source
} else {
    Add-ReportRow "Node.js" "Runtime" "MISSING" "Not installed" "-"
}

# Python
$pyCmd = Get-Command python -ErrorAction SilentlyContinue
if ($pyCmd) {
    $testPy = (& python --version) 2>&1
    if ("$testPy" -match "not found") { $pyCmd = $null }
}
if (-not $pyCmd) {
    $pyCandidates = @(
        "$env:LOCALAPPDATA\Python\bin\python.exe",
        "$env:LOCALAPPDATA\Python\pythoncore-3.14-64\python.exe",
        "$env:LOCALAPPDATA\Programs\Python\Python311\python.exe",
        "$env:LOCALAPPDATA\Programs\Python\Python312\python.exe",
        "C:\Python311\python.exe",
        "C:\Python312\python.exe"
    )
    foreach ($cand in $pyCandidates) {
        if (Test-Path $cand) {
            $pyDir = Split-Path $cand -Parent
            $env:Path = "$pyDir;$pyDir\Scripts;" + $env:Path
            $pyCmd = Get-Command $cand -ErrorAction SilentlyContinue
            break
        }
    }
}
if (-not $pyCmd -and -not $CheckOnly) {
    Write-Host " -> Installing Python 3.11 via winget..."
    winget install Python.Python.3.11 -e --silent --accept-package-agreements --accept-source-agreements
    $pyCmd = Get-Command python -ErrorAction SilentlyContinue
}
if ($pyCmd) {
    $pyVer = (& $pyCmd.Source --version) 2>&1
    Add-ReportRow "Python" "Runtime" "READY" "$pyVer" $pyCmd.Source
} else {
    Add-ReportRow "Python" "Runtime" "MISSING" "Not installed" "-"
}

# Java JDK
$javaCmd = Get-Command java -ErrorAction SilentlyContinue
if (-not $javaCmd -and -not $CheckOnly) {
    Write-Host " -> Installing Java JDK 17 via winget..."
    winget install EclipseAdoptium.Temurin.17.JDK -e --silent --accept-package-agreements --accept-source-agreements
    $javaCmd = Get-Command java -ErrorAction SilentlyContinue
}
if ($javaCmd) {
    $javaVerLine = (& cmd /c "java -version 2>&1" | Select-Object -First 1)
    Add-ReportRow "Java JDK" "Runtime" "READY" "$javaVerLine" $javaCmd.Source
} else {
    Add-ReportRow "Java JDK" "Runtime" "MISSING" "Not installed" "-"
}

# 7-Zip
if (-not (Test-Path $SevenZipPath) -and -not $CheckOnly) {
    Write-Host " -> Installing 7-Zip via winget..."
    winget install 7zip.7zip -e --silent --accept-package-agreements --accept-source-agreements
    if (Test-Path "C:\Program Files\7-Zip\7z.exe") {
        $SevenZipPath = "C:\Program Files\7-Zip\7z.exe"
    }
}
if (Test-Path $SevenZipPath) {
    Add-ReportRow "7-Zip" "Utility" "READY" "Installed" $SevenZipPath
} else {
    Add-ReportRow "7-Zip" "Utility" "MISSING" "Not installed" "-"
}

# FFmpeg (for Sub-Agent #6: game-designer-analyst)
$ffmpegPath = Find-FFmpegExe
if (-not $ffmpegPath -and -not $CheckOnly) {
    Write-Host " -> Installing FFmpeg via winget (Gyan.FFmpeg.Shared)..." -ForegroundColor Cyan
    if (Get-Command winget -ErrorAction SilentlyContinue) {
        winget install Gyan.FFmpeg.Shared -e --silent --accept-package-agreements --accept-source-agreements
        $ffmpegPath = Find-FFmpegExe
    }
    if (-not $ffmpegPath) {
        Write-Host " -> Fallback: Downloading Portable FFmpeg from GitHub (BtbN/FFmpeg-Builds)..." -ForegroundColor Cyan
        $ffmpegDir = Join-Path $ToolsRoot "ffmpeg"
        New-Item -ItemType Directory -Force -Path $ffmpegDir | Out-Null
        $ffmpegZip = Join-Path $ffmpegDir "ffmpeg-win64.zip"
        $dlUrl = "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip"
        if (Get-Command curl.exe -ErrorAction SilentlyContinue) {
            & curl.exe -L -s -o "$ffmpegZip" "$dlUrl"
        } else {
            Invoke-WebRequest -Uri $dlUrl -OutFile $ffmpegZip -UseBasicParsing
        }
        if (Test-Path $SevenZipPath) {
            & $SevenZipPath x "$ffmpegZip" "-o$ffmpegDir" -y | Out-Null
        } else {
            Expand-Archive -Path $ffmpegZip -DestinationPath $ffmpegDir -Force
        }
        Remove-Item -Path $ffmpegZip -Force -ErrorAction SilentlyContinue
        $ffmpegPath = Find-FFmpegExe
    }
}
if ($ffmpegPath) {
    Add-ReportRow "FFmpeg" "Video/GDD" "READY" "Installed (ffmpeg + ffprobe)" $ffmpegPath
} else {
    Add-ReportRow "FFmpeg" "Video/GDD" "MISSING" "Not installed" "-"
}

# ---------------------------------------------------------
# 2. CHECK PYTHON LIBRARIES
# ---------------------------------------------------------
Write-Host "`n[2/4] Checking Python libraries (pyyaml, requests)..." -ForegroundColor Yellow
if ($pyCmd) {
    $pipCheck = (& $pyCmd.Source -c "import yaml, requests; print(f'PyYAML {yaml.__version__}, requests {requests.__version__}')" 2>$null)
    if (-not $pipCheck -and -not $CheckOnly) {
        Write-Host " -> Installing pyyaml and requests..."
        & $pyCmd.Source -m pip install pyyaml requests --quiet
        $pipCheck = (& $pyCmd.Source -c "import yaml, requests; print(f'PyYAML {yaml.__version__}, requests {requests.__version__}')" 2>$null)
    }
    if ($pipCheck) {
        Add-ReportRow "Python Libs" "Library" "READY" "$pipCheck" "site-packages"
    } else {
        Add-ReportRow "Python Libs" "Library" "MISSING" "Missing pyyaml/requests" "-"
    }
}

# ---------------------------------------------------------
# 3. CHECK & INSTALL REA-AGENTS
# ---------------------------------------------------------
Write-Host "`n[3/4] Checking REA (rea-agents)..." -ForegroundColor Yellow
$npmRoot = (& npm root -g 2>$null)
$reaPkgJson = if ($npmRoot) { Join-Path $npmRoot "rea-agents\package.json" } else { "" }

if ((-not $reaPkgJson -or -not (Test-Path $reaPkgJson)) -and -not $CheckOnly) {
    Write-Host " -> Installing global package: rea-agents..."
    & npm install -g rea-agents
    Write-Host " -> Configuring MCP for Antigravity..."
    & npx -y rea-agents setup --client antigravity --yes
    $npmRoot = (& npm root -g 2>$null)
    $reaPkgJson = if ($npmRoot) { Join-Path $npmRoot "rea-agents\package.json" } else { "" }
}

if ($reaPkgJson -and (Test-Path $reaPkgJson)) {
    $reaVer = (Get-Content $reaPkgJson | ConvertFrom-Json).version
    Add-ReportRow "rea-agents" "MCP/Agent" "READY" "v$reaVer" (Split-Path $reaPkgJson -Parent)
} else {
    Add-ReportRow "rea-agents" "MCP/Agent" "MISSING" "Not installed" "-"
}

# ---------------------------------------------------------
# 4. CHECK & DOWNLOAD PORTABLE TOOLS FROM GITHUB RELEASES
# ---------------------------------------------------------
Write-Host "`n[4/4] Checking Portable Tools at $ToolsRoot..." -ForegroundColor Yellow

function Ensure-GitHubTool {
    param(
        [string]$ToolName,
        [string]$Repo,
        [string]$SubFolder,
        [string]$ExePattern,
        [string]$AssetRegex,
        [bool]$IsSingleExe = $false
    )

    $TargetDir = Join-Path $ToolsRoot $SubFolder
    $ExistingExe = $null
    if (Test-Path $TargetDir) {
        $ExistingExe = Get-ChildItem -Path $TargetDir -Filter $ExePattern -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    }
    if (-not $ExistingExe) {
        $altDir = Get-ChildItem -Path $ToolsRoot -Filter "*$SubFolder*" -Directory -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($altDir) {
            $ExistingExe = Get-ChildItem -Path $altDir.FullName -Filter $ExePattern -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($ExistingExe) { $TargetDir = $altDir.FullName }
        }
    }

    if ($ExistingExe) {
        Add-ReportRow $ToolName "RE Tool" "READY" "Installed" $ExistingExe.FullName
        return
    }

    if ($CheckOnly) {
        Add-ReportRow $ToolName "RE Tool" "MISSING" "Not downloaded ($Repo)" $TargetDir
        return
    }

    Write-Host " -> Fetching latest release for $ToolName ($Repo)..." -ForegroundColor Cyan
    try {
        $ApiUrl = "https://api.github.com/repos/$Repo/releases/latest"
        $Headers = @{ "User-Agent" = "Antigravity-REA-Installer" }
        $Release = Invoke-RestMethod -Uri $ApiUrl -Headers $Headers -ErrorAction Stop
        $Tag = $Release.tag_name

        $Asset = $Release.assets | Where-Object { $_.name -match $AssetRegex } | Select-Object -First 1
        if (-not $Asset) {
            Write-Host "    [!] No asset matched '$AssetRegex' in release $Tag" -ForegroundColor Red
            Add-ReportRow $ToolName "RE Tool" "ERROR" "No asset match ($Tag)" $TargetDir
            return
        }

        if (-not (Test-Path $TargetDir)) {
            New-Item -ItemType Directory -Path $TargetDir -Force | Out-Null
        }

        $DownloadPath = Join-Path $TargetDir $Asset.name
        Write-Host "    Downloading $($Asset.name) ($Tag) ($([math]::Round($Asset.size / 1MB, 2)) MB)..."
        if (Get-Command curl.exe -ErrorAction SilentlyContinue) {
            & curl.exe -L -s -o "$DownloadPath" "$($Asset.browser_download_url)"
        } else {
            Invoke-WebRequest -Uri $Asset.browser_download_url -OutFile $DownloadPath -Headers $Headers -UseBasicParsing
        }

        if ($IsSingleExe -or ($Asset.name -match "\.exe$")) {
            $CleanName = $ExePattern -replace "\*", ""
            $FinalExe = Join-Path $TargetDir $CleanName
            if ($DownloadPath -ne $FinalExe) {
                Copy-Item -Path $DownloadPath -Destination $FinalExe -Force
            }
        } elseif ($Asset.name -match "\.zip$") {
            Write-Host "    Extracting $($Asset.name)..."
            if (Test-Path $SevenZipPath) {
                & $SevenZipPath x "$DownloadPath" "-o$TargetDir" -y | Out-Null
            } else {
                Expand-Archive -Path $DownloadPath -DestinationPath $TargetDir -Force
            }
            Remove-Item -Path $DownloadPath -Force -ErrorAction SilentlyContinue
        }

        $ExistingExe = Get-ChildItem -Path $TargetDir -Filter $ExePattern -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($ExistingExe) {
            Add-ReportRow $ToolName "RE Tool" "READY" "$Tag" $ExistingExe.FullName
        } else {
            Add-ReportRow $ToolName "RE Tool" "PARTIAL" "Extracted ($Tag)" $TargetDir
        }
    } catch {
        Write-Host "    [!] Error downloading ${ToolName}: $($_.Exception.Message)" -ForegroundColor Red
        Add-ReportRow $ToolName "RE Tool" "ERROR" $_.Exception.Message $TargetDir
    }
}

# 1. Il2CppDumper (win-v... x64)
Ensure-GitHubTool -ToolName "Il2CppDumper" `
    -Repo "Perfare/Il2CppDumper" `
    -SubFolder "il2cppdumper" `
    -ExePattern "Il2CppDumper.exe" `
    -AssetRegex "^Il2CppDumper-win-v.*\.zip$"

# 2. Cpp2IL (Windows x64 CLI)
Ensure-GitHubTool -ToolName "Cpp2IL" `
    -Repo "SamboyCoding/Cpp2IL" `
    -SubFolder "cpp2il" `
    -ExePattern "Cpp2IL*.exe" `
    -AssetRegex "Cpp2IL-.*-Windows\.exe$" `
    -IsSingleExe $true

# 3. AssetRipper (Windows x64)
Ensure-GitHubTool -ToolName "AssetRipper" `
    -Repo "AssetRipper/AssetRipper" `
    -SubFolder "assetripper" `
    -ExePattern "AssetRipper*.exe" `
    -AssetRegex "^AssetRipper_win_x64\.zip$"

# 4. Jadx (CLI + GUI zip)
Ensure-GitHubTool -ToolName "Jadx" `
    -Repo "skylot/jadx" `
    -SubFolder "jadx" `
    -ExePattern "jadx-gui.bat" `
    -AssetRegex "^jadx-\d+\.\d+\.\d+\.zip$"

# 5. Rizin (Windows 64-bit portable zip)
Ensure-GitHubTool -ToolName "Rizin" `
    -Repo "rizinorg/rizin" `
    -SubFolder "rizin" `
    -ExePattern "rizin.exe" `
    -AssetRegex "rizin-windows-shared64-.*\.zip$|rizin-.*-win64\.zip$|rizin-win64-.*\.zip$|win64\.zip$"

# 6. Ghidra (PUBLIC zip)
if (-not $SkipGhidra) {
    Ensure-GitHubTool -ToolName "Ghidra" `
        -Repo "NationalSecurityAgency/ghidra" `
        -SubFolder "ghidra" `
        -ExePattern "ghidraRun.bat" `
        -AssetRegex "^ghidra_.*_PUBLIC_.*\.zip$"
} else {
    Add-ReportRow "Ghidra" "RE Tool" "SKIPPED" "Skipped via -SkipGhidra" (Join-Path $ToolsRoot "ghidra")
}

Write-Host "`n============================================================" -ForegroundColor Green
Write-Host " TOOL STATUS REPORT (REA & XAPK TO UNITY)" -ForegroundColor Green
Write-Host "============================================================" -ForegroundColor Green
$Report | Format-Table -AutoSize
