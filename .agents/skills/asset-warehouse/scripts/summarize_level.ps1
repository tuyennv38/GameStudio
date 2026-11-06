# Compact, token-friendly summary of a Unity YAML asset (.unity / .prefab / .asset / .controller / .anim).
# Prints the GameObject tree (transforms without default values), components with key fields, MonoBehaviour
# serialized fields (game parameters: speed, duration, force...), resolved asset references (@name) and
# local references (->ObjectName). The agent must use this instead of reading raw YAML.
#
# Examples:
#   summarize_level.ps1 -Path "<warehouse>\Assets\Scenes\Level1.unity" -OutFile "<out>\04_development\level_summary\Level1.txt"
#   summarize_level.ps1 -Path "...\Player.prefab" -Filter "Player|Hand" -Deps
param(
    [Parameter(Mandatory=$true)][string]$Path,
    [string]$Index = "",          # ASSET_INDEX.txt (auto-detected by walking up from -Path)
    [string]$Filter = "",         # regex on GameObject names: print only matching subtrees (and their ancestors)
    [int]$MaxDepth = 14,
    [int]$MaxValueLen = 100,
    [switch]$NoComponents,
    [switch]$NoFields,            # hide MonoBehaviour fields
    [switch]$Deps,                # append list of referenced assets (guid -> path)
    [string]$OutFile = ""
)
$ErrorActionPreference = "Stop"
$inv = [Globalization.CultureInfo]::InvariantCulture
if (-not (Test-Path -LiteralPath $Path)) { throw "Not found: $Path" }
$Path = (Resolve-Path -LiteralPath $Path).Path

# ---------- index ----------
if (-not $Index) {
    $d = Split-Path $Path -Parent
    while ($d -and -not (Test-Path (Join-Path $d 'ASSET_INDEX.txt'))) { $p = Split-Path $d -Parent; if ($p -eq $d) { $d = $null } else { $d = $p } }
    if ($d) { $Index = Join-Path $d 'ASSET_INDEX.txt' }
}
$guidMap = @{}; $prefabByName = @{}
if ($Index -and (Test-Path $Index)) {
    foreach ($l in [IO.File]::ReadAllLines($Index)) {
        $p = $l.Split('|'); if ($p.Count -lt 3) { continue }
        $g = $p[1].Trim(); $rel = $p[2].Trim(); $c = $p[0].Trim()
        $guidMap[$g] = @($c, $rel)
        if ($c -eq 'Prefab') { $prefabByName[[IO.Path]::GetFileNameWithoutExtension($rel).ToLowerInvariant()] = $rel }
    }
}
function Guid-Name([string]$g) {
    if ($guidMap.ContainsKey($g)) { return [IO.Path]::GetFileName($guidMap[$g][1]) }
    if ($g.StartsWith('0000000000000000')) { return 'builtin' }
    return 'guid:' + $g.Substring(0, 8)
}

# ---------- parse documents ----------
$lines = [IO.File]::ReadAllLines($Path)
$docs = New-Object System.Collections.Generic.List[object]
$hdr = [regex]'^--- !u!(\d+) &(-?\d+)( stripped)?'
for ($i = 0; $i -lt $lines.Length; $i++) {
    $m = $hdr.Match($lines[$i])
    if ($m.Success) {
        if ($docs.Count) { $docs[$docs.Count-1].End = $i - 1 }
        $type = if ($i + 1 -lt $lines.Length) { $lines[$i+1].TrimEnd(':') } else { '?' }
        $docs.Add([pscustomobject]@{ Cls=[int]$m.Groups[1].Value; Id=$m.Groups[2].Value; Stripped=$m.Groups[3].Success; Type=$type; Start=$i+2; End=$lines.Length-1; F=$null })
    }
}
$keyRe = [regex]'^  ([A-Za-z_][\w ]*?):(?: (.*))?$'
function Fields($doc) {
    if ($doc.F) { return $doc.F }
    $f = [ordered]@{}; $cur = $null
    for ($i = $doc.Start; $i -le $doc.End; $i++) {
        $l = $lines[$i]
        $m = $keyRe.Match($l)
        if ($m.Success -and -not $l.StartsWith('  - ')) {
            $cur = $m.Groups[1].Value
            $f[$cur] = [pscustomobject]@{ V = $m.Groups[2].Value; Sub = New-Object System.Collections.Generic.List[string] }
        } elseif ($cur -and $l.Length -gt 2) { $f[$cur].Sub.Add($l) }
    }
    $doc.F = $f; return $f
}
function FV($f, [string]$k) { if ($f.Contains($k)) { return $f[$k].V } return $null }
function FileId([string]$v) { if ($v -and $v -match 'fileID: (-?\d+)') { return $Matches[1] } return '0' }

