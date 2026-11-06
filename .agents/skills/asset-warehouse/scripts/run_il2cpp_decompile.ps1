param(
    [Parameter(Mandatory=$true)][string]$ExtractedDir,
    [Parameter(Mandatory=$true)][string]$OutputDir
)

$ErrorActionPreference = "Continue"

function Write-Step($msg) { Write-Host "`n[IL2CPP-DECOMPILE] ==> $msg" -ForegroundColor Cyan }
function Write-Ok($msg)   { Write-Host "  [OK] $msg" -ForegroundColor Green }
function Write-Warn($msg) { Write-Host "  [WARN] $msg" -ForegroundColor Yellow }

$ToolsRoot = Join-Path $env:USERPROFILE ".local\share\rea\tools"
$summaryFile = Join-Path $ExtractedDir "extraction_summary.json"
if (-not (Test-Path $summaryFile)) {
    throw "Không tìm thấy extraction_summary.json tại $ExtractedDir. Hãy chạy extract_xapk.ps1 trước."
}

$info = Get-Content -LiteralPath $summaryFile -Raw -Encoding UTF8 | ConvertFrom-Json
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

$dumperOut = Join-Path $OutputDir "il2cpp_dumper"
$cpp2ilOut = Join-Path $OutputDir "cpp2il_out"
$jadxOut   = Join-Path $OutputDir "jadx_out"

New-Item -ItemType Directory -Force -Path $dumperOut | Out-Null
New-Item -ItemType Directory -Force -Path $cpp2ilOut | Out-Null
New-Item -ItemType Directory -Force -Path $jadxOut   | Out-Null

# 1. Xử lý IL2CPP metadata & native binary
if ($info.scripting_backend -eq "IL2CPP" -and $info.libil2cpp_path -and (Test-Path $info.libil2cpp_path) -and $info.global_metadata_path -and (Test-Path $info.global_metadata_path)) {
    Write-Step "1. Chạy Il2CppDumper với libil2cpp.so..."
    $dumperExe = Get-ChildItem -Path (Join-Path $ToolsRoot "Il2CppDumper") -Filter "Il2CppDumper.exe" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($dumperExe) {
        $configPath = Join-Path $dumperExe.DirectoryName "config.json"
        if (Test-Path $configPath) {
            $cfg = Get-Content $configPath -Raw | ConvertFrom-Json
            $cfg.RequireAnyKey = $false
            $cfg | ConvertTo-Json | Set-Content $configPath -Encoding UTF8
        }
        & $dumperExe.FullName "$($info.libil2cpp_path)" "$($info.global_metadata_path)" "$dumperOut"
        if (Test-Path (Join-Path $dumperOut "dump.cs")) {
            Write-Ok "Đã tạo thành công dump.cs và DummyDll tại: $dumperOut"
        } else {
            Write-Warn "Il2CppDumper chạy xong nhưng chưa thấy dump.cs."
        }
    } else {
        Write-Warn "Không tìm thấy Il2CppDumper.exe tại $ToolsRoot"
    }

    # 2. Chạy Cpp2IL
    Write-Step "2. Chạy Cpp2IL (khôi phục ngữ cảnh IL/C# nâng cao)..."
    $cpp2ilExe = Get-ChildItem -Path (Join-Path $ToolsRoot "Cpp2IL") -Filter "Cpp2IL*.exe" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($cpp2ilExe) {
        & $cpp2ilExe.FullName --game-path "$($info.merged_payload_dir)" --exe-name "libil2cpp.so" --output-root "$cpp2ilOut" --skip-analysis
        Write-Ok "Đã chạy Cpp2IL xuất dữ liệu vào: $cpp2ilOut"
    } else {
        Write-Warn "Không tìm thấy Cpp2IL.exe tại $ToolsRoot"
    }
} elseif ($info.global_metadata_path -and (Test-Path $info.global_metadata_path)) {
    Write-Step "1. libil2cpp.so không có trong gói APK split (base APK). Tiến hành trích xuất siêu dữ liệu C# từ global-metadata.dat..."
    $helperPath = Join-Path $PSScriptRoot "MetadataDumper.cs"
    if (Test-Path $helperPath) {
        $src = Get-Content -LiteralPath $helperPath -Raw -Encoding UTF8
        try {
            Add-Type -TypeDefinition $src -Language CSharp -ErrorAction Stop
        } catch {
            # Type may already be loaded in this session
        }
        $dumpCsPath = Join-Path $dumperOut "dump.cs"
        $stringsPath = Join-Path $dumperOut "string_literals.txt"
        $assembliesJson = Join-Path $dumperOut "assemblies.json"
        
        [MetadataDumper]::Extract($info.global_metadata_path, $dumpCsPath, $stringsPath, $assembliesJson)
        if (Test-Path $dumpCsPath) {
            Write-Ok "Đã trích xuất thành công dump.cs ($( (Get-Item $dumpCsPath).Length ) bytes) và string_literals.txt tại: $dumperOut"
        }
    } else {
        Write-Warn "Không tìm thấy MetadataDumper.cs tại $helperPath"
    }
} else {
    Write-Step "Game sử dụng backend $($info.scripting_backend), bỏ qua Il2CppDumper."
}

