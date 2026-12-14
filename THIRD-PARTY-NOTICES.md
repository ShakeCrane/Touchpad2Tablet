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

It is not redistributed inside this package: `tools/install-virtual-tablet.ps1` downloads the reviewed
release at install time and requires both a valid Authenticode signature and a matching digest (SHA-256
`38cad6d4432b52d5bb9409d9ad03b72fdffc4ada4cd3a48fbeca1a2752a8518a`). Its BSD-2-Clause text is kept in
`tools/drivers/LICENSE-usbip-win2.txt` for reference.

### Patched vendored copy

The Precision Touchpad reader is normally consumed from the 	hird_party/OTD-TouchPad-Support submodule.
Two of its files are vendored under src/Touchpad2Tablet.TouchpadInput/ because they carry local fixes that
the build must be able to reproduce from this repository alone (frame assembly that prefers the contact in
range, a report-id fallback, and runtime decode counters). They remain under the upstream LGPL-3.0; each
file starts with a header listing every local change.

## Interface typography

The Touchpad 2 Tablet lettering is fixed artwork set in Floane Bold Italic by Daler Mukhiddinov.
No Floane font software is distributed. https://www.behance.net/gallery/85254581/

T2T Song is a renamed, static UI subset of Noto Serif SC, copyright © 2017-2023 Adobe
(http://www.adobe.com/). Rebuild with fontTools and tools/subset-ui-font.py using NotoSerifSC-VF.ttf.
T2T Text is a renamed, static subset of Source Serif 4, copyright 2014 The Source Serif 4
Project Authors (https://github.com/adobe-fonts/source-serif). Rebuild using tools/subset-latin-font.py
with SourceSerif4[opsz,wght].ttf from https://github.com/google/fonts/tree/main/ofl/sourceserif4
(SHA-256 97b2d4da6e3cb494b5a1e66ae176914d852ccabef49e0c02c0df25f3e39aca0b).
The following license applies to both font subsets.

Copyright 2012 Google Inc. All Rights Reserved.

This Font Software is licensed under the SIL Open Font License,
Version 1.1.

This license is copied below, and is also available with a FAQ at:
http://scripts.sil.org/OFL

-----------------------------------------------------------
SIL OPEN FONT LICENSE Version 1.1 - 26 February 2007
-----------------------------------------------------------

PREAMBLE
The goals of the Open Font License (OFL) are to stimulate worldwide
development of collaborative font projects, to support the font
creation efforts of academic and linguistic communities, and to
provide a free and open framework in which fonts may be shared and
improved in partnership with others.

The OFL allows the licensed fonts to be used, studied, modified and
redistributed freely as long as they are not sold by themselves. The
fonts, including any derivative works, can be bundled, embedded,
redistributed and/or sold with any software provided that any reserved
names are not used by derivative works. The fonts and derivatives,
however, cannot be released under any other type of license. The
requirement for fonts to remain under this license does not apply to
any document created using the fonts or their derivatives.

DEFINITIONS
"Font Software" refers to the set of files released by the Copyright
Holder(s) under this license and clearly marked as such. This may
include source files, build scripts and documentation.

"Reserved Font Name" refers to any names specified as such after the
copyright statement(s).

"Original Version" refers to the collection of Font Software
components as distributed by the Copyright Holder(s).

"Modified Version" refers to any derivative made by adding to,
deleting, or substituting -- in part or in whole -- any of the
components of the Original Version, by changing formats or by porting
the Font Software to a new environment.

"Author" refers to any designer, engineer, programmer, technical
writer or other person who contributed to the Font Software.

PERMISSION & CONDITIONS
Permission is hereby granted, free of charge, to any person obtaining
a copy of the Font Software, to use, study, copy, merge, embed,
modify, redistribute, and sell modified and unmodified copies of the
Font Software, subject to the following conditions:

1) Neither the Font Software nor any of its individual components, in
Original or Modified Versions, may be sold by itself.

2) Original or Modified Versions of the Font Software may be bundled,
redistributed and/or sold with any software, provided that each copy
contains the above copyright notice and this license. These can be
included either as stand-alone text files, human-readable headers or
in the appropriate machine-readable metadata fields within text or
binary files as long as those fields can be easily viewed by the user.

3) No Modified Version of the Font Software may use the Reserved Font
Name(s) unless explicit written permission is granted by the
corresponding Copyright Holder. This restriction only applies to the
primary font name as presented to the users.

4) The name(s) of the Copyright Holder(s) or the Author(s) of the Font
Software shall not be used to promote, endorse or advertise any
Modified Version, except to acknowledge the contribution(s) of the
Copyright Holder(s) and the Author(s) or with their explicit written
permission.

5) The Font Software, modified or unmodified, in part or in whole,
must be distributed entirely under this license, and must not be
distributed under any other license. The requirement for fonts to
remain under this license does not apply to any document created using
the Font Software.

TERMINATION
This license becomes null and void if any of the above conditions are
not met.

DISCLAIMER
THE FONT SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO ANY WARRANTIES OF
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT
OF COPYRIGHT, PATENT, TRADEMARK, OR OTHER RIGHT. IN NO EVENT SHALL THE
COPYRIGHT HOLDER BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY,
INCLUDING ANY GENERAL, SPECIAL, INDIRECT, INCIDENTAL, OR CONSEQUENTIAL
DAMAGES, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING
FROM, OUT OF THE USE OR INABILITY TO USE THE FONT SOFTWARE OR FROM
OTHER DEALINGS IN THE FONT SOFTWARE.
