# Absolute pen / digitizer input on Windows 11 from a no-driver user-mode process

Research report, 2026-11-30. Target: emit absolute-coordinate **pen** input so that osu!stable / osu!lazer receive it as a pen / absolute pointing device, from a normal user-mode process (no kernel driver, no admin).

Legend: ✅ **Verified** (I ran it on this machine or read the exact source/doc) · 🟡 **Uncertain / inferred** · ❌ **Disproved**

---

## 0. Headline result — the premise in the question is wrong

**`InjectSyntheticPointerInput` is NOT blocked on Windows 11 build 26200.** I compiled and ran native test harnesses on this machine, which is *exactly* the build in question:

```
OS            : 10.0.26200              (Windows 11 专业版, 25H2)
SessionId     : 1                       (interactive)
Elevated      : False                   (no admin token)
uiAccess      : no                      (no manifest at all)
screen        : 3072x1920 @ 200% scaling, virtual desktop origin (0,0)
```

With a normal topmost in-process window and a pumped message loop, a **non-elevated** process got, from a synthetic PT_PEN device:

| injected frame (`pointerFlags`) | result | messages the test window actually received |
|---|---|---|
| control `SendInput` `ABSOLUTE\|MOVE\|VIRTUALDESK` | ret=1 | `WM_MOUSEMOVE` ×3 |
| pen `INRANGE` (hover) | TRUE, err=0 | **`WM_POINTERENTER`, `WM_POINTERUPDATE`, `WM_MOUSEMOVE`, `WM_TABLET_ADDED`, `WM_TABLET_QUERYSYSTEMGESTURESTATUS`** |
| pen `DOWN\|INRANGE\|INCONTACT` | TRUE, err=0 | **`WM_POINTERDOWN`**, `WM_GESTURENOTIFY`, `WM_TABLET_QUERYSYSTEMGESTURESTATUS` ×2 |
| pen `UP\|INRANGE` | TRUE, err=0 | **`WM_POINTERUP`** + promoted `WM_LBUTTONDOWN` + `WM_LBUTTONUP` |
| `DestroySyntheticPointerDevice` | — | `WM_TABLET_DELETED` |

The system cursor also moved to the exact injected pixel coordinates (e.g. `cursor=(800,600)`), and `GetCursorInfo().flags` flipped to `showing = FALSE` while the pen was in range — i.e. Windows really did treat it as a *pen*, not a mouse.

Raw output (`_research/out6.txt`):

```
[B] mouse-in-pointer OFF (default) -> promoted mouse messages
  SendInput ->(200,200) ret=1
  CONTROL sendinput ->200,200      cur=(200,200) msgs: ... WM_NCHITTEST x3; ... WM_MOUSEMOVE x3; ...
  inject(0x00002 @600,400) ret=True err=0
  PEN hover 600,400                cur=(600,400) msgs: ... WM_MOUSEMOVE x1; 0x0219 x1; WM_POINTERUPDATE x1; WM_POINTERENTER x1; WM_TABLET_ADDED x1; 0x02CC x1;
  inject(0x10006 @600,400) ret=True err=0
  PEN down 600,400                 cur=(600,400) msgs: ... 0x011A x1; WM_POINTERDOWN x1; 0x02CC x2;
  inject(0x40002 @600,400) ret=True err=0
  PEN up                           cur=(600,400) msgs: ... WM_LBUTTONDOWN x1; WM_LBUTTONUP x1; WM_POINTERUP x1;
```

So "returns TRUE but nothing happens" is a **code / observation bug in the caller**, not an OS block. The six reproducible causes are in §1.5.

---

## 1. `CreateSyntheticPointerDevice` + `InjectSyntheticPointerInput`

### 1.1 What the documentation requires (and what it does not)

[`CreateSyntheticPointerDevice`](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-createsyntheticpointerdevice):

- `pointerType` — "Must be either `PT_TOUCH` or **`PT_PEN`**".
- `maxCount` — "For `PT_TOUCH` … greater than 0 and less than or equal to `MAX_TOUCH_COUNT`. **For `PT_PEN` this value must be 1.**"
- `mode` — `POINTER_FEEDBACK_*`.
- Minimum client: **Windows 10, version 1809**, desktop apps only. No elevation / manifest / UIAccess clause.

[`InjectSyntheticPointerInput`](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-injectsyntheticpointerinput):

- "The type must match the `pointerType` parameter of the `CreateSyntheticPointerDevice` call that created the injection device."
- "The `ptPixelLocation` for each `POINTER_TYPE_INFO` is specified **relative to top left of the virtual screen**" (= the virtual-desktop origin, i.e. physical desktop pixels).
- count for `PT_PEN` must be 1.

**There is no documented UIAccess, `uiAccess`, `allowUiAccess`, integrity-level, secure-desktop or foreground-window requirement for either function.** The docs' last update is 2021-10-13 (create) / 2024-02-22 (inject).

Compare with the two APIs that *do* document restrictions:

- [`SendInput`](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput) — "This function is subject to UIPI. Applications are permitted to inject input only into applications that are at an equal or lesser integrity level." And, critically for silent failure: *"This function fails when it is blocked by UIPI. Note that **neither GetLastError nor the return value will indicate the failure was caused by UIPI blocking**."*
- [`InitializeTouchInjection`](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-initializetouchinjection) — the only "restriction" documented is about *visual feedback* suppression by **Pen and Touch** control-panel settings (`TOUCH_FEEDBACK_DEFAULT`) — nothing about privilege.

`uiAccess` in the Win32 world is the `<requestedExecutionLevel uiAccess="true">` attribute of the **application manifest**, which only takes effect for an Authenticode-signed binary in a trusted location (e.g. `Program Files`). I found **no `allowUiAccess` attribute in the Win32 application-manifest schema**, and no MS document tying either to synthetic pointer injection. There *is* a genuinely capability-gated pen-injection API — the WinRT `InputInjector` — see §3.6.

### 1.2 Is there a Windows 11 24H2 / 25H2 mitigation, ASR rule, or group policy that blocks synthetic input?

**No — and this is settled empirically, not by search alone.** On build 26200, unprivileged, with Defender's default configuration, injection works (§0). A policy that blocked it could not produce that result.

Supporting search evidence (I searched Microsoft Learn, security blogs and issue trackers for `BlockSyntheticInput`, "restrict synthetic input", "pointer injection" + 24H2/25H2): the only hits are the API docs themselves, the newer `CreateSyntheticPointerDevice2`, `SYNTHETIC_DEVICE_CREATION_OPTIONS`, the WinRT `InjectedInputPointerOptions` enum, and [`ADMX_TouchInput` policy CSP](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-admx-touchinput) (a policy that can turn *touch input* off — 🟡 I did not verify whether it also affects injected pointers, and it cannot explain a pen-only failure on a machine that accepts injection).

