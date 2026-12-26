# EriMixer privacy

EriMixer is a local Windows audio utility. It does not include accounts, advertising, analytics, telemetry, automatic crash uploads, or an update checker. It does not record microphone or playback audio.

## Data handled on your computer
- Windows audio-device names and IDs, audio-session process IDs, volume/mute state and selected output preferences are read to display and control the mixer. Executable paths are used in memory to distinguish apps that share a filename and to retrieve icons; the visible fallback label uses only the file name.
- Windows handles the persisted per-app output preference and default input/output devices. EriMixer does not keep its own routing database or reapply preferences in the background.
- Global shortcuts use Windows RegisterHotKey; EriMixer responds to the shortcuts you configure, rather than capturing ordinary typing.
- Themes and hotkeys are stored locally under `%LOCALAPPDATA%\EriMixer`. Start with Windows uses the current user's Run registry entry. Uninstall leaves settings intact so you can reinstall without losing them; delete that settings folder yourself after uninstall if desired. Windows audio preferences are managed separately.
- If an unhandled UI error occurs, the application may write `last-error.txt` in its local settings directory. This is not uploaded automatically. It may contain local system information or paths; review and redact logs before sharing them.

EriMixer has no application-level network feature. Windows, .NET, audio drivers, and GitHub downloads are separate software and services subject to their own policies. This privacy statement is based on source and package review, not a guarantee about every external component or operating-system behavior.