$byId = @{}; foreach ($d in $docs) { $byId[$d.Id] = $d }
$goName = @{}; $goOfComp = @{}
foreach ($d in $docs) {
    if ($d.Cls -eq 1 -and -not $d.Stripped) {
        $f = Fields $d; $goName[$d.Id] = (FV $f 'm_Name')
        if ($f.Contains('m_Component')) { foreach ($s in $f['m_Component'].Sub) { $c = FileId $s; if ($c -ne '0') { $goOfComp[$c] = $d.Id } } }
    }
}
function Local-Name([string]$id) {
    if ($goName.ContainsKey($id)) { return $goName[$id] }
    if ($goOfComp.ContainsKey($id)) { $t = $byId[$id].Type; return $goName[$goOfComp[$id]] + $(if ($t -notin 'Transform','RectTransform') { '.' + $t } else { '' }) }
    if ($byId.ContainsKey($id)) { return $byId[$id].Type + '#' + $id }
    return '#' + $id
}

# ---------- value formatting ----------
function Num([string]$s) { $x = 0.0; if ([double]::TryParse($s, [Globalization.NumberStyles]::Float, $inv, [ref]$x)) { return [math]::Round($x, 3).ToString($inv) } return $s }
function Vec([string]$v) {
    $ms = [regex]::Matches($v, '\b([xyzwrgba]): (-?[\d.eE+-]+)')
    if ($ms.Count -eq 0) { return $v }
    '(' + (($ms | ForEach-Object { Num $_.Groups[2].Value }) -join ',') + ')'
}
function Ref-Replace([string]$t) {
    $t = [regex]::Replace($t, '\{fileID: -?\d+, guid: ([0-9a-f]{32}), type: \d+\}', { param($m) '@' + (Guid-Name $m.Groups[1].Value) })
    $t = [regex]::Replace($t, '\{fileID: 0\}', 'null')
    $t = [regex]::Replace($t, '\{fileID: (-?\d+)\}', { param($m) '->' + (Local-Name $m.Groups[1].Value) })
    return $t
}
function Cap([string]$s) { if ($s.Length -gt $MaxValueLen) { return $s.Substring(0, $MaxValueLen) + '...' } return $s }
function Fmt($entry) {
    $v = $entry.V.Trim()
    if ($v -match '^\{fileID: 0\}$') { return $null }
    if ($v -match '^\{fileID: ') { return Ref-Replace $v }
    if ($v -match '^\{[xyzwrgba]: ') { return Vec $v }
    if ($v -eq '' -and $entry.Sub.Count -gt 0) {
        $items = @($entry.Sub | Where-Object { $_ -match '^  - ' }).Count
        $body = ($entry.Sub | ForEach-Object { $_.Trim() }) -join ' '
        $body = Ref-Replace $body
        if ($items -gt 0) { return Cap ("[$items] " + $body) }
        return Cap ('{' + $body + '}')
    }
    if ($v -eq '[]' -or $v -eq '') { return $null }
    return Cap (Ref-Replace $v)
}
function Euler([string]$v) {
    $q = @{}; foreach ($m in [regex]::Matches($v, '([xyzw]): (-?[\d.eE+-]+)')) { $q[$m.Groups[1].Value] = [double]::Parse($m.Groups[2].Value, $inv) }
    if ($q.Count -lt 4) { return $null }
    $x=$q.x; $y=$q.y; $z=$q.z; $w=$q.w
    $sx = 2*($w*$x - $y*$z); if ($sx -gt 1) { $sx = 1 } elseif ($sx -lt -1) { $sx = -1 }
    $ex = [math]::Asin($sx); $ey = [math]::Atan2(2*($w*$y + $x*$z), 1 - 2*($x*$x + $y*$y)); $ez = [math]::Atan2(2*($w*$z + $x*$y), 1 - 2*($x*$x + $z*$z))
    $r = @($ex, $ey, $ez) | ForEach-Object { [math]::Round($_ * 180 / [math]::PI, 1) }
    if (($r | Where-Object { [math]::Abs($_) -gt 0.05 }).Count -eq 0) { return $null }
    '(' + (($r | ForEach-Object { $_.ToString($inv) }) -join ',') + ')'
}
$stdKeys = @('m_ObjectHideFlags','m_CorrespondingSourceObject','m_PrefabInstance','m_PrefabAsset','m_GameObject','m_Enabled','m_EditorHideFlags','m_Script','m_Name','m_EditorClassIdentifier','serializedVersion')
$builtinKeys = @{
    'SpriteRenderer' = @('m_Sprite','m_Color','m_SortingOrder','m_FlipX','m_FlipY','m_DrawMode','m_Size')
    'MeshFilter' = @('m_Mesh'); 'MeshRenderer' = @('m_Materials'); 'SkinnedMeshRenderer' = @('m_Mesh','m_Materials')
    'Animator' = @('m_Controller','m_Avatar'); 'Animation' = @('m_Animation','m_Animations')
    'Camera' = @('orthographic','orthographic size','field of view','m_ClearFlags','m_BackGroundColor','near clip plane','far clip plane')
    'Light' = @('m_Type','m_Color','m_Intensity')
    'Rigidbody' = @('m_Mass','m_UseGravity','m_IsKinematic','m_Drag'); 'Rigidbody2D' = @('m_BodyType','m_Mass','m_GravityScale','m_LinearDrag')
    'BoxCollider' = @('m_IsTrigger','m_Size','m_Center'); 'SphereCollider' = @('m_IsTrigger','m_Radius','m_Center'); 'CapsuleCollider' = @('m_IsTrigger','m_Radius','m_Height')
    'MeshCollider' = @('m_IsTrigger','m_Convex'); 'BoxCollider2D' = @('m_IsTrigger','m_Size','m_Offset'); 'CircleCollider2D' = @('m_IsTrigger','m_Radius','m_Offset')
    'PolygonCollider2D' = @('m_IsTrigger'); 'AudioSource' = @('m_audioClip','m_PlayOnAwake','Loop','m_Volume')
    'ParticleSystem' = @('lengthInSec','looping','playOnAwake','simulationSpeed'); 'Canvas' = @('m_RenderMode','m_SortingOrder')
    'LineRenderer' = @('m_Materials'); 'TrailRenderer' = @('m_Materials','m_Time'); 'SpriteMask' = @('m_Sprite')
}

