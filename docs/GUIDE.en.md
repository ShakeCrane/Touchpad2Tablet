# Touchpad 2 Tablet · User guide

[Home and issue reporting](../README.en.md) · [简体中文](GUIDE.md) · [English](GUIDE.en.md) · [日本語](GUIDE.ja.md) · [한국어](GUIDE.ko.md)

## Status

| | |
|---|---|
| Version | **v1.28.2** LTS (installer plus the virtual tablet backend; see the release page) |
| Platform | Windows 10 / 11 x64 (verified on Windows 11 26200) |
| Distribution | Single self-contained exe; no .NET install; no admin rights for normal use |
| Licence | **MIT**, free and open source; third-party notices in [THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md) |
| Device support | any **Windows Precision Touchpad**; only Goodix `27C6:0F9A` was verified on real hardware |
| Optional driver | The virtual tablet backend needs a signed USB/IP client driver (below) |
| Verified on | 3072×1920 @200% display, Goodix TOPS010 touchpad (27C6:0F9A), osu!lazer 2026.1117.0, osu!stable 1.3.3.8 |

Item-by-item acceptance results, including everything **not** tested, are in
[docs/ACCEPTANCE.md](ACCEPTANCE.md).

## What it does

```
Precision Touchpad (Raw Input contacts)
        │  normalised coordinates + contact state
        ▼
Area mapping (crop / invert / rotate)
        │
        ▼
Activation rules (always on / whitelist / blacklist / always off)
        │
        ├─→ VMulti pen      → Windows HID pen (WM_POINTER + promoted mouse)
        └─→ Virtual tablet  → a real USB HID tablet over USB/IP, visible to OTD/lazer
```

> Terms: **OTD** is OpenTabletDriver, the tablet layer built into osu!lazer. **USB/IP** moves a USB device
> into this machine over a network protocol; here it makes Windows believe a real tablet was plugged in.

## Two output backends

| Backend | Use it when | What you get | Cost |
|---|---|---|---|
| **VMulti pen** | no USB/IP driver, but a signed `vmulti` driver is still needed once (one admin prompt) | Absolute pen input; osu!stable and lazer both receive it; no drag in menus | lazer's Tablet settings stay empty (it only accepts devices from its embedded OTD list) |
| **Virtual tablet** (USB/IP) | per-area mapping, rotation and pressure thresholds in lazer | lazer detects it as `Waltop Slim Tablet 5.8"` and its Tablet page works | signed USB/IP driver plus one admin prompt |
  **This is not an anti-cheat bypass**: the app only reads HID reports from your touchpad and emits
  standard pen input; it does not read game memory, inject into processes, or modify game files.

Setup checks both drivers before it finishes. It requests elevation once if needed, verifies the result and preserves conflicting drivers. You can skip launching the app after setup.

**Do I need to install a driver?** Yes, once: the virtual tablet needs a signed
driver, and so does the pen backend. If it is missing, the first page shows an orange note with an
"install driver" button - Windows may request elevation and a restart. Without either driver the app still reads the
touchpad and shows contacts; it just cannot output a pen.

Only one backend runs at a time, and only while the app is active: deactivation lifts the pen and
unmounts the virtual device immediately.

## Features

- **Device identification** through Raw Input: VID/PID, HID axis ranges, report length, physical size.
- **Absolute output**: single-finger contact becomes an absolute pen position; measured landing error
  ≤ 1.4 px, pressure accepted by the system (0–1023).
- **Two click semantics**: *move only* (default; click with the keyboard, no accidental dragging) and
  *click on contact* (tablet-style tap).
- **Area mapping**: left/top offset plus width/height percentages, X/Y inversion, ±45° rotation, with a
  **live preview** that shows physical size and the current finger position.
- **One-click alignment**: fill / 16:9 / 4:3 / 1:1 / the current output display's aspect - picks a centred
  region of that shape on the pad.
