param(
    [Parameter(Mandatory=$true)][string]$XapkPath,
    [Parameter(Mandatory=$true)][string]$OutputDir
)

$ErrorActionPreference = "Stop"

function Write-Step($msg) { Write-Host "`n[XAPK-EXTRACT] ==> $msg" -ForegroundColor Cyan }
function Write-Ok($msg)   { Write-Host "  [OK] $msg" -ForegroundColor Green }
function Write-Warn($msg) { Write-Host "  [WARN] $msg" -ForegroundColor Yellow }

# 1. Tìm 7z.exe
$sevenZip = "C:\Program Files\7-Zip\7z.exe"
if (-not (Test-Path $sevenZip)) {
    $cmd = Get-Command 7z -ErrorAction SilentlyContinue
    if ($cmd) { $sevenZip = $cmd.Source }
    else { throw "Không tìm thấy 7z.exe. Hãy chạy check_and_install.ps1 trước." }
}

if (-not (Test-Path -LiteralPath $XapkPath)) {
    throw "Không tìm thấy file đầu vào: $XapkPath"
}

$rawDir = Join-Path $OutputDir "raw_xapk"
$mergedDir = Join-Path $OutputDir "merged_payload"
New-Item -ItemType Directory -Force -Path $rawDir | Out-Null
New-Item -ItemType Directory -Force -Path $mergedDir | Out-Null

$ext = [System.IO.Path]::GetExtension($XapkPath).ToLower()

Write-Step "1. Giải nén gói gốc ($ext): $XapkPath"
& $sevenZip x "$XapkPath" "-o$rawDir" -y | Out-Null
Write-Ok "Đã giải nén vào: $rawDir"

# Kiểm tra xem đây là XAPK (có chứa các file .apk bên trong) hay là 1 file APK đơn
$innerApks = Get-ChildItem -Path $rawDir -Filter "*.apk" -Recurse -ErrorAction SilentlyContinue
$manifestJsonPath = Join-Path $rawDir "manifest.json"
$manifestInfo = $null
$packageName = ""
$versionName = ""

if (Test-Path $manifestJsonPath) {
    try {
        $manifestInfo = Get-Content -LiteralPath $manifestJsonPath -Raw -Encoding UTF8 | ConvertFrom-Json
        $packageName = $manifestInfo.package_name
        $versionName = $manifestInfo.version_name
        Write-Ok "Đọc manifest.json: Package=$packageName, Version=$versionName"
    } catch {
        Write-Warn "Không thể parse manifest.json, tiếp tục quét file .apk"
    }
}

if ($innerApks.Count -gt 0) {
    Write-Step "2. Phát hiện $($innerApks.Count) gói APK thành phần. Tiến hành giải nén & hợp nhất vào merged_payload..."
    foreach ($apk in $innerApks) {
        Write-Host "  -> Giải nén $($apk.Name)..."
        & $sevenZip x "$($apk.FullName)" "-o$mergedDir" -y | Out-Null
    }
} else {
    Write-Step "2. File đầu vào là APK đơn. Sao chép sang merged_payload..."
    Copy-Item -Path "$rawDir\*" -Destination $mergedDir -Recurse -Force
}

# Nếu chưa có package_name từ manifest.json, đọc trực tiếp từ AndroidManifest.xml nhị phân
$manifestXmlPath = Join-Path $mergedDir "AndroidManifest.xml"
if ((-not $packageName) -and (Test-Path $manifestXmlPath)) {
    try {
        $bytes = [System.IO.File]::ReadAllBytes($manifestXmlPath)
        $stream = New-Object System.IO.MemoryStream(,$bytes)
        $reader = New-Object System.IO.BinaryReader($stream)
        $magic = $reader.ReadInt32()
        $fileSize = $reader.ReadInt32()
        $chunkType = $reader.ReadInt32()
        $chunkSize = $reader.ReadInt32()
        $stringCount = $reader.ReadInt32()
        $styleCount = $reader.ReadInt32()
        $flags = $reader.ReadInt32()
        $stringsOffset = $reader.ReadInt32()
        $stylesOffset = $reader.ReadInt32()
        
        $offsets = New-Object int[] $stringCount
        for ($i = 0; $i -lt $stringCount; $i++) { $offsets[$i] = $reader.ReadInt32() }
        $stringPoolBase = 8 + $stringsOffset
        $strings = New-Object System.Collections.Generic.List[string]
        for ($i = 0; $i -lt $stringCount; $i++) {
            $pos = $stringPoolBase + $offsets[$i]
            $reader.BaseStream.Seek($pos, [System.IO.SeekOrigin]::Begin) | Out-Null
            $len = $reader.ReadInt16()
            if ($len -ge 0x8000) { $len = (($len -band 0x7fff) -shl 16) -bor $reader.ReadInt16() }
            $strBytes = $reader.ReadBytes($len * 2)
            $strings.Add([System.Text.Encoding]::Unicode.GetString($strBytes))
        }
        $reader.BaseStream.Seek(8 + $chunkSize, [System.IO.SeekOrigin]::Begin) | Out-Null
        while ($reader.BaseStream.Position -lt $reader.BaseStream.Length) {
            $chunkPos = $reader.BaseStream.Position
            $cType = $reader.ReadInt32()
            $cSize = $reader.ReadInt32()
            if ($cSize -le 0) { break }
            if ($cType -eq 0x00100102) { # START_ELEMENT
                $reader.ReadInt32() | Out-Null
                $reader.ReadInt32() | Out-Null
                $reader.ReadInt32() | Out-Null
                $nameIdx = $reader.ReadInt32()
                $reader.ReadInt16() | Out-Null
                $reader.ReadInt16() | Out-Null
                $attrCount = $reader.ReadInt16()
                $reader.ReadInt16() | Out-Null
                $reader.ReadInt16() | Out-Null
                $reader.ReadInt16() | Out-Null
                $elemName = if ($nameIdx -ge 0 -and $nameIdx -lt $strings.Count) { $strings[$nameIdx] } else { "" }
                if ($elemName -eq "manifest") {
                    for ($a = 0; $a -lt $attrCount; $a++) {
                        $reader.ReadInt32() | Out-Null
                        $aNameIdx = $reader.ReadInt32()
                        $aValRawIdx = $reader.ReadInt32()
                        $reader.ReadInt32() | Out-Null
                        $aData = $reader.ReadInt32()
                        $aName = if ($aNameIdx -ge 0 -and $aNameIdx -lt $strings.Count) { $strings[$aNameIdx] } else { "" }
                        $aVal = if ($aValRawIdx -ge 0 -and $aValRawIdx -lt $strings.Count) { $strings[$aValRawIdx] } else { $aData.ToString() }
                        if ($aName -eq "package") { $packageName = $aVal }
                        if ($aName -eq "versionName") { $versionName = $aVal }
                    }
                    break
                }
            }
            $reader.BaseStream.Seek($chunkPos + $cSize, [System.IO.SeekOrigin]::Begin) | Out-Null
        }
        $reader.Close()
        $stream.Close()
        Write-Ok "Đọc AndroidManifest.xml: Package=$packageName, Version=$versionName"
    } catch {
        Write-Warn "Không thể parse AndroidManifest.xml: $_"
    }
}

