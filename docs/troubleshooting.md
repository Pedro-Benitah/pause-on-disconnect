# Troubleshooting

Start with the log: right-click the tray icon → **Open log**, or open
`%LOCALAPPDATA%\PauseOnDisconnect\logs\pause-on-disconnect.log`. Each event is written with the
decision and the reason.

## Nothing was paused

- Run `PauseOnDisconnect.exe --list-sessions` while the app plays. If the app is not listed, it does
  not integrate with the Windows media controls and cannot be paused.
  - Firefox: `media.hardwaremediakeys.enabled` must be `true` in `about:config` (it is by default).
    Restarting Firefox fixes sessions that were not registered.
  - VLC: enable the system media controls option.
- If the log says `device was not in use`, the device that disappeared was not the default output for
  media. Check which output Windows was using (tray icon tooltip).
- If the log shows no event at all, the driver did not report the disconnection. Wired 3.5 mm
  headphones on many laptops are the same "Speakers" device and produce no event.
- If the log says `monitor turned off by the user`, enable it in the tray menu.

## It paused when it should not have

Look for the line that triggered it. A device that drops and comes back right away (a flaky
Bluetooth link) is a real disconnection for Windows. Turn on **Resume if reconnected within 15 s** in
the tray menu to undo such pauses automatically.

## Two icons, or it does not start

- One copy runs per user; a second start only shows the status. If an old icon stays in the
  notification area, hover it: Windows removes icons of processes that are gone.
- Check the task: `Get-ScheduledTaskInfo PauseOnDisconnect`. The result `0x800710E0` after a wake-up
  only means the copy that was already running was kept.
- Run `.\install.ps1` again to repair the task and the shortcuts; settings are kept.

## Stop it or remove it

- Temporarily: tray menu → turn off **Pause on disconnect**, or **Exit**.
- From starting with Windows: tray menu → **Start with Windows**.
- Completely: `.\uninstall.ps1` (add `-RemoveSettings` to delete settings and logs).