There is also a real, documented **Windows 11-only successor API**: [`CreateSyntheticPointerDevice2`](https://learn.microsoft.com/en-us/windows/win32/input-precisiontouchpad/createsyntheticpointerdevice2) (Win11+, `User32.dll` ordinal 2690) which adds `PT_TOUCHPAD` and `SDCO_PHYSICAL_SIZE`/`SDCO_TOUCHPAD_GESTURE_ONLY`. Its `PT_PEN` rules are the same as v1 (`maxCount` must be 1, feedback mode `DEFAULT|INDIRECT|NONE`). It is **not** required for pen.

### 1.3 Does the caller need `EnableMouseInPointer`, a message queue, or a UI thread? Does `POINTER_FLAG_NEW` matter?

All four answered by experiment:

| Question | Answer |
|---|---|
| `EnableMouseInPointer(TRUE)` required to get `WM_POINTER`? | **No** ✅ — test `[B]` ran *before* any `EnableMouseInPointer` call and still received `WM_POINTERENTER/UPDATE/DOWN/UP` **and** promoted `WM_MOUSEMOVE`/`WM_LBUTTONDOWN`. `IsMouseInPointerEnabled()` was `False` during that phase. |
| Message queue / UI thread required for the *injection itself*? | **No** ✅ — in test `[A]` the process had **no window at all**; `InjectSyntheticPointerInput` still returned TRUE and the `DOWN` frame still moved the system cursor. |
| Message queue required to *observe* input? | **Yes** ✅ — the target window must be a real, hit-testable window **and its message queue must be pumped**. Input is processed asynchronously; a synchronous "inject → immediately check a flag" in the same call stack sees nothing. My harness pumped 400–500 ms per step. |
| Does `POINTER_FLAG_NEW` matter? | **No** ✅ — a canonical sequence *without* `POINTER_FLAG_NEW` works perfectly (`[B]`), and adding it on the first two frames also returns TRUE (`[A']`). Treat it as system-supplied/optional. |
| Is `pointerId` validated? | **No** ❌ — `pointerId = 7` with `maxCount = 1` **also returns TRUE with err=0**. So the return value cannot be used to validate your struct. Keep `pointerId` in `[0, maxCount)`, i.e. `1` (or `0`) for a single pen. |
| Is `maxCount = 0` rejected? | Yes ✅ — `CreateSyntheticPointerDevice(PT_PEN, 0, …)` → `NULL`, `GetLastError() = 87` (`ERROR_INVALID_PARAMETER`). |
| Must the struct `type` match the device? | Yes ✅ — injecting the pen-shaped struct into a `PT_TOUCH` device returned `FALSE`, `GetLastError() = 87`. |

### 1.4 Verified `POINTER_TYPE_INFO` layout (x64)

`POINTER_TYPE_INFO` is `{ POINTER_INPUT_TYPE type; union { POINTER_TOUCH_INFO; POINTER_PEN_INFO } }`. The union member is the *larger* `POINTER_TOUCH_INFO` (**144** bytes), so the whole struct is **152 bytes** — allocate 152 even for a pen. The pen arm starts at offset 8.

This layout is cross-confirmed by two independent sources: my harness (which worked) and [`nokusukun/draw-stream`'s annotated byte table](https://github.com/nokusukun/draw-stream/blob/main/src/input/backends/windowsPen.ts) ("Verified `POINTER_TYPE_INFO` byte layout (x64) … 152 bytes").

| offset | size | field |
|---:|---:|---|
| 0 | 4 | `POINTER_TYPE_INFO.type` = `PT_PEN` (3) |
| 4 | 4 | *(padding: the union is 8-byte aligned)* |
| 8 | 4 | `penInfo.pointerInfo.pointerType` = `PT_PEN` (3) — **must also be set** |
| 12 | 4 | `pointerId` (0 … maxCount-1) |
| 16 | 4 | `frameId` |
| 20 | 4 | `pointerFlags` |
| 24 | 8 | `sourceDevice` |
| 32 | 8 | `hwndTarget` |
| 40 | 4/4 | `ptPixelLocation.x / .y` (LONG, **physical** virtual-screen px) |
| 48 | 24 | `ptHimetricLocation`, `ptPixelLocationRaw`, `ptHimetricLocationRaw` |
| 72 | 4 | `dwTime` (0 → OS timestamps) |
| 76 | 4 | `historyCount` |
| 80 | 4 | `InputData` |
| 84 | 4 | `dwKeyStates` |
| 88 | 8 | `PerformanceCount` |
| 96 | 4 | `ButtonChangeType` |
| 100 | 4 | *(tail padding — `sizeof(POINTER_INFO)` = 96)* |
| **104** | 4 | **`penInfo.penFlags`** |
| 108 | 4 | `penInfo.penMask` |
| 112 | 4 | `penInfo.pressure` (0 … 1024) |
| 116 | 4 | `penInfo.rotation` |
| 120 | 4 | `penInfo.tiltX` (−90 … 90) |
| 124 | 4 | `penInfo.tiltY` (−90 … 90) |
| 128 | 24 | *(padded out to 152)* |

### 1.5 Why "TRUE but nothing happens" — six causes, in order of likelihood

1. **You only injected hover frames.** ✅ In my no-window run, `INRANGE` alone did **not** update `GetCursorPos`; only the `DOWN|INRANGE|INCONTACT` frame moved the cursor to the pen position. Always drive a real contact frame.
2. **Your test window cannot receive pointer/mouse input.** ✅ I reproduced your exact symptom with class `"STATIC"`: the window got `WM_SETCURSOR` and `WM_TABLET_ADDED` (proving injections were happening) but **zero** `WM_MOUSEMOVE` / `WM_POINTER` — because a `STATIC` is hit-test transparent, so input is routed to the desktop window instead. Use a normal window class you registered yourself (`RegisterClassEx` **with** `hInstance = GetModuleHandle(null)`, and pass the same `hInstance` to `CreateWindowEx`), make it `WS_VISIBLE` + topmost, and verify with a `SendInput` control first. (Note: system classes like `"EDIT"` require `hInstance = NULL`; mixing the two yields `ERROR_CANNOT_FIND_WND_CLASS` 1406/1407 — a trap I hit.)
3. **You checked before the input was processed.** ✅ Injection is asynchronous. Pump messages (and/or sleep a few hundred ms) before asserting. My first harness with 60 ms steps recorded zero messages; the same code with 400–500 ms steps recorded all of them.
4. **DPI / coordinate space mismatch.** ✅ On this 200 %-scaled 3072×1920 panel a DPI-unaware process sees `GetSystemMetrics(SM_CXSCREEN) == 1536`, while `ptPixelLocation` is in **physical** pixels. An unaware process that injects using its own (virtualized) numbers lands at half the intended position — often off-window. Call `SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2)` (`(HANDLE)-4`) and use `SM_XVIRTUALSCREEN/Y/CX/CY` (indices 76–79) for the origin.
5. **Struct/build errors that return TRUE anyway.** ✅ A wrong `pointerId` is silently accepted; so are extra/absent optional fields. If `type` inside the union is left `0` (`PT_POINTER`) nothing is injected. Don't trust `TRUE`; validate by observing the cursor on a `DOWN` frame.
6. **Wrong desktop / secure desktop.** 🟡 If a UAC prompt, lock screen or another session's desktop is up, injected input goes to the *input desktop*, which is not yours. Also relevant: injection into a **higher-integrity** target behaves like UIPI — the documented, silent-failure model of `SendInput` applies. Elevate your tool (or run at the same IL) if the game runs as admin. 🟡 Not directly tested (I had no elevated target); `draw-stream` reports `ERROR_ACCESS_DENIED` from `InjectSyntheticPointerInput` in exactly that case.

### 1.6 Minimal working sample (this is the code I ran successfully)

```csharp
// ---- x64, C# / .NET Framework or .NET 8, user-mode, no manifest, no admin ----
[DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr ctx); // pass (IntPtr)(-4)
[DllImport("user32.dll", SetLastError=true)] static extern IntPtr CreateSyntheticPointerDevice(int pointerType, uint maxCount, int mode);
[DllImport("user32.dll", SetLastError=true)] static extern bool InjectSyntheticPointerInput(IntPtr dev, IntPtr info, uint count);
[DllImport("user32.dll")] static extern bool DestroySyntheticPointerDevice(IntPtr dev);
[DllImport("user32.dll")] static extern int GetSystemMetrics(int i);   // 76..79 = virtual screen

[StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
[StructLayout(LayoutKind.Sequential)] struct POINTER_INFO {
    public int pointerType; public uint pointerId, frameId, pointerFlags;
    public IntPtr sourceDevice, hwndTarget;
    public POINT ptPixelLocation, ptHimetricLocation, ptPixelLocationRaw, ptHimetricLocationRaw;
    public uint dwTime, historyCount; public int InputData; public uint dwKeyStates;
    public ulong PerformanceCount; public int ButtonChangeType;      // sizeof == 96
}
[StructLayout(LayoutKind.Sequential)] struct POINTER_PEN_INFO {
    public POINTER_INFO pointerInfo; public uint penFlags, penMask, pressure, rotation;
    public int tiltX, tiltY;                                          // sizeof == 120
}
[StructLayout(LayoutKind.Explicit, Size = 152)] struct POINTER_TYPE_INFO {
    [FieldOffset(0)] public int type; [FieldOffset(8)] public POINTER_PEN_INFO penInfo;
}

const int PT_PEN = 3, POINTER_FEEDBACK_DEFAULT = 1;
const uint INRANGE = 0x00000002, INCONTACT = 0x00000004,
           DOWN = 0x00010000, UPDATE = 0x00020000, UP = 0x00040000;
const uint PEN_MASK_PRESSURE = 1, PEN_MASK_TILT_X = 4, PEN_MASK_TILT_Y = 8;

static void Frame(IntPtr dev, uint flags, int px, int py, uint pressure, int tiltX, int tiltY) {
    var ti = new POINTER_TYPE_INFO();
    ti.type = PT_PEN;                                    // BOTH type fields
    ti.penInfo.pointerInfo.pointerType = PT_PEN;
    ti.penInfo.pointerInfo.pointerId = 1;                // < maxCount
    ti.penInfo.pointerInfo.pointerFlags = flags;
    ti.penInfo.pointerInfo.ptPixelLocation = new POINT { X = px, Y = py };  // PHYSICAL px
    ti.penInfo.penMask = PEN_MASK_PRESSURE | PEN_MASK_TILT_X | PEN_MASK_TILT_Y;
    ti.penInfo.pressure = pressure;                      // 0..1024
    ti.penInfo.tiltX = tiltX; ti.penInfo.tiltY = tiltY;  // -90..90
    IntPtr buf = Marshal.AllocHGlobal(152);
    Marshal.StructureToPtr(ti, buf, false);
    InjectSyntheticPointerInput(dev, buf, 1);            // returns TRUE even on some bad input
    Marshal.FreeHGlobal(buf);
}

// usage (call from a thread that pumps messages, or just after returning to your loop)
SetProcessDpiAwarenessContext(new IntPtr(-4));
int ox = GetSystemMetrics(76), oy = GetSystemMetrics(77);   // virtual-desktop origin
IntPtr dev = CreateSyntheticPointerDevice(PT_PEN, 1, POINTER_FEEDBACK_DEFAULT);
Frame(dev, INRANGE,                      x-ox, y-oy,   0, 0, 0);  // hover
Frame(dev, DOWN | INRANGE | INCONTACT,   x-ox, y-oy, 512, 0, 0);  // contact  <-- cursor moves here
Frame(dev, UPDATE| INRANGE | INCONTACT,  x2-ox,y2-oy,800, 0, 0);  // move
Frame(dev, UP   | INRANGE,               x2-ox,y2-oy,  0, 0, 0);  // lift, still in range
Frame(dev, UP,                           x2-ox,y2-oy,  0, 0, 0);  // out of range
DestroySyntheticPointerDevice(dev);
```

Notes from the verified runs:
- Set **both** `type` and `penInfo.pointerInfo.pointerType` to `PT_PEN` (3). Leaving the inner one 0 silently injects nothing.
- Always send a hover frame *before* a `DOWN` in a fresh stroke: it establishes in-range state so ink stacks start a pressured stroke instead of a flat tap (this is exactly what `draw-stream` does; see its README "Pointer-flag state machine" and its `forceUp()` disconnect guard).
- Always force a clean `UP` + `UP|INRANGE` (or at least `UP`) on shutdown, otherwise a contact can wedge down.
- While the pen is in range the system **hides** the mouse cursor (`GetCursorInfo` → `showing=FALSE`). That is correct pen behaviour, not a failure.
- Working reference implementation to copy from: [`nokusukun/draw-stream/src/input/backends/windowsPen.ts`](https://github.com/nokusukun/draw-stream/blob/main/src/input/backends/windowsPen.ts) — its README documents "works **without elevation** for target windows at the same or lower integrity level", pointer-flag state machine, 0–1024 pressure, ±90 tilt, and the virtual-origin offset. It is the only complete, tested open-source synthetic-pen injector I found.
- My harnesses are in this workspace: `_research/synthpen_test6.cs` (the definitive one), with raw logs `_research/out6.txt`, `out4.txt`, `out5.txt`.

---

## 2. How OpenTabletDriver actually implements "Windows Ink"

### 2.1 Correction: OTD core has no Windows Ink output and no VMulti

I enumerated the **entire** file list of `OpenTabletDriver/OpenTabletDriver@master` (via jsDelivr's GitHub file API) and grepped it: there is **no** `WindowsInk.cs`, no `WindowsVMulti.cs`, no `/Interop/Output/` directory. The complete Windows output surface is:

```
/OpenTabletDriver.Desktop/Output/AbsoluteMode.cs
/OpenTabletDriver.Desktop/Output/RelativeMode.cs
/OpenTabletDriver.Desktop/Output/LinuxArtistMode.cs
/OpenTabletDriver.Desktop/Interop/Input/Absolute/WindowsAbsolutePointer.cs
/OpenTabletDriver.Desktop/Interop/Input/Relative/WindowsRelativePointer.cs
/OpenTabletDriver.Desktop/Interop/Input/WindowsVirtualMouse.cs
/OpenTabletDriver.Desktop/Interop/Input/WindowsVirtualMouse.cs          (+ WindowsVirtualKeyboard, WindowsKeysProvider)
```

### 2.2 OTD's absolute output = `SendInput` absolute **mouse** (verified source)

[`OpenTabletDriver.Desktop/Interop/Input/Absolute/WindowsAbsolutePointer.cs`](https://github.com/OpenTabletDriver/OpenTabletDriver/blob/master/OpenTabletDriver.Desktop/Interop/Input/Absolute/WindowsAbsolutePointer.cs) — verbatim logic:

```csharp
public class WindowsAbsolutePointer : WindowsVirtualMouse, IAbsolutePointer
{
    public WindowsAbsolutePointer(IVirtualScreen virtualScreen)
    {
        screenToVirtualDesktop = new Vector2(virtualScreen.Width, virtualScreen.Height) / 65535;
    }
    private Vector2 screenToVirtualDesktop;

    public void SetPosition(Vector2 pos)
    {
        SetDirty();
        var virtualDesktopCoords = pos / screenToVirtualDesktop;
        inputs[0].U.mi.dwFlags |= MOUSEEVENTF.ABSOLUTE | MOUSEEVENTF.MOVE | MOUSEEVENTF.VIRTUALDESK;
        inputs[0].U.mi.dx = (int)virtualDesktopCoords.X;
        inputs[0].U.mi.dy = (int)virtualDesktopCoords.Y;
    }
}
```

and the flush in [`WindowsVirtualMouse.cs`](https://github.com/OpenTabletDriver/OpenTabletDriver/blob/master/OpenTabletDriver.Desktop/Interop/Input/WindowsVirtualMouse.cs):

```csharp
public void Flush()
{
    if (_dirty)
    {
        SendInput(1, inputs, INPUT.Size);
        inputs[0].U.mi.dwFlags = 0;
        ...
    }
}
```

So: **`SendInput` with `MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_MOVE | MOUSEEVENTF_VIRTUALDESK`, normalised 0…65535 across the virtual desktop.** That is an absolute *mouse*, not a pen. No privilege beyond a normal user token (OTD installs a WinUSB driver for the *tablet* side, but the output side is plain `SendInput`).

### 2.3 OTD's "Windows Ink" is a **plugin** (X9VoiD/VoiDPlugins) built on **VMulti**, not on `InjectSyntheticPointerInput`

`grep.app` over the whole OSS corpus shows `InjectSyntheticPointerInput` in `X9VoiD/VoiDPlugins` (2 hits) — but those hits are in the **TouchEmu** output mode, i.e. `PT_TOUCH`, not pen. The "Windows Ink" output mode is VMulti-based.

[`src/OutputMode/WindowsInk/Pointer/WinInkBasePointer.cs`](https://github.com/X9VoiD/VoiDPlugins/blob/master/src/OutputMode/WindowsInk/Pointer/WinInkBasePointer.cs):

```csharp
public unsafe abstract class WinInkBasePointer : IPressureHandler, ITiltHandler, IEraserHandler, ISynchronousPointer
{
    private ThinOSPointer? _osPointer;
    protected DigitizerInputReport* RawPointer { get; }
    protected VMultiInstance Instance { get; }

    public bool Sync { set => _osPointer = value ? new ThinOSPointer(_screen) : null; }

    public WinInkBasePointer(string name, TabletReference tabletReference, IVirtualScreen screen)
    {
        _conversionFactor = new Vector2(32767, 32767) / new Vector2(screen.Width, screen.Height);
        Instance = SharedStore.GetOrUpdate(INSTANCE, createInstance, out var updated);
        RawPointer = Instance.Pointer;
        if (Instance.Extended) { Log.Write(name, "Using extended VMulti digitizer"); _pressureConv = 16383; }
        else                   { _pressureConv = 8191; }
        VMultiInstance createInstance() => new VMultiInstance(name, extended =>
            extended ? DigitizerInputReport.Extended() : DigitizerInputReport.Normal());
    }

    public void SetPressure(float percentage) => RawPointer->Pressure = (ushort)(percentage * _pressureConv);
    public void SetTilt(Vector2 tilt) { RawPointer->XTilt = (byte)tilt.X; RawPointer->YTilt = (byte)tilt.Y; }

    public void Flush()
    {
        if (Dirty) { Dirty = false; if (!SharedStore.Get(TIP_PRESSED)) SetPressure(0);
                     if (ForcedSync) SyncOSCursor(); Instance.Write(); }
    }
    private void SyncOSCursor() => _osPointer?.SetPosition(_internalPos);
}
```

[`WinInkAbsolutePointer.cs`](https://github.com/X9VoiD/VoiDPlugins/blob/master/src/OutputMode/WindowsInk/Pointer/WinInkAbsolutePointer.cs):

```csharp
public void SetPosition(Vector2 pos)
{
    if (pos == _prev) return;
    SetInternalPosition(pos);
    Instance.EnableButtonBit((int)WindowsInkButtonFlags.InRange);
    pos = Convert(pos);                       // pos * (32767 / screenSize)
    RawPointer->X = (ushort)pos.X;
    RawPointer->Y = (ushort)pos.Y;
    Dirty = true; _prev = pos;
}
```

[`VMultiInstance.cs`](https://github.com/X9VoiD/VoiDPlugins/blob/master/src/VoiDPlugins.Library/VMulti/VMultiInstance.cs) — the HID plumbing (VID `0x00FF`=255, PID `0xBACC`=47820):

```csharp
var devices = DeviceList.Local.GetHidDevices(vendorID: 255, productID: 47820).ToArray();
foreach (var device in devices)
    if (device.GetMaxOutputReportLength() == 65 && device.GetMaxInputReportLength() == 65)
        if (device.TryOpen(out VMultiDev)) break;
// probe the digitizer TLC for a 10-byte input report exposing IDs 0x05 and 0x06
if (device.GetMaxInputReportLength() == 10) {
    var reportDescriptor = device.GetReportDescriptor();
    if (reportDescriptor.TryGetReport(ReportType.Input, DigitizerInputReport.NormalReportID,   out _)) normal   = true;
    if (reportDescriptor.TryGetReport(ReportType.Input, DigitizerInputReport.ExtendedReportID, out _)) extended = true;
}
if (VMultiDev == null || (!normal && !extended))
    Log.WriteNotify(Name, "Cannot find VirtualHID. Install VMulti driver here: https://github.com/X9VoiD/vmulti-bin/releases/latest", ...);
```

and [`ThinOSPointer.cs`](https://github.com/X9VoiD/VoiDPlugins/blob/master/src/OutputMode/WindowsInk/Pointer/ThinOSPointer.cs) is *only* used to re-sync the normal OS cursor:

```csharp
_inputs[0].mouse.dwFlags = MOUSEEVENTF.ABSOLUTE | MOUSEEVENTF.MOVE | MOUSEEVENTF.VIRTUALDESK;
_inputs[0].mouse.dx = (int)converted.X; _inputs[0].mouse.dy = (int)converted.Y;
_ = SendInput(1, _inputs, INPUT.Size);
```

**Answer to Q2:** OTD's Windows Ink output uses **neither `InjectSyntheticPointerInput` nor `mouse_event`** — it writes HID reports to a **signed virtual HID driver (VMulti)** that exposes a real HID pen top-level collection, and optionally re-syncs the OS cursor with `SendInput` absolute. **Privilege: it requires installing a kernel-mode driver** (admin once, plus a signed/test-signed driver). OTD core's own "Absolute Mode" avoids all of that by using `SendInput` absolute mouse instead.

This is exactly why OTD's own FAQ tells osu!stable users *"Do not use Windows Ink"* (Windows-Ink sources get mangled by stable's absolute handling) — 🟡 that FAQ line is from the parent's earlier research (`_research/osu-stable-pen-input.md` §3.2), not re-fetched here.

---

## 3. Complete list of user-mode ways to make Windows treat input as an absolute pen/digitizer

| # | Mechanism | What Windows sees | Feasible without a driver? | Privilege | What a game sees |
|---|---|---|---|---|---|
| 3.1 | **`CreateSyntheticPointerDevice(PT_PEN)` + `InjectSyntheticPointerInput`** | A real (synthetic) pen pointer: `PT_PEN` | ✅ **Yes — verified working, unelevated, no manifest** | none for same-IL targets; elevation/`uiAccess` only to hit higher-IL windows | ✅ `WM_POINTER*` with `PT_PEN`, **plus** promoted `WM_MOUSEMOVE`/`WM_LBUTTONDOWN` **and** the system cursor moves. Pressure/tilt/eraser available. Raw-Input visibility of a *HID* device: 🟡 not tested (it is not a HID device, so `RIDI_DEVICENAME`/HID enumeration will not list it) |
| 3.2 | `InitializeTouchInjection` + `InjectTouchInput` | `PT_TOUCH` | ✅ yes | none (documented) | Touch pointer: `WM_POINTER` with `PT_TOUCH`; promoted mouse with the **touch** bit set. ❌ Windows does **not** convert touch into pen anywhere — I found no such conversion path, and pen requires tip-pressure/in-range semantics that touch injection cannot express | 
| 3.3 | `CreateSyntheticPointerDevice2` + `PT_TOUCHPAD` (Win11) | `PT_TOUCHPAD` | ✅ yes | none documented | Touchpad gestures / precision-touchpad semantics; `SDCO_PHYSICAL_SIZE` makes input **device-relative** (`ptHimetricLocation`), `SDCO_TOUCHPAD_GESTURE_ONLY` forces "gesture only, cannot be recognised as mouse motion or clicks". Not a pen; useless for absolute pen aiming |
| 3.4 | `SendInput` `MOUSEEVENTF_ABSOLUTE\|MOVE\|VIRTUALDESK` | A **mouse** | ✅ yes (this is what OTD ships) | none for same-IL; UIPI applies (silently) | Raw Input: `RAWMOUSE.usFlags = MOUSE_MOVE_ABSOLUTE (0x01)` and, when `MOUSEEVENTF_VIRTUALDESK` is used, `MOUSE_VIRTUAL_DESKTOP (0x02)`, with `lLastX/lLastY` **normalised 0…65535** (MS doc quoted below). `WM_INPUT` to games therefore looks like an *absolute mouse*, never a pen. No pressure/tilt. This is the transport osu!stable is known to consume |
| 3.5 | `SetCursorPos` / legacy `mouse_event` | A mouse (cursor warp) | ✅ yes | none | 🟡 `SetCursorPos` generally produces **no** WM_INPUT raw event at all (games reading Raw Input will not see it); `mouse_event` is just a `SendInput` wrapper and is subject to UIPI. Neither can claim pen |
| 3.6 | **`Windows.UI.Input.Preview.Injection.InputInjector`** (`InitializePenInjection` + `InjectPenInput`) | A real virtual **pen** device | ⚠️ API exists and is documented, but **gated** | Requires an MSIX-packaged app with the **`inputInjectionBrokered` restricted capability** in `Package.appxmanifest` — a restricted capability, i.e. Store approval or developer-mode sideloading | `PT_PEN`, same class of result as 3.1. Not usable from a plain unpackaged `.exe`, so it does not meet "normal user-mode process" |
| 3.7 | **VMulti / any virtual HID driver** | A genuine HID pen TLC (0x0D/0x02) | ❌ needs a **kernel driver** | admin to install; driver must be signed (or test-signing) | The most "real" device: appears in HID enumeration, works with Wintab/Windows Ink/raw HID, and is what OTD's Windows Ink mode and every tablet-emulator uses. Excluded by the no-driver constraint |

Raw Input / normalised-coordinate quote ([`RAWMOUSE`](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-rawmouse)):

> "If **MOUSE_MOVE_ABSOLUTE** value is specified, **lLastX** and **lLastY** contain normalized absolute coordinates between 0 and 65,535. … In a multimonitor system, the coordinates map to the primary monitor. If **MOUSE_VIRTUAL_DESKTOP** is specified in addition to **MOUSE_MOVE_ABSOLUTE**, the coordinates map to the entire virtual desktop."

And for telling pen from mouse in window messages ([System Events and Mouse Messages](https://learn.microsoft.com/en-us/windows/win32/tablet/system-events-and-mouse-messages)):

> "…call `GetMessageExtraInfo` … mask-checked against `0xFFFFFF00`, and then compared with `0xFF515700` … If the comparison is true, then this mouse message was generated by a Tablet PC pen or touch screen. … the eighth bit, masked by `0x80`, is used to differentiate touch input from pen input (0 = pen, 1 = touch)."

That last one matters for games: a pen-sourced promoted mouse message is **flag-tagged as pen**, so a game that filters "tablet/touch" input can and will ignore it. 🟡 Whether osu!stable/raw-input games do so was not verified here.

---

## 4. VMulti HID report descriptor and report layouts

Source: [`djpnewton/vmulti/sys/vmulti.h`](https://github.com/djpnewton/vmulti/blob/master/sys/vmulti.h) (the descriptor lives in the **driver** as `DefaultReportDescriptor[]`) and [`inc/vmulticommon.h`](https://github.com/djpnewton/vmulti/blob/master/inc/vmulticommon.h) (report IDs + C structs).

### 4.1 Top-level collections (all of them, in descriptor order)

| # | Usage Page / Usage | Type | Report ID | Payload |
|---|---|---|---|---|
| 1 | `0x0D` / `0x04` **Touch Screen** | Application | `REPORTID_MTOUCH` = **0x01** | 2× `MT_TOUCH_COLLECTION` (Tip Switch, In Range, Confidence, Contact ID, X, Y, Width, Height) + Contact Count (0x54) + Feature Contact Count Max (0x55) |
| 2 | `0x0D` / `0x0E` **Device Configuration** | Application | `REPORTID_FEATURE` = **0x02** | Feature: Device Mode (0x52) + Device Identifier (0x53) |
| 3 | `0x01` / `0x02` **Mouse** | Application | `REPORTID_MOUSE` = **0x03** | 5 buttons + **absolute** X/Y 0…32767 + wheel |
| 4 | `0x01` / `0x02` **Mouse** | Application | `REPORTID_RELATIVE_MOUSE` = **0x04** | 5 buttons + **relative** X/Y (−127…127) + wheel |
| 5 | **`0x0D` / `0x02` Pen** | **Application** | `REPORTID_DIGI` = **0x05** | Stylus (0x20) physical collection: Tip Switch (0x42) + In Range (0x32) as 2 bits, 6 const bits, X (0x30) 16-bit 0…32767, Y (0x31) 16-bit 0…32767 → **4-byte report** |
| 6 | `0x01` / `0x04` **Joystick** | Application | `REPORTID_JOYSTICK` = **0x06** | throttle, X, Y, hat, Rx, Ry, 16 buttons |
| 7 | `0x01` / `0x06` **Keyboard** | Application | `REPORTID_KEYBOARD` = **0x07** | 8 modifier bits, 6 keycodes, 5 LED output bits |
| 8 | `0xFF00` / `0x01` **Vendor control** | Application | `REPORTID_CONTROL` = **0x40** | **64-byte INPUT + 64-byte OUTPUT** (65 bytes with the report ID) — the *write channel* |
| 9 | `0xFF00` / `0x02` **Vendor message** | Application | `REPORTID_MESSAGE` = **0x10** | 32-byte input / 64-byte output (driver → client log strings) |

**Yes, it includes a `0x0D`/`0x02` PEN collection** — verbatim from `vmulti.h`:

```c
// Digitizer report starts here
0x05, 0x0d,              // USAGE_PAGE (Digitizers)
0x09, 0x02,              // USAGE (Pen digitizer)
0xa1, 0x01,              // COLLECTION (Application)
0x85, REPORTID_DIGI,     //   REPORT_ID (Digi)   == 0x05
0x05, 0x0d,              //   USAGE_PAGE (Digitizers)
0x09, 0x20,              //   USAGE (Stylus)
0xa1, 0x00,              //   COLLECTION (Physical)
0x09, 0x42,              //     USAGE (Tip Switch)
0x09, 0x32,              //     USAGE (In Range)
0x15, 0x00, 0x25, 0x01, 0x75, 0x01, 0x95, 0x02,
0x81, 0x02,              //     INPUT (Data,Var,Abs)   2 bits
0x75, 0x01, 0x95, 0x06, 0x81, 0x01,   // 6 bits constant
0x05, 0x01, 0x26, 0xff, 0x7f,         // USAGE_PAGE (Generic Desktop), LOGICAL_MAXIMUM 32767
0x75, 0x10, 0x95, 0x01, 0x55, 0x0F, 0x65, 0x11, 0x35, 0x00, 0x45, 0x00,
0x09, 0x30, 0x81, 0x02,  //     USAGE (X) INPUT
0x09, 0x31, 0x81, 0x02,  //     USAGE (Y) INPUT
0xc0, 0xc0               //   END_COLLECTION x2
```

and the touch-screen / dummy-mouse / config / vendor collections are in the same array (quoted in full in `sys/vmulti.h`); device attributes are `VMULTI_VID 0x00FF`, `VMULTI_PID 0xBACC`, `VMULTI_VERSION 0x0001`.

### 4.2 Report IDs and wire layouts

`inc/vmulticommon.h`:

```c
#define REPORTID_MTOUCH          0x01
#define REPORTID_FEATURE         0x02
#define REPORTID_MOUSE           0x03
#define REPORTID_RELATIVE_MOUSE  0x04
#define REPORTID_DIGI            0x05
#define REPORTID_JOYSTICK        0x06
#define REPORTID_KEYBOARD        0x07
#define REPORTID_MESSAGE         0x10
#define REPORTID_CONTROL         0x40

#define CONTROL_REPORT_SIZE 0x41        // 65 = report ID + 64 payload
#define DIGI_TIPSWITCH_BIT 1
#define DIGI_IN_RANGE_BIT  2
#define DIGI_MIN_COORDINATE 0x0000
#define DIGI_MAX_COORDINATE 0x7FFF

typedef struct _VMULTI_CONTROL_REPORT_HEADER { BYTE ReportID; BYTE ReportLength; } VMultiControlReportHeader;
typedef struct _VMULTI_DIGI_REPORT  { BYTE ReportID; BYTE Status; USHORT XValue; USHORT YValue; } VMultiDigiReport;   // 5 bytes incl. ID
typedef struct _VMULTI_MOUSE_REPORT { BYTE ReportID; BYTE Button; USHORT XValue; USHORT YValue; BYTE WheelPosition; } VMultiMouseReport;
```

**How a client actually writes** (this is the non-obvious part): you write to the **control collection** (`0x40`, the device that reports 65-byte input *and* output), and the driver forwards the embedded report. That is why OTD's header struct is:

[`VMultiReportHeader.cs`](https://github.com/X9VoiD/VoiDPlugins/blob/master/src/VoiDPlugins.Library/VMulti/Device/VMultiReportHeader.cs)

```csharp
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct VMultiReportHeader
{
    public VMultiReportHeader(int size, byte reportID)
    { VMultiID = 0x40; ReportLength = (byte)(size - 1); ReportID = reportID; Buttons = 0; }

    public byte VMultiID;        // 0x40 = the control report
    public byte ReportLength;
    public byte ReportID;        // 0x05 normal / 0x06 extended digitizer
    public byte Buttons;         // WindowsInkButtonFlags
}
```

[`DigitizerInputReport.cs`](https://github.com/X9VoiD/VoiDPlugins/blob/main/src/VoiDPlugins.Library/VMulti/Device/DigitizerInputReport.cs)

```csharp
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct DigitizerInputReport
{
    public const byte NormalReportID   = 0x05;
    public const byte ExtendedReportID = 0x06;

    public VMultiReportHeader Header;
    public ushort X;         // 0..32767
    public ushort Y;         // 0..32767
    public ushort Pressure;  // 0..16383 (extended) / 0..8191 (normal)
    public byte   XTilt;     // -127..127
    public byte   YTilt;     // -127..127
}
```

[`WindowsInkButtonFlags.cs`](https://github.com/X9VoiD/VoiDPlugins/blob/master/src/OutputMode/WindowsInk/WindowsInkButtonFlags.cs)

```csharp
[Flags] public enum WindowsInkButtonFlags : byte { Press = 1, Barrel = 2, Eraser = 4, Invert = 8, InRange = 16 }
```

So the 12-byte packet OTD writes to the control pipe for one pen sample is:

| byte | value |
|---|---|
| 0 | `0x40` (control report ID) |
| 1 | `ReportLength` = packet size − 1 |
| 2 | `0x05` (normal) or `0x06` (extended, with pressure+tilt) |
| 3 | buttons: `1`=Press, `2`=Barrel, `4`=Eraser, `8`=Invert, `16`=InRange |
| 4–5 | X, LE, 0…32767 |
| 6–7 | Y, LE, 0…32767 |
| 8–9 | Pressure (max 8191 normal / 16383 extended) |
| 10–11 | XTilt / YTilt, signed bytes −127…127 |

🟡 **Note on the two report IDs.** `djpnewton/vmulti`'s stock descriptor only defines pen report `0x05` with 4 payload bytes (Tip/InRange + X + Y, no pressure/tilt). OTD's plugin needs 10-byte digitizer reports and probes for **both** `0x05` and `0x06`, so **X9VoiD's `vmulti-bin` build must extend the descriptor with an `0x06` "extended digitizer" report carrying pressure and tilt.** I did not fetch that fork's descriptor source (the repo ships binaries/releases), so treat the exact `0x06` descriptor bytes as inferred from the client code, not read from a descriptor.

### 4.3 Does Windows turn a `0x0D/0x01` ("Digitizer") collection into a pointer?

**No.** Windows' pen and touch stacks key off *specific* application-collection usages, not the page's generic `Digitizer` usage:

- Pen — [Required HID Top-Level Collections](https://learn.microsoft.com/en-us/windows-hardware/design/component-guidelines/required-hid-top-level-collections): *"An integrated Windows pen device should use the HID protocol on a Windows 10 system in such a way that the device provides a top-level collection that appears as a **digitizer/integrated pen (Page 0x0D, Usage 0x02)**."* It also documents the **optional "dummy mouse" collection** (`Page 0x01, Usage 0x02`) whose only purpose is "displaying a cursor on operating systems earlier than Windows 10 … No actual mouse reporting is required from this collection; only the presence of the mouse collection in the descriptor."
- Mandatory pen usages (strictly enforced): X `0x01/0x30`, Y `0x01/0x31`, Tip `0x0D/0x42`, In-Range `0x0D/0x32`, Barrel `0x0D/0x44`; optional Invert `0x0D/0x3C`, Eraser `0x0D/0x45`, Tip Pressure `0x0D/0x30`, X-Tilt `0x0D/0x3D`, Y-Tilt `0x0D/0x3E`, Twist `0x0D/0x41`. *"Any device that does not report all mandatory usages at either the contact or report level, will be non-functional as an integrated Windows pen device. Mandatory usages are strictly enforced by the Windows host."*
- Touch — the analogous touchscreen spec requires `0x0D/0x04` (**Touch Screen**); touchpads require `0x0D/0x05` (**Touch Pad**) — that is why `CreateSyntheticPointerDevice2`'s `PT_TOUCHPAD` exists and why the HID usage table lists `0x0D/0x01` as the generic *Digitizer* collection, `0x02` Pen, `0x03` Light Pen, `0x04` Touch Screen, `0x05` Touch Pad.

So: a `0x0D/0x01` application collection by itself is **not** a pointer device; you need `0x02` (pen), `0x04` (touch screen) or `0x05` (touch pad) as the application-collection usage. 🟡 This is stated positively for `0x02` (verified quote) and by strong analogy for `0x04`/`0x05`; I did not find a single sentence that says "usage 0x01 alone produces nothing".

---

## 5. Recommendation table — best output backend in 2026 for a no-driver user-mode tool that must deliver absolute pen input to osu!lazer and osu!stable

Assumptions: osu!lazer = SDL3-based framework (reads pen/mouse through SDL); osu!stable = reads the **system cursor**, with an optional Raw Input path (`RawInput=0` is the default and the recommended setting for tablet users — see `_research/osu-stable-pen-input.md`).

| Rank | Backend | Privilege | lazer | stable | Verdict |
|---|---|---|---|---|---|
| **1** | **`CreateSyntheticPointerDevice(PT_PEN)` + `InjectSyntheticPointerInput`** | **none** (same-IL); no manifest, no `uiAccess` | ✅ Best case: real `PT_PEN`, pressure/tilt, `WM_POINTER*` **and** the system cursor moves, so a mouse-consuming framework still works | ⚠️ Works *through* the cursor (stable does not appear to understand `WM_POINTER`), **but** the promoted mouse messages are extra-info-tagged as pen (`0xFF515700`), and stable's known-bad interaction with "Windows Ink" sources means you must validate with `RawInput=0, MouseSpeed=1` in windowed mode first | **Primary.** Only path that gives a genuine pen with zero privilege — and it is verified working on 26200 |
| **2** | `SendInput` `MOUSEEVENTF_ABSOLUTE\|MOVE\|VIRTUALDESK` | none (UIPI-limited) | ✅ Works as an absolute mouse (no pressure/tilt) | ✅ **The proven, zero-config transport** — this is literally OTD's absolute mode, and VirtualTablet ships it ("Windows Ink doesn't process absolute mouse inputs") | **Mandatory fallback / dual-emit.** Ship it and let the user pick per app |
| **3** | `CreateSyntheticPointerDevice(PT_PEN)` **+** `SendInput` absolute, emitted together (pen first, mouse mirror) | none | ✅ | ✅ | **Recommended architecture**: maximises compatibility; guard against double-cursor movement by mirroring only on a config switch |
| 4 | `Windows.UI.Input.Preview.Injection` (`InjectPenInput`) | MSIX + `inputInjectionBrokered` restricted capability | ✅ | ⚠️ | Only if you accept packaging + restricted-capability approval. Same result as #1 for a much higher cost |
| 5 | Touch injection (`InitializeTouchInjection`/`InjectTouchInput`, `PT_TOUCH`) | none | ⚠️ seen as touch, not pen | ❌ typically filtered as touch | Not a pen. Use only for drawing apps that accept touch |
| 6 | VMulti (`X9VoiD/vmulti-bin`) | **admin + signed driver** | ✅ | ✅ (best fidelity: real HID pen) | **Excluded** by "no kernel driver" — but it is the only way to be indistinguishable from real hardware |
| — | `SetCursorPos` / `mouse_event` | none | 🟡 no Raw Input event | 🟡 | Don't: no pressure, no raw input, no pen identity |

**One-line answer:** use `CreateSyntheticPointerDevice(PT_PEN)` + `InjectSyntheticPointerInput` as the primary transport, keep `SendInput` absolute mouse as a per-app fallback/mirror for osu!stable, and expect stable to consume nothing but the **system cursor** — that part of the problem cannot be solved by any no-driver API.

---

## 6. Verified vs uncertain

**Verified on this machine (Windows 11 10.0.26200, x64, unelevated, no manifest):**
1. `CreateSyntheticPointerDevice(PT_PEN, 1, POINTER_FEEDBACK_DEFAULT)` succeeds; `maxCount = 0` fails with `ERROR_INVALID_PARAMETER` (87).
2. `InjectSyntheticPointerInput` returns TRUE / err 0 for every pen frame; it also returns TRUE for an out-of-range `pointerId` (7) and for unset optional fields → the return value is not a validity check.
3. A normal topmost in-process window receives `WM_POINTERENTER`, `WM_POINTERUPDATE`, `WM_POINTERDOWN`, `WM_POINTERUP`, promoted `WM_MOUSEMOVE`/`WM_LBUTTONDOWN`/`WM_LBUTTONUP`, `WM_TABLET_ADDED`, `WM_TABLET_DELETED`, `WM_TABLET_QUERYSYSTEMGESTURESTATUS` (0x02CC) and `WM_GESTURENOTIFY` (0x011A).
4. `EnableMouseInPointer` is **not** required (`IsMouseInPointerEnabled()` was `False` when the above messages arrived).
5. A message queue / UI thread / window is **not** required for the injection to take effect (cursor moved with no window in the process).
6. `POINTER_FLAG_NEW` is not required.
7. The system cursor moves to the injected `ptPixelLocation` on a contact frame, and `GetCursorInfo` reports `showing = FALSE` while the pen is in range.
8. A hit-test-transparent window (`STATIC`) receives `WM_SETCURSOR`/`WM_TABLET_ADDED` but **no** pointer/mouse messages — i.e. a working injection can look completely dead.
9. Re-injecting into a `PT_TOUCH` device with a pen-typed struct returns FALSE / err 87 (type must match).
10. OTD master's file list contains no `WindowsInk.cs`/`VMulti`; `WindowsAbsolutePointer` is `SendInput` absolute mouse; the Windows Ink plugin is VMulti-based (source quoted).

**Uncertain / not verified here:**
- 🟡 Whether injected pen input produces **`WM_INPUT` / Raw Input** events at all, and whether a synthetic pen appears in `GetRawInputDeviceList` / `WM_INPUT_DEVICE_CHANGE` (it is not a HID device, so I expect **no** HID raw device; the promoted mouse raw path is untested). This is the single most important unknown for osu!stable with `RawInput=1`.
- 🟡 Whether osu!stable filters pen-flagged promoted mouse messages via `GetMessageExtraInfo() & 0x80` ("pen" vs "touch"), and whether lazer/SDL3 surfaces `InjectSyntheticPointerInput` as an SDL pen (`SDL_EVENT_PEN_*`) or only as mouse motion.
- 🟡 Behaviour when injecting into a **higher-integrity** target window (expected: silent no-op / `ERROR_ACCESS_DENIED`, by analogy with `SendInput`'s documented UIPI behaviour). `draw-stream` reports `ERROR_ACCESS_DENIED` in that case.
- 🟡 Secure-desktop / non-input-desktop behaviour (did not test a UAC prompt or lock screen).
- 🟡 `ADMX_TouchInput` (`TouchInputOff`) — whether it also blocks injected pointers.
- 🟡 The exact `0x06` extended-digitizer descriptor bytes in `X9VoiD/vmulti-bin` (inferred from OTD's 10-byte-report probe and `DigitizedInputReport` layout, not from a descriptor source).
- 🟡 Whether `ptPixelLocation` is relative to the **virtual-desktop origin** vs raw screen coords: the docs say virtual-screen top-left; on this single-monitor setup with origin (0,0) the two coincide, so I could not distinguish them experimentally. `draw-stream` subtracts `SM_XVIRTUALSCREEN/SM_YVIRTUALSCREEN` and reports it verified on a 3-monitor layout with a negative origin.
- 🟡 No evidence of any Windows 11 24H2/25H2 mitigation, ASR rule or policy that blocks synthetic pointer input — but this is an argument from (a) my successful run on 26200 and (b) absence of documentation; absence of a private/enterprise-only policy cannot be proven.

---

## 7. Sources

Microsoft Learn
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-createsyntheticpointerdevice
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-injectsyntheticpointerinput
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-destroysyntheticpointerdevice
- https://learn.microsoft.com/en-us/windows/win32/input-precisiontouchpad/createsyntheticpointerdevice2
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-initializetouchinjection
- https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-rawmouse
- https://learn.microsoft.com/en-us/windows/win32/tablet/system-events-and-mouse-messages
- https://learn.microsoft.com/en-us/windows-hardware/design/component-guidelines/required-hid-top-level-collections
- https://learn.microsoft.com/en-us/windows-hardware/design/component-guidelines/pen-protocol-implementation
- https://learn.microsoft.com/en-us/uwp/api/windows.ui.input.preview.injection.inputinjector
- https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-admx-touchinput

Source code
- https://github.com/OpenTabletDriver/OpenTabletDriver/blob/master/OpenTabletDriver.Desktop/Interop/Input/Absolute/WindowsAbsolutePointer.cs
- https://github.com/OpenTabletDriver/OpenTabletDriver/blob/master/OpenTabletDriver.Desktop/Interop/Input/WindowsVirtualMouse.cs
- https://github.com/X9VoiD/VoiDPlugins/blob/master/src/OutputMode/WindowsInk/Pointer/WinInkBasePointer.cs
- https://github.com/X9VoiD/VoiDPlugins/blob/master/src/OutputMode/WindowsInk/Pointer/WinInkAbsolutePointer.cs
- https://github.com/X9VoiD/VoiDPlugins/blob/master/src/OutputMode/WindowsInk/Pointer/ThinOSPointer.cs
- https://github.com/X9VoiD/VoiDPlugins/blob/master/src/OutputMode/WindowsInk/WinInkButtonHandler.cs
- https://github.com/X9VoiD/VoiDPlugins/blob/master/src/VoiDPlugins.Library/VMulti/VMultiInstance.cs
- https://github.com/X9VoiD/VoiDPlugins/blob/main/src/VoiDPlugins.Library/VMulti/Device/DigitizerInputReport.cs
- https://github.com/X9VoiD/VoiDPlugins/blob/master/src/OutputMode/TouchEmu/NativeMethods.cs
- https://github.com/djpnewton/vmulti/blob/master/sys/vmulti.h
- https://github.com/djpnewton/vmulti/blob/master/inc/vmulticommon.h
- https://github.com/X9VoiD/vmulti-bin
- https://github.com/nokusukun/draw-stream (+ `src/input/backends/windowsPen.ts`)

Local artefacts produced for this report (this workspace)
- `_research/synthpen_test.cs` … `synthpen_test6.cs` — harnesses (test6 is the definitive one)
- `_research/out.txt`, `out2.txt`, `out3.txt`, `out4.txt`, `out5.txt`, `out6.txt` — raw run logs
