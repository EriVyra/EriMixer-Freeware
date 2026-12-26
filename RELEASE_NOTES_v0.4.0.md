# EriMixer v0.4.0

EriMixer is a free Windows 11 x64 audio mixer. No account, ads, subscription, analytics or automatic crash uploads. Optional support: https://ko-fi.com/erivyra

## What's new
- Choose an output device per application using the arrow beside Mute, or select Default (System) to clear the override.
- Applications routed away from the default output remain available for volume and mute control.
- Device availability, saved preference checkmarks and clear routing-error feedback.
- Privacy improvements: executable paths used for internal application identity are not displayed in the fallback label or tooltip; release builds omit developer debug paths.

## Download and install
- EriMixer-0.4.0-x64.msi: per-user Windows installer; exit the existing tray copy before installation or upgrade.
- EriMixer-0.4.0-portable-x64.zip: extract and run EriMixer.exe; exit any existing instance first.
- SHA256SUMS.txt: verify both packages before opening them.

Requires Windows 11 x64 and the .NET 8 Desktop Runtime (x64), not bundled. The app and MSI are unsigned; download only from the official release and verify checksums. Settings remain local under %LOCALAPPDATA%\EriMixer.

## Known limitations
- Application routing uses an undocumented Windows interface. A checkmark represents the saved preference; some apps need playback restarted or ignore the preference if they manage their own device, exclusive mode or ASIO. Windows manages device fallback and reconnection. System Sounds cannot be routed individually.
- Input-device switching has not been verified with two active microphones. The final privacy-hardened build passed installation and routing smoke tests; other basic desktop functionality passed the previous candidate playtest. Direct upgrade from v0.3.0, startup-on upgrade, repair/uninstall and the full portable workflow are not individually revalidated in this release cycle.

See PRIVACY.md for local data handling and THIRD-PARTY-NOTICES.txt for dependency licensing.