- **Output range**: the whole virtual desktop, the primary display, or one specific display.
- **Standalone touch test** on the device page: a listen-only session that opens no output backend, installs
  no mouse filter and is independent of the activation mode.
- **Rescue paths**: `--safe` (ignores dangerous settings and writes nothing), automatic recovery from a
  degenerate mapping area, and a `settings.json.bak` written before every save.
- **Native input filter**: filters the touchpad's own relative motion only while the app works, only
  swallows pen-promoted events, never real mouse buttons, and expires 250 ms after the last pen report.
- **Four activation modes**: always on / whitelist (default) / blacklist / always off, switchable from
  the tray at any time.
- **Foreground detection**: WinEvent hook with a 250 ms watchdog; pauses safely when the foreground is
  unknown.
- **Emergency stop**: `Ctrl+Alt+F12` pauses and releases the pen; the tray "quit" stops everything.
- **Autostart**: current-user Run key only, toggleable.
- **Diagnostics**: one-click JSON report, stored locally and never uploaded.

## Screens

Dark, card-based, organised around one question: what is happening right now (working or not, why,
which backend, which device). There are five pages:

| Page | What it holds |
|---|---|
| Start | activation modes, input check and a prefilled GitHub issue draft |
| Games | lists and per-game output overrides. Automatic mode selects the virtual tablet for osu! lazer and for Estella with its built-in tablet enabled. Other games default to the virtual pen |
| Feel | mapping area with live preview, alignment presets, click behaviour, pen pressure |
| Advanced | backend choice, activation rules, native-mouse filter, hotkey, autostart |
| Diagnostics | touch canvas, check results, and the JSON report |

The screenshots under `docs/ui/` are from an older five-page build; [docs/ui/README.md](ui/README.md) says
which of them still describe the current window.

More in [docs/ui/README.md](ui/README.md).

## Install

### Installer (recommended)

