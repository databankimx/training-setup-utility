<#
.SYNOPSIS
Builds a signed release of the Tutorial Setup Utility: a self-contained publish, a single-file installer, and a ZIP, with SHA-256 checksums.

.DESCRIPTION
Run from anywhere. The version is read from Directory.Build.props. The executable and the installer are signed with the DataBank code-signing
certificate, and each signature is checked before the script continues. The certificate password is read from the PowerShell SecretStore
(entry NUGET_SIGN_PFX_PASSWORD), then from the NUGET_SIGN_PFX_PASSWORD environment variable, and otherwise prompted for. Outputs go to the
artifacts folder at the repository root.

Use -SkipSigning for a quick unsigned test build. Do not distribute an unsigned build.

.PARAMETER IsccPath
The path to Inno Setup's command-line compiler, ISCC.exe.

.PARAMETER PfxPath
The path to the code-signing certificate.

.PARAMETER TimestampUrl
The RFC 3161 timestamp server used when signing.

.PARAMETER SkipSigning
Builds without signing. The output is not suitable for distribution.
#>
[CmdletBinding()]
param(
    [string]$IsccPath = (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    [string]$PfxPath = 'C:\Certs\DBIMX.Sign.pfx',
    [string]$TimestampUrl = 'http://timestamp.digicert.com',
    [switch]$SkipSigning
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

function Find-SignTool {
    $sdkBin = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    $tool = Get-ChildItem -Path $sdkBin -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\x64\\signtool\.exe$' } |
        Sort-Object FullName -Descending |
        Select-Object -First 1
    if (-not $tool) {
        throw 'signtool.exe was not found. Install the Windows SDK, or run the script with -SkipSigning for a test build.'
    }
    return $tool.FullName
}

function Get-SigningPassword {
    if (Get-Command Get-Secret -ErrorAction SilentlyContinue) {
        $stored = Get-Secret -Name 'NUGET_SIGN_PFX_PASSWORD' -AsPlainText -ErrorAction SilentlyContinue
        if ($stored) {
            return $stored
        }
    }
    if ($env:NUGET_SIGN_PFX_PASSWORD) {
        return $env:NUGET_SIGN_PFX_PASSWORD
    }
    $secure = Read-Host -Prompt 'Signing certificate password' -AsSecureString
    return [System.Net.NetworkCredential]::new('', $secure).Password
}

function Assert-Signed([string]$path) {
    $signature = Get-AuthenticodeSignature -FilePath $path
    if ($signature.Status -ne 'Valid') {
        throw "$path is not validly signed (status: $($signature.Status))."
    }
    Write-Host "  Signed by: $($signature.SignerCertificate.Subject)"
}

function Invoke-Sign([string]$path) {
    Write-Host "  Signing $(Split-Path -Leaf $path)"
    & $script:signTool sign /f $PfxPath /p $script:signPassword /fd SHA256 `
        /tr $TimestampUrl /td SHA256 /d 'Tutorial Setup Utility' $path
    if ($LASTEXITCODE -ne 0) {
        throw "signtool failed for $path (exit code $LASTEXITCODE)."
    }
    Assert-Signed $path
}

$props = Get-Content -Raw -Path (Join-Path $root 'Directory.Build.props')
$version = [regex]::Match($props, '<Version>([^<]+)</Version>').Groups[1].Value
if (-not $version) {
    throw 'No <Version> was found in Directory.Build.props.'
}

if (-not (Test-Path $IsccPath)) {
    throw "Inno Setup was not found at $IsccPath. Install Inno Setup 6, or pass -IsccPath."
}

# Check the signing inputs before the long publish, so a missing certificate or tool fails early.
if (-not $SkipSigning) {
    if (-not (Test-Path $PfxPath)) {
        throw "The signing certificate was not found at $PfxPath. Pass -PfxPath, or run with -SkipSigning for a test build."
    }
    $script:signTool = Find-SignTool
    $script:signPassword = Get-SigningPassword
    Write-Host "Using $script:signTool"
}

$artifacts = Join-Path $root 'artifacts'
$publish = Join-Path $artifacts 'publish'
$exe = Join-Path $publish 'TrainingSetup.exe'
$setup = Join-Path $artifacts "TrainingSetupUtility-$version-setup.exe"
$zip = Join-Path $artifacts "TrainingSetupUtility-$version.zip"
$checksums = Join-Path $artifacts 'SHA256SUMS.txt'

Write-Host "Building version $version"
if (Test-Path $artifacts) {
    Remove-Item -Path $artifacts -Recurse -Force
}

dotnet publish (Join-Path $root 'TrainingSetup.App\TrainingSetup.App.csproj') `
    -c Release -r win-x64 --self-contained true -o $publish
if ($LASTEXITCODE -ne 0) {
    throw 'dotnet publish failed.'
}

if (-not $SkipSigning) {
    Write-Host ''
    Write-Host 'Signing the executable'
    Invoke-Sign $exe
}

& $IsccPath "/DAppVersion=$version" "/DPublishDir=$publish" (Join-Path $root 'installer\TrainingSetupUtility.iss')
if ($LASTEXITCODE -ne 0) {
    throw 'Inno Setup failed.'
}

if (-not $SkipSigning) {
    Write-Host ''
    Write-Host 'Signing the installer'
    Invoke-Sign $setup
}

Compress-Archive -Path (Join-Path $publish '*') -DestinationPath $zip

Get-ChildItem -Path $setup, $zip, $exe |
    ForEach-Object { '{0}  {1}' -f (Get-FileHash -Algorithm SHA256 -Path $_.FullName).Hash.ToLower(), $_.Name } |
    Set-Content -Path $checksums

# Remove the password from script scope once it is no longer needed.
Remove-Variable -Name signPassword -Scope Script -ErrorAction SilentlyContinue

Write-Host ''
if ($SkipSigning) {
    Write-Warning 'This build is NOT signed. Do not distribute it.'
}
Write-Host "Done. Files in $artifacts"
Get-ChildItem -Path $setup, $zip, $checksums | ForEach-Object { Write-Host "  $($_.Name)" }
