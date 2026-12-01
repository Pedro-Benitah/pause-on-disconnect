# Changelog

All notable changes are recorded here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/)
and the project uses [Semantic Versioning](https://semver.org/). The settings file and the command-line
options are the public interface: an incompatible change to either bumps the major version.

## [Unreleased]

## [1.0.0] - 2026-12-01

### Added

- Pauses media when the audio output in use is disconnected (Bluetooth, USB, Wi-Fi/HDMI), through
  the System Media Transport Controls, one session at a time.
- Manual output switches, unused outputs, microphones and devices disabled by the user never pause.
- Microsoft Teams is never paused; the ignore list is configurable.
- Re-checks the output after waking from sleep, Modern Standby or hibernation, and registers with
  the audio service again; a health check reconnects if the audio service restarts.
- Optional resume when the same device comes back within a configurable window, limited to the
  apps it paused.
- Tray icon with status and menu, notification only when something was paused, English and
  Portuguese (Brazil) interface.
- `settings.json` validated on load and applied when saved; invalid values fall back to defaults.
- Per-user installer and uninstaller: scheduled task at logon and on wake-up, desktop shortcut, no
  administrator rights.
- Unit tests for the decision rule, CI on Windows, releases with SHA-256 and build provenance.

[Unreleased]: https://github.com/Pedro-Benitah/pause-on-disconnect/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/Pedro-Benitah/pause-on-disconnect/releases/tag/v1.0.0
