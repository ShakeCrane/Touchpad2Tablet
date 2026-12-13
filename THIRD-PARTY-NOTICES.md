# Third-party notices

## OpenTabletDriver — Windows Precision Touchpad backend

The application reuses the Windows Precision Touchpad Raw Input backend from:

- Repository: https://github.com/saffroncarp1106/OTD-TouchPad-Support
- Submodule path: third_party/OTD-TouchPad-Support
- Pinned source commit: 676db26cb7240c5608d4be57b8fcd97ff42c5a4c
- Original upstream project: https://github.com/OpenTabletDriver/OpenTabletDriver
- Original upstream version identified by that source tree: v0.6.8.1
- License: GNU Lesser General Public License, version 3 or later (LGPL-3.0-or-later)

Those two files are copied into this repository (vendored) and compiled from there - no project references
the submodule. The copies live at:

- `src/Touchpad2Tablet.TouchpadInput/TouchpadNative.cs`
- `src/Touchpad2Tablet.TouchpadInput/GenericTouchpad.cs`

The submodule stays in the tree as the record of exactly which upstream commit those copies came from
(`git diff --no-index third_party/OTD-TouchPad-Support/upstream/... src/...`), and as the source of the
LGPL text that ships with the release. Building this repository does not need the submodule; producing a
release does, because the licence file is copied from it.

The LGPL license text is kept in this repository as third_party/OTD-TouchPad-Support-LGPL-3.0.txt and ships with every release, so the licence obligation does not depend on the submodule being initialised. The same text is also present in the submodule at upstream/LICENSE. The third-party backend is kept separate from the original Touchpad2Tablet application code. The rest of Touchpad2Tablet remains under the repository's MIT License.

## HidSharp — HID device I/O

- NuGet package: HidSharp 2.6.4
- Upstream: https://github.com/IntergatedCircuits/HidSharp
- Copyright: James F. Bellinger
- License: Apache License 2.0
- The license and upstream NOTICE are retained under `third_party/HidSharp/`.

## VMulti driver package — downloaded on demand

- Upstream binary release: https://github.com/X9VoiD/vmulti-bin/releases/tag/v1.0
- The application does not bundle or mirror the driver binaries. It downloads the upstream archive only after the user explicitly selects driver installation.
- If a compatible Gaomon/HUION VMulti service is already installed, the application reuses that existing control channel and does not replace its vmulti.sys. Incompatible third-party vmulti services are never overwritten automatically.
- The exact archive SHA-256 is pinned in `VMultiDriverManager.cs`; the downloaded archive is cached in the current user's LocalAppData directory.
- Before installation, the application verifies the archive hash and the Microsoft Windows Hardware Compatibility Publisher signature on the driver catalog. Windows performs its own driver package validation during installation.
- Installation is performed by the upstream package's DevCon utility after an explicit user action and Windows UAC approval. The application does not silently install drivers or trigger an automatic reboot.
- Related driver source: https://github.com/djpnewton/vmulti (MIT-licensed source). The separately published binary archive is obtained from the upstream release and is not redistributed by this repository.

## USB/IP client driver (usbip-win2)

The optional virtual-tablet backend enumerates a real USB HID device through the USB/IP client driver
from [vadimgrn/usbip-win2](https://github.com/vadimgrn/usbip-win2) (BSD-2-Clause, Microsoft-signed,
WHLK certified). Windows refuses unsigned kernel drivers, so this project cannot ship its own.

It is not redistributed inside this package: `tools/install-virtual-tablet.ps1` resolves the latest
published release of that driver through the GitHub API and downloads it at install time, so users always
get the current version instead of whatever existed when this app was built. The download must carry a
valid Authenticode signature before it is run; if the API cannot be reached the script falls back to the
build this project was tested against (SHA-256
`38cad6d4432b52d5bb9409d9ad03b72fdffc4ada4cd3a48fbeca1a2752a8518a`). Its BSD-2-Clause text is kept in
`tools/drivers/LICENSE-usbip-win2.txt` for reference.

### Patched vendored copy

The Precision Touchpad reader is normally consumed from the 	hird_party/OTD-TouchPad-Support submodule.
Two of its files are vendored under src/Touchpad2Tablet.TouchpadInput/ because they carry local fixes that
the build must be able to reproduce from this repository alone (frame assembly that prefers the contact in
range, a report-id fallback, and runtime decode counters). They remain under the upstream LGPL-3.0; each
file starts with a header listing every local change.
