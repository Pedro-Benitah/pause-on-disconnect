# Contributing

Issues and pull requests are welcome. For bugs, include the Windows build, the device type
(Bluetooth, USB, jack), the media app and the relevant lines of the log, with device names removed
if you prefer.

## Build and test

```powershell
.\build.ps1
```

It compiles with warnings as errors, runs the unit tests and checks that the program starts. CI runs
the same script, plus a secret scan and a check for personal data.

## Guidelines

- Keep `src/Core` free of Windows APIs. A behaviour change starts with a test in `tests/CoreTests.cs`
  that reproduces it; a bug fix starts with a failing test.
- If it can only be checked with real hardware, add a row to `docs/manual-tests.md`.
- A decision that is not obvious from the code gets a short ADR in `docs/adr`.
- Small commits with [Conventional Commits](https://www.conventionalcommits.org/) messages (`feat:`,
  `fix:`, `docs:`, `test:`, `ci:`).
- Update `CHANGELOG.md` under *Unreleased*. Changes to `settings.json` or the command line are
  marked as such.

## Before opening a pull request

- [ ] `.\build.ps1` passes
- [ ] Tests cover the change, or the manual test plan was updated
- [ ] No personal paths, device names or logs in the diff
- [ ] README and CHANGELOG updated when behaviour changed

## Releasing (maintainer)

1. Move *Unreleased* to a new version in `CHANGELOG.md` and update `VERSION`.
2. Commit, tag `vX.Y.Z` on `main` and push the tag. The release workflow checks that the tag matches
   `VERSION`, builds, attests and publishes.
