# Touchpad 2 Tablet

Turn a laptop's **Windows Precision Touchpad** into a real **absolute-coordinate pen tablet**.

Built for rhythm-game players (osu!stable and osu!lazer first), and usable by anything that accepts
a Windows HID pen or tablet. It lives in the system tray and mounts/unmounts its output device based
on the foreground application. When it is not working, the native touchpad, a physical mouse and an
external tablet are completely unaffected.

**[中文说明 / Chinese documentation: README.md](README.md)**

**Download: [https://github.com/ShakeCrane/Touchpad2Tablet/releases/latest](https://github.com/ShakeCrane/Touchpad2Tablet/releases/latest)**

---

A wireless receiver can advertise a touchpad even without a physical pad. New profiles prefer the internal I²C device and lock to the first actual contact per capture. Existing profiles retain their device selection.

Fresh profiles target osu! stable, osu! lazer, INARI and Estella. Add other games once from Home. Automatic output uses the virtual tablet for lazer and the virtual pen elsewhere. Only matching windows show the indicator. Green shows the actual output, gray means paused, and yellow means waiting. **Ctrl+Alt+F12** temporarily disables mapping globally. Press it again or click Resume on Home to restore the prior mode. Drag to reposition or click to open Home. Use the tray to pause or resume if the shortcut is busy. While a game matches or mapping is paused, the app retries registration every two seconds. Exclusive fullscreen may hide the indicator.

## Status

| | |
|---|---|
| Version | **v1.28.1** LTS (installer plus the virtual tablet backend; see the release page) |
| Platform | Windows 10 / 11 x64 (verified on Windows 11 26200) |
| Distribution | Single self-contained exe; no .NET install; no admin rights for normal use |
| Licence | **MIT**, free and open source; third-party notices in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) |
| Device support | any **Windows Precision Touchpad**; only Goodix `27C6:0F9A` was verified on real hardware |
| Optional driver | The virtual tablet backend needs a signed USB/IP client driver (below) |
| Verified on | 3072×1920 @200% display, Goodix TOPS010 touchpad (27C6:0F9A), osu!lazer 2026.1117.0, osu!stable 1.3.3.8 |

Item-by-item acceptance results, including everything **not** tested, are in
[docs/ACCEPTANCE.md](docs/ACCEPTANCE.md).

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
| Games | lists and per-game output overrides. Fresh profiles use the virtual pen except for osu! lazer, which uses the virtual tablet |
| Feel | mapping area with live preview, alignment presets, click behaviour, pen pressure |
| Advanced | backend choice, activation rules, native-mouse filter, hotkey, autostart |
| Diagnostics | touch canvas, check results, and the JSON report |

The screenshots under `docs/ui/` are from an older five-page build; [docs/ui/README.md](docs/ui/README.md) says
which of them still describe the current window.

More in [docs/ui/README.md](docs/ui/README.md).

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
[docs/QUICK-VERIFY.md](docs/QUICK-VERIFY.md) - install, run `tools\self-check.ps1`,
open the app and read the first page, play once, and export a report if something is wrong.

Users do not need any of that: the first page states what is wrong, and the diagnostics page has the
checklist and the report.

## Evidence

Which claims are **measured**, which are only **code level**, and which were **withdrawn** is listed in [docs/EVIDENCE.md](docs/EVIDENCE.md), each with a command to re-run.

## Command line

| Flag | What it does | When to use it |
|---|---|---|
| `--prepare-pen` | Check and install the virtual pen if missing, skipping conflicting drivers | Legacy setup support |
| `--verify-driver-packages` | Download both packages into a fresh temporary directory and verify hashes and signatures | Release check only. No installation or elevation. Returns 0 on success |
| `--check-game-drivers` | Probe both drivers without opening a window | Setup only |
| `--install-game-drivers` | Prepare missing drivers with elevation | Setup passes the result via `--setup-result` |
| `--safe` | Ignores the mapping and click settings for this session, uses only the whitelist and the virtual pen, and never writes the profile back | The pointer misbehaves after a settings change |
| `--trace-reports` | Writes every report sent to the virtual tablet to the log (roughly 20 per second) | Working out why the position is off while the game is open |
| `--probe` | Runs one device probe, writes `Reports\device-probe.json`, and exits without opening a window | Attach that file to an issue |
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
  is a virtual device. See [docs/VIRTUAL-TABLET-IDENTITY.md](docs/VIRTUAL-TABLET-IDENTITY.md).
