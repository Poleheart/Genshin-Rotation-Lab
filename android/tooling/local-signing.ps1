# Local builds only. Git holds the public certificate fingerprint, never a key or a path.
function Get-RotationTestPin([string]$Root) {
    if (!(Test-Path -LiteralPath (Join-Path $Root '.git'))) { return '' }
    $pins = @(git -C $Root config --local --get-all rotationlab.androidTestCertificate)
    if ($LASTEXITCODE -eq 1 -and !$pins.Count) { return '' }
    if ($LASTEXITCODE -or $pins.Count -ne 1 -or $pins[0] -notmatch '^[a-f0-9]{64}$') {
        throw 'Cannot determine the local Android test certificate. Check the local repository configuration.'
    }
    return $pins[0].ToLowerInvariant()
}

function Get-RotationTestLocation([string]$Pin) {
    if ($Pin -notmatch '^[a-f0-9]{64}$') { throw 'Invalid certificate SHA-256.' }
    $local = [Environment]::GetFolderPath('LocalApplicationData')
    if (!$local) { throw 'No local user profile available for test signing.' }
    return Join-Path $local 'RotationLab' 'AndroidTest' $Pin.ToLowerInvariant()
}

function Get-RotationCertificate([string]$Dir, $Android) {
    foreach ($entry in $Dir, "$Dir/local-test.p12", "$Dir/local-test.pass") {
        if (!(Test-Path -LiteralPath $entry)) {
            throw 'Incomplete Android test signing files. Restore the original pair before building an update.'
        }
        $item = Get-Item -Force -LiteralPath $entry
        if ($item.PSIsContainer -ne ($entry -eq $Dir) -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Expected a local test signing directory with two regular files.'
        }
    }
    # keytool sends only the public certificate to stdout. Pass the password by file.
    $pem = (Invoke-Checked $Android.Keytool @('-exportcert','-rfc','-alias','rotation-test',
        '-keystore',"$Dir/local-test.p12",'-storepass:file',"$Dir/local-test.pass")) -join ''
    if ($pem -notmatch '-----BEGIN CERTIFICATE-----([A-Za-z0-9+/=]+)-----END CERTIFICATE-----') {
        throw 'No local test certificate available.'
    }
    $der = [Convert]::FromBase64String($Matches[1])
    return [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($der)).ToLowerInvariant()
}

function Get-RotationBuildSigner([string]$Root, $Android) {
    $pin = Get-RotationTestPin $Root
    $localDir = Join-Path $Root 'android/out/signing'
    $localCert = ''
    $isLocal = (Test-Path -LiteralPath "$localDir/local-test.p12") -or (Test-Path -LiteralPath "$localDir/local-test.pass")
    if ($isLocal) {
        $localCert = Get-RotationCertificate $localDir $Android
        if ($pin -and $localCert -ne $pin) { throw 'The worktree and repository have different Android test certificates.' }
    }
    if (!$pin) {
        if (!$isLocal -and (Test-Path -LiteralPath "$Root/android/out/RotationLab-test.apk")) {
            throw 'Previous APK exists without its test certificate. Restore the signing files or register the original signer.'
        }
        return @{Directory=$localDir; Certificate=$localCert}
    }
    $dir = Get-RotationTestLocation $pin
    if ((Get-RotationCertificate $dir $Android) -ne $pin) { throw 'The registered Android test certificate changed.' }
    return @{Directory=$dir; Certificate=$pin}
}
