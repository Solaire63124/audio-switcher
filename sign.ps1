param(
    [string]$PfxPath,
    [string]$PfxPassword,
    [string]$Thumbprint,
    [string]$ExePath
)

# Signs dist\AudioSwitcher.exe with a code-signing certificate.
# The certificate is NOT stored in the repository. Either:
#   - import your PFX and pass -PfxPath/-PfxPassword (CI), or
#   - pass -Thumbprint for a cert in Cert:\CurrentUser\My, or
#   - let the script find a cert whose subject contains "Solaire63124".
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $ExePath) { $ExePath = Join-Path $root 'dist\AudioSwitcher.exe' }
if (-not (Test-Path $ExePath)) { throw "找不到 exe，请先运行 build.ps1: $ExePath" }

$cert = $null
if ($PfxPath) {
    $secure = ConvertTo-SecureString $PfxPassword -AsPlainText -Force
    $cert = Import-PfxCertificate -FilePath $PfxPath -CertStoreLocation Cert:\CurrentUser\My -Password $secure
} elseif ($Thumbprint) {
    $cert = Get-Item ("Cert:\CurrentUser\My\" + $Thumbprint)
} else {
    $cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
        Where-Object { $_.Subject -like '*Solaire63124*' } |
        Sort-Object NotAfter -Descending |
        Select-Object -First 1
}

if (-not $cert) {
    throw '找不到代码签名证书。可先创建自签名证书：New-SelfSignedCertificate -Type CodeSigningCert -Subject "CN=Solaire63124 AudioSwitcher" -CertStoreLocation Cert:\CurrentUser\My'
}

Write-Host "Signing with $($cert.Subject) ($($cert.Thumbprint))"
$signature = $null
try {
    $signature = Set-AuthenticodeSignature -FilePath $ExePath -Certificate $cert `
        -TimestampServer 'http://timestamp.digicert.com' -HashAlgorithm SHA256
} catch {
    Write-Warning "时间戳失败，改为不带时间戳签名: $($_.Exception.Message)"
    $signature = Set-AuthenticodeSignature -FilePath $ExePath -Certificate $cert -HashAlgorithm SHA256
}

$check = Get-AuthenticodeSignature $ExePath
$check | Format-List Status, StatusMessage, Path, SignerCertificate
if ($check.SignerCertificate -eq $null) {
    throw '签名失败：文件没有签名者证书。'
}
if ($check.Status -eq 'NotSigned') {
    throw '签名失败：文件没有签名。'
}
Write-Host "Signed: $ExePath"
Write-Host "注意：自签名证书需要用户手动信任 codesign.cer 才会显示为受信任；SmartScreen 仍可能提示。"
