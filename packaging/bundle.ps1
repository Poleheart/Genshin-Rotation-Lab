# Called by build.ps1 for an isolated release output.
param([string]$Root,[string]$Output,[string]$Revision,[string]$Runtime,[string]$Version,[string]$Compiler)
$ErrorActionPreference='Stop'
$app=Join-Path $Output 'app'
$work=[IO.Path]::GetFullPath((Join-Path $Output 'build'))
$dist=Join-Path $Output 'artifacts'
[void](New-Item -ItemType Directory -Path $dist)
$stem="Genshin-Rotation-Lab-v$Version-win-x64"
$zip=Join-Path $dist "$stem-portable.zip"
$setup=Join-Path $dist "$stem-setup.exe"
function Write-TextEntry($Archive,[string]$Name,[string]$Text) {
    $stream=$Archive.CreateEntry($Name).Open()
    try { $stream.Write([Text.Encoding]::UTF8.GetBytes($Text)) } finally { $stream.Dispose() }
}
function Add-PackageFile($Archive,[string]$File,[string]$Name) {
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($Archive,$File,$Name,[IO.Compression.CompressionLevel]::Optimal)
}
function Hash-File([string]$Path) { (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() }
# The modified simulator and its corresponding source travel together.
$archive=[IO.Compression.ZipFile]::Open("$app/engine/source.zip",'Create')
try {
    foreach ($file in Get-ChildItem -LiteralPath "$Root/engine/source" -File -Recurse | Sort-Object FullName) {
        $name=[IO.Path]::GetRelativePath("$Root/engine",$file.FullName).Replace('\','/')
        if ($name -match '(^|/)(\.git|testdata|tests|testhelper|obj|bin)(/|$)|_test\.go$' -or
            $name -notmatch '(\.(go|yml|textproto|json)|/go\.(mod|sum)|/LICENSE(-MIT)?)$') {throw "需要确认源码归档条目 $name"}
        Add-PackageFile $archive $file.FullName $name
    }
    Add-PackageFile $archive "$Root/docs/开发/构建与复测.md" 'BUILD.md'
} finally { $archive.Dispose() }
$rows=foreach ($file in Get-ChildItem -LiteralPath $app -Recurse -Force -File | Sort-Object FullName) {
    $name=[IO.Path]::GetRelativePath($app,$file.FullName).Replace('\','/')
    if ($name -match '(^|/)(\.git|\.vs|Data|roster|tests?|settings|\.env|__pycache__)(/|$)|\.(slnx?|vcxproj|csproj|ps1|pdb|user|log)$|(^|/)(preferences|workspace|recent-plans|\d{9,10})\.json$' -or
        $name.IndexOfAny([char[]]'$"') -ge 0) { throw "发行包存在不应分发的文件 $name" }
    [ordered]@{path=$name;bytes=$file.Length;sha256=(Hash-File $file.FullName)}
}
$info=[ordered]@{
    format='genshin-rotation/distribution';version=1;release=$Version;commit=$Revision;target='win-x64'
    runtime=$Runtime;entry='原神排轴.exe';catalog='examples/08/all-mods.zip';components='third_party/components.json'
    capabilities=@('source-v2','blueprint-ir-v1','rules-v1','elements-v1','release-proof-v1','interactive-v1','encounter-v1','interactive-replay-v1','workbench-commands-v1','sample-comparison-v1','evidence-v1')
    files=@($rows)
}
[IO.File]::WriteAllText("$app/RELEASE.json",($info|ConvertTo-Json -Depth 6))
Write-Host "打包便携版  $($rows.Count) 个文件"
$archive=[IO.Compression.ZipFile]::Open($zip,'Create')
try {
    $prefix='Genshin-Rotation-Lab/'
    foreach ($r in $rows) { Add-PackageFile $archive (Join-Path $app $r.path) ($prefix+$r.path) }
    $marker='Data'
    $info.files+=@([ordered]@{path='portable.flag';bytes=$marker.Length;sha256=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($marker))).ToLowerInvariant()})
    Write-TextEntry $archive ($prefix+'portable.flag') $marker
    Write-TextEntry $archive ($prefix+'RELEASE.json') ($info|ConvertTo-Json -Depth 6)
} finally { $archive.Dispose() }
if ($Compiler) {
    # Compile an exact list of installed files. Empty directories alone are removed.
    $layout=foreach ($r in $rows) { 'Delete "$INSTDIR\'+$r.path.Replace('/','\')+'"' }
    $layout+='Delete "$INSTDIR\RELEASE.json"'
    foreach ($dir in Get-ChildItem -LiteralPath $app -Directory -Recurse | Sort-Object { $_.FullName.Length } -Descending) {
        $layout+='RMDir "$INSTDIR\'+[IO.Path]::GetRelativePath($app,$dir.FullName)+'"'
    }
    [IO.File]::WriteAllLines("$work/files.nsh",[string[]]$layout,[Text.UTF8Encoding]::new($true))
    $size=[int][Math]::Ceiling((($rows.bytes|Measure-Object -Sum).Sum+(Get-Item "$app/RELEASE.json").Length)/1KB)
    Write-Host '生成中文安装器'
    & $Compiler /V2 /INPUTCHARSET UTF8 "/DAPPDIR=$app" "/DROOT=$Root" "/DOUTFILE=$setup" "/DLIST=$work\files.nsh" "/DAPPVERSION=$Version" "/DSIZEKB=$size" "$Root/packaging/setup.nsi"
    if ($LASTEXITCODE -or !(Test-Path -LiteralPath $setup)) {throw '创建安装器失败。'}
}
$lines=foreach ($file in Get-ChildItem -LiteralPath $dist -File | Sort-Object Name) { (Hash-File $file.FullName)+'  '+$file.Name }
[IO.File]::WriteAllLines("$dist/SHA256SUMS.txt",[string[]]$lines,[Text.UTF8Encoding]::new($false))
Write-Output $dist
