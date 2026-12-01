# 4. Start at logon and on wake-up with a per-user scheduled task

Status: accepted (2026-12-01)

## Context

The program must be running after boot and after the PC wakes up, without administrator rights.
A desktop process survives sleep, but on Modern Standby desktop apps are frozen, events can be lost,
and a crash would go unnoticed until the next logon.

## Decision

`install.ps1` registers a task for the current user with:

- a logon trigger that names the user (a non-administrator cannot register a logon trigger for all
  users);
- an event trigger on `Microsoft-Windows-Power-Troubleshooter` 1 (resume from sleep or hibernation)
  and `Microsoft-Windows-Kernel-Power` 507 (exit from Modern Standby), acting as a watchdog;
- `MultipleInstancesPolicy=IgnoreNew`, no execution time limit, allowed on battery, restart on failure.

The program also handles resume itself (`RegisterSuspendResumeNotification`): it registers with the
audio service again and re-checks the output used before sleep. A named mutex guarantees one copy.
If the task cannot be registered, the installer falls back to a Startup-folder shortcut.

## Consequences

- No elevation prompt at install or run time.
- The tray menu can enable or disable the task with `schtasks /Change`, still without elevation.
