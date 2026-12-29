# Only these assets can enter or pass verification of an APK. Examples always
# come directly from the source list, never from previous runs in out/runtime.
$root = Split-Path -Parent $PSScriptRoot
$assets = [ordered]@{}
# Read the same star and upgrade tables as the desktop optimizer, including older plans without rarity.
$assets.Add('assets/artifact-values.json', (Join-Path $root '../core/artifact-values.json'))
foreach ($name in 'controller.js','index.html') {
    $assets.Add("assets/$name", (Join-Path $root "assets/$name"))
}
foreach ($name in 'rotation-core.js','licenses/app.txt','licenses/engine.txt','licenses/go.txt','licenses/inventory.txt','licenses/mit.txt') {
    $assets.Add("assets/$name", (Join-Path $root "out/runtime/assets/$name"))
}
$examples = & "$root/assets-list.ps1" -ListOnly
foreach ($item in $examples.GetEnumerator()) {
    $assets.Add("assets/$($item.Key)", $item.Value)
}
# Only include the fixed reference list. A clean checkout without a cache
# still builds its readable text-only fallback; reject a partial/mixed pack.
$art = Join-Path $root 'out/artbuild/incoming'
$index = Join-Path $root 'art/catalog.tsv'
$assets.Add('assets/licenses/icons.txt', (Join-Path $root 'art/notice.txt'))
if (Test-Path -LiteralPath $art -PathType Container) {
    $assets.Add('assets/art/catalog.tsv', $index)
    $keys = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $hashes = @{}
    foreach ($row in [IO.File]::ReadLines($index)) {
        $pieces = $row.Split([char]9)
        $key, $name, $hash = $pieces
        if ($pieces.Count -ne 3 -or $key -cnotmatch '^(?:[pew]/[a-z0-9]+|r/[a-z0-9]+/[0-4]|t/[a-z0-9]+/(attack|skill|burst))$' -or
            $name -cnotmatch '^[A-Za-z0-9_-]{1,110}$' -or $hash -cnotmatch '^[a-f0-9]{64}$' -or !$keys.Add($key)) { throw 'Invalid art index' }
        if ($hashes.ContainsKey($name)) {
            if ($hashes[$name] -cne $hash) { throw "Conflicting art hashes: $name" }
            continue
        }
        $hashes[$name]=$hash
        $file = Join-Path $art "$name.png"
        if (!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-FileHash -LiteralPath $file).Hash -ne $hash) {
            throw "Missing or changed icon: $name. Run python android/tooling/prepare_art.py --fetch to check the reference pack."
        }
        $assets.Add("assets/art/$name.png", $file)
    }
} else {
    Write-Warning 'No local art cache. Building the offline text fallback. See android/art/README.md.'
}
return $assets
