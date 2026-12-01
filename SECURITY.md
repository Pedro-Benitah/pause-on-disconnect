# Security policy

## Reporting a vulnerability

Please use GitHub's private vulnerability reporting: **Security → Report a vulnerability** on this
repository. Do not open a public issue for security problems.

This is a personal project maintained in spare time. Expect a first answer within about two weeks.
Only the latest release receives fixes.

## What the program does and does not do

- It makes no network requests and sends no telemetry.
- It runs as the signed-in user (`asInvoker`) and never asks for administrator rights.
- It reads audio device state and media sessions, and only pauses or resumes sessions. It does not
  record audio or read what is playing.
- It writes only to its install folder and to `%LOCALAPPDATA%\PauseOnDisconnect` (settings and a
  rotated log). Set `logDeviceNames` to `false` to keep device names out of the log.
- `uninstall.ps1` deletes the install folder only if it carries the installer's marker file, and
  refuses to delete through links.

## Verifying a release

Each release lists SHA-256 hashes in `SHA256SUMS.txt` and carries a build provenance attestation:

```powershell
gh attestation verify .\PauseOnDisconnect-1.0.0.zip -R Pedro-Benitah/pause-on-disconnect
```

You can also rebuild from the tagged source with `.\build.ps1`.
