#Requires -Version 5.1
<#
.SYNOPSIS
    One command that builds and checks everything: compiles the program and the tests with the C#
    compiler that ships with Windows, runs the tests, and fails on any warning.
.EXAMPLE
    .\build.ps1
.EXAMPLE
    .\build.ps1 -SkipTests
#>
[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'out'),
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
$winmd = Join-Path $env:WINDIR 'System32\WinMetadata'
foreach ($required in @($csc, (Join-Path $winmd 'Windows.Media.winmd'), (Join-Path $winmd 'Windows.Foundation.winmd'))) {
    if (-not (Test-Path $required)) { throw "Required file not found: $required (needs Windows 10 1809+ with .NET Framework 4.8)" }
}

$version = (Get-Content (Join-Path $PSScriptRoot 'VERSION') -Raw).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "VERSION must be MAJOR.MINOR.PATCH, found '$version'" }

$obj = Join-Path $OutputDirectory 'obj'
New-Item -ItemType Directory -Force $obj | Out-Null

# Version comes from one place, the VERSION file.
$assemblyInfo = Join-Path $obj 'AssemblyInfo.g.cs'
@"
using System.Reflection;
[assembly: AssemblyTitle("Pause on Disconnect")]
[assembly: AssemblyProduct("Pause on Disconnect")]
[assembly: AssemblyDescription("Pauses media when the audio output in use is disconnected.")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Pedro Benitah. MIT License.")]
[assembly: AssemblyVersion("$version.0")]
[assembly: AssemblyFileVersion("$version.0")]
[assembly: AssemblyInformationalVersion("$version")]
"@ | Set-Content -Path $assemblyInfo -Encoding UTF8

function Invoke-Csc {
    param([string[]]$Arguments)
    & $csc /nologo /langversion:5 /warnaserror /warn:4 /optimize+ @Arguments
    if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
}

$core = Get-ChildItem (Join-Path $PSScriptRoot 'src\Core') -Filter *.cs | ForEach-Object FullName
$platform = Get-ChildItem (Join-Path $PSScriptRoot 'src\Platform') -Filter *.cs | ForEach-Object FullName
$app = Get-ChildItem (Join-Path $PSScriptRoot 'src\App') -Filter *.cs | ForEach-Object FullName
$assets = Join-Path $PSScriptRoot 'assets'
$exe = Join-Path $OutputDirectory 'PauseOnDisconnect.exe'

Write-Host "Building Pause on Disconnect $version"
Invoke-Csc (@(
    '/target:winexe', '/platform:anycpu', "/out:$exe",
    "/win32icon:$(Join-Path $assets 'icon-on.ico')",
    "/win32manifest:$(Join-Path $PSScriptRoot 'src\App\app.manifest')",
    "/resource:$(Join-Path $assets 'icon-on.ico'),PauseOnDisconnect.icon-on.ico",
    "/resource:$(Join-Path $assets 'icon-off.ico'),PauseOnDisconnect.icon-off.ico",
    '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Runtime.Serialization.dll',
    "/r:$(Join-Path $framework 'System.Runtime.dll')",
    "/r:$(Join-Path $framework 'System.Runtime.InteropServices.WindowsRuntime.dll')",
    "/r:$(Join-Path $winmd 'Windows.Foundation.winmd')",
    "/r:$(Join-Path $winmd 'Windows.Media.winmd')",
    $assemblyInfo
) + $core + $platform + $app)

if (-not $SkipTests) {
    $tests = Join-Path $obj 'PauseOnDisconnect.Tests.exe'
    Write-Host 'Building tests'
    Invoke-Csc (@('/target:exe', "/out:$tests", '/r:System.Runtime.Serialization.dll') + $core +
        (Get-ChildItem (Join-Path $PSScriptRoot 'tests') -Filter *.cs | ForEach-Object FullName))
    Write-Host 'Running tests'
    & $tests
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }

    Write-Host 'Smoke test: the program starts and reports its version'
    $reported = & $exe --version | Out-String
    if ($reported.Trim() -ne $version) { throw "Program reports '$($reported.Trim())', expected '$version'" }
}

$hash = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  PauseOnDisconnect.exe" | Set-Content -Path (Join-Path $OutputDirectory 'SHA256SUMS.txt') -Encoding ASCII
Write-Host "OK  $exe"
Write-Host "    sha256 $hash"
