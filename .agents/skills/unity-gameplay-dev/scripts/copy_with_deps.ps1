# On-demand selective copy: warehouse asset(s) + all GUID dependencies (recursive) + .meta -> new Unity project.
# - Keeps the original relative folder structure under -DestFolder (avoids name collisions, keeps GUIDs).
# - Skips ripped C# scripts by default (they are stubs). Lists them so the developer can re-implement them;
#   reusing the original script .meta GUID lets prefabs keep their serialized field values.
# - Skips ripped shaders by default (usually broken) and lists materials that need a shader remap.
# - Never overwrites; reports GUID collisions with the destination project.
# Example:
#   copy_with_deps.ps1 -Warehouse "<out>\03_unity_project\<ProjectName>" -Dest "<UnityProject>" -Targets "Assets/GameObject/Player.prefab","<guid>" -DryRun
param(
    [Parameter(Mandatory=$true)][string]$Warehouse,     # exported project folder (contains Assets/)
    [Parameter(Mandatory=$true)][string]$Dest,          # new Unity project root (contains Assets/)
    [Parameter(Mandatory=$true)][string[]]$Targets,     # GUIDs or warehouse-relative paths (Assets/...)
    [string]$DestFolder = "Assets/_Game/Ripped",
    [string]$Index = "",
    [switch]$IncludeScripts,
    [switch]$IncludeShaders,
    [switch]$DryRun,
    [string]$LogFile = ""
)
$ErrorActionPreference = "Stop"
$Warehouse = (Resolve-Path -LiteralPath $Warehouse).Path
$Dest = (Resolve-Path -LiteralPath $Dest).Path
if (-not (Test-Path (Join-Path $Dest 'Assets'))) { throw "Dest is not a Unity project (no Assets/): $Dest" }
if (-not $Index) { $Index = Join-Path (Split-Path $Warehouse -Parent) 'ASSET_INDEX.txt' }

