# 2. Tell a disconnection from a manual switch

Status: accepted (2026-12-01)

## Context

The program must pause when the output in use disappears, and must not pause when the user switches
outputs on purpose. Windows reports both through the same callbacks: `OnDefaultDeviceChanged` and
`OnDeviceStateChanged`. When a device in use disappears, Windows may move the default to another
output *before* it reports the old device as unplugged.

## Decision

Pause only on a loss event (`NOTPRESENT`, `UNPLUGGED` or removal) for a render device that is the
current default for the console or multimedia role, or that stopped being the default within
`switchGraceSeconds` (3 s). A manual switch leaves the old device present, so it never produces a
loss event. Other cases do nothing and are logged with the reason:

- `DISABLED` is a deliberate action in the Sound control panel;
- capture devices and the communications role (calls) are out of scope;
- devices that were not in use, such as a sleeping monitor's HDMI audio.

Pause at once, not after a delay: waiting lets audio leak through the speakers, which is the problem
being solved. A cooldown (`pauseCooldownSeconds`) turns a burst of events into one pause.

## Consequences

- A switch immediately followed by unplugging the old device (within 3 s) pauses. That is rare and
  harmless.
- The rule lives in `DisconnectPolicy`, which has no Windows dependencies, so every case above is a
  unit test.
