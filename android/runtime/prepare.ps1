#requires -Version 7.2
[CmdletBinding()]
param([switch]$ScriptsOnly, [string]$Ndk)
$ErrorActionPreference = 'Stop'
$root = (Get-Item -LiteralPath "$PSScriptRoot/../..").FullName
$out = Join-Path $root 'android/out'
$runtime = Join-Path $out 'runtime'
$source = Join-Path $root 'engine/source'
$tools = Join-Path $out 'engine-tools'

function Find-RotationNdk {
    if ($Ndk) {
        $choices = @($Ndk)
    } else {
        $choices = @($env:ANDROID_NDK_HOME, $env:ANDROID_NDK_ROOT)
        foreach ($sdkPath in $env:ANDROID_HOME,$env:ANDROID_SDK_ROOT,"$env:LOCALAPPDATA/Android/Sdk") {
            if ($sdkPath -and (Test-Path -LiteralPath "$sdkPath/ndk")) {
                $choices += @(Get-ChildItem -LiteralPath "$sdkPath/ndk" -Directory | Sort-Object Name -Descending | ForEach-Object FullName)
            }
        }
        $unity = "$env:ProgramFiles/Unity/Hub/Editor"
        if (Test-Path -LiteralPath $unity) {
            $choices += @(Get-ChildItem -LiteralPath $unity -Directory | Sort-Object Name -Descending |
                ForEach-Object { Join-Path $_.FullName 'Editor/Data/PlaybackEngines/AndroidPlayer/NDK' })
        }
    }
    foreach ($choice in $choices) {
        if (!$choice) { continue }
        $compiler = "$choice/toolchains/llvm/prebuilt/windows-x86_64/bin/clang.exe"
        if (Test-Path -LiteralPath $compiler) { return (Get-Item -LiteralPath $compiler).FullName }
    }
    throw 'Set ANDROID_NDK_HOME to a locally installed Android NDK for the x86_64 build.'
}

function Initialize-RotationCompiler {
    # Only a build dependency. The verified package is cached outside the APK.
    $archive = Join-Path $tools 'esbuild-0.25.11.tgz'
    $exe = Join-Path $tools 'package/esbuild.exe'
    $digest = 'BFB5D74D47FE94EF99FF7541F97F844C8979BD70C8255D796C2E74BBB3EB99F9'
    if ((Test-Path -LiteralPath $exe) -and (Get-FileHash -LiteralPath $exe).Hash -eq $digest) { return }
    [IO.Directory]::CreateDirectory($tools) | Out-Null
    if (!(Test-Path -LiteralPath $archive)) {
        Invoke-WebRequest -Uri 'https://registry.npmjs.org/@esbuild/win32-x64/-/win32-x64-0.25.11.tgz' -OutFile $archive -TimeoutSec 120
    }
    $actual = [Convert]::ToBase64String([Security.Cryptography.SHA512]::HashData([IO.File]::ReadAllBytes($archive)))
    if ($actual -cne 'D7Hpz6A2L4hzsRpPaCYkQnGOotdUpDzSGRIv9I+1ITdHROSFUWW95ZPZWQmGka1Fg7W3zFJowyn9WGwMJ0+KPA==') {
        throw "esbuild package failed integrity verification. Check $archive"
    }
    & tar -xf $archive -C $tools package/esbuild.exe
    if ($LASTEXITCODE -ne 0 -or (Get-FileHash -LiteralPath $exe).Hash -ne $digest) {
        throw 'Invalid local esbuild executable.'
    }
}

function Build-RotationRunner([string]$Os, [string]$Arch, [string]$OutputPath, [string[]]$Files, [string]$Compiler) {
    [IO.Directory]::CreateDirectory((Split-Path $OutputPath -Parent)) | Out-Null
    $previous = @($env:GOOS, $env:GOARCH, $env:CGO_ENABLED, $env:CC)
    try {
        $env:GOOS = $Os
        $env:GOARCH = $Arch
        $env:CGO_ENABLED = '0'
        $flags = '-s -w'
        $compileOptions = @()
        if ($Compiler) {
            $env:CGO_ENABLED = '1'
            $env:CC = '"' + $Compiler + '" --target=x86_64-linux-android26'
            $flags += ' -extldflags=-Wl,-z,max-page-size=16384'
        } elseif ($Os -eq 'android') {
            $flags += ' -R 16384'
            # The x86_64 engine rounds products before subtraction. On ARM64
            # implicit fused operations can leave a nonzero first residual in
            # inlined StreamStats.Add(damage * time), making a one-sample SD
            # infinite. Go 1.27's -y matches no sites for implicit FMA.
            if ($Arch -eq 'arm64') { $compileOptions += '-gcflags=all=-d=fmahash=-y' }
        }
        & go -C $source build -mod=readonly -buildvcs=false -trimpath @compileOptions -ldflags $flags -o $OutputPath @Files
        if ($LASTEXITCODE -ne 0) { throw "Go build failed for $Os/$Arch" }
    } finally {
        $env:GOOS, $env:GOARCH, $env:CGO_ENABLED, $env:CC = $previous
    }
}

Initialize-RotationCompiler
& node "$PSScriptRoot/bundle.cjs"
if ($LASTEXITCODE -ne 0) { throw 'Could not assemble offline core.' }
if (!$ScriptsOnly) {
    # Explicit files only. Excludes the desktop web server and update commands.
    $stage = Join-Path $out 'goentry'
    [IO.Directory]::CreateDirectory($stage) | Out-Null
    $files = foreach ($item in "$PSScriptRoot/runner.go","$PSScriptRoot/live.go","$source/cmd/gcsim/lab_eval.go",
            "$source/cmd/gcsim/lab_debug.go","$source/cmd/gcsim/lab_rules.go","$source/cmd/gcsim/lab_live.go",
            "$source/cmd/gcsim/lab_live_detail.go","$source/cmd/gcsim/lab_encounter.go") {
        (Copy-Item -LiteralPath $item -Destination $stage -Force -PassThru).FullName
    }
}
if (!$ScriptsOnly) {
    $clang = Find-RotationNdk
    Build-RotationRunner 'android' 'arm64' "$runtime/lib/arm64-v8a/librotation.so" $files
    Build-RotationRunner 'android' 'amd64' "$runtime/lib/x86_64/librotation.so" $files $clang
}
if (Test-Path -LiteralPath "$PSScriptRoot/../assets-list.ps1") {
    & "$PSScriptRoot/../assets-list.ps1"
}
