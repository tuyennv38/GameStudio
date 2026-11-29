<#
.SYNOPSIS
  Contact sheets of many PNGs (numbered thumbnails) so an agent or a person can look at hundreds of assets in a few images.
.DESCRIPTION
  Reads every *.png in -Dir (sorted by name), draws each scaled into a square cell on a checkerboard (so transparency is visible),
  prints the 4-digit sequence number (the filename prefix) over the tile, and writes sheet_01.png, sheet_02.png ... to -OutDir.
  Also writes INDEX.tsv (sheet, cell, file, width, height) so a number seen on a sheet maps back to a file.
  Used in step 2 (assets) of clone-game-orchestrator: the agent looks at the sheets (not at single files) and picks the gameplay assets.
.PARAMETER Dir      folder with the PNGs (output of carve_png.mjs, or any Art folder)
.PARAMETER OutDir   where the sheets go (created)
.PARAMETER Cols     tiles per row (default 12)
.PARAMETER Cell     cell size in pixels (default 96)
.PARAMETER PerSheet tiles per sheet (default 120 = 12 x 10)
.PARAMETER MinDim   skip images whose width AND height are below this (default 8: hides 2x2 colour swatches)
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Dir,
    [Parameter(Mandatory = $true)][string]$OutDir,
    [int]$Cols = 12, [int]$Cell = 96, [int]$PerSheet = 120, [int]$MinDim = 8
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$files = Get-ChildItem -LiteralPath $Dir -Filter *.png -File | Sort-Object Name
$items = New-Object System.Collections.Generic.List[object]
foreach ($f in $files) {
    try { $img = [System.Drawing.Image]::FromFile($f.FullName) } catch { continue }
    $w = $img.Width; $h = $img.Height; $img.Dispose()
    if ($w -lt $MinDim -and $h -lt $MinDim) { continue }
    $items.Add([pscustomobject]@{ File = $f; W = $w; H = $h })
}
if ($items.Count -eq 0) { Write-Host "No PNG >= $MinDim px in $Dir"; return }
$rowsPer = [int][math]::Ceiling($PerSheet / $Cols)
$font = New-Object System.Drawing.Font('Consolas', 9, [System.Drawing.FontStyle]::Bold)
$bgA = [System.Drawing.Color]::FromArgb(214, 214, 214); $bgB = [System.Drawing.Color]::FromArgb(246, 246, 246)
$index = New-Object System.Collections.Generic.List[string]; $index.Add("sheet`tcell`tfile`twidth`theight")
$sheetCount = [int][math]::Ceiling($items.Count / $PerSheet)
for ($s = 0; $s -lt $sheetCount; $s++) {
    $chunk = $items | Select-Object -Skip ($s * $PerSheet) -First $PerSheet
    $bmp = New-Object System.Drawing.Bitmap ($Cols * $Cell), ($rowsPer * $Cell)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.Clear([System.Drawing.Color]::White)
    $i = 0
    foreach ($it in $chunk) {
        $cx = ($i % $Cols) * $Cell; $cy = [int][math]::Floor($i / $Cols) * $Cell
        # checkerboard (8 px squares) inside the cell
        for ($yy = 0; $yy -lt $Cell; $yy += 8) { for ($xx = 0; $xx -lt $Cell; $xx += 8) {
            $col = if ((($xx + $yy) / 8) % 2 -eq 0) { $bgA } else { $bgB }
            $b = New-Object System.Drawing.SolidBrush $col; $g.FillRectangle($b, $cx + $xx, $cy + $yy, 8, 8); $b.Dispose() } }
        $img = [System.Drawing.Image]::FromFile($it.File.FullName)
        $k = [math]::Min(($Cell - 6) / $it.W, ($Cell - 6) / $it.H); if ($k -gt 1) { $k = [math]::Min($k, 1.0) }
        $dw = [int][math]::Max(1, $it.W * $k); $dh = [int][math]::Max(1, $it.H * $k)
        $g.DrawImage($img, $cx + [int](($Cell - $dw) / 2), $cy + [int](($Cell - $dh) / 2), $dw, $dh); $img.Dispose()
        $label = ($it.File.Name -split '_')[0]
        $g.DrawString($label, $font, [System.Drawing.Brushes]::White, $cx + 2, $cy + 1)
        $g.DrawString($label, $font, [System.Drawing.Brushes]::Black, $cx + 1, $cy)
        $g.DrawRectangle([System.Drawing.Pens]::Silver, $cx, $cy, $Cell - 1, $Cell - 1)
        $index.Add(("{0:00}`t{1}`t{2}`t{3}`t{4}" -f ($s + 1), $i, $it.File.Name, $it.W, $it.H))
        $i++
    }
    $g.Dispose(); $path = Join-Path $OutDir ("sheet_{0:00}.png" -f ($s + 1)); $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
}
[IO.File]::WriteAllLines((Join-Path $OutDir 'INDEX.tsv'), $index)
Write-Host "$($items.Count) image(s) -> $sheetCount sheet(s) in $OutDir (cell $Cell px, $Cols columns)"
