# Touchpad 2 Tablet · User guide

[Home and issue reporting](../README.en.md) · [中文](GUIDE.md)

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

### Portable (recommended)

1. Download `Touchpad2Tablet-<version>-win-x64.zip` (or the `-setup.exe`) and extract it anywhere (not under `Program Files`).
2. Run `Touchpad2Tablet.exe`. The VMulti backend works as soon as a compatible VMulti is present.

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

1. Open **Mapping area** and confirm your touchpad is selected (VID/PID and physical size are shown).
2. Move the four sliders (or press *restore full area*) to pick the active region; the preview follows live.
3. Keep **application whitelist** and leave `osu!.exe` in the list (both stable and lazer use that name).
4. Pick a backend and a click behaviour on the output page.
5. Play: move with the touchpad, click with the keyboard, or enable *click on contact*.

## Recommendations for osu!

**osu!lazer**

- For in-game tablet area/rotation/pressure threshold: choose the virtual tablet backend, then
  `Settings → Input → Tablet` lists the device.
- For absolute aiming without dragging: keep *move only* and tap with the keyboard.
- lazer's pen path (no driver) also works since v0.3.0, but without area/rotation.

**osu!stable**

- Keep the defaults: `RawInput = 0`, `MouseSpeed = 1`, `AbsoluteToOsuWindow = 0`, `Tablet = 0`,
  `SkipTablet = 0`.
- stable uses the promoted-mouse path, so either backend works; the pen position was measured landing
  exactly on its UI elements (see the acceptance table).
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

| Symptom | Check |
|---|---|
| Cursor barely moves, still feels like a touchpad | Is the app in its working state (header card)? Keep *filter the touchpad's own relative motion* on |
| No pen input in game | Does the header show the backend as mounted? Try the other backend; check the `capture start` log line |
| No device in lazer's Tablet settings | Backend is the virtual tablet? Driver installed (`usbip.exe port` runs)? `%APPDATA%\osu\logs\*.input.log` should contain `Found tablet` |
| The desktop cursor is being driven by the virtual pen | You are in *always on* (or *virtual tablet + always on*); switch to the whitelist |
| Need to stop now | `Ctrl+Alt+F12`, or tray → always off / quit |

Diagnostic report: **Device test → generate report**. It contains model, VID/PID, axis ranges and
current settings only — no paths, serial numbers, user names or touch traces.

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
