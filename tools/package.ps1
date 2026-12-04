<#
.SYNOPSIS
    Builds the PilaBlue MSIX for one architecture.
.DESCRIPTION
    1. Publishes the agent (NativeAOT) to the layout root and the panel to layout\Settings.
    2. Copies the manifest (with Version and ProcessorArchitecture set), logos and localized strings.
    3. Builds resources.pri, then packs artifacts\PilaBlue_<arch>.msix.
    4. With -Sign, signs it with the development certificate from tools\new-dev-cert.ps1; the package's
       Publisher becomes the certificate's subject so it installs locally. Without -Sign the package keeps
       the Store identity and is ready to upload to Partner Center (the Store signs it).
    The panel depends on the Windows App SDK runtime framework package (declared in the manifest).
.EXAMPLE
    .\tools\package.ps1 -Arch x64 -Sign
#>
[CmdletBinding()]
param(
    [ValidateSet('x64', 'arm64')]
    [string]$Arch = 'x64',
    [string]$Version = '1.0.0.0',
    [switch]$Sign,
    [securestring]$PfxPassword,
    [string]$DevPublisher = 'CN=PilaBlueDev'
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '..')
$artifacts = Join-Path $root 'artifacts'
$layout = Join-Path $artifacts "layout-$Arch"
$msix = Join-Path $artifacts "PilaBlue_$Arch.msix"
$rid = "win-$Arch"
$platform = if ($Arch -eq 'arm64') { 'ARM64' } else { 'x64' }

function Invoke-Tool([string]$exe, [string[]]$arguments) {
    & $exe @arguments
    if ($LASTEXITCODE -ne 0) { throw "$(Split-Path -Leaf $exe) failed with exit code $LASTEXITCODE" }
}

# Windows SDK tools (makepri, makeappx, signtool): newest SDK that has them.
$sdkBin = Get-ChildItem 'C:\Program Files (x86)\Windows Kits\10\bin' -Directory -Filter '10.0.*' |
    Sort-Object { [version]$_.Name } -Descending |
    ForEach-Object { Join-Path $_.FullName 'x64' } |
    Where-Object { Test-Path (Join-Path $_ 'makeappx.exe') } |
    Select-Object -First 1
if (-not $sdkBin) { throw 'Windows SDK not found (install Windows SDK 10.0.26100).' }

# NativeAOT finds the C++ linker through vswhere.
$installer = 'C:\Program Files (x86)\Microsoft Visual Studio\Installer'
if ((Test-Path $installer) -and ($env:PATH -notlike "*$installer*")) { $env:PATH += ";$installer" }

if (Test-Path $layout) { Remove-Item $layout -Recurse -Force }
New-Item -ItemType Directory -Force $layout | Out-Null

Write-Host "== Publishing agent ($rid)"
Invoke-Tool 'dotnet' @('publish', (Join-Path $root 'src\PilaBlue.Agent'), '-c', 'Release', '-r', $rid, '-o', $layout, '-nologo', '-v', 'q')

Write-Host "== Publishing panel ($rid)"
Invoke-Tool 'dotnet' @('publish', (Join-Path $root 'src\PilaBlue.Settings'), '-c', 'Release', '-r', $rid, "-p:Platform=$platform",
    '--self-contained', '-o', (Join-Path $layout 'Settings'), '-nologo', '-v', 'q')

Get-ChildItem $layout -Recurse -Filter '*.pdb' | Remove-Item -Force

Write-Host '== Manifest, logos and strings'
[xml]$manifest = Get-Content (Join-Path $root 'packaging\Package.appxmanifest') -Raw
$manifest.Package.Identity.Version = $Version
$manifest.Package.Identity.ProcessorArchitecture = $Arch
if ($Sign) { $manifest.Package.Identity.Publisher = $DevPublisher }   # must match the signing certificate
$manifest.Save((Join-Path $layout 'AppxManifest.xml'))
Copy-Item (Join-Path $root 'packaging\Assets') (Join-Path $layout 'Assets') -Recurse
Copy-Item (Join-Path $root 'packaging\Strings') (Join-Path $layout 'Strings') -Recurse

Write-Host '== resources.pri'
Invoke-Tool (Join-Path $sdkBin 'makepri.exe') @('new', '/pr', $layout, '/cf', (Join-Path $root 'packaging\priconfig.xml'),
    '/mn', (Join-Path $layout 'AppxManifest.xml'), '/of', (Join-Path $layout 'resources.pri'), '/o')
Remove-Item (Join-Path $layout 'Strings') -Recurse -Force   # compiled into resources.pri

Write-Host '== Packing'
New-Item -ItemType Directory -Force $artifacts | Out-Null
Invoke-Tool (Join-Path $sdkBin 'makeappx.exe') @('pack', '/d', $layout, '/p', $msix, '/o')

if ($Sign) {
    $pfx = Join-Path $env:USERPROFILE '.pilablue\PilaBlueDev.pfx'
    if (-not (Test-Path $pfx)) { throw "Development certificate not found: $pfx (run tools\new-dev-cert.ps1)." }
    if (-not $PfxPassword) { $PfxPassword = Read-Host -AsSecureString 'Password for PilaBlueDev.pfx' }
    $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR([Runtime.InteropServices.Marshal]::SecureStringToBSTR($PfxPassword))
    Write-Host '== Signing'
    Invoke-Tool (Join-Path $sdkBin 'signtool.exe') @('sign', '/fd', 'SHA256', '/f', $pfx, '/p', $plain, $msix)
}

$size = [Math]::Round((Get-Item $msix).Length / 1MB, 1)
Write-Host "Done: $msix ($size MB)"
