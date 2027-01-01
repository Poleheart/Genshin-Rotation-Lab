#requires -Version 7.2
# Build and sign a local, offline APK without Gradle. See tooling/README.md.
[CmdletBinding()]
param(
    [string]$Sdk,
    [string]$Jdk,
    [string]$Ndk,
    [switch]$ScriptsOnly,
    [switch]$Isolated
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/tooling/sdk.ps1"
. "$PSScriptRoot/tooling/local-signing.ps1"
$android = Get-AndroidBuildTools $Sdk $Jdk
$out = Join-Path $PSScriptRoot 'out'
$runtime = Join-Path $out 'runtime'
$work = Join-Path $out ('package-' + [guid]::NewGuid().ToString('N'))
$signer = Get-RotationBuildSigner (Split-Path $PSScriptRoot -Parent) $android
$signing = $signer.Directory
$apkName = 'RotationLab-test.apk'
$destination = if ($Isolated) { Join-Path $out ('preview-' + [guid]::NewGuid().ToString('N')) } else { $out }

Write-Host '[1/5] Preparing engine and offline content'
& "$PSScriptRoot/runtime/prepare.ps1" -Ndk $Ndk -ScriptsOnly:$ScriptsOnly
$payload = [ordered]@{}
foreach ($abi in 'arm64-v8a','x86_64') {
    $entry = "lib/$abi/librotation.so"
    $payload.Add($entry, (Get-Item -LiteralPath "$runtime/$entry").FullName)
}
$assets = & "$PSScriptRoot/tooling/assets.ps1"
foreach ($item in $assets.GetEnumerator()) {
    $file = Get-Item -LiteralPath $item.Value
    if ($file.LinkType -or $file.PSIsContainer) { throw "Expected a regular file: $($item.Key)" }
    $payload.Add($item.Key, $file.FullName)
}

try {
    foreach ($dir in $signing, "$work/generated", "$work/classes", "$work/dex") {
        [IO.Directory]::CreateDirectory($dir) | Out-Null
    }
    Write-Host '[2/5] Compiling resources and Java'
    $linked = "$work/resources.apk"
    # AAPT2 34 on Windows cannot enumerate an absolute non-ASCII resource directory.
    # Use one canonical icon for desktop and Android. Stage a byte-identical nodpi
    # resource so AAPT and density scaling cannot blur or re-encode the pixel art.
    $desktopPixel = Join-Path $PSScriptRoot '../native/Assets/AppIcon.png'
    $res = Join-Path $work 'res'
    Copy-Item -LiteralPath "$PSScriptRoot/res" -Destination $res -Recurse
    [IO.Directory]::CreateDirectory("$res/drawable-nodpi") | Out-Null
    Copy-Item -LiteralPath $desktopPixel -Destination "$res/drawable-nodpi/desktop_pixel.png"
    Push-Location -LiteralPath $work
    try { Invoke-Checked $android.Aapt @('compile','--no-crunch','--dir','res','-o',"$work/res.zip") }
    finally { Pop-Location }
    Invoke-Checked $android.Aapt @('link','-I',$android.Jar,'--manifest',"$PSScriptRoot/AndroidManifest.xml",
        '--java',"$work/generated",'-o',$linked,"$work/res.zip")
    $sources = @(Get-ChildItem -LiteralPath "$PSScriptRoot/src", "$work/generated" -Recurse -File -Filter '*.java' |
        Sort-Object FullName | ForEach-Object FullName)
    $boot = "$($android.Tools)/core-lambda-stubs.jar;$($android.Jar)"
    Invoke-Checked $android.Javac (@('-J-Dfile.encoding=UTF-8','-encoding','UTF-8','-source','8','-target','8','-bootclasspath',$boot,
        '-proc:none','-g:source,lines','-d',"$work/classes") + $sources)
    if (!(Test-Path "$work/classes/cn/rotationlab/mobile/MainActivity.class")) { throw 'Missing entry point.' }
    [IO.Compression.ZipFile]::CreateFromDirectory("$work/classes", "$work/classes.jar")
    Invoke-Checked $android.Java @('-cp',$android.D8,'com.android.tools.r8.D8','--release','--min-api','26',
        '--lib',$android.Jar,'--output',"$work/dex","$work/classes.jar")
    foreach ($dex in Get-ChildItem -LiteralPath "$work/dex" -Filter 'classes*.dex' -File | Sort-Object Name) {
        $payload.Add($dex.Name, $dex.FullName)
    }

    Write-Host '[3/5] Packaging both ABIs and aligning the APK'
    $archive = [IO.Compression.ZipFile]::Open($linked, [IO.Compression.ZipArchiveMode]::Update)
    try {
        foreach ($item in $payload.GetEnumerator()) {
            # Compress native executables. extractNativeLibs=true makes Android install them under nativeLibraryDir.
            $entry = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $item.Value, $item.Key,
                [IO.Compression.CompressionLevel]::Optimal)
            $entry.LastWriteTime = [DateTimeOffset]'2000-01-01T00:00:00Z'
        }
    } finally { $archive.Dispose() }
    Invoke-Checked $android.Zipalign @('4',$linked,"$work/aligned.apk")

    Write-Host '[4/5] Signing with a local test certificate'
    $store = "$signing/local-test.p12"
    $password = "$signing/local-test.pass"
    if (!(Test-Path -LiteralPath $store)) {
        if ($signer.Certificate -or (Test-Path -LiteralPath $password)) { throw 'Refusing to silently change the test certificate.' }
        $value = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
        [IO.File]::WriteAllText($password, $value, [Text.Encoding]::ASCII)
        Invoke-Checked $android.Keytool @('-genkeypair','-storetype','PKCS12','-keystore',$store,'-storepass:file',$password,
            '-alias','rotation-test','-keyalg','RSA','-keysize','3072','-validity','10000','-dname','CN=RotationLab Local Test')
    }
    if (!(Test-Path -LiteralPath $password)) { throw 'Restore the original out/signing directory before signing an update.' }
    Invoke-Checked $android.Java @('-jar',$android.Signer,'sign','--ks',$store,'--ks-key-alias','rotation-test',
        '--ks-pass',"file:$password",'--v1-signing-enabled','false','--v2-signing-enabled','true',
        '--v3-signing-enabled','true','--v4-signing-enabled','false','--out',"$work/$apkName","$work/aligned.apk")

    Write-Host '[5/5] Verifying signed APK'
    $report = & "$PSScriptRoot/tooling/verify.ps1" -Apk "$work/$apkName" -Sdk $Sdk -Jdk $Jdk -Payload $payload
    if ($signer.Certificate -and $report.certificateSha256 -ne $signer.Certificate) {
        throw 'The new APK certificate differs from the approved local test certificate.'
    }
    $report | ConvertTo-Json -Depth 7 | Set-Content -Encoding utf8 "$work/$apkName.json"
    "$($report.sha256)  $apkName" | Set-Content -Encoding ascii "$work/$apkName.sha256"
    [IO.Directory]::CreateDirectory($destination) | Out-Null
    foreach ($name in $apkName, "$apkName.json", "$apkName.sha256") {
        [IO.File]::Move("$work/$name", "$destination/$name", !$Isolated)
    }
    Write-Host "APK: $(Join-Path $destination $apkName)"
    Write-Host "SHA256: $($report.sha256)"
    Write-Host "Certificate SHA256: $($report.certificateSha256)"
} finally {
    if (Test-Path -LiteralPath $work) {
        $actual = (Resolve-Path -LiteralPath $work).Path
        if ((Split-Path $actual) -ne $out -or (Split-Path $actual -Leaf) -notmatch '^package-[0-9a-f]{32}$') {
            throw "Unexpected temporary directory: $actual"
        }
        Remove-Item -LiteralPath $actual -Force -Recurse
    }
}
