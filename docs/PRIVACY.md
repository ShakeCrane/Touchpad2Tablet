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

## Excluded

- Full HID device path or device instance path (only whether a device is selected is written).
- Device serial number.
- Windows user name and computer name.
- Raw HID input reports (a short SHA-256 fingerprint of the first report is written instead) or touch-coordinate history (one recent sample is written, not the sequence).
- Foreground application executable paths (the process name is written) or the whitelist/blacklist contents (only the number of entries is written).
- IP address, network identifiers, browser data or files from the user's computer.

## Submission

The “Open GitHub submission page” action opens a prefilled issue form. The user must manually review the issue, attach the locally generated JSON file and submit it on GitHub. Opening the form does not upload the report.
