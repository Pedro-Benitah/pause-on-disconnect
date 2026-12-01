#Requires -Version 5.1
<#
.SYNOPSIS
    Builds and tests, then packages the release: a zip with the program, the install and uninstall
    scripts, README and LICENSE, plus SHA256SUMS.txt for the zip and the bare executable.
#>
[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\out')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Resolve-Path (Join-Path $PSScriptRoot '..')
& (Join-Path $root 'build.ps1') -OutputDirectory $OutputDirectory

$version = (Get-Content (Join-Path $root 'VERSION') -Raw).Trim()
$name = "PauseOnDisconnect-$version"
$stage = Join-Path $OutputDirectory $name
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory $stage | Out-Null

Copy-Item (Join-Path $OutputDirectory 'PauseOnDisconnect.exe') $stage
Copy-Item (Join-Path $root 'scripts\install.ps1'), (Join-Path $root 'scripts\uninstall.ps1') $stage
Copy-Item (Join-Path $root 'README.md'), (Join-Path $root 'README.pt-BR.md'), (Join-Path $root 'LICENSE'), (Join-Path $root 'CHANGELOG.md') $stage

$zip = Join-Path $OutputDirectory "$name.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip

$sums = foreach ($file in @($zip, (Join-Path $OutputDirectory 'PauseOnDisconnect.exe'))) {
    "$((Get-FileHash $file -Algorithm SHA256).Hash.ToLowerInvariant())  $(Split-Path $file -Leaf)"
}
$sums | Set-Content -Path (Join-Path $OutputDirectory 'SHA256SUMS.txt') -Encoding ASCII
$sums | ForEach-Object { Write-Host "    $_" }
Write-Host "OK  $zip"
