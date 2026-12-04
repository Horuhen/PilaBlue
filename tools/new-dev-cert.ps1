<#
.SYNOPSIS
    Creates the self-signed development certificate used to sign test MSIX packages.
.DESCRIPTION
    Creates CN=PilaBlueDev in Cert:\CurrentUser\My and exports it OUTSIDE the repository:
      %USERPROFILE%\.pilablue\PilaBlueDev.pfx  (private key, protected by the password you choose)
      %USERPROFILE%\.pilablue\PilaBlueDev.cer  (public part, to trust it on each PC)
    Never copy these files into the repository. The Store signs published packages itself.
.EXAMPLE
    .\tools\new-dev-cert.ps1
    Then, once per PC, from an elevated PowerShell:
    Import-Certificate -FilePath "$env:USERPROFILE\.pilablue\PilaBlueDev.cer" -CertStoreLocation Cert:\LocalMachine\TrustedPeople
#>
[CmdletBinding()]
param(
    [securestring]$Password
)

$ErrorActionPreference = 'Stop'
$subject = 'CN=PilaBlueDev'
$outDir = Join-Path $env:USERPROFILE '.pilablue'
$pfx = Join-Path $outDir 'PilaBlueDev.pfx'
$cer = Join-Path $outDir 'PilaBlueDev.cer'

if (-not $Password) { $Password = Read-Host -AsSecureString 'Password for the .pfx' }
New-Item -ItemType Directory -Force $outDir | Out-Null

$cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq $subject -and $_.NotAfter -gt (Get-Date) } | Select-Object -First 1
if ($cert) {
    Write-Host "Reusing existing certificate $($cert.Thumbprint)"
}
else {
    # Code signing EKU; not a CA. The subject must match the manifest's Publisher.
    $cert = New-SelfSignedCertificate -Type Custom -Subject $subject -FriendlyName 'PilaBlue development' `
        -KeyUsage DigitalSignature -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 `
        -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddYears(3) `
        -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
    Write-Host "Created certificate $($cert.Thumbprint)"
}

Export-PfxCertificate -Cert $cert -FilePath $pfx -Password $Password | Out-Null
Export-Certificate -Cert $cert -FilePath $cer | Out-Null

Write-Host "Exported:`n  $pfx`n  $cer"
Write-Host "To trust it on this PC (once, needs an elevated PowerShell):"
Write-Host "  Import-Certificate -FilePath `"$cer`" -CertStoreLocation Cert:\LocalMachine\TrustedPeople"
