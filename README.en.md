# Touchpad 2 Tablet

Play rhythm games with your laptop touchpad. Touch a spot on the pad to aim at the corresponding spot on screen. Switch back to the desktop to use your touchpad as usual.

**v1.28.2** LTS · Windows 10 / 11 x64 · Windows Precision Touchpad · [简体中文](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

Development builds follow Windows by default. Choose a language in the header and confirm to restart the app. The v1.28.2 download still uses Chinese.

[**Download the installer**](https://github.com/ShakeCrane/Touchpad2Tablet/releases/download/v1.28.2/Touchpad2Tablet-v1.28.2-setup.exe) · [Portable ZIP and checksums](https://github.com/ShakeCrane/Touchpad2Tablet/releases/tag/v1.28.2) · [User guide](https://github.com/ShakeCrane/Touchpad2Tablet/blob/release/1.28-lts/docs/GUIDE.en.md) · [Report a problem](https://github.com/ShakeCrane/Touchpad2Tablet/issues/new?template=device-compatibility.md)

## Make your first move

1. **Install** with automatic driver setup selected. Approve the Windows prompt if needed. To upgrade, quit T2T from the tray first.
2. **Switch to your game.** “Waiting for game” is normal on the desktop. Leave the mapping area and output on their defaults.
3. **Try two taps in the game menu.** Touch near the left edge of the pad, lift, then touch near the right. The pointer should jump to the corresponding side. Use the keyboard to hit notes.

**Ctrl + Alt + F12** pauses or resumes mapping. A grey dot means paused. Click the indicator to open T2T. Exclusive fullscreen can hide it.

| Game | What to do |
| --- | --- |
| osu! stable · INARI | Open the game. T2T selects the virtual pen. |
| osu! lazer | T2T selects the virtual tablet. Check Settings → Input → Tablet for the device. |
| Estella | Enable the built-in tablet in Estella, then switch back to the game. Raw mouse input can stay on. If you forced the virtual pen, select the recommended option under Games → Estella. |
| Another game | Choose Home → Add game and select the game executable, not the launcher. |

## Something went wrong?

**Please report even intermittent problems.** You can skip troubleshooting and [open an issue](https://github.com/ShakeCrane/Touchpad2Tablet/issues/new?template=device-compatibility.md) if installation fails, the app won't open or you need support for a new device or game.

For a game problem, click **Report issue** within two minutes of switching out, before starting the touch test. In v1.28.2, scroll down on 开始 (Home) and select 提交问题. In builds with Quick tour, look in the bottom right corner. Review the GitHub draft, add the game version and what happened, then submit. If someone [already reported it](https://github.com/ShakeCrane/Touchpad2Tablet/issues), add your experience there.

> “Estella shows a touch marker but the crosshair follows the mouse, even when I leave the mouse still.”

Issues are public. Skip full logs, JSON and settings files. Hide usernames, paths and serial numbers in screenshots. [Privacy](https://github.com/ShakeCrane/Touchpad2Tablet/blob/release/1.28-lts/docs/PRIVACY.md)

<details>
<summary>Quick checks for input and aiming problems</summary>

| What you see | Try this |
| --- | --- |
| No response at all | Return to Home. Follow any driver prompt first. Select No response to touch and move one finger for 30 seconds. |
| Touch feedback but the aim is wrong | Check the game row above. In your report, mention whether the pointer drifts, jumps back or stops moving. |
| Mapping on the desktop | Under Home → When to run, select Allowlist to limit mapping to listed games. |

</details>

## 1.28 LTS scope

Core input and mapping behaviour is stable. Maintenance is limited to compatibility adjustments for specific games, devices or system environments. Defaults for unaffected players should stay the same.

The touchpad does not provide real pen pressure. See the [test evidence](https://github.com/ShakeCrane/Touchpad2Tablet/blob/release/1.28-lts/docs/EVIDENCE.md) for hardware coverage and limits.

[Contributing](https://github.com/ShakeCrane/Touchpad2Tablet/blob/release/1.28-lts/CONTRIBUTING.md) · [MIT](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md)