1. [Download the latest release](https://github.com/ShakeCrane/Touchpad2Tablet/releases/latest) and run the file ending in **-setup.exe**. Quit the old version from the tray before upgrading.
2. Leave automatic driver preparation selected. Approve the Windows prompt if a driver is missing. Restart only if prompted.
3. Open Touchpad 2 Tablet from Start if it did not launch. Follow any prompt on the first card. “Waiting for game” means you can switch to a game.

### Portable ZIP

Extract the ZIP to a writable folder and run Touchpad2Tablet.exe. If prompted, prepare the drivers on the Start page.

### Installed mode (optional, no administrator rights)

If you want a Start Menu entry and an entry under Settings -> Apps:

```powershell
powershell -ExecutionPolicy Bypass -File tools\install-app.ps1           # installs to %LOCALAPPDATA%\Programs\Touchpad2Tablet
powershell -ExecutionPolicy Bypass -File tools\install-app.ps1 -Desktop  # also create a desktop shortcut
powershell -ExecutionPolicy Bypass -File tools\install-app.ps1 -Uninstall # remove it (settings and logs are kept)
powershell -ExecutionPolicy Bypass -File tools\install-app.ps1 -Purge     # also delete settings and logs
```

Everything it touches is per user: `%LOCALAPPDATA%\Programs\Touchpad2Tablet`, a Start Menu shortcut
and an `HKCU\...\Uninstall` entry. It never requests elevation and never writes to `HKLM` - the optional kernel drivers are the exception and need one admin prompt.

### Enabling lazer's Tablet settings (virtual tablet backend)

One admin step installs a signed USB/IP client driver
([usbip-win2](https://github.com/vadimgrn/usbip-win2), WHLK certified / Microsoft signed, BSD-2-Clause):

```powershell
# in the app folder, from an elevated PowerShell
powershell -ExecutionPolicy Bypass -File tools\install-virtual-tablet.ps1
```

The script downloads a pinned release, verifies its SHA256 and Authenticode signature, then
installs silently. It does **not** disable Secure Boot, memory integrity, driver signature enforcement
or enable test signing. New profiles choose the output automatically.
Uninstall with the same script plus `-Uninstall`.

### Build from source

```powershell
dotnet build src\Touchpad2Tablet.App\Touchpad2Tablet.App.csproj -c Release
dotnet test  tests\Touchpad2Tablet.Tests\Touchpad2Tablet.Tests.csproj -c Release
dotnet publish src\Touchpad2Tablet.App\Touchpad2Tablet.App.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish\win-x64
```

## Quick start

In builds with the guided tour, the first launch highlights one control at a time. Press Esc to skip or click Quick tour at the bottom to replay. Report issue is always in the bottom right. On v1.28.2, scroll down on Home instead.

1. Switch to the game. In its menu, touch the left side of the pad, lift and touch the right. The pointer should jump between the two positions. Use the keyboard to hit notes.
2. For another game, select Home → Add game and choose the actual game executable. Keep the default whitelist to use the touchpad normally on the desktop.
3. Press **Ctrl + Alt + F12** to pause or resume. A grey dot means paused. If fullscreen hides the indicator, use the tray menu.

### Estella

Enable the built-in tablet in Estella. Switch back to the game to refresh detection. Raw mouse input can stay enabled. If a saved override forces the virtual pen, open Games, select the matching Estella installation and choose Recommended. If it says Inherited, check the parent Estella entry too.

## Recommendations for osu!

**osu!lazer**

- For in-game tablet area/rotation/pressure threshold: automatic mode selects the virtual tablet. Open
  `Settings → Input → Tablet` to check for the device.
- For absolute aiming without dragging: keep *move only* and tap with the keyboard.
- The virtual pen requires the VMulti driver and does not expose tablet area or rotation controls in lazer.

**osu!stable**

- Keep the defaults: `RawInput = 0`, `MouseSpeed = 1`, `AbsoluteToOsuWindow = 0`, `Tablet = 0`,
  `SkipTablet = 0`.
- Use the recommended virtual pen for stable. Its promoted mouse events place the pointer on the game UI.
- Do not enable RawInput just to make the cursor move: that bypasses absolute positioning.

## Files

| What | Where |
|---|---|
| Settings | `%LOCALAPPDATA%\Touchpad2Tablet\settings.json` |
| Logs | `%LOCALAPPDATA%\Touchpad2Tablet\logs\app-*.log` |
| Diagnostic report | `%LOCALAPPDATA%\Touchpad2Tablet\Reports\` |

Settings are written atomically (temp file + replace) with schema migration, so upgrades keep your choices.

## Moving to a new machine / troubleshooting

Maintainers and collaborators: see the **15 minute checklist** in
[docs/QUICK-VERIFY.md](QUICK-VERIFY.md) - install, run `tools\self-check.ps1`,
open the app and read the first page, play once, and export a report if something is wrong.

Users do not need any of that: the first page states what is wrong, and the diagnostics page has the
checklist and the report.

## Evidence

Which claims are **measured**, which are only **code level**, and which were **withdrawn** is listed in [docs/EVIDENCE.md](EVIDENCE.md), each with a command to re-run.

## Command line

| Flag | What it does | When to use it |
|---|---|---|
| `--prepare-pen` | Check and install the virtual pen if missing, skipping conflicting drivers | Legacy setup support |
| `--verify-driver-packages` | Download both packages into a fresh temporary directory and verify hashes and signatures | Release check only. No installation or elevation. Returns 0 on success |
| `--check-game-drivers` | Probe both drivers without opening a window | Setup only |
| `--install-game-drivers` | Prepare missing drivers with elevation | Setup passes the result via `--setup-result` |
| `--safe` | Ignores the mapping and click settings for this session, uses only the whitelist and the virtual pen, and never writes the profile back | The pointer misbehaves after a settings change |
| `--trace-reports` | Writes every report sent to the virtual tablet to the log (roughly 20 per second) | Working out why the position is off while the game is open |
| `--probe` | Runs one device probe, writes `Reports\device-probe.json`, and exits without opening a window | For local inspection. Use the in-app draft for public issues |
| `--minimized` | Goes straight to the tray, but only when "start minimised" is on | That is how autostart launches it |

Example: `"C:\...\Touchpad2Tablet.exe" --safe`

## Troubleshooting

For a problem in a game, open **Report issue** within two minutes of switching out, before running the touch test. The test replaces the previous capture. Add what you saw to the draft before submitting. [Report a startup or installation issue](https://github.com/ShakeCrane/Touchpad2Tablet/issues/new?template=device-compatibility.md) even if the app cannot open.

| Symptom | First check |
| --- | --- |
| No response | Follow any driver prompt on Home. Select No response to touch and draw circles with one finger for 30 seconds. |
| Touch detected but aim is wrong | Check the selected game and output under Games. For Estella see [the game instructions](#estella). |
| No device in lazer | Switch to the game, then check Settings → Input → Tablet. If missing, check the driver prompt in T2T. |
| Mapping stays on at the desktop | Select Home → When to run → Allowlist. Closing the window keeps T2T in the tray. |
| Need to stop now | Press Ctrl + Alt + F12, or pause from the tray. |

A full JSON report is optional. Keep it local and see [Privacy](PRIVACY.md) before sharing details.

## Known limits

- **No real pressure**: the touchpad reports position and contact only; pressure is a constant
  (usable as lazer's press threshold, but it is not pen pressure).
- **Tilt is always 0**; no side buttons, no eraser.
- **The virtual tablet uses a compatibility identity**: stock lazer only accepts devices from its
  embedded OTD list, so a discontinued Waltop model identifier is borrowed; the product string says it
  is a virtual device. See [docs/VIRTUAL-TABLET-IDENTITY.md](VIRTUAL-TABLET-IDENTITY.md).
- **Exclusive fullscreen** has not been verified per-mode yet (see the acceptance table); the
  windowed/borderless path does have evidence.
- **Multi-finger contact** releases the pen immediately so two contacts are never merged into one pen.
- **Single-monitor verification only**; multi-monitor and mixed-DPI setups are untested.

## Privacy

Input processing stays local. The app does not read beatmaps or game memory. Downloading drivers and opening GitHub drafts use the network. See [docs/PRIVACY.md](PRIVACY.md).

## Licence and third parties

MIT for this project ([LICENSE](../LICENSE)). Third-party components, licences and source obligations are
listed in [THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md): touchpad parsing reuses OpenTabletDriver
(LGPL-3.0) code, the virtual pen is vmulti, and the virtual tablet depends on usbip-win2
(BSD-2-Clause, downloaded and verified by the install script).

## Documentation

- [docs/TIMINGS.md](TIMINGS.md) — timing baseline for activation, attach, switching, per-frame cost
- [docs/QUICK-VERIFY.md](QUICK-VERIFY.md) — 15 minute checklist for a new machine
- [docs/VERIFY.md](VERIFY.md) — re-run every acceptance claim yourself (commands + expected output)
- [docs/PROJECT-STATUS.md](PROJECT-STATUS.md) — support boundary and what is still unverified
- [docs/UPSTREAM-NOTES.md](UPSTREAM-NOTES.md) - what osu!framework actually does (device selection, no idle timeout, pressure hysteresis, default area)
- [docs/ACCEPTANCE.md](ACCEPTANCE.md) — per-item acceptance record with evidence
- [docs/VIRTUAL-PEN-PROTOCOL.md](VIRTUAL-PEN-PROTOCOL.md) — pen report protocol and measurements
- [docs/VIRTUAL-TABLET-IDENTITY.md](VIRTUAL-TABLET-IDENTITY.md) — identity choice, driver route, parameter mapping
- [docs/research/](research/) — osu!/Windows input-chain research

[Release history](https://github.com/ShakeCrane/Touchpad2Tablet/releases)