- **Exclusive fullscreen** has not been verified per-mode yet (see the acceptance table); the
  windowed/borderless path does have evidence.
- **Multi-finger contact** releases the pen immediately so two contacts are never merged into one pen.
- **Single-monitor verification only**; multi-monitor and mixed-DPI setups are untested.

## Privacy

No network access, no uploads, no reading of beatmaps or game memory. See [docs/PRIVACY.md](docs/PRIVACY.md).

## Licence and third parties

MIT for this project ([LICENSE](LICENSE)). Third-party components, licences and source obligations are
listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md): touchpad parsing reuses OpenTabletDriver
(LGPL-3.0) code, the virtual pen is vmulti, and the virtual tablet depends on usbip-win2
(BSD-2-Clause, downloaded and verified by the install script).

## Documentation

- [docs/TIMINGS.md](docs/TIMINGS.md) — timing baseline for activation, attach, switching, per-frame cost
- [docs/QUICK-VERIFY.md](docs/QUICK-VERIFY.md) — 15 minute checklist for a new machine
- [docs/VERIFY.md](docs/VERIFY.md) — re-run every acceptance claim yourself (commands + expected output)
- [docs/PROJECT-STATUS.md](docs/PROJECT-STATUS.md) — support boundary and what is still unverified
- [docs/UPSTREAM-NOTES.md](docs/UPSTREAM-NOTES.md) - what osu!framework actually does (device selection, no idle timeout, pressure hysteresis, default area)
- [docs/ACCEPTANCE.md](docs/ACCEPTANCE.md) — per-item acceptance record with evidence
- [docs/VIRTUAL-PEN-PROTOCOL.md](docs/VIRTUAL-PEN-PROTOCOL.md) — pen report protocol and measurements
- [docs/VIRTUAL-TABLET-IDENTITY.md](docs/VIRTUAL-TABLET-IDENTITY.md) — identity choice, driver route, parameter mapping
- [docs/research/](docs/research/) — osu!/Windows input-chain research
- [docs/RELEASE-NOTES-v1.8.63.md](docs/RELEASE-NOTES-v1.8.63.md) - one command now runs the checklist steps and writes a timestamped record
- [docs/RELEASE-NOTES-v1.8.62.md](docs/RELEASE-NOTES-v1.8.62.md) - the fifteen minute checklist executed end to end, with the raw result recorded
- [docs/RELEASE-NOTES-v1.8.61.md](docs/RELEASE-NOTES-v1.8.61.md) - the report no longer reads process-wide statics; registration and discovery arrive as explicit snapshots
- [docs/RELEASE-NOTES-v1.8.60.md](docs/RELEASE-NOTES-v1.8.60.md) - the extracted files now import only what they use (16/11/3 lines instead of a shared 25)
- [docs/RELEASE-NOTES-v1.8.59.md](docs/RELEASE-NOTES-v1.8.59.md) - the self-check read key names the report never contained; the report now carries them and the rules read the real ones
- [docs/RELEASE-NOTES-v1.8.58.md](docs/RELEASE-NOTES-v1.8.58.md) - fixed a regression the review caught (the docs gate read the wrong file) and eight factual errors in the docs
- [docs/RELEASE-NOTES-v1.8.57.md](docs/RELEASE-NOTES-v1.8.57.md) - 660 lines of auxiliary types moved out of MainWindow into three files, behaviour unchanged
- [docs/RELEASE-NOTES-v1.8.56.md](docs/RELEASE-NOTES-v1.8.56.md) - the checklist gained a "where to look when a check fails" table
- [docs/RELEASE-NOTES-v1.8.55.md](docs/RELEASE-NOTES-v1.8.55.md) - the self check now covers docs drift and links by default (10 checks)
- [docs/RELEASE-NOTES-v1.8.54.md](docs/RELEASE-NOTES-v1.8.54.md) - a doc link checker (221 links, none broken) that also found an orphan document
- [docs/RELEASE-NOTES-v1.8.53.md](docs/RELEASE-NOTES-v1.8.53.md) - a checker for numbers that drift between the docs and the code, with a negative test
- [docs/RELEASE-NOTES-v1.8.52.md](docs/RELEASE-NOTES-v1.8.52.md) - every measured claim re-checked against the current build; two numbers corrected
- [docs/RELEASE-NOTES-v1.8.51.md](docs/RELEASE-NOTES-v1.8.51.md) - the tool list is grouped by purpose, with a check that every mentioned script exists and every script is described
- [docs/RELEASE-NOTES-v1.8.50.md](docs/RELEASE-NOTES-v1.8.50.md) - a hard kill while mounted leaves no phantom tablet, and the next start re-attaches
- [docs/RELEASE-NOTES-v1.8.49.md](docs/RELEASE-NOTES-v1.8.49.md) - an upgrade leaves no stale files, and uninstall keeps the user profile
- [docs/RELEASE-NOTES-v1.8.48.md](docs/RELEASE-NOTES-v1.8.48.md) - the upgrade path measured: an old profile is translated and backed up, and a corrupt one does not block startup
- [docs/RELEASE-NOTES-v1.8.47.md](docs/RELEASE-NOTES-v1.8.47.md) - after an observation window the first-page action offers to copy the result instead of rescanning
- [docs/RELEASE-NOTES-v1.8.46.md](docs/RELEASE-NOTES-v1.8.46.md) - the observation window now feeds the status badge and the report (schema 9 adds a diagnose block)
- [docs/RELEASE-NOTES-v1.8.45.md](docs/RELEASE-NOTES-v1.8.45.md) - the first page shows an overall status badge driven by the same verdict as the report
- [docs/RELEASE-NOTES-v1.8.44.md](docs/RELEASE-NOTES-v1.8.44.md) - report schema 8 adds a top-level status word and per-severity counts
- [docs/RELEASE-NOTES-v1.8.43.md](docs/RELEASE-NOTES-v1.8.43.md) - the emergency pause only reports when it actually inhibits output, with a matrix and a live hotkey test
- [docs/RELEASE-NOTES-v1.8.42.md](docs/RELEASE-NOTES-v1.8.42.md) - the combination matrix now covers listen-only test sessions
- [docs/RELEASE-NOTES-v1.8.41.md](docs/RELEASE-NOTES-v1.8.41.md) - a combination matrix test caught a whitelist-only idle message; it now follows the configured mode
- [docs/RELEASE-NOTES-v1.8.40.md](docs/RELEASE-NOTES-v1.8.40.md) - four region/rotation/invert combinations checked against independently computed expectations
- [docs/RELEASE-NOTES-v1.8.39.md](docs/RELEASE-NOTES-v1.8.39.md) - both install handlers are guarded, plus source hygiene tests for nullable delegates and async void
- [docs/RELEASE-NOTES-v1.8.38.md](docs/RELEASE-NOTES-v1.8.38.md) - a port conflict no longer surfaces as a NullReferenceException, and the fallback is consistent everywhere
- [docs/RELEASE-NOTES-v1.8.37.md](docs/RELEASE-NOTES-v1.8.37.md) - report schema 7 records the backend actually in use and a backend-fallback verdict
- [docs/RELEASE-NOTES-v1.8.36.md](docs/RELEASE-NOTES-v1.8.36.md) - fixed a note that landed inside a code block, answered "do I need a driver", and addressed the anti-cheat question
- [docs/RELEASE-NOTES-v1.8.35.md](docs/RELEASE-NOTES-v1.8.35.md) - the build section moved to the tail and the three terms are explained where they first appear
- [docs/RELEASE-NOTES-v1.8.34.md](docs/RELEASE-NOTES-v1.8.34.md) - fixed a factual error about the VMulti driver, added licence and device scope, moved the known limits up
- [docs/RELEASE-NOTES-v1.8.33.md](docs/RELEASE-NOTES-v1.8.33.md) - a temporary failure no longer rewrites the chosen backend, and the README version cannot drift again
- [docs/RELEASE-NOTES-v1.8.32.md](docs/RELEASE-NOTES-v1.8.32.md) - added a timing baseline table with the conditions behind every number
- [docs/RELEASE-NOTES-v1.8.31.md](docs/RELEASE-NOTES-v1.8.31.md) - switching backend measured: 0.37 s to the tablet (attach cost), 0.05 s back to the pen
- [docs/RELEASE-NOTES-v1.8.30.md](docs/RELEASE-NOTES-v1.8.30.md) - per frame cost measured while the game runs: p95 22.2us, still 360x headroom
- [docs/RELEASE-NOTES-v1.8.29.md](docs/RELEASE-NOTES-v1.8.29.md) - a timed sweep shows one frame costs p95 16.6us, 482x inside a 125 Hz report interval
- [docs/RELEASE-NOTES-v1.8.28.md](docs/RELEASE-NOTES-v1.8.28.md) - the report self-check rules moved into the product and into `dotnet test`; the script is now a wrapper
- [docs/RELEASE-NOTES-v1.8.27.md](docs/RELEASE-NOTES-v1.8.27.md) - a self-consistency check that every verdict matches the data it claims, with a negative test proving it objects
- [docs/RELEASE-NOTES-v1.8.26.md](docs/RELEASE-NOTES-v1.8.26.md) - report schema 6 carries the filter breakdown and a new gate-unexplained check
- [docs/RELEASE-NOTES-v1.8.25.md](docs/RELEASE-NOTES-v1.8.25.md) - the mouse filter now counts and logs why it dropped something, so every drop can be justified
- [docs/RELEASE-NOTES-v1.8.24.md](docs/RELEASE-NOTES-v1.8.24.md) - the invariant that the first page line is always one of the reported findings is now a tested `TopForHint`
- [docs/RELEASE-NOTES-v1.8.23.md](docs/RELEASE-NOTES-v1.8.23.md) - comparing the summary with the report found two mismatches (version string, settings key casing); report goes to schema 5 and a comparison script was added
- [docs/RELEASE-NOTES-v1.8.22.md](docs/RELEASE-NOTES-v1.8.22.md) - the observation window can copy a five line summary straight into an issue, with no paths or coordinates
- [docs/RELEASE-NOTES-v1.8.21.md](docs/RELEASE-NOTES-v1.8.21.md) - the observation window records per-frame shape and report length, so the log alone separates the three failure modes
- [docs/RELEASE-NOTES-v1.8.20.md](docs/RELEASE-NOTES-v1.8.20.md) - a first-page "I touched it and nothing happened" button that separates "no contacts reported" from "the game side"
- [docs/RELEASE-NOTES-v1.8.19.md](docs/RELEASE-NOTES-v1.8.19.md) - added the 15 minute checklist for a new machine, and moved maintainer content out of the README
- [docs/RELEASE-NOTES-v1.8.18.md](docs/RELEASE-NOTES-v1.8.18.md) - self check gained two opt-in stages, A15 now has 12 cycles, and the test scripts restore state and close the game even when interrupted
- [docs/RELEASE-NOTES-v1.8.17.md](docs/RELEASE-NOTES-v1.8.17.md) - fixes the log rotation leaving six files, and adds measured evidence for in-app attach cycles and rotation
- [docs/RELEASE-NOTES-v1.8.16.md](docs/RELEASE-NOTES-v1.8.16.md) - the evidence register rewritten after review: nine criteria tightened, log limit moved to code-level, test count corrected to 138
- [docs/RELEASE-NOTES-v1.8.15.md](docs/RELEASE-NOTES-v1.8.15.md) - an evidence register that separates measured from inferred, plus three first-page false alarms fixed
- [docs/RELEASE-NOTES-v1.8.14.md](docs/RELEASE-NOTES-v1.8.14.md) - activation and deactivation latency are now measured and reported (50 ms pen backend, 692 ms tablet)
- [docs/RELEASE-NOTES-v1.8.13.md](docs/RELEASE-NOTES-v1.8.13.md) - end-to-end numbers (activation under 0.7 s) and no more flash of a wrong first-run message
- [docs/RELEASE-NOTES-v1.8.12.md](docs/RELEASE-NOTES-v1.8.12.md) - a stuck hook thread is reported, session callbacks are hardened, UI exceptions are rate limited, and one review finding did not hold up
- [docs/RELEASE-NOTES-v1.8.11.md](docs/RELEASE-NOTES-v1.8.11.md) - fixes the lock-screen crash regression, a use-after-free, missing fallback and hot-plug recovery, and an idle timer
- [docs/RELEASE-NOTES-v1.8.10.md](docs/RELEASE-NOTES-v1.8.10.md) - soak, session-cycle and leak-check scripts with measured numbers, and no empty counters in the log
- [docs/RELEASE-NOTES-v1.8.9.md](docs/RELEASE-NOTES-v1.8.9.md) - the published sample is generation-guarded, and the first-run note follows the real activation mode
- [docs/RELEASE-NOTES-v1.8.8.md](docs/RELEASE-NOTES-v1.8.8.md) - fixes six code risks (port hijacking, phantom pen releases) and ten documentation errors
- [docs/RELEASE-NOTES-v1.8.7.md](docs/RELEASE-NOTES-v1.8.7.md) - the product own tablet backend verified end to end, and the port retry narrowed to the errors worth waiting for
- [docs/RELEASE-NOTES-v1.8.6.md](docs/RELEASE-NOTES-v1.8.6.md) - self check now has 8 items including "OTD sees the tablet", and the TIME_WAIT rebind failure is fixed
- [docs/RELEASE-NOTES-v1.8.5.md](docs/RELEASE-NOTES-v1.8.5.md) - correction: lazer does detect the virtual tablet, with the log and a reproducible procedure
- [docs/RELEASE-NOTES-v1.8.4.md](docs/RELEASE-NOTES-v1.8.4.md) - correction: lazer still does not see the virtual tablet; the probe now checks OTD acceptance and the open path
- [docs/RELEASE-NOTES-v1.8.3.md](docs/RELEASE-NOTES-v1.8.3.md) - the `tablet-visible` probe proves the virtual tablet is enumerated by Windows and by games; the self check now has 7 items
- [docs/RELEASE-NOTES-v1.8.2.md](docs/RELEASE-NOTES-v1.8.2.md) - `tools\self-check.ps1` runs every evidence probe in one command; startup writes an environment summary to the log
- [docs/RELEASE-NOTES-v1.8.1.md](docs/RELEASE-NOTES-v1.8.1.md) - the checklist stops hard-coding its two claims, and the verdict is written to the log
- [docs/RELEASE-NOTES-v1.8.0.md](docs/RELEASE-NOTES-v1.8.0.md) - the first-run note uses an explicit marker, and a corrupt profile is surfaced on screen
- [docs/RELEASE-NOTES-v1.7.3.md](docs/RELEASE-NOTES-v1.7.3.md) - the verdict stops misleading in combined states, and the first-run note only promises what the driver can deliver
- [docs/RELEASE-NOTES-v1.7.2.md](docs/RELEASE-NOTES-v1.7.2.md) - stops the guaranteed "tablet not mounted" false alarm at rest, opens the report for evidence-only problems, better rejection sampling
- [docs/RELEASE-NOTES-v1.7.1.md](docs/RELEASE-NOTES-v1.7.1.md) - the switch button also starts the driver install, and a fresh install says what is already set up
- [docs/RELEASE-NOTES-v1.7.0.md](docs/RELEASE-NOTES-v1.7.0.md) - the first-page verdict now comes with a one-click fix, and end-to-end testing removed two false alarms
- [docs/RELEASE-NOTES-v1.6.1.md](docs/RELEASE-NOTES-v1.6.1.md) - the verdict now sits on the first page, from the same rules as the report
- [docs/RELEASE-NOTES-v1.6.0.md](docs/RELEASE-NOTES-v1.6.0.md) - the report now opens with an automatic verdict, with 12 unit tests pinning the rules
- [docs/RELEASE-NOTES-v1.5.1.md](docs/RELEASE-NOTES-v1.5.1.md) - the published sample is now same-frame and thread safe, the fingerprint is machine-independent, and units/staleness are explicit
- [docs/RELEASE-NOTES-v1.5.0.md](docs/RELEASE-NOTES-v1.5.0.md) - report schema 4: descriptor summary and fingerprint, first report with a contact, the final published sample, discovery time
- [docs/RELEASE-NOTES-v1.4.2.md](docs/RELEASE-NOTES-v1.4.2.md) - fixes a reader-shutdown crash, an unbounded UI freeze and a dead trailing preview; five more decoder fixes; the report says why capture is idle
- [docs/RELEASE-NOTES-v1.4.1.md](docs/RELEASE-NOTES-v1.4.1.md) - no preview drawing while a game has focus; the report records its own CPU cost so frame drops can be attributed
- [docs/RELEASE-NOTES-v1.4.0.md](docs/RELEASE-NOTES-v1.4.0.md) - diagnostic report schema 3: registration result, rejected devices with reasons, timestamps, raw coordinate sample
- [docs/RELEASE-NOTES-v1.3.2.md](docs/RELEASE-NOTES-v1.3.2.md) - contact-driven frame assembly, six freeze/silent-failure fixes, report schema 2
- [docs/RELEASE-NOTES-v1.3.1.md](docs/RELEASE-NOTES-v1.3.1.md) - hybrid-mode touchpads could never assemble a frame (caught by new tests); the decoder is now a testable project, 115 tests
- [docs/RELEASE-NOTES-v1.3.0.md](docs/RELEASE-NOTES-v1.3.0.md) - decode fixes for other touchpads, a report detailed enough to fix remotely, and a simpler first screen
- [docs/RELEASE-NOTES-v1.2.3.md](docs/RELEASE-NOTES-v1.2.3.md) - hotfix: the frame thread read WPF state, which raised a cross-thread error
- [docs/RELEASE-NOTES-v1.2.2.md](docs/RELEASE-NOTES-v1.2.2.md) - the diagnostic report now carries the backend, the selected device and driver state; the built-in panel wins by default
- [docs/RELEASE-NOTES-v1.2.1.md](docs/RELEASE-NOTES-v1.2.1.md) - ten fixes from a multi-angle review: disabled filter, leaked receiver, teardown order, backend races, UI-thread stalls
- [docs/RELEASE-NOTES-v1.2.0.md](docs/RELEASE-NOTES-v1.2.0.md) - **installer release**: double-click Setup.exe, the driver is an optional task inside it
- [docs/RELEASE-NOTES-v1.1.4.md](docs/RELEASE-NOTES-v1.1.4.md) - virtual tablet is the default backend, the installer installs the driver, in-app one-click driver install
- [docs/RELEASE-NOTES-v1.1.3.md](docs/RELEASE-NOTES-v1.1.3.md) - four tabs instead of five, one-click setup, sensible first-run defaults
- [docs/RELEASE-NOTES-v1.1.2.md](docs/RELEASE-NOTES-v1.1.2.md) - the absolute pen and the touchpad no longer fight (filter enforced), lock-free hook, coalesced preview
- [docs/RELEASE-NOTES-v1.1.1.md](docs/RELEASE-NOTES-v1.1.1.md) - the driver installer now fetches the latest GitHub release (fixes issue #1), update checker, multi-monitor refresh
- [docs/RELEASE-NOTES-v1.1.0.md](docs/RELEASE-NOTES-v1.1.0.md) — **first stable release**: no UI freeze on deactivate, with the evidence matrix
- [docs/RELEASE-NOTES-v1.0.14.md](docs/RELEASE-NOTES-v1.0.14.md) - fix the filter position when the output range and the virtual tablet are combined
- [docs/RELEASE-NOTES-v1.0.13.md](docs/RELEASE-NOTES-v1.0.13.md) - trace-reports, a gesture replay probe, and the upstream notes
- [docs/RELEASE-NOTES-v1.0.12.md](docs/RELEASE-NOTES-v1.0.12.md) - no more 250 ms status re-render: GC objects stop growing, memory flat
- [docs/RELEASE-NOTES-v1.0.11.md](docs/RELEASE-NOTES-v1.0.11.md) - standalone touch test, split device page with smart checks, area alignment, output range
- [docs/RELEASE-NOTES-v1.0.10.md](docs/RELEASE-NOTES-v1.0.10.md) - uncompressed single file: +1.5 MB download for 80 MB less RAM
- [docs/RELEASE-NOTES-v1.0.9.md](docs/RELEASE-NOTES-v1.0.9.md) - latency statistics make "how fast is the write" a number
- [docs/RELEASE-NOTES-v1.0.8.md](docs/RELEASE-NOTES-v1.0.8.md) - race between async startup and user actions (session generation check)
- Older notes: `docs/RELEASE-NOTES-v1.0.0.md` ... `v1.0.7.md`
