#requires -Version 7.4
[CmdletBinding()]
param(
    [string]$OutputDirectory,
    [string]$NodePath = (Get-Command node.exe -ErrorAction SilentlyContinue).Source,
    [switch]$Bundle,
    [switch]$WithSync,
    [string]$SyncCache,
    [string]$MakeNSIS
)
$ErrorActionPreference = 'Stop'
$src = $PSScriptRoot
$version = ([xml][IO.File]::ReadAllText("$src/packaging/desktop.xml")).Project.PropertyGroup.Version
if (!$IsWindows -or [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture -ne 'X64') { throw '请使用 64 位 Windows 和 x64 PowerShell。' }
if (!$OutputDirectory) { $OutputDirectory = Join-Path $src ('out/'+(Get-Date -Format 'yyyyMMdd-HHmmss')) }
$out = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $out) { throw "为避免覆盖已有文件，请指定一个尚未创建的目录。$out" }
if (!$NodePath -or !(Test-Path -LiteralPath $NodePath -PathType Leaf)) { throw '请通过 -NodePath 指定 Node.js 24 x64 的 node.exe。' }
$NodePath = (Resolve-Path -LiteralPath $NodePath).Path
$node = & $NodePath -p "process.arch + '-' + process.versions.node"
if ($LASTEXITCODE -or $node -notmatch '^x64-24\.') { throw "需要 x64 Node.js 24，当前为 $node" }
$dotnet = (Get-Command dotnet.exe).Source
$fx = Split-Path -Parent $dotnet
$runtime = (Get-ChildItem "$fx/shared/Microsoft.WindowsDesktop.App" -Directory |
    Where-Object { $_.Name -match '^11\.0\.\d+$' -and
        (Test-Path "$fx/shared/Microsoft.NETCore.App/$($_.Name)") -and
        (Test-Path "$fx/host/fxr/$($_.Name)/hostfxr.dll") } |
    Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1).Name
