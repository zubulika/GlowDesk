# GlowDesk

Windows 11 x64 tray brightness control for external displays using DDC/CI luminance (0x10). Quit Seelen UI and other brightness controllers first to avoid competing writes.

## Build and run

Use .NET SDK 8.0.428 or a later 8.0.4xx patch with the test packages and Windows x64 runtime packs cached for offline builds. Run in PowerShell from the repository root.

```powershell
dotnet build
dotnet test
dotnet publish src/GlowDesk -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
$exe = Resolve-Path src/GlowDesk/bin/Release/net8.0-windows/win-x64/publish/GlowDesk.exe
& $exe --probe | Out-Host
& $exe
```

Exit the tray app before probing. A second instance exits silently. Probe writes the current raw value back only if it can read it. Windows may report a generic name. A successful write confirms API acceptance only.

Left-click the sun to adjust each display. Escape or clicking elsewhere hides the popup. Ctrl+Alt+Up/Down adjusts all included displays. A GPU utility may reserve these shortcuts. If a conflict balloon appears, release the shortcut in the other app and restart GlowDesk.

Right-click to enable startup, open settings or logs, or exit. Keep the executable in a stable location before enabling startup. Restart after editing %AppData%\GlowDesk\settings.json. Defaults are a 10-point step, 10–100% limits and 150 ms debounce. Keep the lower limit above zero to avoid a black screen. Add exact probe IDs to ignoreMonitors. Identical descriptions use enumeration order, which may change after reconnecting displays.

UNKNOWN means a read failed. The slider can still write using cached values or a starting estimate of 50% with raw maximum 100. If both operations fail, the row displays “Not responding to DDC/CI”. Reopen to retry. A stalled driver can delay all displays. See %AppData%\GlowDesk\logs\glowdesk.log and %AppData%\GlowDesk\state.json.

## Install and updates

Download `GlowDesk-win-Installer.exe` for guided setup and choose the install
location, or `GlowDesk-win-Setup.exe` for Velopack's one-click per-user
install. A portable build is also available as `GlowDesk-win-Portable.zip`
from the [latest GitHub release](https://github.com/zubulika/GlowDesk/releases/latest).
The guided installer is per-user and does not normally require administrator
rights; choose a folder your Windows account can write to. GlowDesk checks for
updates on startup and applies them automatically — downloads are delta
packages, so a typical update is under 1 MB. See
[docs/releasing.md](docs/releasing.md) for the release pipeline.

To move an existing installation to another drive, uninstall it from Windows
Settings → Apps first, then run the guided installer and choose the new
location. Your settings and state remain in `%AppData%\GlowDesk\`.

## Acceptance checklist

- [ ] Build without warnings, pass tests, verify only GlowDesk.exe in publish.
- [ ] Probe identifies LM22-C201PL and reports current and maximum.
- [ ] Tray icon appears and left-click opens the popup.
- [ ] Dragging changes physical brightness.
- [ ] Both shortcuts change brightness by the configured step.
- [ ] After a joystick adjustment the next shortcut starts from that value.
- [ ] Toggle Start with Windows and check that HKCU\Software\Microsoft\Windows\CurrentVersion\Run gains and loses the GlowDesk value with the quoted executable path.
- [ ] Sleep, resume, wait three seconds and adjust again.
- [ ] Exit clears the icon and releases both shortcuts.
