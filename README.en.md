# Touchpad 2 Tablet

Play rhythm games with your laptop touchpad. Touch a spot on the pad to aim at the corresponding spot on screen. Switch back to the desktop to use your touchpad as usual.

**v1.28.2** LTS · Windows 10 / 11 x64 · Windows Precision Touchpad · [中文](README.md)

[**Download the installer**](https://github.com/ShakeCrane/Touchpad2Tablet/releases/download/v1.28.2/Touchpad2Tablet-v1.28.2-setup.exe) · [Portable ZIP and checksums](https://github.com/ShakeCrane/Touchpad2Tablet/releases/tag/v1.28.2) · [User guide](https://github.com/ShakeCrane/Touchpad2Tablet/blob/release/1.28-lts/docs/GUIDE.en.md)

## Something went wrong? Open an issue

**Please tell us about missed input, inaccurate aiming, incorrect game detection or a change after an update.** Even an occasional failure is worth reporting. Describe what you saw. We can investigate the cause.

- **If the app opens**, go to Start (开始) → Report a problem (提交问题) shortly after the problem occurs. Review the GitHub draft in your browser, add what you did and what happened, then submit.
- **If setup or startup fails, or you need support for a game or device**, [open an issue here](https://github.com/ShakeCrane/Touchpad2Tablet/issues/new?template=device-compatibility.md). Tell us which game or device was involved and where you got stuck. Include any error code you saw. An exact model number is optional.
- **Found the same problem [in an existing issue](https://github.com/ShakeCrane/Touchpad2Tablet/issues)?** Add a comment with your setup and anything that differs.

> Example — “After updating osu! lazer, aiming works in windowed mode. In fullscreen the cursor stays in the top left corner until I switch back.”
>
> Issues are public. Skip full JSON reports, settings files and logs. Hide usernames, paths and serial numbers in screenshots. [Diagnostic data and privacy](https://github.com/ShakeCrane/Touchpad2Tablet/blob/release/1.28-lts/docs/PRIVACY.md)

## Getting started

1. Run the installer with automatic driver setup selected. Windows may request permission to install drivers.
2. Open your game. Aim with your finger and tap with the keyboard. osu! stable and INARI default to the virtual pen. osu! lazer defaults to the virtual tablet. Add other games under 游戏名单.
3. Press **Ctrl + Alt + F12** to pause or resume. A grey dot means paused. Click the indicator to open the app. Exclusive fullscreen can hide it.

**Estella** — If the game shows touch feedback but the mouse takes over aiming, enable the built-in tablet in Estella. Switch back to the game and T2T will select the virtual tablet automatically. You can leave raw mouse input enabled. If you forced the virtual pen, restore the recommended mode for Estella under 游戏名单.

## 1.28 LTS scope

Core input and mapping behaviour is stable. Maintenance is limited to compatibility adjustments for specific games, devices or system environments. Defaults for unaffected players should stay the same.

The touchpad does not provide real pen pressure. See the [test evidence](https://github.com/ShakeCrane/Touchpad2Tablet/blob/release/1.28-lts/docs/EVIDENCE.md) for hardware coverage and limits.

[Contributing](https://github.com/ShakeCrane/Touchpad2Tablet/blob/release/1.28-lts/CONTRIBUTING.md) · [MIT](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md)