if (!$runtime) { throw '找不到 .NET 11 x64 桌面运行库。请安装 .NET 11 SDK。' }
if ($MakeNSIS) { $MakeNSIS = (Resolve-Path -LiteralPath $MakeNSIS).Path; $Bundle=$true }
if ($Bundle -and $node -ne 'x64-24.14.0') { throw '正式打包需要 Node.js v24.14.0 x64 和对应的许可文件。' }
$sha=''
if ((Test-Path -LiteralPath "$src/.git") -and (Get-Command git.exe -ErrorAction SilentlyContinue)) {
    $sha = & git -C $src rev-parse --verify --quiet HEAD
    if ($LASTEXITCODE -or (git -C $src status --porcelain)) { $sha='' }
}
$work="$out/build"
$app="$out/app"
function Ensure-Directory([string]$Path) { [void][IO.Directory]::CreateDirectory($Path) }
function Stage-File([string]$Relative,[string]$To=$app) {
    $destination = Join-Path $To $Relative
    Ensure-Directory (Split-Path -Parent $destination)
    Copy-Item -LiteralPath (Join-Path $src $Relative) -Destination $destination
}
Ensure-Directory "$work/native"
Ensure-Directory "$app/engine/js"
Write-Host '1/4  编译模拟引擎'
$before=@{}
Push-Location -LiteralPath "$src/engine/source"
try {
    foreach ($k in 'GOOS','GOARCH','CGO_ENABLED','GOWORK') { $before[$k]=[Environment]::GetEnvironmentVariable($k,'Process') }
    $env:GOOS='windows'; $env:GOARCH='amd64'; $env:CGO_ENABLED='0'; $env:GOWORK='off'
    go build -mod=readonly -buildvcs=false -trimpath -ldflags '-s -w' -o "$app/engine/gcsim.exe" ./cmd/gcsim
    if ($LASTEXITCODE) { throw 'Go 编译失败。' }
} finally {
    foreach ($k in $before.Keys) { [Environment]::SetEnvironmentVariable($k,$before[$k],'Process') }
    Pop-Location
}
Write-Host '2/4  编译桌面工作台'
foreach ($file in Get-ChildItem -LiteralPath "$src/native" -File | Where-Object Extension -in '.cs','.xaml','.manifest','.json') {
    Stage-File "native/$($file.Name)" $work
}
foreach ($file in 'engine/source/pkg/blueprint/signals.json','engine/source/internal/template/polearm/low_dash.json','examples/全量节点/蓝图索引.json','examples/06/original.element-set.json','genshin排轴.ico') {
    Stage-File $file $work
}
foreach ($file in Get-ChildItem -LiteralPath "$src/docs/使用" -Filter '*.md' -File) { Stage-File "docs/使用/$($file.Name)" $work }
Copy-Item -LiteralPath "$src/packaging/desktop.xml" -Destination "$work/native/Rotation.csproj"
& $dotnet publish "$work/native/Rotation.csproj" -c Release --nologo --self-contained false -v:q -o $app
if ($LASTEXITCODE) { throw '桌面编译失败。' }
Write-Host "3/4  准备运行库与示例   .NET $runtime   Node $node"
foreach ($file in 'showcase.cjs','account.py','mobile.py','verify.html','artifact-names.json','requirements.txt') {
    Stage-File "sync/$file"
}
foreach ($folder in 'core','docs','mcp','examples','third_party') {
    foreach ($file in Get-ChildItem -LiteralPath "$src/$folder" -Recurse -File) {
        $key=[IO.Path]::GetRelativePath($src,$file.FullName).Replace('\','/')
        if ($key -match '^(core/[^/]+\.(c?js|json|txt)|mcp/(README\.md|server\.cjs|client-config\.example\.json)|docs/.+\.(md|png|csv)|examples/.+\.(md|json|csv|html)|examples/7\.4/启玄-7\.4-V2\.zip|third_party/[^/]+\.(txt|json))$') {
            Stage-File $key
        }
    }
}
foreach ($file in 'LICENSE.txt','README.md','engine/LICENSE','engine/LICENSE-MIT','engine/js/LICENSE','使用说明.txt') { Stage-File $file }
Copy-Item -LiteralPath $NodePath -Destination "$app/engine/js/node.exe"
foreach ($folder in 'host/fxr','shared/Microsoft.NETCore.App','shared/Microsoft.WindowsDesktop.App') {
    Ensure-Directory "$app/runtime/$folder"
    Copy-Item -LiteralPath "$fx/$folder/$runtime" -Destination "$app/runtime/$folder/$runtime" -Recurse
}
foreach ($file in 'LICENSE.txt','ThirdPartyNotices.txt') { Copy-Item -LiteralPath "$fx/$file" -Destination "$app/runtime" }
$manifest=Get-Content -LiteralPath "$src/third_party/components.json" -Raw | ConvertFrom-Json -Depth 16
if ($Bundle -or $WithSync) {
    Write-Host '准备角色同步组件并核对 SHA256'
    & "$src/packaging/sync-runtime.ps1" -App $app -Work $work -Cache $SyncCache -Manifest $manifest
}
foreach ($entry in $manifest.items) {
    if ($entry.name -eq '.NET Desktop') {
        $entry.version = $runtime
        $entry.location = "runtime/shared/Microsoft.WindowsDesktop.App/$runtime/PresentationFramework.dll"
        $entry.upstream = "https://github.com/dotnet/wpf/tree/v$runtime"
    }
    if ($entry.name -eq 'Node.js') { $entry.version=$node.Substring(4) }
}
[IO.File]::WriteAllText("$app/third_party/components.json",($manifest | ConvertTo-Json -Depth 16))
Write-Host '4/4  构建离线手册并复放随包方案'
Push-Location -LiteralPath $work
try {
    & $dotnet "$app/原神排轴.dll" --build-manual-index
    if ($LASTEXITCODE) { throw '手册索引不完整。' }
    Copy-Item -LiteralPath "$work/handbook.zh-CN.br" -Destination "$app/core"
    $mode=if ($Bundle) { '--build-library' } else { '--build-examples' }
    & $dotnet "$app/原神排轴.dll" $mode
    if ($LASTEXITCODE) { throw '生成随包数据失败。' }
    Copy-Item -Path "$work/content/*" -Destination "$app/examples/08" -Force
} finally { Pop-Location }
if (!$Bundle) {
    [IO.File]::WriteAllText("$app/portable.flag","Data")
    Write-Output "$app/原神排轴.exe"
    return
}
& "$src/packaging/bundle.ps1" -Root $src -Output $out -Revision $sha -Runtime $runtime -Version $version -Compiler $MakeNSIS
