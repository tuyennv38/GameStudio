# check_binding_coverage.ps1 - Technical Designer self-check: does BUILD_SPEC section 4 "Targets" cover everything the original level actually uses?
#
# Method (pure GUID graph, no Unity needed):
#   1. Parse the "Targets" bullet of BUILD_SPEC section 4. Accepts full paths (Assets/...), 32-hex GUIDs, GUID prefixes written "6b28947e...",
#      bare file names / stems (`background`, `Smoke_19`), "A/B" alternates (`LilitaOne O Blue/Green`, `taget_1/2/3`) and ranges (`Cat meow 1-7.ogg`).
#      Lines that say "Khong copy / do not copy / skip" are ignored (they name assets that must NOT be targets).
#   2. TargetClosure = every asset reachable from Targets through `guid:` references, recursively (same rule as copy_with_deps.ps1:
#      scripts and shaders are not followed/copied).
#   3. For each Source (scene/prefab of the original level) walk the same graph. Everything reachable from the Source that is NOT in
#      TargetClosure (and is not a Source itself) is a GAP.
#   3b. AT RISK = covered only because a Target prefab/scene that carries game scripts (.cs) is expanded recursively. Such prefabs are usually rebuilt by hand
#      (scripts rewritten) and then only the explicitly listed leaves get copied, so list those assets as explicit leaf Targets (section AT RISK, grouped by prefab).
#   4. Report the gaps grouped by type, flag VFX/Particle prefabs, UI (Canvas/RectTransform/Image), TMP text + fonts, Spine, plus script GUIDs not named in BUILD_SPEC.
#
# Limits: only static GUID references are seen. Assets loaded by name/path from code (Resources.Load, Addressables, JSON ids such as lv_1.json -> cat ids)
#         are invisible here: list them in Targets by hand. A GAP is "used by the original Source", not necessarily "needed by Level 1":
#         scene-wide noise (ads, boosters, cheat panels) shows up too; use -ExcludeRegex to silence it and read the "Direct" rows first.
# Exit code is always 0. Full result goes to -OutFile; console gets 3 lines.
#
# Columns of the gap tables:
#   Dir  = D when the referrer is a Source or already covered (a real hole at the border); T when the referrer is itself a gap (consequence of another gap)
#   Src  = which -Sources (letters from the legend) reach the asset;  Depth = hops from the first Source;  Ref'd by = first referrer found
#   Covered-by = target whose closure holds the asset ("-" = not covered)
#
# Examples:
#   powershell -NoProfile -ExecutionPolicy Bypass -File check_binding_coverage.ps1 `
#     -Warehouse "<W>\03_unity_project\<ProjectName>" -BuildSpec "<W>\03_technical_design\BUILD_SPEC.md" `
#     -Sources "Assets/Modules/Essentials/LoadingScenes/Scenes/Gameplay.unity","Assets/GameObject/WinPopup.prefab" `
#     -OutFile "<W>\03_technical_design\binding_coverage.txt" [-ExcludeRegex "Ads|Booster|Cheat"] [-ShowCovered]
param(
    [Parameter(Mandatory=$true)][string]$Warehouse,     # <W>\03_unity_project\<ProjectName> (contains Assets/)
    [Parameter(Mandatory=$true)][string]$BuildSpec,     # BUILD_SPEC.md
    [Parameter(Mandatory=$true)][string[]]$Sources,     # original scene/prefab: path relative to warehouse (Assets/...) or GUID
    [Parameter(Mandatory=$true)][string]$OutFile,
    [string]$Index = "",                                # ASSET_INDEX.txt (default: ..\ASSET_INDEX.txt next to the warehouse)
    [string]$ExcludeRegex = "",                         # regex on asset path: matching gaps are only counted, not listed (noise filter)
    [switch]$ShowCovered,                               # also list covered assets (with the Target that covers them)
    [int]$MaxRowsPerType = 300
)
$ErrorActionPreference = "Stop"
try {
$Warehouse = (Resolve-Path -LiteralPath $Warehouse).Path
$BuildSpec = (Resolve-Path -LiteralPath $BuildSpec).Path
if (-not $Index) { $Index = Join-Path (Split-Path $Warehouse -Parent) 'ASSET_INDEX.txt' }
$assetsDir = Join-Path $Warehouse 'Assets'

# ---------- guid <-> path (same sources as copy_with_deps.ps1) ----------
$g2p = @{}
if (Test-Path -LiteralPath $Index) { foreach ($l in [IO.File]::ReadAllLines($Index)) { $p = $l.Split('|'); if ($p.Count -ge 3) { $g2p[$p[1].Trim()] = $p[2].Trim() } } }
foreach ($sub in 'Shader','Plugins') {
    $dir = Join-Path $assetsDir $sub
    if (-not (Test-Path -LiteralPath $dir)) { continue }
    foreach ($m in [IO.Directory]::GetFiles($dir, '*.meta', [IO.SearchOption]::AllDirectories)) {
        $sr = New-Object IO.StreamReader($m); [void]$sr.ReadLine(); $l2 = $sr.ReadLine(); $sr.Close()
        if ($l2 -and $l2.StartsWith('guid: ')) {
            $g = $l2.Substring(6).Trim()
            if (-not $g2p.ContainsKey($g)) { $g2p[$g] = 'Assets/' + $m.Substring($assetsDir.Length + 1).Replace('\','/').Replace('.meta','') }
        }
    }
}
$p2g = @{}; foreach ($k in $g2p.Keys) { $p2g[$g2p[$k].ToLowerInvariant()] = $k }
$stemMap = @{}; $nameMap = @{}
foreach ($k in $g2p.Keys) {
    $rel = $g2p[$k]; $fn = [IO.Path]::GetFileName($rel).ToLowerInvariant()
    if ($fn.EndsWith('.cs')) { continue }
    $st = [IO.Path]::GetFileNameWithoutExtension($rel).ToLowerInvariant()
    if (-not $stemMap.ContainsKey($st)) { $stemMap[$st] = New-Object System.Collections.Generic.List[string] }; $stemMap[$st].Add($k)
    if (-not $nameMap.ContainsKey($fn)) { $nameMap[$fn] = New-Object System.Collections.Generic.List[string] }; $nameMap[$fn].Add($k)
}
function Guid-OfPath([string]$rel) {
    $key = $rel.Replace('\','/').ToLowerInvariant()
    if ($p2g.ContainsKey($key)) { return $p2g[$key] }
    $meta = Join-Path $Warehouse (($rel -replace '/', '\') + '.meta')
    if (Test-Path -LiteralPath $meta) {
        $g = ((Get-Content -LiteralPath $meta -TotalCount 2)[1] -replace '^guid: ','').Trim()
        $g2p[$g] = $rel.Replace('\','/'); $p2g[$key] = $g; return $g
    }
    return $null
}

# ---------- node cache: type, flags, deps ----------
$yamlExt = '.prefab','.unity','.mat','.asset','.controller','.overridecontroller','.anim','.mask','.playable','.spriteatlas','.physicmaterial','.physicsmaterial2d','.signal','.lighting','.terrainlayer','.flare','.guiskin','.fontsettings','.rendertexture','.cubemap'
$guidRe = [regex]'guid: ([0-9a-f]{32})'
$vfxName = [regex]'(?i)vfx|particle|effect|smoke|explo|trail|glow|ray|spark|confetti|flash|burst|fx'
$nodes = @{}
function Get-Node([string]$g) {
    if ($nodes.ContainsKey($g)) { return $nodes[$g] }
    $rel = $null; if ($g2p.ContainsKey($g)) { $rel = $g2p[$g] }
    $n = [pscustomobject]@{ Guid=$g; Rel=$rel; Type='?'; Flags=''; Deps=@(); Exists=$false }
    if ($rel) {
        $src = Join-Path $Warehouse ($rel -replace '/', '\')
        $ext = [IO.Path]::GetExtension($rel).ToLowerInvariant()
        $n.Exists = Test-Path -LiteralPath $src
        $fl = New-Object System.Collections.Generic.List[string]
        switch ($ext) {
            '.prefab' { $n.Type = 'Prefab' } '.unity' { $n.Type = 'Scene' } '.mat' { $n.Type = 'Material' }
            '.anim' { $n.Type = 'Anim' } '.controller' { $n.Type = 'Controller' } '.overridecontroller' { $n.Type = 'Controller' }
            '.png' { $n.Type = 'Texture' } '.jpg' { $n.Type = 'Texture' } '.jpeg' { $n.Type = 'Texture' } '.tga' { $n.Type = 'Texture' } '.psd' { $n.Type = 'Texture' } '.exr' { $n.Type = 'Texture' }
            '.ogg' { $n.Type = 'Audio' } '.wav' { $n.Type = 'Audio' } '.mp3' { $n.Type = 'Audio' }
            '.ttf' { $n.Type = 'Font' } '.otf' { $n.Type = 'Font' } '.fontsettings' { $n.Type = 'Font' }
            '.cs' { $n.Type = 'Script' } '.shader' { $n.Type = 'Shader' } '.shadergraph' { $n.Type = 'Shader' } '.cginc' { $n.Type = 'Shader' } '.hlsl' { $n.Type = 'Shader' }
            '.dll' { $n.Type = 'Plugin' } '.mesh' { $n.Type = 'Mesh' } '.fbx' { $n.Type = 'Mesh' }
            default { $n.Type = 'Other' }
        }
        if ($n.Exists -and $ext -in $yamlExt) {
            $text = [IO.File]::ReadAllText($src)
            $n.Deps = @($guidRe.Matches($text) | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique)
            if ($ext -eq '.asset') {
                $h = $text.Substring(0, [math]::Min(400, $text.Length))
                if ($h -match '(?m)^Sprite:') { $n.Type = 'Sprite' }
                elseif ($h -match '(?m)^Texture2D:') { $n.Type = 'Texture' }
                elseif ($h -match '(?m)^AudioClip:') { $n.Type = 'Audio' }
                elseif ($h -match '(?m)^(Mesh|AnimationClip|Material):') { $n.Type = $Matches[1] }
                elseif ($h -match '(?m)^MonoBehaviour:') {
                    if ($text -match 'm_FontAssetCreationSettings|m_AtlasTextures|m_FaceInfo|m_CharacterTable') { $n.Type = 'Font' }
                    elseif ($text -match 'skeletonJSON|skeletonDataAsset') { $n.Type = 'Spine' }
                    elseif ($text -match 'atlasFile|m_Materials') { $n.Type = 'SpineAtlas' }
                    else { $n.Type = 'Data(SO)' }
                } else { $n.Type = 'Other' }
            }
            if ($n.Type -in 'Prefab','Scene') {
                $ps = ([regex]::Matches($text, '(?m)^--- !u!198 ')).Count
                $psr = ([regex]::Matches($text, '(?m)^--- !u!199 ')).Count
                if ($ps -gt 0) { $fl.Add("ParticleSystem(x$ps)") }
                if ($ps -gt 0 -and $psr -eq 0) { $fl.Add('no-ParticleSystemRenderer') }
                if ($ps -gt 0 -and $text -notmatch 'playOnAwake: 1') { $fl.Add('playOnAwake=0') }
                if (($ps -gt 0) -or $vfxName.IsMatch([IO.Path]::GetFileNameWithoutExtension($rel))) { $fl.Add('VFX') }
                if ($text -match '(?m)^--- !u!223 ') { $fl.Add('Canvas') }
                if ($text -match '(?m)^--- !u!224 ') { $fl.Add('UI') }
                if (($text -match '(?m)^--- !u!222 ') -and ($text -match '(?m)^  m_Sprite: \{fileID: [1-9-]')) { $fl.Add('Image') }
                if ($text -match 'm_fontAsset:|m_text:') { $fl.Add('TMP') }
                if ($text -match 'm_FontData:') { $fl.Add('Text') }
                if ($text -match 'skeletonDataAsset:') { $fl.Add('Spine') }
                if ($text -match '(?m)^  m_Controller: \{fileID: [1-9-]') { $fl.Add('Animator') }
            } elseif ($n.Type -eq 'Font') { $fl.Add('Font') }
            elseif ($n.Type -eq 'Material') {
                if ($vfxName.IsMatch([IO.Path]::GetFileNameWithoutExtension($rel))) { $fl.Add('fx-name') }
                $sm = [regex]::Match($text, 'm_Shader: \{fileID: -?\d+, guid: ([0-9a-f]{32})')
                if ($sm.Success -and -not $sm.Groups[1].Value.StartsWith('0000000000000000') -and -not $g2p.ContainsKey($sm.Groups[1].Value)) { $fl.Add('shader-unresolved') }
            }
        }
        if ($n.Type -eq 'Font' -and -not $fl.Contains('Font')) { $fl.Add('Font') }
        if ($n.Type -in 'Spine','SpineAtlas') { $fl.Add('Spine') }
        if ($n.Type -eq 'Sprite' -and $rel -match '(?i)/(ui|icon|bt_|btn|button|st_)') { $fl.Add('UI-ish') }
        $n.Flags = ($fl -join ',')
    }
    $nodes[$g] = $n; return $n
}
$fileSkipTypes = 'Script','Shader'
# BFS from a root list; scripts/shaders are recorded but not expanded
$scriptPrefab = @{}
# prefab/scene that carries ripped game scripts (.cs): copying it gives Missing Script components, so a developer usually rebuilds it by hand
function Has-GameScripts($n) {
    if ($scriptPrefab.ContainsKey($n.Guid)) { return $scriptPrefab[$n.Guid] }
    $c = 0; foreach ($d in $n.Deps) { if ($g2p.ContainsKey($d) -and $g2p[$d].EndsWith('.cs')) { $c++ } }
    $scriptPrefab[$n.Guid] = $c; return $c
}
# $literal: do not expand prefabs/scenes that carry game scripts (models "developer builds it by hand and copies only the listed leaves")
function Walk($rootGuids, [hashtable]$store, [int]$tag, [bool]$literal = $false) {
    $q = New-Object System.Collections.Generic.Queue[object]
    foreach ($r in $rootGuids) { if (-not $store.ContainsKey($r)) { $store[$r] = [pscustomobject]@{ Depth=0; Parent=''; Tag=$tag; Mask=0 }; $q.Enqueue($r) } }
    while ($q.Count) {
        $g = $q.Dequeue(); $info = $store[$g]
        if ($g.StartsWith('0000000000000000')) { continue }
        $n = Get-Node $g
        if (-not $n.Rel -or $n.Type -in $fileSkipTypes) { continue }
        if ($literal -and $n.Type -in 'Prefab','Scene' -and (Has-GameScripts $n) -gt 0) { continue }
        foreach ($d in $n.Deps) {
            if ($d -eq $g -or $d.StartsWith('0000000000000000')) { continue }
            if (-not $store.ContainsKey($d)) { $store[$d] = [pscustomobject]@{ Depth=$info.Depth+1; Parent=$g; Tag=$tag; Mask=0 }; $q.Enqueue($d) }
        }
    }
}

# ---------- parse Targets ----------
$spec = [IO.File]::ReadAllLines($BuildSpec, [Text.Encoding]::UTF8)
$sec = $false; $inT = $false; $tLines = New-Object System.Collections.Generic.List[string]
foreach ($l in $spec) {
    if ($l -match '^##\s+4[\.\s]') { $sec = $true; continue }
    if ($sec -and $l -match '^##\s') { break }
    if (-not $sec) { continue }
    if ($l -match '^-\s+Targets') { $inT = $true; $tLines.Add($l); continue }
    if ($inT -and $l -match '^-\s') { $inT = $false }
    if ($inT) { $tLines.Add($l) }
}
if ($tLines.Count -eq 0) { throw "Cannot find '- Targets' bullet inside section 4 of $BuildSpec" }
$targetGuids = New-Object System.Collections.Generic.List[string]
$targetLabel = @{}    # guid -> label
$unresolvedTok = New-Object System.Collections.Generic.List[string]
$ambig = New-Object System.Collections.Generic.List[string]
function Add-Target([string]$g, [string]$label) { if (-not $targetLabel.ContainsKey($g)) { $targetLabel[$g] = $label; $targetGuids.Add($g) } }
function Resolve-Token([string]$tok) {
    $t = $tok.Trim().Replace('\','/')
    $out = New-Object System.Collections.Generic.List[string]
    if ($t -match '^[0-9a-f]{32}$') { $out.Add($t); return ,$out }
    if ($t -match '^[0-9a-f]{8,31}$' -or $t -match '^([0-9a-f]{8,31})\.\.\.$') {
        $pre = ($t -replace '\.\.\.$','')
        foreach ($k in $g2p.Keys) { if ($k.StartsWith($pre)) { $out.Add($k) } }
        return ,$out
    }
    if ($t -match '^Assets/') { $g = Guid-OfPath $t; if ($g) { $out.Add($g) } else { $unresolvedTok.Add($t) }; return ,$out }
    if ($t -match '\.cs$') { return ,$out }
    $cands = New-Object System.Collections.Generic.List[string]
    $cands.Add($t)
    $rm = [regex]::Match($t, '^(.*?)(\d+)-(\d+)(\.\w+)?$')
    if ($rm.Success) { $cands.Clear(); for ($i = [int]$rm.Groups[2].Value; $i -le [int]$rm.Groups[3].Value; $i++) { $cands.Add($rm.Groups[1].Value + $i + $rm.Groups[4].Value) } }
    elseif ($t.Contains('/') -and -not ($t -match '\.')) {
        $parts = $t.Split('/')
        if ($parts.Count -ge 2 -and $parts[0] -notmatch '\.') {
            $first = $parts[0]; $m2 = [regex]::Match($first, '^(.*[ _])?([^ _]+)$'); $stemPre = if ($m2.Groups[1].Success) { $m2.Groups[1].Value } else { '' }
            if ($stemPre -eq '' -and $first -match '^(.*?)(\d+)$') { $stemPre = $Matches[1] }
            $cands.Clear(); $cands.Add($t); $cands.Add($first)
            for ($i = 1; $i -lt $parts.Count; $i++) { $cands.Add($stemPre + $parts[$i]) }
        }
    }
    foreach ($c in $cands) {
        $lc = $c.ToLowerInvariant(); $found = $null
        if ($c.Contains('/')) {   # partial path, suffix match
            $found = @($g2p.Keys | Where-Object { ($g2p[$_].ToLowerInvariant().EndsWith('/' + $lc) -or ($g2p[$_].ToLowerInvariant() -replace '.[^./]+$','').EndsWith('/' + $lc)) -and -not $g2p[$_].EndsWith('.cs') })
        } elseif ($nameMap.ContainsKey($lc)) { $found = @($nameMap[$lc]) }
        elseif ($stemMap.ContainsKey($lc)) { $found = @($stemMap[$lc]) }
        if ($found -and $found.Count) { foreach ($f in $found) { $out.Add($f) }; if ($found.Count -gt 1) { $ambig.Add("$c -> $($found.Count) files") } }
        elseif (-not ($c -eq $t -and $cands.Count -gt 1)) { $unresolvedTok.Add($c) }
    }
    return ,$out
}
foreach ($l in $tLines) {
    if ($l -match 'kh.ng copy|do not copy|don.t copy|\bskip\b|\bnot copy') { continue }
    $toks = New-Object System.Collections.Generic.List[string]
    foreach ($m in [regex]::Matches($l, '`([^`]+)`')) { $toks.Add($m.Groups[1].Value) }
    foreach ($m in [regex]::Matches($l, '\b([0-9a-f]{32})\b')) { $toks.Add($m.Groups[1].Value) }
    foreach ($m in [regex]::Matches($l, '\b([0-9a-f]{8,31})\.\.\.')) { $toks.Add($m.Groups[1].Value + '...') }
    foreach ($tok in $toks) {
        if ($tok -match '[\(\)\[\]=\{\}]' -or $tok.Length -gt 140) { continue }
        foreach ($g in (Resolve-Token $tok)) { Add-Target $g $tok }
    }
}

# ---------- Sources ----------
$srcGuids = New-Object System.Collections.Generic.List[string]
foreach ($s0 in $Sources) {
    foreach ($s in ($s0 -split '[,;]')) {
        $s = $s.Trim(); if (-not $s) { continue }
        if ($s -match '^[0-9a-f]{32}$') { $srcGuids.Add($s) }
        else { $g = Guid-OfPath $s; if ($g) { $srcGuids.Add($g) } else { $unresolvedTok.Add("SOURCE $s") } }
    }
}
if ($srcGuids.Count -eq 0) { throw "No Source resolved" }
$srcSet = @{}; foreach ($g in $srcGuids) { $srcSet[$g] = 1 }

# ---------- closures ----------
$cover = @{}   # guid -> info (Tag = target index)
$ti = 0; $tList = @($targetGuids)
$coverLit = @{}
foreach ($tg in $tList) { Walk @($tg) $cover $ti; Walk @($tg) $coverLit $ti $true; $ti++ }
function Gate-Prefab([string]$g) {   # nearest script-bearing prefab/scene on the discovery chain of a recursively-covered asset
    $cur = $cover[$g].Parent
    while ($cur) { $n = Get-Node $cur; if ($n.Type -in 'Prefab','Scene' -and (Has-GameScripts $n) -gt 0) { return $n }; $cur = $cover[$cur].Parent }
    return $null
}
$reach = @{}; $si = 0
foreach ($sg in $srcGuids) {
    $store = @{}; Walk @($sg) $store $si
    foreach ($k in $store.Keys) {
        if (-not $reach.ContainsKey($k)) { $reach[$k] = $store[$k]; $reach[$k].Mask = 0 }
        $reach[$k].Mask = $reach[$k].Mask -bor (1 -shl $si)
    }
    $si++
}
function Letters([int]$mask) { $s = ''; for ($i = 0; $i -lt 8; $i++) { if ($mask -band (1 -shl $i)) { $s += [char](65 + $i) } }; return $s }
function ShortName([string]$g) { if (-not $g) { return '-' }; $n = Get-Node $g; if ($n.Rel) { return [IO.Path]::GetFileName($n.Rel) } return 'guid:' + $g.Substring(0,8) }

$excl = $null; if ($ExcludeRegex) { $excl = New-Object Text.RegularExpressions.Regex($ExcludeRegex, 'IgnoreCase') }
$gaps = New-Object System.Collections.Generic.List[object]; $covered = New-Object System.Collections.Generic.List[object]
$scriptsUsed = New-Object System.Collections.Generic.List[object]; $unres = New-Object System.Collections.Generic.List[string]
$excludedCount = 0; $pkgGuids = 0
foreach ($g in $reach.Keys) {
    if ($g.StartsWith('0000000000000000')) { continue }
    $n = Get-Node $g
    if (-not $n.Rel) { if (-not $srcSet.ContainsKey($g)) { $pkgGuids++; if ($unres.Count -lt 25 -and -not $cover.ContainsKey($g)) { $unres.Add("$g  (via $(ShortName $reach[$g].Parent))") } }; continue }
    if ($srcSet.ContainsKey($g)) { continue }
    if ($n.Type -eq 'Script') { $scriptsUsed.Add($n); continue }
    if ($n.Type -eq 'Shader') { continue }
    $r = $reach[$g]
    if ($cover.ContainsKey($g)) {
        $gate = $null; if (-not $coverLit.ContainsKey($g)) { $gate = Gate-Prefab $g }
        $covered.Add([pscustomobject]@{ N=$n; By=$targetLabel[$tList[$cover[$g].Tag]]; Src=(Letters $r.Mask); Gate=$gate })
    } else {
        if ($excl -and $excl.IsMatch($n.Rel)) { $excludedCount++; continue }
        $direct = ($r.Parent -eq '' -or $srcSet.ContainsKey($r.Parent) -or $cover.ContainsKey($r.Parent))
        $gaps.Add([pscustomobject]@{ N=$n; Depth=$r.Depth; Parent=(ShortName $r.Parent); Dir=$(if ($direct) { 'D' } else { 'T' }); Src=(Letters $r.Mask) })
    }
}

# ---------- report ----------
$o = New-Object System.Collections.Generic.List[string]
$o.Add("# BINDING COVERAGE  (generated $(Get-Date -Format 'yyyy-MM-dd HH:mm'))")
$o.Add("Warehouse: $Warehouse")
$o.Add("BuildSpec: $BuildSpec")
$letter = 0; foreach ($sg in $srcGuids) { $lt = $letter; $o.Add("Source $([char](65 + $letter)): $(if ($g2p.ContainsKey($sg)) { $g2p[$sg] } else { $sg })  reaches=$(@($reach.Keys | Where-Object { ($reach[$_].Mask -band (1 -shl $lt)) }).Count) guids"); $letter++ }
$o.Add("Targets parsed: $($targetGuids.Count) assets resolved | TargetClosure: $($cover.Count) guids | Sources reach: $($reach.Count) guids")
if ($unresolvedTok.Count) { $o.Add("Target tokens NOT resolved to a warehouse asset ($(@($unresolvedTok | Select-Object -Unique).Count)): " + ((@($unresolvedTok) | Select-Object -Unique | Select-Object -First 30) -join ' ; ')) }
if ($ambig.Count) { $o.Add("Target tokens matching several files (all included): " + ((@($ambig) | Select-Object -Unique | Select-Object -First 15) -join ' ; ')) }
$o.Add("")
$byType = @($gaps | Group-Object { $_.N.Type } | Sort-Object Count -Descending)
$o.Add("## SUMMARY - MISSING ASSETS (used by Sources, not in Targets/their dependencies): $($gaps.Count)" + $(if ($excludedCount) { "  (+$excludedCount hidden by -ExcludeRegex)" } else { '' }))
$o.Add(("by type: " + (($byType | ForEach-Object { "$($_.Name)=$($_.Count)" }) -join '  ')))
function CntFlag([string]$f) { return @($gaps | Where-Object { $_.N.Flags -match $f }).Count }
$o.Add("flags: VFX/Particle prefabs=$(CntFlag 'VFX') (with ParticleSystem=$(CntFlag 'ParticleSystem')) | UI prefabs=$(CntFlag 'UI|Canvas|Image') | TMP text=$(CntFlag 'TMP') | Spine=$(CntFlag 'Spine') | fonts=$(@($gaps | Where-Object { $_.N.Type -eq 'Font' }).Count) | direct(D)=$(@($gaps | Where-Object { $_.Dir -eq 'D' }).Count) transitive(T)=$(@($gaps | Where-Object { $_.Dir -eq 'T' }).Count)")
$o.Add("AT RISK (covered only via script-bearing prefab Target): $(@($covered | Where-Object { $_.Gate }).Count) - see section AT RISK")
$o.Add("unresolved guids (packages/builtin/missing): $pkgGuids | scripts: see last section")
$o.Add("")
$order = 'Prefab','Sprite','Texture','Anim','Controller','Font','Material','Spine','SpineAtlas','Audio','Data(SO)','Mesh','Other'
$typeNames = @($byType | ForEach-Object { $_.Name })
$sorted = @($order | Where-Object { $typeNames -contains $_ }) + @($typeNames | Where-Object { $order -notcontains $_ })
foreach ($tn in $sorted) {
    $rows = @($gaps | Where-Object { $_.N.Type -eq $tn } | Sort-Object @{e={$_.Dir}}, @{e={$_.Depth}}, @{e={$_.N.Rel}})
    $o.Add("## MISSING $tn ($($rows.Count))")
    $o.Add("Dir | Src | Depth | Flags | Asset | Ref'd by | Covered-by")
    foreach ($r in ($rows | Select-Object -First $MaxRowsPerType)) { $o.Add("$($r.Dir) | $($r.Src) | $($r.Depth) | $($r.N.Flags) | $($r.N.Rel) | $($r.Parent) | -") }
    if ($rows.Count -gt $MaxRowsPerType) { $o.Add("... +$($rows.Count - $MaxRowsPerType) more (raise -MaxRowsPerType)") }
    $o.Add("")
}
$vf = @($gaps | Where-Object { $_.N.Flags -match 'VFX' -and $_.N.Type -eq 'Prefab' })
if ($vf.Count) { $o.Add("## VFX / PARTICLE PREFABS MISSING ($($vf.Count))  - the prefab must also be Play()-ed by code when playOnAwake=0"); foreach ($r in $vf) { $o.Add("  $($r.N.Rel)  [$($r.N.Flags)]  ref'd by $($r.Parent)") }; $o.Add("") }
$ui = @($gaps | Where-Object { $_.N.Flags -match 'TMP|Canvas|Image|UI' -and $_.N.Type -eq 'Prefab' })
if ($ui.Count) { $o.Add("## UI PREFABS MISSING ($($ui.Count))"); foreach ($r in $ui) { $o.Add("  $($r.N.Rel)  [$($r.N.Flags)]  ref'd by $($r.Parent)") }; $o.Add("") }
$fonts = @($gaps | Where-Object { $_.N.Type -eq 'Font' })
if ($fonts.Count) { $o.Add("## FONTS MISSING ($($fonts.Count))"); foreach ($r in $fonts) { $o.Add("  $($r.N.Rel)  ref'd by $($r.Parent)") }; $o.Add("") }

# at-risk: covered only because a script-bearing prefab/scene Target is expanded recursively
$risk = @($covered | Where-Object { $_.Gate })
$o.Add("## AT RISK - covered ONLY through a prefab/scene Target that carries game scripts: $($risk.Count)")
$o.Add("copy_with_deps would copy these along with the prefab, but if the developer rebuilds that prefab by hand (scripts must be rewritten) and copies only the leaves he lists,")
$o.Add("these assets are lost (this is how st_bt_on / win_feature_* / GlowRays / mascot / skeleton_1 / LilitaOne atlas went missing). Fix: list the ones you need as explicit leaf Targets.")
foreach ($gr in ($risk | Group-Object { $_.Gate.Rel } | Sort-Object Count -Descending)) {
    $gn = $gr.Group[0].Gate
    $o.Add("### via $($gr.Name)  (scripts=$(Has-GameScripts $gn), $($gr.Count) assets)")
    $o.Add("Type | Src | Flags | Asset")
    foreach ($c in ($gr.Group | Sort-Object { $_.N.Type }, { $_.N.Rel } | Select-Object -First $MaxRowsPerType)) { $o.Add("$($c.N.Type) | $($c.Src) | $($c.N.Flags) | $($c.N.Rel)") }
}
$o.Add("")

# covered breakdown
$cg = @($covered | Group-Object { $_.By } | Sort-Object Count -Descending)
$o.Add("## COVERED (reachable from Sources AND inside a Target closure): $($covered.Count)")
$o.Add("per Target (first Target that reaches the asset): " + (($cg | Select-Object -First 25 | ForEach-Object { "$($_.Name)=$($_.Count)" }) -join '  '))
if ($ShowCovered) {
    $o.Add("Type | Asset | Covered-by | Src")
    foreach ($c in ($covered | Sort-Object { $_.N.Type }, { $_.N.Rel })) { $o.Add("$($c.N.Type) | $($c.N.Rel) | $($c.By) | $($c.Src)") }
}
$o.Add("")
$unusedT = @($tList | Where-Object { -not $reach.ContainsKey($_) -and (Get-Node $_).Type -ne 'Script' } | ForEach-Object { $g2p[$_] })
if ($unusedT.Count) { $o.Add("## TARGETS NOT REACHED from any Source ($($unusedT.Count)) - fine if loaded by code, otherwise dead weight"); foreach ($u in ($unusedT | Select-Object -First 40)) { $o.Add("  $u") }; $o.Add("") }

# scripts
$specText = [string]::Join("`n", $spec)
$sMiss = @($scriptsUsed | Where-Object {
    $cls = [IO.Path]::GetFileNameWithoutExtension($_.Rel)
    -not ($specText -match [regex]::Escape($_.Guid.Substring(0,8))) -and -not ($specText -match ('\b' + [regex]::Escape($cls) + '\b'))
} | Sort-Object Rel)
$o.Add("## SCRIPTS reached by Sources and NOT named (class or guid prefix) in BUILD_SPEC: $($sMiss.Count) of $($scriptsUsed.Count)")
foreach ($s in ($sMiss | Select-Object -First 80)) { $o.Add("  $($s.Guid.Substring(0,8)) | $([IO.Path]::GetFileNameWithoutExtension($s.Rel)) | $($s.Rel)") }
if ($sMiss.Count -gt 80) { $o.Add("  ... +$($sMiss.Count - 80) more") }
$o.Add("")
if ($unres.Count) { $o.Add("## Unresolved guids reached (first 25; packages/builtin/missing)"); foreach ($u in $unres) { $o.Add("  $u") }; $o.Add("") }
$o.Add("## RESULT: MISSING=$($gaps.Count) (D=$(@($gaps | Where-Object { $_.Dir -eq 'D' }).Count), T=$(@($gaps | Where-Object { $_.Dir -eq 'T' }).Count)) | at-risk=$(@($covered | Where-Object { $_.Gate }).Count) | covered=$($covered.Count) | scripts-not-in-spec=$($sMiss.Count)")
$dir = Split-Path $OutFile -Parent; if ($dir) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
[IO.File]::WriteAllLines($OutFile, [string[]]$o, (New-Object Text.UTF8Encoding($true)))
Write-Output "check_binding_coverage: MISSING=$($gaps.Count) covered=$($covered.Count) targets=$($targetGuids.Count) unresolved_tokens=$(@($unresolvedTok | Select-Object -Unique).Count)"
Write-Output "by type: $(($byType | ForEach-Object { "$($_.Name)=$($_.Count)" }) -join ' ')"
Write-Output "report: $OutFile"
} catch {
    $msg = "check_binding_coverage ERROR: $($_.Exception.Message) at line $($_.InvocationInfo.ScriptLineNumber)"
    try { $d2 = Split-Path $OutFile -Parent; if ($d2) { New-Item -ItemType Directory -Force -Path $d2 | Out-Null }; [IO.File]::WriteAllText($OutFile, $msg) } catch {}
    Write-Output $msg
}
exit 0
