# 3. Pause each media session, never send the global media key

Status: accepted (2026-12-01)

## Context

The simplest way to pause is to send `VK_MEDIA_PLAY_PAUSE`. Windows then decides which app receives
it: possibly a paused app (which would start playing) or Microsoft Teams during a call.

## Decision

Use `GlobalSystemMediaTransportControlsSessionManager`, list every session, and call `TryPauseAsync`
only on sessions that are `Playing` and whose app id does not match `ignoredApps` (default `teams`,
compared case-insensitively; it matches both `MSTeams_8wekyb3d8bbwe!MSTeams` and classic Teams).
Remember which app ids were paused so that the optional resume only touches those.

## Consequences

- Nothing that is already paused can start playing, and Teams is never touched.
- Apps that do not register a media session cannot be paused (documented limitation).
- A Chromium browser has one session for all tabs; only the tab that owns it is paused.
