# Diagnostic data and privacy

Touchpad2Tablet does not run background telemetry and does not send diagnostic information automatically.

## When a report is created

A report is created only after the user clicks “Generate diagnostic report”. The JSON file is saved locally under the current Windows user's LocalAppData directory. Foreground process detection is performed locally; application paths and whitelist/blacklist entries are stored in the local settings file and are never included in the diagnostic report.

## Included

- Touchpad2Tablet version.
- Windows version, .NET runtime description and process architecture.
- Detected Precision Touchpad friendly name.
- HID vendor ID and product ID.
- HID usage page and usage.
- Input report length, coordinate-axis logical/physical ranges and reported physical dimensions.
- The application's conversion-area, startup/tray settings and selected activation mode.

## Logs

The log exists to answer "why did it not work", and players paste it into public issues. What it contains, exactly:

| Written | Not written |
|---|---|
| Friendly touchpad name, vendor and product id, usage page/usage | Device interface path or instance path (only `savedPathSelected=true/false`) |
| Which backend is in use, activation mode, and the **name** of the foreground program (for example `osu!.exe`) | Full path of any program, window titles |
| Counters: reports decoded, frames, pen writes, dropped samples, gaps, latencies | Raw HID report bytes |
| Screen size, position and DPI of the desktop layout | User name, computer name, IP addresses |
| Exception **type**, `HResult`, and the method that threw | Exception message and stack traces (kept for `--trace-reports`) |
| One pen coordinate per session (`output: first pen write x= y=`), rounded to the virtual tablet's range | A coordinate trace - unless `--trace-reports` is passed, which writes up to 20 lines per second |

`--trace-reports` is session-only (it is never saved to the settings file). Pass it when reproducing a problem, then
close the app; the extra lines stop when the process exits.

**Limits.** One file is at most 2 MB and the folder keeps the 5 newest files (daily names, rotated at 2 MB), so the
log cannot grow without bound; older files are deleted automatically. With `--trace-reports` on, 2 MB holds roughly
20 minutes, so only the last two hours or so survive.

**Where.** `%LOCALAPPDATA%\Touchpad2Tablet\logs\app-*.log` (reports live beside it in `Reports\`).

**Deleting.** The Diagnostics page has an **Open logs folder** button. Close the app and delete the `logs` folder (or individual files in it). Uninstalling keeps
`%LOCALAPPDATA%\Touchpad2Tablet` on purpose, so settings survive a reinstall - delete the folder by hand if you want it
gone. Nothing is uploaded automatically in any case.

## Excluded

- Full HID device path or device instance path (only whether a device is selected is written).
- Device serial number.
- Windows user name and computer name.
- Raw HID input reports (a short SHA-256 fingerprint of the first report is written instead) or touch-coordinate history (one recent sample is written, not the sequence).
- Foreground application executable paths (the process name is written) or the whitelist/blacklist contents (only the number of entries is written).
- IP address, network identifiers, browser data or files from the user's computer.

## Submission

「开始」→「提交问题」会把精简诊断信息放入 GitHub 草稿链接。浏览器打开时会将链接中的信息发送给 GitHub。检查草稿并手动提交后，内容才会公开。无需上传本地 JSON、日志或配置。

The 提交问题 button opens a GitHub draft. Opening the URL sends the included diagnostic summary to GitHub. Review it before submitting publicly. The local JSON stays on your device. You do not need to attach it, your settings or your logs.