# ---------- tree ----------
$tf = @{}           # transform id -> doc
$children = @{}     # parent transform/instance id -> list of child node ids
$instParent = @{}   # stripped transform id -> prefab instance id
$roots = New-Object System.Collections.Generic.List[string]
foreach ($d in $docs) {
    if ($d.Cls -in 4, 224) {
        $f = Fields $d
        if ($d.Stripped) { $instParent[$d.Id] = FileId (FV $f 'm_PrefabInstance'); continue }
        $tf[$d.Id] = $d
    }
}
function AddChild([string]$p, [string]$c) { if (-not $children.ContainsKey($p)) { $children[$p] = New-Object System.Collections.Generic.List[string] }; $children[$p].Add($c) }
function Owner([string]$tid) { if ($instParent.ContainsKey($tid)) { return 'PI' + $instParent[$tid] } return $tid }
foreach ($id in $tf.Keys) {
    $f = Fields $tf[$id]; $p = FileId (FV $f 'm_Father')
    if ($p -eq '0') { $roots.Add($id) } else { AddChild (Owner $p) $id }
}
foreach ($d in $docs) {
    if ($d.Cls -eq 1001) {
        $f = Fields $d; $p = '0'
        if ($f.Contains('m_Modification')) { foreach ($s in $f['m_Modification'].Sub) { if ($s -match '^\s+m_TransformParent: (.*)$') { $p = FileId $Matches[1]; break } } }
        if ($p -eq '0') { $roots.Add('PI' + $d.Id) } else { AddChild (Owner $p) ('PI' + $d.Id) }
    }
}
# order roots by SceneRoots if present, children by m_Children order
$sr = $docs | Where-Object { $_.Cls -eq 1660057539 } | Select-Object -First 1
if ($sr) {
    $f = Fields $sr; $order = @(); if ($f.Contains('m_Roots')) { $order = @($f['m_Roots'].Sub | ForEach-Object { Owner (FileId $_) }) }
    $rest = @($roots | Where-Object { $_ -notin $order })
    $roots = @($order | Where-Object { $_ -in $roots }) + $rest
}
function Ordered-Children([string]$id) {
    if (-not $children.ContainsKey($id)) { return @() }
    $list = $children[$id]
    if ($tf.ContainsKey($id)) {
        $f = Fields $tf[$id]
        if ($f.Contains('m_Children')) {
            $ord = @($f['m_Children'].Sub | ForEach-Object { Owner (FileId $_) })
            return @($ord | Where-Object { $list -contains $_ }) + @($list | Where-Object { $ord -notcontains $_ })
        }
    }
    return @($list)
}
function NodeName([string]$id) {
    if ($id.StartsWith('PI')) {
        $f = Fields $byId[$id.Substring(2)]; $n = $null
        if ($f.Contains('m_Modification')) {
            $s = $f['m_Modification'].Sub
            for ($i = 0; $i -lt $s.Count; $i++) { if ($s[$i] -match 'propertyPath: m_Name$' -and $i + 1 -lt $s.Count -and $s[$i+1] -match 'value: (.*)$') { $n = $Matches[1]; break } }
        }
        if (-not $n) { $n = Guid-Name (([regex]::Match((FV $f 'm_SourcePrefab'), 'guid: ([0-9a-f]{32})')).Groups[1].Value) }
        return $n
    }
    $g = FileId (FV (Fields $tf[$id]) 'm_GameObject'); if ($goName.ContainsKey($g)) { return $goName[$g] } return '?'
}
$keep = @{}
function Mark([string]$id) {
    $hit = ($Filter -eq '') -or ((NodeName $id) -match $Filter)
    $any = $false; foreach ($c in (Ordered-Children $id)) { if (Mark $c) { $any = $true } }
    if ($hit -or $any) { $keep[$id] = $hit; return $true } return $false
}
foreach ($r in $roots) { [void](Mark $r) }

