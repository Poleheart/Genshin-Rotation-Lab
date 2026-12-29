# Windows tools only. Never mutate JAVA_HOME, ANDROID_HOME or PATH.
function Get-AndroidBuildTools([string]$Sdk, [string]$Jdk) {
    $tools = $null
    $bin = $null
    $unity = @(Get-ChildItem -Directory -Path "$env:ProgramFiles\Unity\Hub\Editor\*\Editor\Data\PlaybackEngines\AndroidPlayer" -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | ForEach-Object FullName)
    if (!$Sdk) {
        $candidates = @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT, "$env:LOCALAPPDATA\Android\Sdk") + @($unity | ForEach-Object { "$_\SDK" })
    } else { $candidates = @($Sdk) }
    foreach ($root in $candidates) {
        if (!$root -or !(Test-Path -LiteralPath "$root\platforms\android-35\android.jar")) { continue }
        $tools = Get-ChildItem -Directory -LiteralPath "$root\build-tools" -ErrorAction SilentlyContinue |
            Where-Object {
                $_.Name -match '^\d+\.\d+\.\d+$' -and [version]$_.Name -ge [version]'34.0.0' -and
                (Test-Path "$_\aapt2.exe") -and (Test-Path "$_\zipalign.exe") -and
                (Test-Path "$_\core-lambda-stubs.jar") -and
                (Test-Path "$_\lib\d8.jar") -and (Test-Path "$_\lib\apksigner.jar")
            } | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
        if ($tools) { break }
    }
    if (!$tools) { throw 'Missing SDK. Pass -Sdk with platforms/android-35 and build-tools 34.0.0 or later.' }
    if (!$Jdk) {
        $candidates = @($env:JAVA_HOME, "$env:ProgramFiles\Android\Android Studio\jbr")
        $found = Get-Command javac.exe -ErrorAction SilentlyContinue
        if ($found) { $candidates += Split-Path (Split-Path $found.Source) }
        $candidates += @($unity | ForEach-Object { "$_\OpenJDK" })
    } else { $candidates = @($Jdk) }
    foreach ($path in $candidates) {
        if ($path -and (Test-Path "$path\bin\javac.exe") -and (Test-Path "$path\bin\keytool.exe") -and (Test-Path "$path\bin\java.exe")) {
            $bin = (Resolve-Path -LiteralPath "$path\bin").Path
            break
        }
    }
    if (!$bin) { throw 'Missing JDK. Pass -Jdk with a full JDK (tested with OpenJDK 11).' }
    [pscustomobject]@{
        Jar = (Resolve-Path -LiteralPath "$root\platforms\android-35\android.jar").Path
        Tools = $tools.FullName
        Aapt = "$tools\aapt2.exe"
        Zipalign = "$tools\zipalign.exe"
        D8 = "$tools\lib\d8.jar"
        Signer = "$tools\lib\apksigner.jar"
        Java = "$bin\java.exe"
        Javac = "$bin\javac.exe"
        Keytool = "$bin\keytool.exe"
    }
}

function Invoke-Checked([string]$Program, [string[]]$Arguments) {
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$([IO.Path]::GetFileName($Program)) failed with exit code $LASTEXITCODE"
    }
}

# Older local APKs may predate the current example allowlist. Check their actual
# signatures, manifest, package identity and zip alignment before replacing them.
function Get-CheckedAndroidPackage($Android, [string]$Apk) {
    Invoke-Checked $android.Zipalign @('-c','4',$Apk) | Out-Null
    $cert = (Invoke-Checked $android.Java @('-jar',$android.Signer,'verify','--verbose','--print-certs',$Apk)) -join [Environment]::NewLine
    if ($cert -notmatch 'Verified using v2 scheme[^\n]*: true' -or $cert -notmatch 'Verified using v3 scheme[^\n]*: true' -or
        $cert -notmatch 'Signer #1 certificate SHA-256 digest: ([\da-f]{64})') { throw "Invalid signature: $cert" }
    $digest = $Matches[1]
    $badging = (Invoke-Checked $android.Aapt @('dump','badging',$Apk)) -join [Environment]::NewLine
    $xml = (Invoke-Checked $android.Aapt @('dump','xmltree',$Apk,'--file','AndroidManifest.xml')) -join [Environment]::NewLine
    if ($badging -notmatch "package: name='cn\.rotationlab\.mobile' versionCode='(\d+)' versionName='([^']+)'") {
        throw 'Unexpected package or version'
    }
    $code = [int]$Matches[1]
    $version = $Matches[2]
    if ($badging -notmatch "launchable-activity: name='cn\.rotationlab\.mobile\.MainActivity'" -or
        $badging -notmatch "(?m)^sdkVersion:'26'" -or $badging -notmatch "(?m)^targetSdkVersion:'35'" -or
        $xml -match 'E: uses-permission' -or $xml -match ':debuggable\([^)]+\)=true' -or
        $xml -notmatch ':extractNativeLibs\([^)]+\)=true' -or $xml -notmatch ':allowBackup\([^)]+\)=false' -or
        $xml -notmatch ':usesCleartextTraffic\([^)]+\)=false') { throw "Review the manifest: $xml" }

    [ordered]@{
        file = (Split-Path $Apk -Leaf)
        bytes = (Get-Item -LiteralPath $Apk).Length
        sha256 = (Get-FileHash -LiteralPath $Apk).Hash.ToLowerInvariant()
        certificateSha256 = $digest
        signatures = @('v2','v3')
        package = 'cn.rotationlab.mobile'
        versionCode = $code
        versionName = $version
        launcher = 'cn.rotationlab.mobile.MainActivity'
        minSdk = 26
        targetSdk = 35
        permissions = @()
        extractNativeLibs = $true
    }
}
