# Manual test plan

Unit tests cover the decision rule. These checks need real devices; run them before a release and
note the Windows build and devices used. Watch `%LOCALAPPDATA%\PauseOnDisconnect\logs\pause-on-disconnect.log`:
every event is written with its decision and reason.

| # | Setup | Action | Expected |
| --- | --- | --- | --- |
| 1 | Spotify playing on Bluetooth headphones | Turn the headphones off | Paused within a second, one notification |
| 2 | YouTube playing in Chrome or Edge on Bluetooth | Walk out of range | Paused |
| 3 | Music on a USB headset | Unplug it | Paused |
| 4 | Music on headphones | Switch the output to the speakers from the volume flyout | Keeps playing, log says nothing was lost |
| 5 | Music on headphones, monitor with HDMI audio | Let the monitor sleep | Keeps playing, log says "device was not in use" |
| 6 | Teams call on the headset, Spotify paused | Disconnect the headset | Teams call untouched, log says "kept ... (ignored app)" |
| 7 | Teams meeting with Spotify playing | Disconnect the headset | Spotify paused, Teams untouched |
| 8 | Music on Bluetooth | Sleep the PC, turn the headphones off, wake it | Paused right after waking, nothing plays through the speakers |
| 9 | Music on Bluetooth | Sleep and wake with the headphones on | Keeps playing (or stays as it was) |
| 10 | Resume on reconnect enabled | Turn headphones off and on within 15 s | Paused, then resumed; only the apps it paused |
| 11 | Program running | Open the desktop shortcut | Notification with the status, still one process |
| 12 | Program running | Edit `settings.json` with an invalid value | Log shows the warning, default used |
| 13 | Fresh logon | Sign out and in | Program running, task history shows the logon trigger |
| 14 | Microphone in use | Unplug a USB microphone | Nothing happens |

## Last run

Fill in with the date, Windows build, devices and results.
