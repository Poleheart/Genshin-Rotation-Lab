#requires -Version 7.2
# Independently inspect the APK that will actually be installed.
[CmdletBinding()]
param(
    [string]$Apk = "$PSScriptRoot/../out/RotationLab-test.apk",
    [string]$Sdk,
    [string]$Jdk,
    [Collections.IDictionary]$Payload
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/sdk.ps1"
$android = Get-AndroidBuildTools $Sdk $Jdk
$Apk = (Resolve-Path -LiteralPath $Apk).Path

function Test-NativeProgram([IO.Compression.ZipArchiveEntry]$Entry, [int]$Machine) {
    # Only the ELF64 header, program headers and interpreter name are needed.
    $reader = [IO.BinaryReader]::new($Entry.Open())
    try { $header = $reader.ReadBytes(65536) } finally { $reader.Dispose() }
    if ([BitConverter]::ToUInt32($header, 0) -ne 0x464c457f -or $header[4] -ne 2 -or $header[5] -ne 1 -or
        [BitConverter]::ToUInt16($header,16) -ne 3 -or [BitConverter]::ToUInt16($header,18) -ne $Machine -or
        [BitConverter]::ToUInt64($header,24) -eq 0) { throw "Unexpected ELF header: $($Entry.FullName)" }
    $start = [int][BitConverter]::ToUInt64($header,32)
    $size = [BitConverter]::ToUInt16($header,54)
    $count = [BitConverter]::ToUInt16($header,56)
    $alignments = @()
    $interpreter = ''
    for ($i = 0; $i -lt $count; $i++) {
        $offset = $start + $i * $size
        $kind = [BitConverter]::ToUInt32($header,$offset)
        $fileOffset = [BitConverter]::ToUInt64($header,$offset + 8)
        if ($kind -eq 1) {
            $virtual = [BitConverter]::ToUInt64($header,$offset + 16)
            $alignment = [BitConverter]::ToUInt64($header,$offset + 48)
            if ($alignment -lt 16384 -or $fileOffset % 16384 -ne $virtual % 16384) {
                throw "Segment is not 16 KiB compatible: $($Entry.FullName)"
            }
            $alignments += $alignment
        } elseif ($kind -eq 3) {
            $length = [int][BitConverter]::ToUInt64($header,$offset + 32)
            $interpreter = [Text.Encoding]::ASCII.GetString($header,[int]$fileOffset,$length - 1)
        }
    }
    if (!$alignments.Count -or $interpreter -cne '/system/bin/linker64') { throw "Invalid PIE: $($Entry.FullName)" }
    if ($Entry.CompressedLength -ge $Entry.Length) {
        throw "Expected a compressed engine for install-time extraction: $($Entry.FullName)"
    }
    [ordered]@{
        machine = $Machine
        interpreter = $interpreter
        loadAlignments = $alignments
        compressedBytes = $Entry.CompressedLength
        extractedBytes = $Entry.Length
    }
}

$package = Get-CheckedAndroidPackage $android $Apk

$abi = [ordered]@{ 'arm64-v8a' = 183; 'x86_64' = 62 }
$native = [ordered]@{}
$files = [ordered]@{}
$assets = & "$PSScriptRoot/assets.ps1"
$desktopPixelEntry = 'res/drawable-nodpi-v4/desktop_pixel.png'
$required = @('classes.dex','AndroidManifest.xml','resources.arsc','res/drawable/launcher.xml',
    'res/mipmap-anydpi-v26/launcher.xml','res/drawable/launcher_background.xml',$desktopPixelEntry,
    'res/drawable/large_icon_background.xml','res/layout/large_icon.xml','res/xml/large_icon_info.xml') +
    @($assets.Keys) + @($abi.Keys | ForEach-Object { "lib/$_/librotation.so" })
$archive = [IO.Compression.ZipFile]::OpenRead($Apk)
try {
    foreach ($entry in $archive.Entries) {
        $path = $entry.FullName
        if ($path -cnotin $required) { throw "Unexpected entry: $path" }
        if ($path -eq 'resources.arsc' -and $entry.Length -ne $entry.CompressedLength) { throw 'Compressed resources.arsc' }
        $stream = $entry.Open()
        try { $hash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash.ToLowerInvariant() }
        finally { $stream.Dispose() }
        $files.Add($path, [ordered]@{ bytes = $entry.Length; sha256 = $hash })
    }
    foreach ($name in $required) {
        if (!$files.Contains($name) -or !$files[$name].bytes) { throw "Missing or empty: $name" }
    }
    $desktopPixel = Join-Path $PSScriptRoot '../../native/Assets/AppIcon.png'
    if ($files[$desktopPixelEntry].sha256 -ne (Get-FileHash -LiteralPath $desktopPixel -Algorithm SHA256).Hash) {
        throw 'The Android icon is not identical to the desktop pixel artwork.'
    }
    foreach ($item in $abi.GetEnumerator()) {
        $entry = $archive.GetEntry("lib/$($item.Key)/librotation.so")
        if (!$entry) { throw "Missing ABI: $($item.Key)" }
        $native.Add($item.Key, (Test-NativeProgram $entry $item.Value))
    }
    if ($Payload) {
        foreach ($item in $Payload.GetEnumerator()) {
            if ($files[$item.Key].sha256 -ne (Get-FileHash -LiteralPath $item.Value).Hash) {
                throw "Missing or changed after packaging: $($item.Key)"
            }
        }
    }
} finally { $archive.Dispose() }

$package.native = $native
$package.files = $files
[pscustomobject]$package