$out = New-Object System.Collections.Generic.List[string]
$isSceneFile = $Path -match '\.unity$'
function Emit([string]$id, [int]$depth, [bool]$inHit) {
    if (-not $keep.ContainsKey($id) -and -not $inHit) { return }
    $hit = $inHit -or ($keep.ContainsKey($id) -and $keep[$id])
    $pad = '  ' * $depth
    if ($id.StartsWith('PI')) {
        $d = $byId[$id.Substring(2)]; $f = Fields $d
        $src = ([regex]::Match((FV $f 'm_SourcePrefab'), 'guid: ([0-9a-f]{32})')).Groups[1].Value
        $mods = New-Object System.Collections.Generic.List[string]
        if ($f.Contains('m_Modification')) {
            $s = $f['m_Modification'].Sub
            for ($i = 0; $i -lt $s.Count; $i++) {
                if ($s[$i] -match 'propertyPath: (.+)$') {
                    $pp = $Matches[1]; $val = ''
                    if ($i + 1 -lt $s.Count -and $s[$i+1] -match 'value: ?(.*)$') { $val = $Matches[1] }
                    if ($i + 2 -lt $s.Count -and $s[$i+2] -match 'objectReference: (\{.*guid.*\})') { $val = Ref-Replace $Matches[1] }
                    if ($pp -match '^(m_Name|m_RootOrder|m_LocalEulerAnglesHint\.|m_AnchorMin\.|m_AnchorMax\.)$') { continue }
                    if ($pp -match '^m_LocalRotation\.') { continue }
                    $mods.Add("$pp=$(Num $val)")
                }
            }
        }
        $line = "$pad$(NodeName $id)  [PrefabInstance @$(Guid-Name $src)]"
        if ($mods.Count) { $line += ' ' + (Cap (($mods | Select-Object -First 12) -join ' ')) }
        $out.Add($line)
    } else {
        $f = Fields $tf[$id]; $g = FileId (FV $f 'm_GameObject')
        $name = NodeName $id; $parts = @($pad + $name)
        $gf = if ($byId.ContainsKey($g)) { Fields $byId[$g] } else { $null }
        if ($gf -and (FV $gf 'm_IsActive') -eq '0') { $parts += '[off]' }
        $pos = Vec (FV $f 'm_LocalPosition'); if ($pos -and $pos -ne '(0,0,0)') { $parts += "pos$pos" }
        $rot = Euler (FV $f 'm_LocalRotation'); if ($rot) { $parts += "rot$rot" }
        $scl = Vec (FV $f 'm_LocalScale'); if ($scl -and $scl -ne '(1,1,1)') { $parts += "scl$scl" }
        if ($tf[$id].Cls -eq 224) {
            $parts += "anchor$(Vec (FV $f 'm_AnchorMin'))-$(Vec (FV $f 'm_AnchorMax'))"
            $ap = Vec (FV $f 'm_AnchoredPosition'); if ($ap -ne '(0,0)') { $parts += "apos$ap" }
            $parts += "size$(Vec (FV $f 'm_SizeDelta'))"
        }
        if ($isSceneFile -and $prefabByName.ContainsKey($name.ToLowerInvariant())) { $parts += "~prefab:$($prefabByName[$name.ToLowerInvariant()])" }
        $out.Add(($parts -join ' '))
        if (-not $NoComponents -and $gf -and $gf.Contains('m_Component')) {
            foreach ($s in $gf['m_Component'].Sub) {
                $cid = FileId $s; if (-not $byId.ContainsKey($cid)) { continue }
                $cd = $byId[$cid]; if ($cd.Cls -in 4, 224) { continue }
                $cf = Fields $cd; $bits = @()
                if ($cd.Cls -eq 114) {
                    $sg = ([regex]::Match((FV $cf 'm_Script'), 'guid: ([0-9a-f]{32})')).Groups[1].Value
                    $label = if ($sg) { ([IO.Path]::GetFileNameWithoutExtension((Guid-Name $sg))) } else { 'MonoBehaviour' }
                    if ((FV $cf 'm_Enabled') -eq '0') { $label += '(off)' }
                    if (-not $NoFields) { foreach ($k in $cf.Keys) { if ($k -in $stdKeys) { continue }; $v = Fmt $cf[$k]; if ($null -ne $v) { $bits += "$k=$v" } } }
                } else {
                    $label = $cd.Type
                    if ($builtinKeys.ContainsKey($cd.Type)) { foreach ($k in $builtinKeys[$cd.Type]) { if ($cf.Contains($k)) { $v = Fmt $cf[$k]; if ($null -ne $v) { $bits += "$($k -replace '^m_','')=$v" } } } }
                }
                $out.Add("$pad  + $label" + $(if ($bits.Count) { ' ' + ($bits -join ' ') } else { '' }))
            }
        }
    }
    if ($depth -ge $MaxDepth) { if ((Ordered-Children $id).Count) { $out.Add("$pad  ... (MaxDepth)") }; return }
    foreach ($c in (Ordered-Children $id)) { Emit $c ($depth + 1) $hit }
}
foreach ($r in $roots) { Emit $r 0 $false }

