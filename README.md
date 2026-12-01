# Pause on Disconnect

[![CI](https://github.com/Pedro-Benitah/pause-on-disconnect/actions/workflows/ci.yml/badge.svg)](https://github.com/Pedro-Benitah/pause-on-disconnect/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/Pedro-Benitah/pause-on-disconnect)](https://github.com/Pedro-Benitah/pause-on-disconnect/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

**Português:** [README.pt-BR.md](README.pt-BR.md)

Your Bluetooth headphones run out of battery, and Spotify keeps playing, now through the laptop
speakers. Pause on Disconnect is a tiny Windows tray program that pauses media the moment the audio
output **you are using** goes away, and leaves everything else alone.

![Tray menu and the notification shown after a pause](assets/menu.svg)

## What it does

| Situation | Result |
| --- | --- |
| Bluetooth headphones turned off, out of range or out of battery | **pauses** |
| USB headset unplugged, dock removed, Wi-Fi/HDMI output lost while in use | **pauses** |
| PC wakes up and the headphones used before sleep are gone | **pauses** |
| You switch the output by hand (the old device stays connected) | keeps playing |
| An output you were not using disappears (a sleeping monitor's HDMI audio) | keeps playing |
| Microphones, or a device disabled in the Sound control panel | ignored |
| Microsoft Teams (calls, meetings, ringtone) | **never touched** |

It pauses Spotify, YouTube and other sites in Chrome, Edge or Firefox, and any app that shows up in
the Windows media flyout. Optionally, it resumes what it paused if the same device comes back within
15 seconds.

## Install

1. Download `PauseOnDisconnect-<version>.zip` from [Releases](https://github.com/Pedro-Benitah/pause-on-disconnect/releases)
   and check it against `SHA256SUMS.txt`:
   ```powershell
   Get-FileHash .\PauseOnDisconnect-1.0.0.zip -Algorithm SHA256
   gh attestation verify .\PauseOnDisconnect-1.0.0.zip -R Pedro-Benitah/pause-on-disconnect   # optional
   ```
2. Extract it and run, in PowerShell:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\install.ps1
   ```

The installer needs no administrator rights. It copies the program to
`%LOCALAPPDATA%\Programs\PauseOnDisconnect`, creates a desktop shortcut, and registers a per-user
scheduled task that starts it **at logon and whenever the PC wakes up** (sleep, Modern Standby or
hibernation). The task never starts a second copy.

The executable is not code-signed, so SmartScreen may warn on first run ("More info" → "Run
anyway"). If you prefer, build it yourself; it takes a few seconds and needs nothing beyond Windows.

**Remove:** `.\uninstall.ps1` (add `-RemoveSettings` to also delete settings and logs).

## Use

Click the headphones icon in the notification area to see the output in use. Right-click for the
menu: turn the monitor on or off, resume on reconnect, notifications, start with Windows, pause now,
settings, log. Opening the desktop shortcut while it runs shows the status instead of starting twice.

Settings live in `%LOCALAPPDATA%\PauseOnDisconnect\settings.json` and are applied as soon as the file
is saved. Invalid values are logged and replaced by the defaults below.

| Key | Default | Meaning |
| --- | --- | --- |
| `enabled` | `true` | Monitor on or off |
| `switchGraceSeconds` | `3` | A device that stopped being the default this recently still counts as in use |
| `pauseCooldownSeconds` | `2` | A burst of events for one disconnection pauses once |
| `resumeOnReconnectSeconds` | `0` | Resume what was paused if the same device returns in time (`0` = never) |
| `ignoredApps` | `["teams"]` | Apps never paused, matched case-insensitively against the app id |
| `logDeviceNames` | `true` | `false` writes `device-1a2b` labels instead of device names |
| `showNotifications` | `true` | Notify only when something was actually paused |

Command line: `PauseOnDisconnect.exe --list-sessions | --pause-now | --exit | --version | --help`.

## How it works

```mermaid
flowchart LR
    A[Core Audio<br/>IMMNotificationClient] -->|state / default changed| Q[(event queue)]
    P[WM_POWERBROADCAST<br/>suspend / resume] --> Q
    Q --> W[worker thread]
    W --> D{DisconnectPolicy<br/>pure logic}
    D -->|Pause| S[System Media Transport Controls<br/>TryPauseAsync per session]
    D -->|None| L[log the reason]
    S -.->|skips| T[Teams and ignored apps]
```

- Windows reports device changes through Core Audio callbacks. They only enqueue; one worker thread
  makes every decision, so the rule needs no locks and COM objects stay in one apartment.
- `DisconnectPolicy` knows which output is the default for media and which one was the default a
  moment ago. A loss of that device pauses; a manual switch never produces a loss, so it never pauses.
- Pausing goes through the System Media Transport Controls, one session at a time. The global
  play/pause key is never sent, because Windows decides which app receives it, and that could be a call.
- On wake-up it registers with the audio service again and re-checks the output used before sleep,
  since events can be lost while desktop apps are frozen in standby. A health check every minute
  reconnects if the audio service restarted.

Design decisions and their trade-offs are recorded in [docs/adr](docs/adr).

## Known limitations

- A Chromium browser exposes one media session for the whole browser, following the most recently
  active tab. With several tabs playing, only that one is paused.
- Apps that do not integrate with the Windows media controls cannot be paused (for example, VLC with
  that option off, or pages that play through Web Audio only).
- Wired headphones in a 3.5 mm jack are detected only if the audio driver reports jack removal;
  many laptops route them as the same "Speakers" device.
- Teams in a browser tab is the browser's session and is treated like any other site.

More in [docs/troubleshooting.md](docs/troubleshooting.md).

## Privacy and security

No network access, no telemetry, no administrator rights. It writes only to its install folder and
to `%LOCALAPPDATA%\PauseOnDisconnect`. See [SECURITY.md](SECURITY.md).

## Development

Requirements: Windows 10 1809 or later with .NET Framework 4.8 (included in Windows). No SDK, no
NuGet: the build uses the C# compiler that ships with Windows.

```powershell
.\build.ps1                    # compile with warnings as errors, run the tests, smoke-test the exe
.\scripts\install.ps1          # install the build you just made
```

The decision logic (`src/Core`) has no Windows dependencies and is covered by unit tests that replay
event sequences. What needs real hardware is listed in [docs/manual-tests.md](docs/manual-tests.md).
See [CONTRIBUTING.md](CONTRIBUTING.md).

```
src/Core      decision rule, session filter, settings (pure, tested)
src/Platform  Core Audio COM interop, media sessions (WinRT)
src/App       tray icon, worker, power notifications, entry point
tests         unit tests and a dependency-free runner
scripts       install, uninstall, release packaging, icon generation, publishing checks
```

## License

[MIT](LICENSE)
