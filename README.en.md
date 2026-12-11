# AudioSwitcher · Windows audio output switcher

English | [中文](README.md)

A small tray utility for Windows 10/11: favorite your playback devices and switch the default audio output with global hotkeys, the tray menu, or a compact picker. Switching sets the **Console / Multimedia / Communications** default roles together.

- Single exe, no installer, no third-party DLLs
- Chinese UI (this README is English)
- Disconnected Bluetooth favorites are reconnected automatically (e.g. a Bluetooth headset)
- The notification card updates in place, so rapid switches never queue

[Download](https://github.com/Solaire63124/audio-switcher/releases/latest) ·
[Source](https://github.com/Solaire63124/audio-switcher) ·
[Issues](https://github.com/Solaire63124/audio-switcher/issues)

![Switch notification](docs/toast.png)

![Bluetooth reconnect demo](docs/demo.gif)

> Tested on Windows 11; Windows 10 1903+ should work. Personal device names in screenshots are redacted.

## Features

| Feature | Description |
| --- | --- |
| Favorites | The settings window lists active playback devices by default; enable “Show disconnected / disabled devices” to favorite a headset before it is connected |
| Cycle switching | Cycles through favorites; disconnected Bluetooth favorites are included and will be woken up, disconnected non-Bluetooth devices are skipped |
| Quick picker | Compact popup with favorites and all devices; keyboard-driven |
| Bluetooth reconnect | For a disconnected Bluetooth favorite, finds the paired device, requests A2DP/HFP, triggers a WinRT connection, then switches output |
| Notification card | Custom topmost card, updated in place on rapid switches; fades after ~2.4 s, click to dismiss |
| Tray menu | Switch devices, favorite the current device, manage favorites, settings, auto-start |
| Global hotkeys | Recordable Ctrl/Alt/Win combinations, F1–F24 and media keys; bare letters/Tab/Space are rejected |
| Auto refresh | Device changes, Bluetooth connections and external default-device changes are picked up by polling |
| Single instance | Running the exe again opens the settings window of the running instance |
| Auto-start | Writes the current user's `HKCU\...\Run` entry; starts hidden in the tray |

## Screenshots

| Settings | Picker |
| --- | --- |
| ![Settings](docs/settings.png) | ![Picker](docs/picker.png) |

A disconnected Bluetooth favorite is shown as “未连接 · 点击连接” (disconnected · click to connect):

![Bluetooth favorite](docs/picker_bluetooth.png)

Cycling onto an offline Bluetooth headset first shows “正在连接蓝牙设备” (connecting Bluetooth device):

![Cycle Bluetooth](docs/cycle_bluetooth.png)

## Install

1. Download `AudioSwitcher.exe` from [Releases](https://github.com/Solaire63124/audio-switcher/releases/latest).
2. Put it in a normal folder, e.g. `%LOCALAPPDATA%\Programs\AudioSwitcher` or the Desktop.
3. Run it. The tray icon may be in the overflow area (`^`); look for the blue speaker.
4. On first run (no settings file) the settings window opens: pick favorites, order them, record hotkeys, save.

No administrator rights, services or drivers are required.

> **Do not run `dist\AudioSwitcher.exe` directly** if the project lives in a managed / low-integrity workspace: the file carries `Mandatory Label\Low`, so Windows starts it as a Low-integrity process, the taskbar refuses its tray icon, and hotkeys may be restricted. Use the release download, or copy the exe to a normal folder with `deploy.ps1`.

### SmartScreen / “Internet security settings blocked…”

The exe is self-signed with a certificate that Windows does not trust by default. SmartScreen may show “Windows protected your PC”: choose **More info → Run anyway**. If Windows shows “Internet security settings blocked one or more files”, click OK, or right-click the exe → Properties → Unblock.

## Usage

### Tray

- **Left click**: open the quick picker.
- **Right click**: switch devices, favorite the current device, manage favorites, settings, auto-start.

### Default hotkeys

| Action | Default |
| --- | --- |
| Next favorite | `Ctrl+Alt+PageDown` |
| Previous favorite | `Ctrl+Alt+PageUp` |
| Quick picker | `Ctrl+Alt+Home` |

All three can be re-recorded in Settings; they must be different.

### Picker

`↑` / `↓` select, `Enter` switch, `Space` favorite/unfavorite, `Esc` close. Disconnected Bluetooth favorites show “未连接 · 点击连接”; press Enter to connect.

### Favorites and cycling

- Favorites are stored in order; the cycle hotkeys follow that order.
- With no favorites, cycling falls back to all currently active devices.
- Disconnected **Bluetooth** favorites are included and will trigger a connection. Disconnected wired/HDMI/virtual devices are skipped.
- Pressing a hotkey while a Bluetooth connection is in progress shows the target device and “please wait” instead of starting a second attempt.

### Bluetooth reconnect

For a disconnected Bluetooth favorite:

1. Find the paired device by name in Windows.
2. Request A2DP/HFP via `BluetoothSetServiceState` and trigger a connection with WinRT `BluetoothDevice`.
3. Wait up to ~30 seconds for the audio endpoint to become active.
4. Set it as the default output and show a notification.

The device must be **paired, powered on and in range**, with Bluetooth enabled. A headset that is off cannot be connected by software; the app will report failure and you can connect it manually in Windows Settings.

### Notifications

Notifications are custom topmost cards, not Windows toast notifications:

- Rapid switches reuse the same card and update it **in place**, so nothing queues;
- The card fades after ~2.4 s; click to dismiss;
- It is independent of Focus Assist / notification settings; the app's “show notification on switch” setting controls it.

## Configuration

Default paths:

```
%APPDATA%\AudioSwitcher\settings.json
%APPDATA%\AudioSwitcher\app.log
```

If a portable settings file exists next to the exe:

```
<exe folder>\AudioSwitcherData\settings.json
```

that portable file wins. If `%APPDATA%` is not writable (e.g. a restricted terminal), the app falls back to `AudioSwitcherData\` next to the exe. The “Open config folder” button in Settings opens the directory actually in use.

Favorites are matched by device ID first, then by a normalized device name. Bluetooth reconnects often create a new endpoint ID; when an active endpoint with the same name is found, the favorite ID is migrated automatically.

Delete `settings.json` to reset.

## Requirements

- Windows 10 (1903+) / Windows 11, x64
- .NET Framework 4.8 (included in Windows 10 1903+ / Windows 11)
- Windows 10/11 WinRT Bluetooth APIs (built in)

## Build

Prerequisites:

- Visual Studio 2019/2022/2026 Build Tools (Roslyn `csc.exe`)
- .NET Framework 4.0 reference assemblies
- **Windows 10/11 SDK** (`Windows.winmd`; needed for the WinRT Bluetooth APIs)
- .NET Framework 4.8 runtime

No .NET SDK, NuGet packages or third-party libraries are required.

```powershell
.\build.ps1
# or build.cmd
```

If script execution is blocked:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

`build.ps1` locates the VS WinRT facades and `Windows Kits\10\UnionMetadata\...\Windows.winmd`. Output:

```
dist\AudioSwitcher.exe   (~136 KB unsigned; 146,512 bytes / ~143 KB signed in Releases; no third-party DLLs)
```

### Deploy to a normal folder (optional)

If `dist` is inside a managed workspace, the exe carries the Low label. From a normal Explorer / PowerShell (not the Low chat terminal):

```powershell
.\deploy.ps1
```

It copies the exe to `%LOCALAPPDATA%\Programs\AudioSwitcher`, preserves an existing `AudioSwitcherData\settings.json`, creates/refreshes a Desktop shortcut and starts the app. You can also copy the exe (and optional `AudioSwitcherData`) manually.

### Code signing

Release builds are signed with a **self-signed certificate**. The public certificate is [codesign.cer](codesign.cer); the private key is not in the repository.

- Self-signed certificates are not trusted by Windows by default, so SmartScreen may still warn. To trust this certificate, import it into “Trusted Root Certification Authorities” and “Trusted Publishers”:

```powershell
Import-Certificate -FilePath .\codesign.cer -CertStoreLocation Cert:\CurrentUser\Root
Import-Certificate -FilePath .\codesign.cer -CertStoreLocation Cert:\CurrentUser\TrustedPublisher
```

- Sign a local build:

```powershell
.\sign.ps1
```

The script finds a code-signing certificate whose subject contains `Solaire63124`; it also accepts `-Thumbprint` or `-PfxPath/-PfxPassword`. To create a self-signed certificate:

```powershell
New-SelfSignedCertificate -Type CodeSigningCert `
  -Subject "CN=Solaire63124 AudioSwitcher, O=Solaire63124" `
  -CertStoreLocation Cert:\CurrentUser\My
```

### GitHub Actions

[`.github/workflows/build.yml`](.github/workflows/build.yml):

- Push to `main` / PR: build and upload the `AudioSwitcher.exe` artifact;
- Push a `v*` tag: build; package and create a **draft release** only when the signing secrets are configured, otherwise upload the artifact only;
- Set repository secrets `CODESIGN_PFX_BASE64` and `CODESIGN_PFX_PASSWORD` to sign in CI; without them the build stays unsigned and no release assets are generated.

## Project layout

```
src\Program.cs         Entry point, single instance, Low-integrity check
src\TrayApp.cs         Tray icon, menu, cycling/switching, notifications, Bluetooth coordination
src\AudioManager.cs    Core Audio COM interop (enumeration, default device)
src\KeyboardHook.cs    WH_KEYBOARD_LL global hotkey hook / recorder
src\BluetoothAudio.cs  Paired Bluetooth lookup, A2DP/HFP, WinRT connection
src\FavoriteDevices.cs Favorite ID/name resolution for changing Bluetooth endpoint IDs
src\Integrity.cs       Process vs. shell integrity check
src\SettingsForm.cs    Settings window
src\PickerForm.cs      Quick picker
src\ToastForm.cs       In-place notification card
src\AppSettings.cs     Settings, JSON, auto-start
app.manifest           DPI / theme / permissions manifest
assets\app.ico         Icon
tools\make_icon.py     Icon generator (optional)
tools\make_demo_gif.py Demo GIF generator
README.md              Chinese README
README.en.md           This file
ROADMAP.md             Planned work
LICENSE                MIT
sign.ps1               Code-signing script
codesign.cer           Self-signed certificate (public key)
.github\workflows\build.yml  CI
```

## How it works

- **Enumeration / switching**: Windows Core Audio `IMMDeviceEnumerator` + `IPolicyConfig.SetDefaultEndpoint` for Console, Multimedia and Communications; errors from the communications role are ignored if the other two succeed.
- **Hotkeys**: `WH_KEYBOARD_LL` low-level keyboard hook; the recorder shows the VK/scan code Windows actually receives.
- **Bluetooth**: `BluetoothFindFirstDevice` / `BluetoothSetServiceState` to find the paired device and request A2DP/HFP, then WinRT `BluetoothDevice.FromBluetoothAddressAsync` + `GetRfcommServicesAsync`; afterwards the audio endpoint is polled until active.
- **Notifications**: one reusable topmost WinForms card; a new notification only updates the text and resets the timer, avoiding the native balloon queue.

## Limitations

- The exe is self-signed, not signed by a trusted CA; SmartScreen may still warn.
- No installer, auto-update or crash reporting.
- No profiles, per-app routing, volume/mute controls; combine with SoundSwitch / AudioSwitch / EarTrumpet if needed.
- Bluetooth reconnect requires a paired, powered, in-range device.
- Cycling onto an offline Bluetooth favorite can wait up to ~30 seconds; use the tray/picker for explicit switching if you prefer.
- UI is Chinese only.
- No automated tests/CI beyond the build workflow; `TrayApp.cs` is large.

## FAQ

**Tray icon missing?**
- Check the overflow area (`^`).
- If the exe carries a Low integrity label, the taskbar refuses it; copy it to the Desktop/`%LOCALAPPDATA%`.
- Windows may hide new tray icons; enable it in Settings → Personalization → Taskbar → Other system tray icons.
- Check `app.log` in the config directory.

**Cycling says “only one device available”?**
The cycle includes disconnected Bluetooth favorites. If only one device is reported, either there is only one active device and no usable offline Bluetooth favorite, or the Bluetooth favorite was removed. Add the headset to favorites and retry.

**Fn+Tab does nothing?**
Fn is usually handled by keyboard firmware and is not sent to Windows; AutoHotkey/PowerToys usually cannot see it either. If the recorder only shows `Tab`, the keyboard does not report Fn. Map Fn+Tab to `Ctrl+Alt+PageDown` in the keyboard software, or use the default hotkeys.

**SmartScreen / “Internet security settings blocked…”?**
Self-signed exe: choose More info → Run anyway. For the attachment-manager prompt, click OK or unblock the file in Properties. See “Code signing” to trust `codesign.cer`.

**Settings won't save?**
The app tries `%APPDATA%\AudioSwitcher\` first; if that fails it falls back to `AudioSwitcherData\` next to the exe. The settings window shows the actual directory; include the error and `app.log` in a report if both fail.

**Bluetooth connection fails?**
- Make sure the device is paired, powered on and in range, with Bluetooth enabled.
- Connect it once manually in Windows Settings to verify the device.
- Check the “蓝牙连接请求” and “WinRT 蓝牙” lines in `app.log`; they include the matched device, address and WinRT result.

**Hotkey does nothing?**
- Another app may own the combination; try another.
- Do not run as administrator (not required); UIPI can restrict hooks.
- Check that `AudioSwitcher.exe` is still running.

**Why not native Windows notifications?**
`ShowBalloonTip` ignores the timeout on Windows 10/11, the shell controls how long it stays, and only one balloon displays at a time. Rapid switches would show stale state, so the app uses an in-place custom card instead.

## Similar projects

Not a ranking; related projects:

| Project | Notes | Difference |
| --- | --- | --- |
| [SoundSwitch](https://github.com/Belphemur/SoundSwitch) | C#, GPL-3.0, ~3.6k stars, active; tray, hotkeys, profiles, per-app rules, CLI, installer/auto-update | Much more mature and feature-rich; larger; focuses on currently available devices, does not emphasize offline Bluetooth reconnect |
| [AudioSwitch](https://github.com/sirWest/AudioSwitch) | C#/.NET WPF, Apache-2.0, ~1.1k stars; tray, hotkeys, volume/mute, playback/recording switching | Broader audio controls; no offline Bluetooth reconnect |
| [Audio Device Switcher](https://github.com/josetr/AudioDeviceSwitcher) | C#, Apache-2.0, ~55 stars; hotkey cycling, offline command mode | Closest to cycle switching; no tray favorites or Bluetooth reconnect |
| [ToothTray](https://github.com/m2jean/ToothTray) | C++, ~280 stars; tray connect/disconnect for Bluetooth audio | Only connects Bluetooth; does not switch the default output or manage favorites |
| [EarTrumpet](https://github.com/File-New-Project/EarTrumpet) | C#/WPF, ~11.6k stars; per-app volume mixer | Not a default-output switcher; complementary |

This project combines “favorites + cycle/picker + offline Bluetooth reconnect + queue-free notifications” in a ~143 KB self-signed exe. ToothTray only connects the headset; this app turns “connect → switch default → favorite” into one action.

## Roadmap

See [ROADMAP.md](ROADMAP.md). Volume/mute, input/output switching, profiles and CLI are not implemented yet; the current release focuses on the single exe, Bluetooth reconnect, notifications and the release pipeline.

## License

MIT License, see [LICENSE](LICENSE). No code from SoundSwitch (GPL-3.0) or other GPL projects was copied; those projects are referenced for comparison only.