# Kiểm tra nếu có file .obb trong Android/obb
$obbFiles = Get-ChildItem -Path $rawDir -Filter "*.obb" -Recurse -ErrorAction SilentlyContinue
foreach ($obb in $obbFiles) {
    Write-Step "Giải nén thêm OBB: $($obb.Name)"
    & $sevenZip x "$($obb.FullName)" "-o$mergedDir" -y | Out-Null
}

# 3. Xác định libil2cpp.so, global-metadata.dat và Managed DLLs
Write-Step "3. Kiểm tra thành phần Unity (IL2CPP / Mono)..."
$il2cppFiles = Get-ChildItem -Path $mergedDir -Filter "libil2cpp.so" -Recurse -ErrorAction SilentlyContinue
$metadataFile = Get-ChildItem -Path $mergedDir -Filter "global-metadata.dat" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
$assemblyCSharp = Get-ChildItem -Path $mergedDir -Filter "Assembly-CSharp.dll" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
$dataDir = Join-Path $mergedDir "assets\bin\Data"

# Ưu tiên chọn arm64-v8a nếu có nhiều ABI
$selectedIl2cpp = $null
$selectedAbi = ""
if ($il2cppFiles) {
    $arm64 = $il2cppFiles | Where-Object { $_.FullName -match "arm64-v8a" } | Select-Object -First 1
    if ($arm64) {
        $selectedIl2cpp = $arm64.FullName
        $selectedAbi = "arm64-v8a"
    } else {
        $selectedIl2cpp = $il2cppFiles[0].FullName
        $selectedAbi = $il2cppFiles[0].Directory.Name
    }
    Write-Ok "Tìm thấy libil2cpp.so ($selectedAbi): $selectedIl2cpp"
} else {
    Write-Warn "Không tìm thấy file libil2cpp.so trong gói APK hiện tại (gói base APK của App Bundle, split ABI APK riêng)."
}

if ($metadataFile) {
    Write-Ok "Tìm thấy global-metadata.dat: $($metadataFile.FullName)"
}

$backend = if ($selectedIl2cpp -or $metadataFile) { "IL2CPP" } elseif ($assemblyCSharp) { "Mono" } else { "Unknown" }
Write-Ok "Scripting Backend: $backend"

$summary = [ordered]@{
    input_file          = $XapkPath
    package_name        = $packageName
    version_name        = $versionName
    scripting_backend   = $backend
    abi                 = $selectedAbi
    merged_payload_dir  = $mergedDir
    unity_data_dir      = if (Test-Path $dataDir) { $dataDir } else { "" }
    libil2cpp_path      = if ($selectedIl2cpp) { $selectedIl2cpp } else { "" }
    global_metadata_path= if ($metadataFile) { $metadataFile.FullName } else { "" }
    assembly_csharp_path= if ($assemblyCSharp) { $assemblyCSharp.FullName } else { "" }
    inner_apks          = @($innerApks | ForEach-Object { $_.Name })
}

$summaryPath = Join-Path $OutputDir "extraction_summary.json"
$summary | ConvertTo-Json -Depth 5 | Set-Content -Path $summaryPath -Encoding UTF8
Write-Ok "Đã lưu báo cáo giải nén tại: $summaryPath"