# 3. Chạy Jadx dịch ngược tầng Android (Manifest & DEX)
Write-Step "3. Chạy Jadx dịch ngược tầng Android (Manifest & DEX)..."
$jadxBat = Get-ChildItem -Path (Join-Path $ToolsRoot "jadx") -Filter "jadx.bat" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
if ($jadxBat) {
    $manifestOutput = Join-Path $jadxOut "resources\AndroidManifest.xml"
    if (Test-Path $manifestOutput) {
        Write-Ok "Jadx đã hoàn thành trước đó tại: $jadxOut"
    } else {
        $rawXapkDir = Join-Path $ExtractedDir "raw_xapk"
        $baseApk = Get-ChildItem -Path $rawXapkDir -Filter "*.apk" -ErrorAction SilentlyContinue | Where-Object { $_.Name -notmatch "^config\." -and $_.Name -notmatch "AssetPack" } | Select-Object -First 1
        if (-not $baseApk -and $info.input_file -and (Test-Path $info.input_file) -and $info.input_file -like "*.apk") {
            $baseApk = Get-Item $info.input_file
        }

        if ($baseApk) {
            Write-Host "  Đang chạy Jadx trên $($baseApk.FullName)..."
            & $jadxBat.FullName -d "$jadxOut" "$($baseApk.FullName)" --no-debug-info
            Write-Ok "Đã dịch ngược tầng Java/Android của $($baseApk.Name) vào: $jadxOut"
        } else {
            $dexFile = Get-ChildItem -Path $info.merged_payload_dir -Filter "classes.dex" -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($dexFile) {
                & $jadxBat.FullName -d "$jadxOut" "$($dexFile.FullName)" --no-debug-info
                Write-Ok "Đã dịch ngược classes.dex vào: $jadxOut"
            }
        }
    }
} else {
    Write-Warn "Không tìm thấy jadx.bat tại $ToolsRoot"
}

# 4. Quét danh sách Namespace chính từ dump.cs
$dumpCs = Join-Path $dumperOut "dump.cs"
$customNamespaces = @()
if (Test-Path $dumpCs) {
    Write-Step "4. Trích xuất danh sách Namespace của Game từ dump.cs..."
    $nsMatches = Select-String -Path $dumpCs -Pattern "^// Namespace:\s*(.+)$" | ForEach-Object { $_.Matches[0].Groups[1].Value.Trim() }
    $customNamespaces = $nsMatches | Where-Object {
        $_ -ne "" -and
        $_ -notmatch "^(UnityEngine|Unity|System|Microsoft|Mono|TMPro|DG\.Tweening|UniRx|Cysharp|Google|Firebase|Facebook|Newtonsoft|JetBrains|AOT|AFMiniJSON|Internal)"
    } | Sort-Object -Unique
    Write-Ok "Tìm thấy $($customNamespaces.Count) custom namespaces của game."
}

$decompileSummary = [ordered]@{
    dump_cs_exists      = (Test-Path $dumpCs)
    dump_cs_path        = if (Test-Path $dumpCs) { $dumpCs } else { "" }
    dummy_dll_dir       = Join-Path $dumperOut "DummyDll"
    cpp2il_out_dir      = $cpp2ilOut
    jadx_out_dir        = $jadxOut
    custom_namespaces   = @($customNamespaces | Select-Object -First 100)
    total_custom_namespaces = $customNamespaces.Count
}

$summaryOutPath = Join-Path $OutputDir "decompile_summary.json"
$decompileSummary | ConvertTo-Json -Depth 5 | Set-Content -Path $summaryOutPath -Encoding UTF8
Write-Ok "Đã lưu tóm tắt dịch ngược tại: $summaryOutPath"
