#Requires -Version 5.1
<#
.SYNOPSIS
    Removes Pause on Disconnect for the current user.
.DESCRIPTION
    Stops the program, removes the scheduled task, the Startup and desktop shortcuts and the install
    folder (only if it carries the installer's marker). Settings and logs stay unless -RemoveSettings.
.EXAMPLE
    .\scripts\uninstall.ps1 -RemoveSettings
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\PauseOnDisconnect'),
    [switch]$RemoveSettings
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$TaskName = 'PauseOnDisconnect'
$ShortcutName = 'Pause on Disconnect.lnk'
$target = Join-Path $InstallDirectory 'PauseOnDisconnect.exe'

if (-not $PSCmdlet.ShouldProcess($InstallDirectory, 'Uninstall Pause on Disconnect')) { return }

if (Test-Path $target) { Start-Process -FilePath $target -ArgumentList '--exit' -Wait -WindowStyle Hidden }
Start-Sleep -Seconds 1
Get-Process PauseOnDisconnect -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $target } | Stop-Process -Force

if (Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue) {
    Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false
    Write-Host "Removed scheduled task '$TaskName'"
}
foreach ($folder in 'Startup', 'Desktop') {
    $link = Join-Path ([Environment]::GetFolderPath($folder)) $ShortcutName
    if (Test-Path $link) { Remove-Item $link -Force; Write-Host "Removed $link" }
}

if (Test-Path $InstallDirectory) {
    $item = Get-Item $InstallDirectory -Force
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Refusing to delete through a link: $InstallDirectory" }
    if (-not (Test-Path (Join-Path $InstallDirectory '.pause-on-disconnect'))) { throw "Not an installer-made folder (marker missing): $InstallDirectory" }
    Remove-Item $InstallDirectory -Recurse -Force
    Write-Host "Removed $InstallDirectory"
}

if ($RemoveSettings) {
    $data = Join-Path $env:LOCALAPPDATA 'PauseOnDisconnect'
    if (Test-Path $data) { Remove-Item $data -Recurse -Force; Write-Host "Removed $data" }
}
