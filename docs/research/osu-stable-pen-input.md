# How osu!stable (Stable40, b2024xxxx/b2025xxxx) handles absolute pen/tablet input on Windows

Research brief for feeding osu!stable from a **virtual HID pen digitizer**.
Compiled 2026-11-30. Scope: osu!**stable** (closed source). osu!**lazer** is cited only where it
explains a mechanism or where it is the *only* available evidence.

## Confidence legend used below

| Mark | Meaning |
| :-- | :-- |
| ✅ **VERIFIED** | Stated by an official osu! source (osu-wiki page or its GitHub source), by an osu! developer on an official tracker, or directly observable in the client's own UI/config text. |
| 🟡 **COMMUNITY** | osu! forum posts (incl. Global Moderator / Technical Support replies), GitHub issue reports by users, OpenTabletDriver docs, third-party vendor docs. Widely repeated but not authoritative. |
| ❓ **INFERRED / UNVERIFIED** | My reasoning from the above. No primary source. Do not treat as fact. |

Note on versions: the release stream really is named `stable40`
([osu-wiki Help centre links `changelog/stable40/…`](https://osu.ppy.sh/wiki/en/Help_centre/Client)),
and current builds use `b{YYYYMMDD}` versions — e.g. a 2025 report is tagged
`Stable b20250815` ([forum 2133096](https://osu.ppy.sh/community/forums/topics/2133096)).

---

## 1. What `RawInput` does; does osu!stable use WM_INPUT, and how does it treat absolute reports?

### 1.1 Default value and stated behaviour — ✅ VERIFIED

osu!stable's Options ▸ Input ▸ Mouse contains **`Raw input`**, documented as:

> **`Raw input`** — "Read mouse/tablet positional values directly from the hardware, without any
> post-processing (this is to ignore mouse acceleration)." **Type:** Checkbox. **Default: `Disabled`.**

> "When `Raw Input` is enabled, it will display the number of reports it receives per second and the
> latency in milliseconds."

Source: [osu-wiki Client/Options](https://osu.ppy.sh/wiki/en/Client/Options)
(raw markdown: [ppy/osu-wiki `wiki/Client/Options/en.md`](https://github.com/ppy/osu-wiki/blob/master/wiki/Client/Options/en.md)).
The cfg key mapping `RawInput` = 0/1 ↔ in-game "Raw input" is listed in
[User configuration file](https://osu.ppy.sh/wiki/en/Client/Program_files/User_configuration_file).

So: **default off**, and it is a *positional source switch*, not a smoothing/acceleration toggle.
Two consequences follow directly from the shipped UI:

- The client **does** receive and count WM_INPUT-style HID reports (that's what the reports/sec +
  latency readout measures). ✅ VERIFIED that a raw-input report path exists.
- That path explicitly includes **absolute** devices — see `AbsoluteToOsuWindow` in §2, whose whole
  existence presupposes absolute raw reports from pen tablets.

### 1.2 Does the *cursor* come from raw input when `RawInput=1`? — ❓ INFERRED (strong)

osu!stable is closed source, so there is no line of code to cite. The inference chain:

1. With Raw Input **on**, in-game **sensitivity** applies to a tablet; with it **off**, sensitivity
   cannot be applied. A user reports exactly this: "my tablet only stays in top left when raw input is
   enabled… It will move properly without raw input **however I cannot change the sens with raw input**"
   — 🟡 [forum 1495963](https://osu.ppy.sh/community/forums/topics/1495963).
2. When raw input is on, osu!'s own cursor stops following the physical cursor: "whenever I press raw
   input, my cursor stays at the top whenever I put my pen onto the tablet or anywhere near it"
   — 🟡 [r/osugame](https://www.reddit.com/r/osugame/comments/jt0tzj/tablet_issue_help_pls/) (snippet only; page itself blocks scraping).
3. Therefore osu! computes its in-game cursor position itself from raw data when `RawInput=1`, and
   reads the OS cursor position when `RawInput=0`.

osu!stable always has *two* coordinate notions: the OS cursor and the in-game cursor. ✅ VERIFIED
indirectly by a 2015 report that distinguishes them: with the absolute-mapping option on, "the osu!
cursor is mapped to the osu! window, [but] the 'actual' windows cursor is still mapped to fullscreen"
— 🟡 [forum 354187](https://osu.ppy.sh/community/forums/posts/4395412).

### 1.3 Absolute (`MOUSE_MOVE_ABSOLUTE`) vs relative — ❓ partially unverified

What is established:

- osu!stable **distinguishes** absolute from relative raw input and has a **user-visible mapping
  switch for the absolute case**: `Map absolute raw input to the osu! window` — "Confine input devices
  with absolute positioning (e.g. pen tablets) to the game client window only." ✅ VERIFIED
  ([Options](https://osu.ppy.sh/wiki/en/Client/Options)).
- osu!stable can consume a tablet's absolute HID data **with no tablet driver installed at all**.
  peppy, 2015: *"Don't install drivers and use raw input instead."* 🟡
  ([forum 354187, peppy's reply](https://osu.ppy.sh/community/forums/posts/4398271)).
  That is only possible if the absolute HID digitizer reports are parsed by the client.
- The official Help centre repeats that "All osu! branded tablets support raw input by default, and
  may have their sensitivity easily adjusted … by using the raw input option in-game and using the
  mouse sensitivity slider." ✅ VERIFIED ([Help centre/Client](https://osu.ppy.sh/wiki/en/Help_centre/Client)).

What is **not** documented anywhere public: whether it keys off the `MOUSE_MOVE_ABSOLUTE` flag in
`RAWMOUSE.usFlags`, whether it normalises 0–65535 or 0–32767, whether it maps against the primary
monitor rect, the virtual-desktop rect or the window rect, and which HID usage pages it registers
(generic mouse vs digitizer). ❓ **Unverified.**

The observable *failure geometry* is consistent with "absolute raw values are scaled against a rect
that does not match the device's logical range":

- Multi-monitor: with absolute mapping on, the tablet covers only **half** the screen — 🟡
  [forum 976693](https://osu.ppy.sh/community/forums/topics/976693) (workaround: `Win+P` → "PC screen
  only", set tablet driver display, then re-enable Extend).
- Windows Ink source: cursor confined to "an extremely small area on top left of osu!'s window" — 🟡
  [OpenTabletDriver Windows App-specific FAQ](https://opentabletdriver.net/Wiki/FAQ/WindowsAppSpecific).

### 1.4 Is there a known behaviour where enabling Raw Input breaks absolute tablet positioning? — 🟡 YES, well documented

**It genuinely breaks for a large class of tablet setups, and "turn Raw Input off" is the standard
official-adjacent fix.** Multiple independent sources:

- **osu! developer (smoogipoo), 2024**, on the official stable issue tracker:
  *"Stable doesn't have an integrated tablet driver like Lazer. You'll need to use an external driver,
  either from the manufacturer or OpenTabletDriver. **If that still doesn't work then you may need to
  turn off Raw Input in settings.**"* — 🟡
  [ppy/osu-stable-issues#1239](https://github.com/ppy/osu-stable-issues/issues/1239) (closed as
  "not planned"; the reporter confirmed OpenTabletDriver fixed it).
- **Global Moderator "confirmed" support thread** for the Windows 10 Creators Update:
  *"This seems to be an issue with Windows Ink & Raw input in the latest Windows update, as having
  Windows Ink and or Raw input enabled causes the cursor to not work for most."* Workaround #2 is
  literally **"Disable Raw Input — If you are using a tablet, you should be keeping your sensitivity
  to 1x and disabling raw input ingame. If you wish to change your area, please use your tablets
  drivers to change the active area instead of changing sensitivity."** It also states *"having your
  sensitivity set to anything not 1x will force Raw Input"* — 🟡
  [forum 590367](https://osu.ppy.sh/community/forums/topics/590367).
- **Global Moderators, 2022**: *"Disable Windows ink in your tablet driver. If that doesn't work, the
  only solution is likely going to be setting your sensitivity to 1, keeping raw input disabled, and
  changing your tablet's area in its driver instead"*; *"You shouldn't be using sensitivity and/or raw
  input for tablet in the first place."* — 🟡
  [forum 1495963](https://osu.ppy.sh/community/forums/topics/1495963).
- A dozen near-identical "cursor teleporting / stuck in the **top left corner** with raw input
  enabled" threads: [579587](https://osu.ppy.sh/community/forums/topics/579587),
  [583449](https://osu.ppy.sh/community/forums/topics/583449),
  [666537](https://osu.ppy.sh/community/forums/topics/666537),
  [726684](https://osu.ppy.sh/community/forums/topics/726684),
  [965971](https://osu.ppy.sh/community/forums/topics/965971),
  [971060](https://osu.ppy.sh/community/forums/topics/971060),
  [1002056](https://osu.ppy.sh/community/forums/topics/1002056) — 🟡 (titles/snippets; not all read in full).

**Device-enumeration timing also matters** (very relevant to a *virtual* device): a user reports that
if the tablet is **not plugged in at Windows boot**, osu!stable locks the cursor to the top-left of the
game window whenever Raw Input is on — across Wacom/Hawku/OpenTabletDriver; plugging it in before boot
fixes it. He also notes the opposite preference: "having raw input off causes unplayable tablet lag and
cursor skipping" — 🟡 [ppy/osu-stable-issues#990](https://github.com/ppy/osu-stable-issues/issues/990)
(closed "completed").

**Counter-evidence (so this is not one-sided):** some users run tablet **with** Raw Input on and report
it is fine on stable — e.g. *"On stable, using Raw Input works fine and causes no issues"* (the same
report says lazer + binary OpenTabletDriver locks the cursor to half the window) — 🟡
[ppy/osu/discussions/27823](https://github.com/ppy/osu/discussions/27823). And OpenTabletDriver's own
guidance for stable is *not* "turn Raw Input off", it is "turn off **Map raw input to osu! window**"
(§2.3). So both configurations are in active use; the failure modes cluster around *how* the absolute
device is enumerated/mapped, not around raw input being universally broken.

> Note the terminology trap: the "Windows Ink" / "Support TabletPC" checkboxes that osu! forums tell
> you to **uncheck** are in the **tablet driver**, *not* osu!'s own `OS TabletPC support` option (§2.1).

---

## 2. The config keys `Tablet`, `SkipTablet`, `AbsoluteToOsuWindow`, `MouseSpeed`, `RawInput`, `ConfineMouse`

All six are documented in
[User configuration file](https://osu.ppy.sh/wiki/en/Client/Program_files/User_configuration_file)
with the in-game option they mirror. ✅ VERIFIED unless marked.

| Key | Type | Documented meaning | In-game | Default |
| :-- | :-- | :-- | :-- | :-- |
| `Tablet` | 0/1 | "Enable OS TabletPC support" | Options ▸ Input ▸ Other ▸ `OS TabletPC support` — "Improves compatibility with graphic tablets and tablet PCs." | **Disabled** |
| `SkipTablet` | 0/1 | "Disables osu!'s special tablet handling code" | *none* — "Not changeable in-game" | — |
| `AbsoluteToOsuWindow` | 0/1 | "Map absolute raw input to the osu! window" | Options ▸ Input ▸ Mouse ▸ `Map absolute raw input to the osu! window` — "Confine input devices with absolute positioning (e.g. pen tablets) to the game client window only." | **"The same value as `Raw input`"** |
| `MouseSpeed` | Decimal | "Sensitivity" | Options ▸ Input ▸ Mouse ▸ `Sensitivity` — "If changed, it may automatically enable `Raw input`." | **`1x`** |
| `RawInput` | 0/1 | "Raw input" | `Raw input` | **Disabled** |
| `ConfineMouse` | String | "Confine mouse cursor" | dropdown: `Never` / `Only when fullscreen` / `Always` | **`Only when fullscreen`** ("this also includes `Letterboxing`") |

### 2.1 `Tablet` = "OS TabletPC support" — what it is, and what it is not

✅ VERIFIED: it is a user-facing checkbox in Options ▸ Input ▸ Other, default **off**, described only as
"Improves compatibility with graphic tablets and tablet PCs"
([Options](https://osu.ppy.sh/wiki/en/Client/Options)).

✅ VERIFIED supporting fact: osu!stable **ships `Microsoft.Ink.dll`**
([Program files](https://osu.ppy.sh/wiki/en/Client/Program_files)). `Microsoft.Ink` is the legacy
**Tablet PC / Ink** managed API (tablet collection + `WM_TABLET_*` / Real-Time Stylus-era plumbing) —
i.e. osu!stable carries a Tablet-PC-ink code path, which is exactly what an option called "OS TabletPC
support" implies. (The wiki's own one-line description of that DLL — "shared code module that osu! uses
to perform certain system tasks in parallel with other applications" — is boilerplate and uninformative.)

❓ **Unverified:** what the code path actually does (pen packet collection? pressure? ignoring
`WM_MOUSEMOVE` when a tablet is present?). There is no public documentation and no decompilation cited
here. Do **not** rely on a guess about its internals.

⚠️ Practical reading: `Tablet` is a **legacy compatibility extra**, not "the" tablet support. osu!stable
has no built-in tablet driver at all (developer statement, §1.4), and the driverless path that peppy
recommended is **raw input**, not this option ([peppy 2015](https://osu.ppy.sh/community/forums/posts/4398271)).
Default `Tablet=0` matches the fact that virtually every tablet player uses a vendor driver or OTD.

### 2.2 `SkipTablet` = "Disables osu!'s special tablet handling code"

✅ VERIFIED: that is the entire documented description; the key is **not exposed in the options menu**
([User configuration file](https://osu.ppy.sh/wiki/en/Client/Program_files/User_configuration_file)).

❓ **Unverified:** which code it disables, and whether it is the same subsystem as `Tablet`. I could not
find any osu! staff statement, wiki page, or issue that explains it, and cfg dumps in the wild show both
`SkipTablet = 0` with `Tablet = 0` and `Tablet = 1`
(e.g. [a public cfg](https://github.com/Natic/osu/blob/master/osu!.Josh.cfg)). Treat `SkipTablet` as an
undocumented escape hatch; **leave it at 0** unless you are deliberately working around the legacy
tablet path.

### 2.3 `AbsoluteToOsuWindow` — yes, it maps absolute input into the window

✅ VERIFIED semantics (two independent official texts):
"Map absolute raw input to the osu! window" / "**Confine input devices with absolute positioning
(e.g. pen tablets) to the game client window only**"
([Options](https://osu.ppy.sh/wiki/en/Client/Options)).
Its **default follows `RawInput`**, so turning raw input on also turns this on unless you change it.

🟡 Behavioural detail from a 2015 bug report (before the option was defaulted off):
with it **ticked** and osu! **windowed**, the *in-game* cursor was confined to the osu! window, but the
**real Windows cursor still traversed the whole screen** — so moving to the tablet corner pushed the
real cursor outside the window and osu! **lost focus**. The suggested workaround was letterboxing or
not using the option. Global Moderator advice in the same thread: if you play 16:9 with a square tablet
area, **do not** enable it, "because it will probably mess up your area".
([forum 354187](https://osu.ppy.sh/community/forums/topics/354187))

🟡 Multi-monitor consequence: with it on, the absolute range spans the **whole virtual desktop**, so the
tablet only covers part of the osu! window ("half the screen") unless the desktop is temporarily
reduced to one monitor ([forum 976693](https://osu.ppy.sh/community/forums/topics/976693)).

🟡 OpenTabletDriver's osu!stable FAQ entry for "I can't reach certain areas of osu!'s window with my
tablet" is: **"Set mouse sensitivity to 1.0x in osu!'s settings and disable 'Map raw input to osu!
window'."** ([OTD FAQ](https://opentabletdriver.net/Wiki/FAQ/WindowsAppSpecific)) — i.e. the
recommended absolute setup maps the device over the **desktop**, not over the window.

### 2.4 `MouseSpeed` — the trap

✅ `Sensitivity`, default **1x**, and *"If changed, it may automatically enable `Raw input`"*
([Options](https://osu.ppy.sh/wiki/en/Client/Options)). 🟡 Global Moderators state it more strongly:
*"having your sensitivity set to anything not 1x will force Raw Input"*
([forum 590367](https://osu.ppy.sh/community/forums/topics/590367)).

Implication: **any** non-1.0 `MouseSpeed` silently moves osu! onto the raw-input path. For an absolute
device that is the path with all the failure modes in §1.4. Community + OTD + osu! GM advice all
converge on **sensitivity exactly 1.0** and doing area/scaling in the tablet layer
([OTD FAQ](https://opentabletdriver.net/Wiki/FAQ/WindowsAppSpecific),
[forum 1495963](https://osu.ppy.sh/community/forums/topics/1495963)).

⚠️ **Conflict worth knowing:** the official wiki's Help centre (troubleshooting page, not the Options
reference) actually *suggests* raw input for tablets: "We suggest enabling `raw input` in the game
options and using the drivers for your peripheral of choice to alter sensitivity"
([Help centre/Client](https://osu.ppy.sh/wiki/en/Help_centre/Client)). The forum-moderator consensus is
the opposite for tablets. This looks like an un-reconciled doc-vs-support divergence, not a difference
of fact.

---

## 3. Does osu!stable support Windows Ink / `WM_POINTER` at all?

### 3.1 The answer

**No evidence of `WM_POINTER` / Windows-Ink pointer support. The primary path is the OS cursor
position, plus an optional raw-input path, plus an optional legacy Tablet-PC ink path.** ❓ for the
negative (absence of code), ✅ for each supporting fact:

- ✅ **No built-in tablet driver**: smoogipoo, 2024 — *"Stable doesn't have an integrated tablet driver
  like Lazer."* ([ppy/osu-stable-issues#1239](https://github.com/ppy/osu-stable-issues/issues/1239)).
- ✅ osu!stable ships **`Microsoft.Ink.dll`** (legacy Tablet PC ink), not a modern pointer-input stack
  ([Program files](https://osu.ppy.sh/wiki/en/Client/Program_files)). osu!stable is .NET-Framework-era
  code that predates the Windows 8+ `WM_POINTER` API surface.
- ✅ The client **renders its own cursor** and can therefore be driven by either the OS cursor position
  or raw data — which is why "the osu! cursor" and "the actual windows cursor" can diverge
  (🟡 [forum 354187](https://osu.ppy.sh/community/forums/posts/4395412)).
- ✅ The Options reference describes `Raw input` as reading "mouse/**tablet** positional values directly
  from the hardware" — the documented tablet story is raw input, not Ink/pointer
  ([Options](https://osu.ppy.sh/wiki/en/Client/Options)).

### 3.2 What the community/wiki recommends for real drawing tablets

Two internally-consistent configurations exist; **A is the one osu! support staff recommend**, **B is
what OpenTabletDriver's own FAQ prescribes for its users**:

**A — "driver owns the cursor" (osu! staff recommendation)** 🟡
- `RawInput = 0`, `MouseSpeed = 1`, `Tablet = 0`.
- Tablet area/scaling set **in the tablet driver** (or OTD), not in osu!.
- Why: raw input + a driver-installed absolute device is the classic broken combination (cursor pinned
  top-left / jumping / Windows Ink conflicts). Sources:
  [forum 590367](https://osu.ppy.sh/community/forums/topics/590367),
  [forum 1495963](https://osu.ppy.sh/community/forums/topics/1495963),
  [ppy/osu-stable-issues#1239](https://github.com/ppy/osu-stable-issues/issues/1239).

**B — "raw input owns the cursor" (OTD guidance)** 🟡
- `MouseSpeed = 1.0`, **`AbsoluteToOsuWindow = 0`** ("disable Map raw input to osu! window"), area set
  in OTD; do **not** route through Windows Ink.
- Why: with raw input osu! gets the report stream (lower latency, no OS pointer processing) but the
  window-vs-desktop mapping must be left at "whole desktop" or areas get clipped.
  ([OTD FAQ](https://opentabletdriver.net/Wiki/FAQ/WindowsAppSpecific))

Either way: **do not use the Windows Ink pen path for stable.** OTD's stable FAQ for "cursor only moving
in an extremely small area on top left of osu!'s window" is literally *"Do not use Windows Ink."* 🟡

---

## 4. Exclusive fullscreen

### 4.1 Is it a true exclusive fullscreen? — ✅ yes (with a correction to the premise)

- The osu! team's own stable issue tracker uses the phrase as the feature name:
  *"**Cannot enter exclusive fullscreen** with integrated graphics"*
  ([ppy/osu-stable-issues#412](https://github.com/ppy/osu-stable-issues/issues/412), 2020, still open,
  38 comments) and *"AMD drivers have had broken **OpenGL exclusive fullscreen**"*
  ([#1092](https://github.com/ppy/osu-stable-issues/issues/1092)) — the latter notes exclusive fullscreen
  only works on AMD 22.5.1, on **compatibility mode**, or on modded drivers.
- ✅ The cfg carries `OverrideRefreshRate` + `RefreshRate` ("Custom refresh rate"), which only has
  meaning when the app owns the display mode
  ([User configuration file](https://osu.ppy.sh/wiki/en/Client/Program_files/User_configuration_file)).
- ✅ Options describe `Fullscreen mode` as "Run the game client in fullscreen (usually decreases input
  latency)", default **Enabled**, and the Help centre says windowed/borderless "introduce a
  *considerable* amount of input delay. Fullscreen is optimal"
  ([Options](https://osu.ppy.sh/wiki/en/Client/Options),
  [Help centre/Client](https://osu.ppy.sh/wiki/en/Help_centre/Client)).

⚠️ **The "Direct3D 9 exclusive device" part of the question looks wrong for current builds.** Evidence
points to a **default OpenGL renderer** (`OpenTK.dll`, `libEGL.dll`/`libGLESv2.dll` shipped; issue #1092
is explicitly about *OpenGL* exclusive fullscreen) with **`Compatibility mode` = the older renderer**
("Use the old renderer that osu! used before with older computers" —
[Options](https://osu.ppy.sh/wiki/en/Client/Options)). ❓ Which API `Compatibility mode` uses is not
documented (D3D9 is plausible given `d3dcompiler_47.dll`, but unverified). For your purposes this
matters little: **a true exclusive/mode-switching fullscreen is confirmed either way.**

### 4.2 Does the OS cursor still track pen/tablet input in that mode?

❓ **No direct documentation; strongly implied yes.**

- Default config is `Fullscreen = 1` + `RawInput = 0` + `MouseSpeed = 1` (all ✅ per
  [Options](https://osu.ppy.sh/wiki/en/Client/Options)). That is also the configuration osu! support
  staff tell tablet users to run (§1.4/§2.4). If the OS cursor stopped tracking absolute devices in
  exclusive fullscreen, the default configuration would be unusable for the majority of the player base
  — so behaviourally, the cursor keeps tracking in fullscreen.
- Mechanically, exclusive fullscreen changes the *display mode / DWM composition*, not the OS input
  stack: the mouse/pen cursor position is still maintained by `win32k`, and osu! both hides the OS
  cursor and draws its own. osu!'s `ConfineMouse` ("Only when fullscreen… this also includes
  Letterboxing") only *confines* the cursor to the client area — it does not stop position updates.
- 🟡 A vendor of a virtual-tablet product confirms stable needs **no configuration at all** and works
  "perfectly with default settings… Full support for multi-monitor setups"
  ([VirtualTablet osu! setup](https://www.sunnysidesoft.com/docs/osu-setup/)) — but see the caveat in
  §6: their transport is an **absolute mouse**, not a pen pointer.

### 4.3 "Fullscreen exclusive tablet not working" — what I actually found

I did **not** find a credible Windows/osu!stable report of pen or cursor input *stopping entirely* in
exclusive fullscreen. What the reports actually are:

| Symptom | Real cause found | Source |
| :-- | :-- | :-- |
| Cursor pinned to top-left / tiny area | Raw input + absolute device, or Windows Ink source | 🟡 [forum 1495963](https://osu.ppy.sh/community/forums/topics/1495963), [OTD FAQ](https://opentabletdriver.net/Wiki/FAQ/WindowsAppSpecific) |
| Tablet covers only half the screen | `AbsoluteToOsuWindow` over a multi-monitor virtual desktop | 🟡 [forum 976693](https://osu.ppy.sh/community/forums/topics/976693) |
| Cursor can't reach window edges | Same mapping mismatch ("can't reach certain areas of osu!'s window") | 🟡 [OTD FAQ](https://opentabletdriver.net/Wiki/FAQ/WindowsAppSpecific), [forum 507465](https://osu.ppy.sh/community/forums/topics/507465) |
| Input dies only while osu! is focused | **osu! running elevated** (integrity-level/UIPI mismatch with the injector) | 🟡 [forum 2133096](https://osu.ppy.sh/community/forums/topics/2133096), [OTD FAQ](https://opentabletdriver.net/Wiki/FAQ/WindowsAppSpecific) |
| Cursor drift after alt-tab | Recent stable alt-tab behaviour change with raw input | 🟡 [ppy/osu-stable-issues#1187](https://github.com/ppy/osu-stable-issues/issues/1187) |
| Cursor can leave the window (stable) | Confine-mouse behaviour | 🟡 [forum 2058658](https://osu.ppy.sh/community/forums/topics/2058658) |

**Exclusive-fullscreen breakage that *is* real** — but on **lazer/Linux**, not stable/Windows:
"in exclusive fullscreen, osu! locks the mouse pointer, so the system reports only how far the pointer
moved instead of where it is. VirtualTablet sends absolute cursor positions, so the cursor freezes in
place while your clicks still land wherever the pointer was locked. Borderless gives you the same
full-screen view without that lock." 🟡
([VirtualTablet docs](https://www.sunnysidesoft.com/docs/osu-setup/)); related:
[OTD#2075 "Tablet not working on fullscreen applications when using wayland"](https://github.com/OpenTabletDriver/OpenTabletDriver/issues/2075),
[ppy/osu#12156 "Incorrect tablet mapping when running in fullscreen mode"](https://github.com/ppy/osu/issues/12156) (lazer).
This is the *pointer-lock → relative-only* mechanism. It is a documented **Linux/lazer** behaviour; I
found no evidence that osu!stable on Windows grabs the mouse in relative mode, so **do not assume it
applies** — but it is the exact failure you would see if it did.

### 4.4 Refresh-rate / windowed workarounds commonly reported

- 🟡 **Force a refresh rate via cfg**: `OverrideRefreshRate = 1` and `RefreshRate = <Hz>`
  (✅ both keys exist and are documented as "Custom refresh rate" / "Whether or not `RefreshRate` is
  used"; not changeable in-game —
  [User configuration file](https://osu.ppy.sh/wiki/en/Client/Program_files/User_configuration_file)).
  Long-standing user threads: [forum 151128](https://osu.ppy.sh/community/forums/topics/151128),
  [forum 499678](https://osu.ppy.sh/community/forums/topics/499678). ❓ That this only takes effect in
  exclusive fullscreen is inference (you cannot set a display refresh for another app's window).
- 🟡 **Compatibility mode as the fallback when exclusive fullscreen misbehaves** — e.g. the AMD
  OpenGL-exclusive-fullscreen breakage above ("Exclusive fullscreen works on… compatibility mode (but
  has issues with alt tabbing)") — [#1092](https://github.com/ppy/osu-stable-issues/issues/1092).
- 🟡 **Windowed as a diagnostic** (but the wiki explicitly warns it costs input delay:
  "Both windowed and borderless mode introduce a *considerable* amount of input delay. Fullscreen is
  optimal") — [Help centre/Client](https://osu.ppy.sh/wiki/en/Help_centre/Client). Note the same page
  elsewhere recommends windowed/borderless for tearing, so the wiki is self-inconsistent here too.
- osu!stable's Options expose only `Fullscreen mode` + `Render at native resolution`/letterboxing; there
  is **no dedicated borderless key** in the documented config
  ([Options](https://osu.ppy.sh/wiki/en/Client/Options),
  [User configuration file](https://osu.ppy.sh/wiki/en/Client/Program_files/User_configuration_file)).
  ❓ Whether the Help centre's "borderless" means letterboxed fullscreen is unclear.

---

## 5. Does osu!stable ignore or filter injected / synthetic input?

### 5.1 Technical filtering — no evidence found ❓ (negative evidence)

I found **no** report, issue, or documentation indicating that osu!stable inspects
`LLMHF_INJECTED`-style flags, rejects `SendInput`, or validates the input source. Circumstantial
evidence points the other way:

- 🟡 OpenTabletDriver's **`Absolute Mode` is `SendInput`-based** and is the mainstream tablet setup for
  osu!stable — the OTD FAQ says Vanguard "blocks input from certain sources. This includes `SendInput`
  API which OpenTabletDriver uses in its `Absolute Mode`", and recommends a kernel-level VMulti driver
  *for Valorant only* ([OTD FAQ](https://opentabletdriver.net/Wiki/FAQ/WindowsAppSpecific)). If
  osu!stable filtered `SendInput`, OTD's absolute mode would not work in osu! at all.
- 🟡 A commercial virtual-tablet product states that osu!**stable** needs **no configuration** and works
  "perfectly with default settings", using a mode that "uses an absolute mouse device to send cursor
  positions directly"
  ([VirtualTablet docs](https://www.sunnysidesoft.com/docs/osu-setup/)).
- 🟡 osu! developer advice in #1239 is to install a **third-party tablet driver** (OTD) — i.e.
  third-party input drivers are expected and supported
  ([#1239](https://github.com/ppy/osu-stable-issues/issues/1239)).
- 🟡 lazer (not stable) raw-input issues show the *framework* mishandling absolute devices
  ([#1301](https://github.com/ppy/osu/issues/1301), [#3911](https://github.com/ppy/osu/issues/3911)),
  not the client rejecting them.

### 5.2 Input that *is* blocked in practice — and why (this is what people misreport as anti-cheat)

1. **Elevation / UIPI mismatch.** If osu! runs elevated (admin / "silent elevation") and the tablet
   tool runs non-elevated, input stops **only while osu! has focus** and resumes when unfocused.
   🟡 Confirmed case: stable `b20250815` + OTD 0.6.5.1 — "The process of the game was for some reason
   running with silent elevation… I turned it off and it works perfectly now"
   ([forum 2133096](https://osu.ppy.sh/community/forums/topics/2133096)). OTD's stable FAQ entry #1 is
   literally **"No input from my tablet is detected → Don't run osu! as admin."**
   ([OTD FAQ](https://opentabletdriver.net/Wiki/FAQ/WindowsAppSpecific)).
   → This is a Windows integrity-level boundary, **not** osu! input validation.
2. **Windows Ink / pen-pointer sources** get mangled by stable's absolute handling (§1.4, §3.2).
3. **Foreground requirement** — osu! only reads input for its own focused window; the 2015 report shows
   the window losing focus when the real cursor leaves it
   ([forum 354187](https://osu.ppy.sh/community/forums/posts/4395412)).

### 5.3 Policy (separate from technical filtering) — ✅ VERIFIED

osu!'s Rules, rule 2 "Play fair": *"Using third-party utilities of any kind to get any sort of advantage
is not okay… Macros, keybinds, or hardware where a physical action (e.g. pressing a key down) does not
correspond to the same in-game action are similarly disallowed."* Footnote: 1:1 key rebinding **is**
allowed ([osu-wiki Rules](https://osu.ppy.sh/wiki/en/Rules)). Enforcement is account-level (silences /
restrictions), not a client-side input filter.

So for a tool like yours the risk is **policy**, not packet sniffing: an input *transport* (tablet/pen
digitizer that a human physically drives 1:1) is the same category as OTD/Wacom drivers and is fine;
anything that *generates* plays is not.

---

## 6. Would a virtual HID pen digitizer drive osu!stable?

Setup assumed: a real HID device that Windows enumerates as a **pen digitizer**, so Windows maintains
the system cursor from it and delivers `WM_POINTER` **pen** events (+ legacy mouse messages) to apps.

### 6.a Windowed / borderless — ❓ likely **yes**, with two specific caveats

**Reasoning.** With `RawInput = 0` (the default) osu!stable takes the cursor position from the OS. A pen
digitizer is an absolute pointing device; Windows moves the system cursor to the pen's mapped position
and appends mouse messages. osu! then draws its own cursor at that position inside its client rect. This
is exactly the shape of the recommended tablet configuration (§3.2 A) — the OS/driver layer owns
absolute positioning, osu! merely reads it. So a virtual pen that behaves like a real digitizer should
be followed.

**Caveats (both are the ones that actually bite):**

1. **`RawInput` must stay off** (and `MouseSpeed` exactly 1.0, or it turns raw input on by itself —
   §2.4). If osu! switches to raw input, your device's absolute reports go down the path that produces
   "pinned to the top-left / tiny area" and "half screen" for a large fraction of users (§1.4). A real
   HID digitizer *will* be visible to a raw-input registration, so this is a live risk, not a
   theoretical one — unlike OTD's `InjectSyntheticPointerInput` path, which has no HID device behind it.
2. **Focus loss in windowed mode.** With the window not covering the screen, the *real* cursor can leave
   the osu! window and the window loses focus (documented in
   [forum 354187](https://osu.ppy.sh/community/forums/posts/4395412)). Mitigation: `ConfineMouse = Always`
   ("Prevent mouse cursor from leaving the game client window", default is `Only when fullscreen`) or run
   fullscreen/letterboxed.

🟡 Independent support for "absolute transport works with stable, zero config": VirtualTablet's osu!
guide — **but note their transport is an absolute *mouse*, explicitly not Windows Ink** ("This mode uses
an absolute mouse device to send cursor positions directly, taking advantage of the fact that Windows Ink
doesn't process absolute mouse inputs"). That is a meaningful difference from a pen digitizer, so it is
supporting evidence, not proof.

### 6.b Exclusive fullscreen — ❓ likely **yes on Windows**, untested in public sources

**Reasoning.** Exclusive fullscreen changes the display mode and DWM composition; it does not remove the
OS cursor from `win32k`, and osu!stable confines (not freezes) the cursor (`ConfineMouse` default "Only
when fullscreen… includes Letterboxing"). Since the default configuration is *fullscreen + raw input
off*, and that is what support staff tell tablet users to run, absolute cursor tracking must keep working
there. Absent raw input, there is no relative-mode pointer grab in stable that I could find.

**Residual risks in fullscreen (mapping, not liveness):**

- If osu!'s fullscreen resolution ≠ the desktop resolution, or the pen's logical range spans the virtual
  desktop, absolute positions land scaled/clamped — the same class of bug as the "half screen" report
  ([forum 976693](https://osu.ppy.sh/community/forums/topics/976693)). Running fullscreen at native
  resolution (or letterboxing) keeps the mapping 1:1.
- If you *do* enable raw input, fullscreen has no special protection: the top-left pinning mode is
  window-mode agnostic (🟡 [#990](https://github.com/ppy/osu-stable-issues/issues/990) reports it in
  both).

🟡 Counter-evidence to keep in mind (different platform): on **Linux/lazer**, exclusive fullscreen locks
the pointer and absolute positions are ignored, so a virtual tablet freezes there while clicks still
register ([VirtualTablet](https://www.sunnysidesoft.com/docs/osu-setup/)). If you ever observe the same
"cursor frozen, clicks land at the old spot" signature on Windows stable, that is the pointer-lock
mechanism — but I found **no** Windows/stable report of it.

### What is still genuinely unverified

1. Whether osu!stable registers for the HID **digitizer** usage page (0x0D) or only generic mouse, i.e.
   whether it will see your pen's raw reports at all. (Consequence: whether enabling raw input is
   "slightly wrong" or "catastrophic" for your device.)
2. The exact absolute→pixel normalisation (65535 vs 32767, desktop vs window rect, DPI awareness).
3. Whether stable reacts to `WM_POINTER` at all — I found no evidence either way; assumed **no**.
4. Internals of `Tablet` / `SkipTablet` (§2.1, §2.2).
5. Whether the pen path (as opposed to an absolute mouse) is what VirtualTablet/OTD users actually
   exercise on stable — their docs say mouse.

**Cheap experiments that would settle 1–3** (all read-only to osu!, ~10 min):
(a) run your virtual pen with `RawInput=0, MouseSpeed=1` in windowed mode → expect correct absolute
tracking; (b) toggle `RawInput=1` and watch for the top-left-pinning signature; if it appears, osu! *is*
reading your device's absolute reports; (c) with `RawInput=1`, enable the in-game reports/sec + latency
readout — a non-zero rate while only the pen moves proves osu! receives the pen's WM_INPUT stream;
(d) repeat (a) in exclusive fullscreen at native resolution.

---

## Bottom line: what configuration our virtual pen must satisfy for osu!stable

**Non-negotiables**

1. **`RawInput = 0`** (default). Keep it off. Do not rely on osu!'s absolute-raw path; it is the path
   with the documented "top-left pinning / half-screen / tiny-area" failure modes, and it depends on
   device enumeration at client start
   ([#990](https://github.com/ppy/osu-stable-issues/issues/990),
   [forum 1495963](https://osu.ppy.sh/community/forums/topics/1495963),
   [#1239](https://github.com/ppy/osu-stable-issues/issues/1239)).
2. **`MouseSpeed = 1`** exactly — any other value silently forces raw input on
   ([Options](https://osu.ppy.sh/wiki/en/Client/Options),
   [forum 590367](https://osu.ppy.sh/community/forums/topics/590367)).
3. **`AbsoluteToOsuWindow = 0`** (default with raw input off). Let absolute mapping happen in the
   device/OS layer over the desktop, never window-relative
   ([OTD FAQ](https://opentabletdriver.net/Wiki/FAQ/WindowsAppSpecific),
   [forum 354187](https://osu.ppy.sh/community/forums/topics/354187)).
4. **`Tablet = 0`**, `SkipTablet = 0` — leave the legacy Tablet-PC path alone
   ([Options](https://osu.ppy.sh/wiki/en/Client/Options)).
5. **Do not rely on `WM_POINTER` / Windows Ink being understood by osu!stable.** Make your device also
   behave like an ordinary absolute pointing device so the **system cursor moves**, which is the path
   stable actually consumes. (OTD's answer to the pen-shaped problem is to switch to an absolute *mouse*
   transport: "Do not use Windows Ink" — [OTD FAQ](https://opentabletdriver.net/Wiki/FAQ/WindowsAppSpecific);
   VirtualTablet does the same deliberately, "Windows Ink doesn't process absolute mouse inputs" —
   [docs](https://www.sunnysidesoft.com/docs/osu-setup/).)
6. **Never require osu! to run elevated.** Same integrity level as your tool, or osu! non-elevated
   ([OTD FAQ](https://opentabletdriver.net/Wiki/FAQ/WindowsAppSpecific),
   [forum 2133096](https://osu.ppy.sh/community/forums/topics/2133096)).
7. **1:1 human-driven motion only** — the Rules bar "utilities… to get any sort of advantage" and
   non-1:1 macros ([osu-wiki Rules](https://osu.ppy.sh/wiki/en/Rules)).

**Strongly recommended**

8. **Single monitor, or `Win+P` → "PC screen only"**, and osu! fullscreen resolution == desktop
   resolution, so the absolute range maps 1:1 to the client area
   ([forum 976693](https://osu.ppy.sh/community/forums/topics/976693)).
9. **`ConfineMouse = Always`** if you support windowed mode, so the real cursor cannot leave the window
   and steal focus (default is `Only when fullscreen`) —
   [Options](https://osu.ppy.sh/wiki/en/Client/Options), [forum 354187](https://osu.ppy.sh/community/forums/posts/4395412).
10. **Ship a "stable profile"** that documents/auto-checks: `RawInput=0`, `MouseSpeed=1`,
    `AbsoluteToOsuWindow=0`, `Tablet=0`, `ConfineMouse` per mode, osu! not elevated, game window
    foreground.
11. **Assume fullscreen works** (it is the default and the lowest-latency mode —
    [Help centre/Client](https://osu.ppy.sh/wiki/en/Help_centre/Client)), but keep a windowed mode as
    the fallback/diagnostic, since windowed costs input latency.
12. If you *ever* want the raw path (sub-frame precision), treat it as an opt-in experimental mode that
    requires: device present **before** osu! starts, `AbsoluteToOsuWindow=0`, single monitor, and a
    fallback to `RawInput=0` on any cursor-pinning symptom.

**Do not do**

- Do not inject through `InjectSyntheticPointerInput`/Windows Ink and expect stable to behave — that is
  the documented broken combination for stable.
- Do not set non-1.0 sensitivity inside osu! "to fit the area" — that flips you onto raw input; scale in
  your device layer instead.
- Do not confuse osu!'s `OS TabletPC support` with the tablet driver's "Windows Ink"/"Support TabletPC"
  checkboxes; the driver-side ones are the ones forums tell users to switch **off**.