# guid -> relative path, built from index + a lazy fallback scan of .meta for excluded folders (Shader/Plugins)
$g2p = @{}
if (Test-Path $Index) { foreach ($l in [IO.File]::ReadAllLines($Index)) { $p = $l.Split('|'); if ($p.Count -ge 3) { $g2p[$p[1].Trim()] = $p[2].Trim() } } }
$scanned = $false
function Resolve-Guid([string]$g) {
    if ($g2p.ContainsKey($g)) { return $g2p[$g] }
    if (-not $script:scanned) {
        $script:scanned = $true
        foreach ($sub in 'Shader','Plugins') {
            $dir = Join-Path $Warehouse "Assets\$sub"
            if (-not (Test-Path $dir)) { continue }
            foreach ($m in [IO.Directory]::GetFiles($dir, '*.meta', [IO.SearchOption]::AllDirectories)) {
                $sr = New-Object IO.StreamReader($m); [void]$sr.ReadLine(); $l2 = $sr.ReadLine(); $sr.Close()
                if ($l2 -and $l2.StartsWith('guid: ')) {
                    $rel = 'Assets/' + $m.Substring((Join-Path $Warehouse 'Assets').Length + 1).Replace('\','/')
                    $g2p[$l2.Substring(6).Trim()] = $rel.Substring(0, $rel.Length - 5)
                }
            }
        }
    }
    if ($g2p.ContainsKey($g)) { return $g2p[$g] }
    return $null
}
$p2g = @{}; foreach ($k in $g2p.Keys) { $p2g[$g2p[$k]] = $k }

# guids already used in destination project
$destGuids = @{}
foreach ($m in [IO.Directory]::GetFiles((Join-Path $Dest 'Assets'), '*.meta', [IO.SearchOption]::AllDirectories)) {
    $sr = New-Object IO.StreamReader($m); [void]$sr.ReadLine(); $l2 = $sr.ReadLine(); $sr.Close()
    if ($l2 -and $l2.StartsWith('guid: ')) { $destGuids[$l2.Substring(6).Trim()] = $m }
}

$yamlExt = '.prefab','.unity','.mat','.asset','.controller','.overridecontroller','.anim','.mask','.playable','.spriteatlas','.physicmaterial','.physicsmaterial2d','.signal','.lighting','.terrainlayer','.flare','.guiskin','.fontsettings','.rendertexture','.cubemap'
$queue = New-Object System.Collections.Generic.Queue[string]
$seen = @{}
foreach ($t in $Targets) {
    $t = $t.Trim().Replace('\','/')
    if ($t -match '^[0-9a-f]{32}$') { $queue.Enqueue($t) }
    elseif ($p2g.ContainsKey($t)) { $queue.Enqueue($p2g[$t]) }
    else {
        $meta = Join-Path $Warehouse (($t -replace '/', '\') + '.meta')
        if (-not (Test-Path -LiteralPath $meta)) { throw "Target not found in warehouse: $t" }
        $g = ((Get-Content -LiteralPath $meta -TotalCount 2)[1] -replace '^guid: ','').Trim()
        $g2p[$g] = $t; $queue.Enqueue($g)
    }
}
$copied = New-Object System.Collections.Generic.List[string]
$skipped = New-Object System.Collections.Generic.List[string]
$scripts = New-Object System.Collections.Generic.List[string]
$shaders = New-Object System.Collections.Generic.List[string]
$unresolved = New-Object System.Collections.Generic.List[string]
$matShader = New-Object System.Collections.Generic.List[string]

while ($queue.Count) {
    $g = $queue.Dequeue()
    if ($seen.ContainsKey($g)) { continue }; $seen[$g] = 1
    if ($g.StartsWith('0000000000000000')) { continue }   # built-in resources
    $rel = Resolve-Guid $g
    if (-not $rel) { $unresolved.Add($g); continue }
    $src = Join-Path $Warehouse ($rel -replace '/', '\')
    if (-not (Test-Path -LiteralPath $src)) { $unresolved.Add("$g ($rel missing)"); continue }
    $ext = [IO.Path]::GetExtension($src).ToLowerInvariant()
    if ($ext -eq '.cs' -and -not $IncludeScripts) { $scripts.Add("$g | $rel"); continue }
    if (($ext -in '.shader','.shadergraph','.cginc','.hlsl') -and -not $IncludeShaders) { $shaders.Add("$g | $rel"); continue }

    if ($ext -in $yamlExt) {
        $text = [IO.File]::ReadAllText($src)
        foreach ($m in [regex]::Matches($text, 'guid: ([0-9a-f]{32})')) { $queue.Enqueue($m.Groups[1].Value) }
        if ($ext -eq '.mat') {
            $sm = [regex]::Match($text, 'm_Shader: \{fileID: (-?\d+), guid: ([0-9a-f]{32})')
            if ($sm.Success -and -not $sm.Groups[2].Value.StartsWith('0000000000000000') -and -not $IncludeShaders) {
                $sp = Resolve-Guid $sm.Groups[2].Value
                $matShader.Add("$rel -> shader $(if ($sp) { [IO.Path]::GetFileName($sp) } else { $sm.Groups[2].Value })")
            }
        }
    }
    $relUnder = $rel.Substring('Assets/'.Length)
    $dst = Join-Path $Dest ((Join-Path $DestFolder $relUnder) -replace '/', '\')
    if ($destGuids.ContainsKey($g)) {
        $existing = $destGuids[$g].Substring(0, $destGuids[$g].Length - 5)
        if ($existing -ieq $dst) { $skipped.Add("exists  | $rel") } else { $skipped.Add("GUID COLLISION | $rel | already used by $existing") }
        continue
    }
    if (Test-Path -LiteralPath $dst) { $skipped.Add("path exists (different guid) | $rel"); continue }
    if (-not $DryRun) {
        New-Item -ItemType Directory -Force -Path (Split-Path $dst -Parent) | Out-Null
        Copy-Item -LiteralPath $src -Destination $dst
        if (Test-Path -LiteralPath ($src + '.meta')) { Copy-Item -LiteralPath ($src + '.meta') -Destination ($dst + '.meta') }
    }
    $copied.Add($rel)
}

$r = New-Object System.Collections.Generic.List[string]
$r.Add("# copy_with_deps $(if ($DryRun) { '(DRY RUN)' }) -> $DestFolder")
$r.Add("copied=$($copied.Count) skipped=$($skipped.Count) scripts_to_reimplement=$($scripts.Count) shaders_skipped=$($shaders.Count) unresolved=$($unresolved.Count)")
$byType = $copied | Group-Object { [IO.Path]::GetExtension($_).ToLowerInvariant() } | Sort-Object Count -Descending | ForEach-Object { "$($_.Name)=$($_.Count)" }
if ($byType) { $r.Add("by type: " + ($byType -join ' ')) }
if ($scripts.Count)   { $r.Add('## Scripts referenced (not copied; re-implement, optionally reuse GUID in new .cs.meta)'); $scripts | ForEach-Object { $r.Add("  $_") } }
if ($matShader.Count) { $r.Add('## Materials needing shader remap (pipeline shader of the new project)'); $matShader | Select-Object -First 40 | ForEach-Object { $r.Add("  $_") } }
if ($skipped.Count)   { $r.Add('## Skipped'); $skipped | Select-Object -First 40 | ForEach-Object { $r.Add("  $_") } }
if ($unresolved.Count) { $r.Add('## Unresolved guids (package/builtin/missing)'); $unresolved | Select-Object -First 20 | ForEach-Object { $r.Add("  $_") } }
if ($LogFile) {
    $all = $r + @('## Copied files') + @($copied | ForEach-Object { "  $_" })
    $dir = Split-Path $LogFile -Parent; if ($dir) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
    [IO.File]::WriteAllLines($LogFile, [string[]]$all)
    $r.Add("full list: $LogFile")
}
$r | ForEach-Object { Write-Output $_ }