# Files without GameObjects (.asset ScriptableObject, .controller, .anim, .mat): list documents with scalar fields
if ($tf.Count -eq 0 -and $roots.Count -eq 0) {
    foreach ($d in $docs) {
        $f = Fields $d; $label = $d.Type
        if ($d.Cls -eq 114) { $sg = ([regex]::Match((FV $f 'm_Script'), 'guid: ([0-9a-f]{32})')).Groups[1].Value; if ($sg) { $label = [IO.Path]::GetFileNameWithoutExtension((Guid-Name $sg)) } }
        $bits = @(); $n = FV $f 'm_Name'; if ($n) { $bits += "'$n'" }
        foreach ($k in $f.Keys) {
            if ($k -in $stdKeys) { continue }
            if ($k -match 'Curves$|^m_Events$|^m_ClipBindingConstant$' -and $f[$k].Sub.Count) { $bits += "$k=[$(@($f[$k].Sub | Where-Object { $_ -match '^  - ' }).Count)]"; continue }
            $v = Fmt $f[$k]; if ($null -ne $v) { $bits += "$k=$v" }
            if ($bits.Count -ge 14) { $bits += '...'; break }
        }
        $out.Add("$label " + ($bits -join ' '))
    }
}

# ---------- header + deps ----------
$gos = @($docs | Where-Object { $_.Cls -eq 1 }).Count
$mbs = @($docs | Where-Object { $_.Cls -eq 114 }).Count
$pis = @($docs | Where-Object { $_.Cls -eq 1001 }).Count
$head = @("# $([IO.Path]::GetFileName($Path)) | GameObjects=$gos MonoBehaviours=$mbs PrefabInstances=$pis | lines shown=$($out.Count)$(if ($Filter) { " | filter=$Filter" })",
          "# legend: pos/rot/scl local (defaults hidden) | [off]=inactive | + Component field=value | @asset | ->local object | ~prefab: same-name prefab in warehouse")
if ($Deps) {
    $all = [regex]::Matches([IO.File]::ReadAllText($Path), 'guid: ([0-9a-f]{32})') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
    $out.Add(''); $out.Add("# Dependencies (direct, $(@($all).Count) guids)")
    foreach ($g in $all) {
        if ($guidMap.ContainsKey($g)) { $out.Add("  $($guidMap[$g][0]) | $g | $($guidMap[$g][1])") }
        elseif (-not $g.StartsWith('0000000000000000')) { $out.Add("  ? | $g | (not in index: shader/plugin/package)") }
    }
}
$result = $head + $out
if ($OutFile) {
    $dir = Split-Path $OutFile -Parent; if ($dir) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
    [IO.File]::WriteAllLines($OutFile, [string[]]$result, (New-Object Text.UTF8Encoding($false)))
    Write-Host $head[0]
    Write-Host "Saved: $OutFile ($($result.Count) lines). Read it in chunks if large."
} else { $result | ForEach-Object { Write-Output $_ } }
