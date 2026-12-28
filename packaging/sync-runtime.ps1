# Pinned Windows x64 embedded Python and pure/Windows wheels for the two import dialogs.
# Never copy a working interpreter, user site-packages, pip configuration or account files.
param([string]$App,[string]$Work,[string]$Cache,[object]$Manifest)
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$packages=Get-Content -Raw -LiteralPath "$PSScriptRoot/sync-lock.json" | ConvertFrom-Json
$target=Join-Path $App 'sync/runtime'
$store=Join-Path $Work 'sync-archives'
[void][IO.Directory]::CreateDirectory($store)
if ($Cache) { $Cache=[IO.Path]::GetFullPath($Cache) }
if (Test-Path -LiteralPath $target) { throw "请在全新的输出目录中创建同步组件。" }
[void][IO.Directory]::CreateDirectory($target)
$notices=@()
foreach ($pkg in $packages) {
    $uri=[uri]$pkg.url
    $file=$uri.Segments[-1]
    $base=$pkg.name -eq 'CPython'
    if ($uri.Scheme -ne 'https' -or $file -notmatch '^[a-zA-Z0-9_.-]+\.(zip|whl)$' -or
        ($base -and $uri.Host -ne 'www.python.org') -or (!$base -and $uri.Host -ne 'files.pythonhosted.org')) {
        throw "同步组件来源无效 $file"
    }
    $path=Join-Path $store $file
    if ($Cache -and (Test-Path -LiteralPath (Join-Path $Cache $file) -PathType Leaf)) {
        Copy-Item -LiteralPath (Join-Path $Cache $file) -Destination $path
    } else {
        Invoke-WebRequest -Uri $uri -OutFile $path -TimeoutSec 120 -MaximumRetryCount 2 -RetryIntervalSec 2
    }
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $pkg.sha256) {
        throw "同步组件 SHA256 不符，停止打包。$file"
    }
    $archive=[IO.Compression.ZipFile]::OpenRead($path)
    $location=''; $texts=@()
    try {
        foreach ($entry in $archive.Entries) {
            $name=$entry.FullName
            if (!$entry.Name -or $name -match '(^|/)(tests?|__pycache__)(/|$)|/(_testcapi\..*\.pyd)$') { continue }
            if ($name -match '(^|/)\.\.?(/|$)|[\\:"$]|^/|\.data/|\.pth$') { throw "不支持的同步组件文件 $name" }
            $dest=Join-Path $target $name
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$dest)
            if ($name -match '(^|/)(LICENSE|LICENCE|NOTICE|COPYING|COPYRIGHT)(\.\w+)?$') {
                $texts+=$name+"`n`n"+[IO.File]::ReadAllText($dest)
            }
            if ($name -match '\.dist-info/METADATA$') { $location=$name }
        }
    } finally { $archive.Dispose() }
    if ($base) { $location='python.exe' }
    if (!$location) { throw "缺少组件说明 $file" }
    if (!$texts.Count) {
        $license=[regex]::Match([IO.File]::ReadAllText((Join-Path $target $location)),'(?m)^License: .*(?:\r?\n[ \t].*)*')
        if (!$license.Success) { throw "未找到同步组件许可 $file" }
        $texts+=$license.Value
    }
    if ($base) { $texts+=[IO.File]::ReadAllText("$App/third_party/sync-binaries.txt") }
    $notices+=[ordered]@{name=$pkg.name;text=($texts -join "`n`n")}
    $upstream=if ($base) { $pkg.url } else { "https://pypi.org/project/$($pkg.name)/$($pkg.version)/" }
    $Manifest.items+=@([ordered]@{
        group='角色同步';name=$pkg.name;version=$pkg.version;use='米游社扫码与安卓角色详情导入'
        change='使用上游发行文件，省略测试目录';location="sync/runtime/$location"
        source='packaging/sync-lock.json';upstream=$upstream;texts=@("sync:"+$pkg.name);note=''
    })
}
$info=[ordered]@{format='genshin-rotation/sync-notices';version=1;items=$notices}
[IO.File]::WriteAllText("$App/third_party/sync-notices.json",($info|ConvertTo-Json -Depth 5))
$Manifest.runtimeFiles=@(Get-ChildItem -LiteralPath $target -Recurse -File |
    Where-Object Extension -in '.exe','.dll','.pyd','.zip' | Sort-Object FullName |
    ForEach-Object { [IO.Path]::GetRelativePath($App,$_.FullName).Replace('\','/') })
& "$target/python.exe" -I -B -c "import genshin, aiohttp, qrcode, rsa, yarl; from PIL import Image; qrcode.make('offline').get_image().load()"
if ($LASTEXITCODE) { throw '角色同步组件离线检查失败。' }
