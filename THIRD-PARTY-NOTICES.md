# Third-party notices

## OpenTabletDriver — Windows Precision Touchpad backend

The application reuses the Windows Precision Touchpad Raw Input backend from:

- Repository: https://github.com/saffroncarp1106/OTD-TouchPad-Support
- Submodule path: third_party/OTD-TouchPad-Support
- Pinned source commit: 676db26cb7240c5608d4be57b8fcd97ff42c5a4c
- Original upstream project: https://github.com/OpenTabletDriver/OpenTabletDriver
- Original upstream version identified by that source tree: v0.6.8.1
- License: GNU Lesser General Public License, version 3 or later (LGPL-3.0-or-later)

The app compiles these source files from the submodule:

- upstream/OpenTabletDriver/Devices/AsusTouchpad/TouchpadNative.cs
- upstream/OpenTabletDriver/Devices/AsusTouchpad/GenericTouchpad.cs

The LGPL license text is retained in the submodule at upstream/LICENSE. The third-party backend is kept separate from the original Touchpad2Tablet application code. The rest of Touchpad2Tablet remains under the repository's MIT License.
