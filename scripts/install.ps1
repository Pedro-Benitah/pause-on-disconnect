#Requires -Version 5.1
<#
.SYNOPSIS
    Installs Pause on Disconnect for the current user: no administrator rights needed.
.DESCRIPTION
    - copies PauseOnDisconnect.exe to %LOCALAPPDATA%\Programs\PauseOnDisconnect;
    - registers a per-user scheduled task that starts it at logon and, as a watchdog, whenever the
      PC wakes from sleep, Modern Standby or hibernation (it never starts a second copy);
    - falls back to a Startup-folder shortcut if the task cannot be registered;
    - creates a desktop shortcut and starts the program.
    Running it again upgrades in place and keeps settings.json.
.EXAMPLE
    .\scripts\install.ps1
.EXAMPLE
    .\scripts\install.ps1 -SourceExe .\PauseOnDisconnect.exe -NoDesktopShortcut
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$SourceExe,
    [string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\PauseOnDisconnect'),
    [switch]$NoAutoStart,
    [switch]$NoDesktopShortcut,
    [switch]$NoStart
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$TaskName = 'PauseOnDisconnect'
$ShortcutName = 'Pause on Disconnect.lnk'
$Marker = '.pause-on-disconnect'

if (-not $SourceExe) {
    $candidates = @(
        (Join-Path $PSScriptRoot 'PauseOnDisconnect.exe'),
        (Join-Path $PSScriptRoot '..\PauseOnDisconnect.exe'),
        (Join-Path $PSScriptRoot '..\out\PauseOnDisconnect.exe')
    )
    $SourceExe = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $SourceExe) { throw 'PauseOnDisconnect.exe not found. Build it with .\build.ps1 or pass -SourceExe.' }
}
$SourceExe = (Resolve-Path $SourceExe).Path
$target = Join-Path $InstallDirectory 'PauseOnDisconnect.exe'

function New-Shortcut([string]$Path, [string]$Target, [string]$Description) {
    $shell = New-Object -ComObject WScript.Shell
    $link = $shell.CreateShortcut($Path)
    $link.TargetPath = $Target
    $link.WorkingDirectory = Split-Path $Target
    $link.IconLocation = "$Target,0"
    $link.Description = $Description
    $link.Save()
}

function Stop-RunningCopy {
    if (Test-Path $target) {
        Start-Process -FilePath $target -ArgumentList '--exit' -Wait -WindowStyle Hidden
    }
    $deadline = (Get-Date).AddSeconds(5)
    while ((Get-Date) -lt $deadline) {
        $running = Get-Process PauseOnDisconnect -ErrorAction SilentlyContinue |
            Where-Object { $_.Path -eq $target }
        if (-not $running) { return }
        Start-Sleep -Milliseconds 200
    }
    $running | Stop-Process -Force
}

function Get-TaskXml([string]$Exe) {
    $user = [Security.Principal.WindowsIdentity]::GetCurrent().Name
    $esc = [Security.SecurityElement]
    # Watchdog when waking up: Power-Troubleshooter 1 (sleep/hibernate), Kernel-Power 507 (Modern Standby).
    $query = '<QueryList><Query Id="0" Path="System">' +
        "<Select Path=`"System`">*[System[Provider[@Name='Microsoft-Windows-Power-Troubleshooter'] and EventID=1]]</Select>" +
        "<Select Path=`"System`">*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=507]]</Select>" +
        '</Query></QueryList>'
    @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.4" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo>
    <Description>Pause on Disconnect: pauses media when the audio output in use is disconnected.</Description>
    <URI>\$TaskName</URI>
  </RegistrationInfo>
  <Triggers>
    <LogonTrigger>
      <Enabled>true</Enabled>
      <UserId>$($esc::Escape($user))</UserId>
    </LogonTrigger>
    <EventTrigger>
      <Enabled>true</Enabled>
      <Delay>PT5S</Delay>
      <Subscription>$($esc::Escape($query))</Subscription>
    </EventTrigger>
  </Triggers>
  <Principals>
    <Principal id="Author">
      <UserId>$($esc::Escape($user))</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>LeastPrivilege</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <StartWhenAvailable>true</StartWhenAvailable>
    <AllowHardTerminate>true</AllowHardTerminate>
    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>7</Priority>
    <RestartOnFailure><Interval>PT1M</Interval><Count>3</Count></RestartOnFailure>
  </Settings>
  <Actions Context="Author">
    <Exec>
      <Command>$($esc::Escape($Exe))</Command>
    </Exec>
  </Actions>
</Task>
"@
}

if ($PSCmdlet.ShouldProcess($InstallDirectory, 'Install Pause on Disconnect')) {
    Stop-RunningCopy
    New-Item -ItemType Directory -Force $InstallDirectory | Out-Null
    Set-Content -Path (Join-Path $InstallDirectory $Marker) -Value 'Installed by install.ps1; uninstall.ps1 only deletes folders with this file.' -Encoding ASCII
    Copy-Item $SourceExe $target -Force
    Write-Host "Installed $target"

    $startupLink = Join-Path ([Environment]::GetFolderPath('Startup')) $ShortcutName
    if (-not $NoAutoStart) {
        try {
            Register-ScheduledTask -TaskName $TaskName -Xml (Get-TaskXml $target) -Force | Out-Null
            Write-Host "Scheduled task '$TaskName': starts at logon and when the PC wakes up"
            if (Test-Path $startupLink) { Remove-Item $startupLink -Force }
        }
        catch {
            Write-Warning "Could not register the scheduled task ($($_.Exception.Message)). Using the Startup folder instead; it starts at logon only, and the program itself still handles sleep and resume."
            New-Shortcut $startupLink $target 'Pause on Disconnect'
        }
    }

    if (-not $NoDesktopShortcut) {
        $desktopLink = Join-Path ([Environment]::GetFolderPath('Desktop')) $ShortcutName
        New-Shortcut $desktopLink $target 'Pause on Disconnect: show status, or start it if it is not running'
        Write-Host "Desktop shortcut: $desktopLink"
    }

    if (-not $NoStart) {
        Start-Process -FilePath $target
        Write-Host 'Started. Look for the headphones icon in the notification area.'
    }
}
