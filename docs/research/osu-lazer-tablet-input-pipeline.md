# osu!lazer / osu-framework 输入管线技术报告（Tablet / OTD / SDL3 Pen）

**证据基线（2026-11-30 抓取）**

| 仓库 | 抓取方式 | Commit |
|---|---|---|
| `ppy/osu` (lazer) | `git clone --depth 1` master | `5ca4317` "Add support for online offset (#39259)" |
| `ppy/osu-framework` | `git clone --depth 1` master | `acae8b2` "Fix files not opening on iOS (#6857)" |
| `OpenTabletDriver/OpenTabletDriver` | clone at **NuGet 包里记录的 commit** | `e5f2eeff9813ef7d9fcf2580c3d7bc6f24317b3b`（= `OpenTabletDriver` **0.6.8.1**） |

NuGet 实际下载校验：`OpenTabletDriver 0.6.8.1` 只含 `lib/net10.0/OpenTabletDriver.dll`（70 KB），依赖 `OpenTabletDriver.Configurations` / `.Plugin` / `.Native` / `HidSharpCore 1.3.0` / `Microsoft.Extensions.DependencyInjection 10.0.1` / `Newtonsoft.Json 13.0.4`。

---

## 1. `TabletSettings`：出现条件、绑定对象、无平板时显示什么

### 1.1 何时出现（两条门槛都必须过）

**门槛 A：handler 必须是 `ITabletHandler` 且当前平台是桌面。**
`osu.Game/OsuGameBase.cs:659-696`

```csharp
public virtual SettingsSubsection CreateSettingsSubsectionFor(InputHandler handler)
{
    if (RuntimeInfo.IsDesktop)
    {
        switch (handler)
        {
            case ITabletHandler th:
                return new TabletSettings(th);
        }
    }
    switch (handler) { case MouseHandler mh: return new MouseSettings(mh); ... case PenHandler ph: return new PenSettings(ph); ... }
}
```

`InputSection` 只是遍历 `host.AvailableInputHandlers` 插入子面板（`osu.Game/Overlays/Settings/Sections/InputSection.cs:39-45`）。
**⇒ 没有 `ITabletHandler` 实例时，整个 "Tablet" 小节根本不存在**（不是显示为灰色，而是没有这个 drawable）。

**门槛 B：`AvailableInputHandlers` 里必须有 `OpenTabletDriverHandler`（唯一实现 `ITabletHandler` 的类）。**
`osu-framework/Platform/SDLGameHost.cs:44-57`

```csharp
protected override IEnumerable<InputHandler> CreateAvailableInputHandlers()
{
    yield return new KeyboardHandler();
    // tablet should get priority over mouse to correctly handle cases where tablet drivers report as mice as well.
    yield return new OpenTabletDriverHandler();

    if (FrameworkEnvironment.UseSDL3)
        yield return new PenHandler();

    yield return new MouseHandler();
    yield return new TouchHandler();
    yield return new JoystickHandler();
    yield return new MidiHandler();
}
```

继承链：`WindowsGameHost : DesktopGameHost : SDLGameHost`（`WindowsGameHost.cs:70` 只把 `MouseHandler` 换成 `WindowsMouseHandler`）。`FrameworkEnvironment.UseSDL3` 默认在非 macOS 为 `true`（`FrameworkEnvironment.cs:56-60`，可用环境变量 `OSU_SDL3=0` 覆盖）。
**⇒ 在 Windows 上 lazer 默认同时拥有 OTD 平板 handler 与 SDL3 pen handler。**

`OpenTabletDriverHandler.Initialize()` **永远 `return true`**（`OpenTabletDriverHandler.cs:63-105`），所以不会因为"没平板"而被 `GameHost.initialiseInputHandlers()` 置为 disabled。

### 1.2 绑定哪个 interface / 哪些 bindable

`osu.Game/Overlays/Settings/Sections/Input/TabletSettings.cs:82`：`public TabletSettings(ITabletHandler tabletHandler) : base((InputHandler)tabletHandler)`，即面板本体就是该 handler 的 `InputSubsection`（右上角开关直接绑 `handler.Enabled`，见 `InputSubsection.cs:40-54`）。

绑定关系（`TabletSettings.LoadComplete()`）：

| UI 控件 | 绑定到 | 位置 |
|---|---|---|
| 可视化平板区域 `TabletAreaSelection` | `AreaOffset` + `AreaSize` + `Tablet` | `TabletAreaSelection.cs:27,47` |
| Reset to full area | `areaOffset.SetDefault(); areaSize.SetDefault();` | `TabletSettings.cs:114-119` |
| X/Y offset 滑块 | `tabletHandler.AreaOffset`（单位=毫米，`Vector2`） | `TabletSettings.cs:143,150` |
| Rotation 滑块 (0–360°) | `tabletHandler.Rotation` | `TabletSettings.cs:157` |
| Aspect ratio / lock | 本地算法（`aspectRatio`, `aspectLock`），最终写 `AreaSize` | `TabletSettings.cs:168-176` |
| Width / Height 滑块 | `tabletHandler.AreaSize` | `TabletSettings.cs:180-186` |
| Tip pressure for click | `tabletHandler.PressureThreshold` | `TabletSettings.cs:189-193` |
| **无 UI** | `OutputAreaSize` / `OutputAreaOffset`（代码里 `BindTo` 了，但没有任何控件） | `TabletSettings.cs:245-246` |

`ITabletHandler` 成员全集见 `osu.Framework/Input/Handlers/Tablet/ITabletHandler.cs`：`AreaOffset, AreaSize, OutputAreaOffset, OutputAreaSize, Tablet, Rotation, PressureThreshold, Enabled`。

### 1.3 检测不到平板时显示什么

`TabletSettings.cs:290-300`

```csharp
private void updateVisibility()
{
    if (tablet.Value != null) { noTabletMessage.Hide(); mainSettings.Show(); }
    else { mainSettings.Hide(); noTabletMessage.Show(); }
}
```

`NoTabletMessage`（`TabletSettings.cs:340-420`）：标题 **"No tablet detected!"**，正文 "If your tablet is not detected, please read [this FAQ]({0}) for troubleshooting steps." 链接到 `https://opentabletdriver.net/Wiki/FAQ/General`（`TabletSettings.cs` 内 `const string url`）。
字符串常量：`osu.Game/Localisation/TabletSettingsStrings.cs:20,25`。

`tablet.Value` 由 handler 设置：`OpenTabletDriverHandler.updateTabletAndInputArea()` → `tablet.Value = new TabletInfo(inputDevice.Properties.Name, AreaSize.Default)`（`OpenTabletDriverHandler.cs:218-256`），设备消失时 `tablet.Value = null`（`handleTabletsChanged`，`:152-171`）。

---

## 2. Windows 上 OTD 平板如何被发现 / 匹配

### 2.1 结论速览

| 问题 | 答案 |
|---|---|
| 配置来自哪里 | **编译进 `OpenTabletDriver.Configurations.dll` 的 363 个内嵌 JSON 资源**（`TabletConfigurations/**/*.json`），运行时**只读** |
| 能否读 `%LOCALAPPDATA%` 下的外部 JSON | **不能**（那是 OTD daemon 自己的 `DesktopDeviceConfigurationProvider`，lazer 不用） |
| 能否通过 `TabletConfigurations` setter 注入 | **不能**，属性是 get-only |
| 匹配依据 | `VendorID` + `ProductID` 必须相等；再加上可选的 `Input/Output/FeatureReportLength`、`DeviceStrings`（index→正则）、`Attributes`（`WinUsage` / `Interface` / `HidReports`）、以及 `CanOpen` |
| 未知 HID 数字化仪 | 不匹配 → 静默（见 2.4 的日志行为） |
| 权限 | 普通 HID 路径（HidSharp）**不需要管理员**；WinUSB 路径要求设备已绑定 WinUSB 驱动（Zadig，需要管理员） |
| Windows 后端 | `HidSharpDeviceRootHub`（全部 HID 设备）+ `WinUSBRootHub`（仅 Windows，按 WinUSB 设备接口 GUID 枚举）；**都不按 usage page 过滤** |

### 2.2 lazer 侧：`TabletDriver.Create()` 用固定 DI 容器

`osu-framework/Input/Handlers/Tablet/TabletDriver.cs:91-97`

```csharp
public static TabletDriver Create()
{
    IServiceCollection serviceCollection = new DriverServiceCollection()
        .AddTransient<Driver>();          // 注意：AddTransient 的泛型参数是 OpenTabletDriver.Driver
    var provider = serviceCollection.BuildServiceProvider();
    return provider.GetRequiredService<TabletDriver>();
}
```

`OpenTabletDriver/DriverServiceCollection.cs:13-19`（OTD 0.6.8.1）

```csharp
private static IEnumerable<ServiceDescriptor> RequiredServices =>
[
    ServiceDescriptor.Singleton<IReportParserProvider, ReportParserProvider>(),
    ServiceDescriptor.Singleton<IDeviceHubsProvider, DeviceHubsProvider>(serviceProvider => new DeviceHubsProvider(serviceProvider)),
    ServiceDescriptor.Singleton<ICompositeDeviceHub, RootHub>(RootHub.WithProvider),
    ServiceDescriptor.Singleton<IDeviceConfigurationProvider, DeviceConfigurationProvider>(),
];
```

`TabletDriver` 构造函数把 `configurationProvider` 传给 `Driver`，并只取它的 `DigitizerIdentifiers` 里的 VID 做"已知厂商"集合：

`TabletDriver.cs:28-53`

```csharp
public TabletDriver(ICompositeDeviceHub deviceHub, IReportParserProvider reportParserProvider, IDeviceConfigurationProvider configurationProvider)
    : base(deviceHub, reportParserProvider, configurationProvider)
{
    var vendors = from config in configurationProvider.TabletConfigurations
                  from id in config.DigitizerIdentifiers
                  select id.VendorID;
    knownVendors = vendors.Distinct().ToArray();
    Log.Output += postLog;
    deviceHub.DevicesChanged += (_, args) =>
    {
        // it's worth noting that this event fires on *any* device change system-wide, including non-tablet devices.
        if (!Tablets.Any() && args.Additions.Any()) detectAsync();
    };
    detectAsync();
}
```

`TabletDriver.cs:63-89`（热插拔"快速预筛"）

```csharp
int foundVendor = CompositeDeviceHub.GetDevices().Select(d => d.VendorID).Intersect(knownVendors).FirstOrDefault();
if (foundVendor > 0)
{
    PostLog?.Invoke($"Tablet detected (vid{foundVendor}), searching for usable configuration...", LogLevel.Verbose, null);
    Detect();
    ...
}
```

> **关键**：`Enabled` 变化时（handler 初始化那次）会无条件执行一次 `tabletDriver.Detect()`（`OpenTabletDriverHandler.cs:79-104`），所以启动时确实会把 363 个配置全部比对一遍；但**热插拔**时如果新设备的 VID 不在 `knownVendors` 里，就完全不进 `Detect()`，也不打任何日志。

### 2.3 配置来源：内嵌资源，非外部文件

`OpenTabletDriver.Configurations/DeviceConfigurationProvider.cs:11-24`（0.6.8.1）

```csharp
public class DeviceConfigurationProvider : IDeviceConfigurationProvider
{
    public DeviceConfigurationProvider()
    {
        var asm = typeof(DeviceConfigurationProvider).Assembly;
        var jsonSerializer = new JsonSerializer();

        TabletConfigurations = asm.GetManifestResourceNames()
            .Where(path => path.Contains(".json"))
            .Select(path => Deserialize(jsonSerializer, asm.GetManifestResourceStream(path)!))
            .ToArray();
    }

    public IEnumerable<TabletConfiguration> TabletConfigurations { get; }
}
```

接口（`OpenTabletDriver.Plugin/Components/IDeviceConfigurationProvider.cs`）**没有 setter**：

```csharp
public interface IDeviceConfigurationProvider
{
    IEnumerable<TabletConfiguration> TabletConfigurations { get; }
}
```

打包方式（`OpenTabletDriver.Configurations/OpenTabletDriver.Configurations.csproj`）：

```xml
<ItemGroup Label="Configurations">
  <EmbeddedResource Include="Configurations\**\*.json">
    <IncludeInPackage>true</IncludeInPackage>
    <!-- e.g. "TabletConfigurations/Wacom/CTL-472.json" -->
    <LogicalName>Tablet%(Identity)</LogicalName>
  </EmbeddedResource>
</ItemGroup>
```

**实测校验**：下载 `opentabletdriver.configurations.0.6.8.1.nupkg` 后包内只有 `lib/net10.0/OpenTabletDriver.Configurations.dll`（394 KB，无散落 JSON）；在该 DLL 中可数出 **363 个** `TabletConfigurations/<Vendor>/<Device>.json` 资源名，例如
`TabletConfigurations/XP-Pen/Deco 640 (IT640).json`、`TabletConfigurations/Huion/Kamvas 16 (2021).json`。
（源仓库 `OpenTabletDriver.Configurations/Configurations/**` 同样是 363 个 `.json`，28 个厂商目录。）

**唯一存在"外部 JSON"的地方是 OTD 自己的 daemon**，lazer 不引用它：
`OpenTabletDriver.Desktop/DesktopDeviceConfigurationProvider.cs:18-54` 会把 `AppInfo.Current.ConfigurationDirectory`（Windows = `%LOCALAPPDATA%\OpenTabletDriver\Configurations`，`AppInfo.cs:57,177-190`）里的 `*.json` 与内嵌配置按 `Name` 合并/覆盖；
该类型只在 `OpenTabletDriver.Daemon/Program.cs:190` 注册：
`serviceCollection.AddSingleton<IDeviceConfigurationProvider, DesktopDeviceConfigurationProvider>();`
——lazer 侧 `TabletDriver.Create()` 用的是 `DriverServiceCollection`，**不会**走到这里。

### 2.4 设备↔配置匹配的确切规则

`OpenTabletDriver/Driver.cs:174-186`

```csharp
private IDeviceEndpoint[] GetMatchingDevices(TabletConfiguration configuration, DeviceIdentifier identifier)
{
    return [.. from device in CompositeDeviceHub.GetDevices()
           where identifier.VendorID == device.VendorID
           where identifier.ProductID == device.ProductID
           where device.CanOpen
           where identifier.InputReportLength == null || identifier.InputReportLength == device.InputReportLength
           where identifier.OutputReportLength == null || identifier.OutputReportLength == device.OutputReportLength
           where identifier.FeatureReportLength == null || identifier.FeatureReportLength == device.FeatureReportLength
           where DeviceMatchesStrings(device, identifier.DeviceStrings, DeviceStringCache)
           where DeviceMatchesAttribute(device, identifier.Attributes, configuration.Attributes)
           select device];
}
```

* `DeviceMatchesStrings`（`Driver.cs:188-229`）：`DeviceStrings` 是 `Dictionary<byte,string>`（HID 字符串索引 → **正则**，`Regex.IsMatch`）；查不到字符串索引 / 抛异常 → 直接判不匹配（Debug 级日志）。
* `DeviceMatchesAttribute`（`Driver.cs:231-267`）：仅 Windows 的 `WinUsage` 会用 `device.DevicePath` 正则匹配 `&col{WinUsage}`；`Interface` 比对 `USB_INTERFACE_NUMBER`（Windows 上由 `HidSharpEndpoint.GetDeviceAttributesWindows` 从路径 `&mi_(\d+)` 提取）；`HidReports` 比对 `HID_REPORTS` 属性。
* 报告长度语义：`HidSharpEndpoint`（`Devices/HidSharpBackend/HidSharpEndpoint.cs:23-25`）= `device.GetMaxInputReportLength()` 等；取不到时为 `-1`。
* `HID_REPORTS` 格式为 `reportId:usagePage:usageId`（`Devices/HidSharpBackend/Extensions.cs:39-47`），因此 usage page / report ID 只在配置**显式**用 `"HidReports"` 时才参与匹配。

**未知设备的行为**：
1. VID/PID 谁都不匹配 → `GetMatchingDevices` 空集，无任何日志；`Driver.Detect()` 最终只打一条 `"Detect: No tablets were detected."`（`Driver.cs:92-95`，Verbose）。逐配置的 `"Searching for tablet 'X'"` 是 Debug 级，而且被 `InputHandler.Log` 显式丢弃（`InputHandler.cs:99-105`：`if (message.Contains("Searching for tablet")) return;`）。
2. VID 是已知厂商但 PID 未知 → 同样走 `Detect()`，结果同上（`"No tablets were detected."`）。
3. 匹配上了但打不开 → `MatchDevice` 里 `catch (Exception ex) { Log.Exception(ex, LogLevel.Warning); }`（`Driver.cs:159-169`）。
4. UI 上表现为 "No tablet detected!"，功能不启用。

> 附注（**未在运行时验证，标记为不确定**）：lazer 会把 `LoggingTarget.Input` 且消息以 `"[Tablet] "` 开头的 Error 级日志弹通知并**禁用所有 `ITabletHandler`**（`osu.Game/OsuGame.cs:1506-1553`，`tablet_log_prefix` 定义在 `:124`）。但 `InputHandler.Log` 实际写的是 `$"[{this}] {message}"`，`this.ToString()` = 类名（`InputHandler.cs:98-107`），因此前缀看起来是 `[OpenTabletDriverHandler]` 而非 `[Tablet]` —— 这条通知路径在 master 上可能永不触发。

### 2.5 Windows 上的"后端"（device hubs）与权限

`OpenTabletDriver/ComponentProviders/DeviceHubsProvider.cs:16-21` 用 `[DeviceHub]` + `[SupportedPlatform]` 反射收集**执行程序集（OpenTabletDriver.dll）内**的 hub，`RootHub` 再合并（`Devices/RootHub.cs:154-158`）。

**(a) 普通 HID —— `HidSharpDeviceRootHub`**（`Devices/HidSharpBackend/HidSharpDeviceRoot.cs`）

```csharp
[DeviceHub]
public class HidSharpDeviceRootHub : IDeviceHub
{
    private IEnumerable<IDeviceEndpoint> hidDevices = DeviceList.Local.GetHidDevices().Select(d => new HidSharpEndpoint(d));
    public IEnumerable<IDeviceEndpoint> GetDevices() => DeviceList.Local.GetHidDevices().Select(d => new HidSharpEndpoint(d));
    ...
}
```

* 枚举 **所有** HID 设备（`GetHidDevices()` 无 usage page 过滤）；打开走 `device.TryOpen(...)`（`HidSharpEndpoint.cs:35`）。
* 这是**普通 HID 访问（CreateFile 打开 `\\?\hid#...` 路径），不需要管理员权限**；`DeviceList.Local.Changed` 提供热插拔事件。

**(b) WinUSB —— `WinUSBRootHub`**（`[DeviceHub, SupportedPlatform(PluginPlatform.Windows)]`，`Devices/WinUSB/WinUSBRootHub.cs:16-53`）

```csharp
private static readonly Guid[] _winUsbGuids =
[
    // Standard WinUSB (Zadig)
    new Guid("{dee824ef-729b-4a0e-9c14-b7117d33a817}"),
    // Huion WinUSB
    new Guid("{62f12d4c-3431-4efd-8dd7-8e9aab18d30c}"),
];
```

用 `SetupDiGetClassDevs(..., DIGCF.Present | DIGCF.DeviceInterface)` 按上述**设备接口 GUID** 枚举，并用 `CM_Register_Notification` 做热插拔。
⇒ 只有当设备已经被绑定到 **WinUSB 驱动**（Zadig 之类）时才可见；OTD 官方 `TABLETS.md` 也只在少数机型注明 "Windows: Requires Zadig's WinUSB to be installed on interface N"，**绝大多数机型是普通 HID**（引用：仓库根 `TABLETS.md` 的 Quirks 列）。

**usage page / report ID 要求：无硬性要求。** 两个 hub 都不按 usage page 过滤；`HidSharp` 报告描述符只在需要时被解析成 `HID_REPORTS` 属性供配置正则匹配（见 2.4）。

### 2.6 平板输入如何变成指针（决定"虚拟设备"要发什么）

* `OpenTabletDriverHandler` 同时实现 `IAbsolutePointer` / `IRelativePointer` / `IPressureHandler`（`:22`），把 OTD 的输出变成 framework 的 `IInput`：
  * 绝对位置 → `MousePositionAbsoluteInputFromPen { Position, DeviceType = TabletPenDeviceType.Unknown }`（`:110-118`）
  * 压力 → `IPressureHandler.SetPressure`（`:125-150`）带 **±0.02 迟滞**，阈值 = `PressureThreshold`，跨阈值才发 `MouseButtonInputFromPen`（`setPressed`，`:173-180`）
  * 笔侧键 → `TabletPenButtonInput`，平板快捷键 → `TabletAuxiliaryButtonInput`（`:258-277`）
  * **仅窗口处于 active 时才入队**：`if (!windowActive.Value) return;`（`:279-283`）
* 区域映射：`updateTabletAndInputArea`（`:218-256`）把 `AreaSize/AreaOffset`（**毫米**，来自匹配配置的 `Digitizer.Width/Height`）设为 `AbsoluteOutputMode.Input = new Area(w, h, offset, Rotation)`；`updateOutputArea`（`:193-216`）把 `Output` 设为窗口内 `OutputAreaSize/Offset` 指定的矩形。真正做变换的是 `OpenTabletDriver.Plugin/Output/AbsoluteOutputMode.cs`。
* 优先级：`InputManager.GetPendingInputs()` 按 handler 构造顺序给"位置输入"授权，且 50 ms 防抖（`Input/InputManager.cs:538-589`），注释明确 "tablet should get priority over mouse"。

---

## 3. SDL3 Pen 路径（`PenHandler` / `SDL3Window`）

### 3.1 Windows 上确实走 WM_POINTER

osu-framework 只订阅 SDL 的 pen 事件（`Platform/SDL3/SDL3Window.cs:633-650`）：`SDL_EVENT_PEN_PROXIMITY_IN/OUT`、`SDL_EVENT_PEN_DOWN/UP`、`SDL_EVENT_PEN_BUTTON_DOWN/UP`、`SDL_EVENT_PEN_MOTION`。

框架初始化时设的 hint（`SDL3Window.cs:222-229`）：

```csharp
SDL_SetHint(SDL_HINT_WINDOWS_CLOSE_ON_ALT_F4, "0"u8)
SDL_SetHint(SDL_HINT_MOUSE_RELATIVE_MODE_CENTER, "0"u8)
SDL_SetHint(SDL_HINT_TOUCH_MOUSE_EVENTS, "0"u8)
SDL_SetHint(SDL_HINT_MOUSE_TOUCH_EVENTS, "0"u8)
SDL_SetHint(SDL_HINT_PEN_TOUCH_EVENTS, "0"u8)
SDL_SetHint(SDL_HINT_PEN_MOUSE_EVENTS, "0"u8)   // 禁止 SDL 把笔合成鼠标事件
SDL_SetHint(SDL_HINT_IME_IMPLEMENTED_UI, "composition"u8)
SDL_SetHint(SDL_HINT_WINDOWS_RAW_KEYBOARD, "1"u8)
```

SDL3 官方实现在 Windows 上的笔输入确实是 **WM_POINTER**（`libsdl-org/SDL` main，`src/video/windows/SDL_windowsevents.c:1323-1465`）：

```c
case WM_POINTERDOWN: case WM_POINTERUP: case WM_POINTERUPDATE: {
    ...
    } else if (pointer_type != PT_PEN) { break; }        // 只处理 PT_PEN
    ...
    } else if (!data->videodata->GetPointerPenInfo || !data->videodata->GetPointerPenInfo(pointerid, &pen_info)) { break; }
    ...
    SDL_SendPenMotion(timestamp, pen, window, fx, fy);
    SDL_SendPenButton(timestamp, pen, window, 1, (pen_info.penFlags & PEN_FLAG_BARREL) != 0);
    if (pen_info.penMask & PEN_MASK_PRESSURE)
        SDL_SendPenAxis(timestamp, pen, window, SDL_PEN_AXIS_PRESSURE, ((float) pen_info.pressure) / 1024.0f);
    if (pen_info.penMask & PEN_MASK_TILT_X) SDL_SendPenAxis(..., SDL_PEN_AXIS_XTILT, ...);
```

* **`SetThreadDpiAwarenessContext`：framework 里没有对 SDL3 调用**（全仓 grep 只有 SDL2 的 `SDL2WindowsWindow.declareDpiAwareV2()` 用进程级 `SetProcessDpiAwarenessContext(PER_MONITOR_AWARE_V2)`，`Platform/Windows/SDL2WindowsWindow.cs:55-76`）；SDL3 路径的 DPI 由 SDL 自己处理，坐标倍增靠 `* Scale`（`SDL3Window.Input.cs:560,568`）。
* 没有 "enable mouse in pointer" 之类的显式调用；Windows 上同时收到 WM_POINTER 与（若合成）WM_MOUSEMOVE 的情况，被 `SDL_HINT_PEN_MOUSE_EVENTS=0` 规避。
* framework 只调用 `SetWindowFeedbackSetting(..., false)` 关闭触摸/笔的视觉反馈（`Platform/Windows/SDL3WindowsWindow.cs:53-60`，注释 "disable all pen and touch feedback ... under Direct3D11"）。

### 3.2 `PenHandler` 提供什么、不提供什么

`osu.Framework/Input/Handlers/Pen/PenHandler.cs`

```csharp
public class PenHandler : InputHandler
{
    public BindableDouble Sensitivity { get; } = new BindableDouble(1) { MinValue = 0.1, MaxValue = 10, Precision = 0.01 };
    public override bool IsActive => true;

    public override bool Initialize(GameHost host)
    {
        if (!base.Initialize(host)) return false;
        if (host.Window is not SDL3Window sdlWindow) return false;   // 非 SDL3 直接失败
        window = sdlWindow;
        Enabled.BindValueChanged(enabled => { if (enabled.NewValue) { window.PenMove += ...; window.PenTouch += ...; window.PenButton += ...; } ... }, true);
        return true;
    }

    private void handlePenMove(TabletPenDeviceType deviceType, Vector2 position, bool pressed)
    {
        if (pressed && deviceType == TabletPenDeviceType.Direct) enqueueInput(new TouchInput(new Input.Touch(TouchSource.PenTouch, position), true));
        else enqueueInput(new MousePositionAbsoluteInputFromPen { DeviceType = deviceType, Position = applySensitivity(position) });
    }

    private void handlePenTouch(TabletPenDeviceType deviceType, bool pressed, Vector2 position)
    {
        if (deviceType == TabletPenDeviceType.Direct) enqueueInput(new TouchInput(..., pressed));
        else enqueueInput(new MouseButtonInputFromPen(pressed) { DeviceType = deviceType });
    }
```

| 能力 | 结论 |
|---|---|
| 绝对位置 | ✅ 通过 `MousePositionAbsoluteInputFromPen`（相对窗口客户区，乘以 `Scale`） |
| 压力 | ❌ **完全没有**。framework 不处理 `SDL_EVENT_PEN_AXIS`；`IPressureHandler` 只有 `OpenTabletDriverHandler` 实现 |
| 可绑定设置 | 只有 `Sensitivity`（0.1–10，单位倍数，围绕窗口/屏幕中心缩放；`applySensitivity`，`:120-160`） |
| 笔侧键 | `TabletPenButton` → `TabletPenButtonInput` |
| 设备类型 | Windows WM_POINTER 路径 SDL **不设置** `info.device_type`（`SDL_pen.c` 只在其他后端赋值），故 `SDL_PEN_DEVICE_TYPE_UNKNOWN`(0) → `TabletPenDeviceType.Unknown`（`SDL3Extensions.cs:1056-1069`）⇒ 走"鼠标绝对位置"分支，不会走 `TouchInput` |

### 3.3 lazer 里 pen handler 是否默认启用？

**是（Windows/Linux 默认，macOS 除外）。**
* 创建：`SDLGameHost.cs:50-51`（`FrameworkEnvironment.UseSDL3` → true，见 `FrameworkEnvironment.cs:56-60`）
* `Enabled` 默认 `true`（`InputHandler.cs:90`），`Initialize` 成功后保持启用；失败则 `GameHost.initialiseInputHandlers()` 置 false（`GameHost.cs:1158-1165`）
* `IgnoredInputHandlers` 的老式开关仍可作用（见 §4.3）

---

## 4. `framework.ini` 四个 key 的精确语义

`osu.Framework/Configuration/FrameworkConfigManager.cs:29,49-51`（默认值）

```csharp
SetDefault(FrameworkSetting.ConfineMouseMode, ConfineMouseMode.Fullscreen);
#pragma warning disable 618
SetDefault(FrameworkSetting.MapAbsoluteInputToWindow, false);
SetDefault(FrameworkSetting.IgnoredInputHandlers, string.Empty);
SetDefault(FrameworkSetting.CursorSensitivity, 1.0, 0.1, 6, 0.01);
#pragma warning restore 618
```

> ⚠️ 重要事实：**这三个 key 已废弃**。枚举成员上写着
> `[Obsolete("Input-related settings are now stored in InputConfigManager. Adjustments should be made via Host.AvailableInputHandlers bindables directly.")]`（`FrameworkConfigManager.cs:110-118`）。
> 真正的持久化文件是 **`input.json`**（`InputConfigManager.FILENAME = "input.json"`，`Configuration/InputConfigManager.cs:25`），按 handler 的 `$type` 保存各自的 bindable。

### 4.1 `MapAbsoluteInputToWindow`

* **在 master 上没有任何消费者**：`grep -r MapAbsoluteInputToWindow` 在 `ppy/osu` + `ppy/osu-framework` 全部源码中只有两处命中 —— 默认值（`FrameworkConfigManager.cs:49`）与枚举成员声明（`:118`）。
* ⇒ **写这个 key 不会有任何效果**；也不存在"如何变换绝对坐标"的现行代码路径。（历史上它属于 SDL2 时代，但本次会话未能在 tag 中回溯验证，标记为不确定。）
* 绝对输入的现行路径是：`AbsoluteOutputMode.Input/Output` 两个 `Area` 的变换矩阵（OTD 平板，§2.6）与 `PenHandler.applySensitivity`（pen）。

### 4.2 `ConfineMouseMode`

* 枚举：`Never / Fullscreen / Always`（`Input/ConfineMouseMode.cs`）。
* 消费点：`SDL3Window.Input.cs:29-32`（`config.BindWith(FrameworkSetting.ConfineMouseMode, ConfineMouseMode)`）+ `updateConfineMode()`（`:658-677`）

```csharp
switch (ConfineMouseMode.Value)
{
    case Input.ConfineMouseMode.Fullscreen: confine = WindowMode.Value != Configuration.WindowMode.Windowed; break;
    case Input.ConfineMouseMode.Always:     confine = true; break;
}
if (confine) CursorStateBindable.Value |= CursorState.Confined; else CursorStateBindable.Value &= ~CursorState.Confined;
```

* **lazer 会在运行时覆盖它**：`osu.Game/Input/ConfineMouseTracker.cs:46-73` 把游戏内设置 `OsuSetting.ConfineMouseMode`（默认 `DuringGameplay`，`OsuConfigManager.cs:124`）映射到 framework 值；独占全屏且"失焦最小化"为真时强制 `Fullscreen`（`:52-57`）。所以手改 `framework.ini` 的该值会被覆盖（除非在游戏内改对应设置）。

### 4.3 `CursorSensitivity`

* `GameHost.SetupConfig`（`Platform/GameHost.cs:1274-1286`）

```csharp
Config.BindWith(FrameworkSetting.CursorSensitivity, cursorSensitivity);
var cursorSensitivityHandlers = AvailableInputHandlers.OfType<IHasCursorSensitivity>();
cursorSensitivity.BindValueChanged(val => { foreach (var h in cursorSensitivityHandlers) h.Sensitivity.Value = val.NewValue; }, true);
foreach (var h in cursorSensitivityHandlers) h.Sensitivity.BindValueChanged(s => cursorSensitivity.Value = s.NewValue);
```

* 只有实现 `IHasCursorSensitivity` 的 handler 受影响 = `MouseHandler`（及其 Windows 子类）。**`PenHandler` 与 `OpenTabletDriverHandler` 都不实现它** ⇒ 这个 key 不影响笔/平板灵敏度（笔的灵敏度在 `input.json` 的 `PenHandler.Sensitivity`）。
* 而且 `MouseHandler.Sensitivity` 只乘在**相对**输入上：`enqueueInput(new MousePositionRelativeInput { Delta = delta * (float)Sensitivity.Value });`（`MouseHandler.cs:209-212`）；绝对位置输入不缩放（`:203-207`）。
* 启动时生效（`BindValueChanged(..., true)` 的立即回调），与 4.4 不同。

### 4.4 `IgnoredInputHandlers`

* 语义 = **按 handler 类型名（`ToString()` = 类名）空格分隔的黑名单**：`Platform/GameHost.cs:1260-1272`

```csharp
ignoredInputHandlers = Config.GetBindable<string>(FrameworkSetting.IgnoredInputHandlers);
ignoredInputHandlers.ValueChanged += e =>
{
    var configIgnores = e.NewValue.Split(' ').Where(s => !string.IsNullOrWhiteSpace(s));
    foreach (var handler in AvailableInputHandlers)
    {
        string handlerType = handler.ToString();                 // e.g. "OpenTabletDriverHandler"
        handler.Enabled.Value = configIgnores.All(ch => ch != handlerType);
    }
};
```

* ⚠️ **只订阅 `ValueChanged`，没有初始 `TriggerChange()`**。ini 里的值在 `SetupConfig` 之前就已加载（`IniConfigManager`），订阅发生在后 ⇒ **仅靠 framework.ini 写这一行在启动时不会关闭 handler**。要让已存值生效，需要触发一次变化或调用 `GameHost.ResetInputHandlers()`（`GameHost.cs:1170-1179` 里 `ignoredInputHandlers.TriggerChange();`），其唯一 lazer 入口是全局动作 `GlobalAction.ResetInputSettings`（`osu.Game/OsuGame.cs:1652-1655`）。
* 注意匹配的是**类名**：要屏蔽 OTD 平板要写 `OpenTabletDriverHandler`（不是 `Tablet`，也不是 `Description`）；屏蔽笔写 `PenHandler`。
* `ResetInputHandlers()` 同时会 `handler.Reset()`（各自回默认值），对鼠标会 `Sensitivity.SetDefault()`（`MouseHandler.cs:181`）。

---

## 5. 普通 Windows-Ink 笔（非 OTD 平板）在 lazer 设置里的表现

* **"Tablet" 小节（OTD）**：永远存在（只要 `ITabletHandler` 在），但只要 OTD 没匹配到任何配置，就只显示 **"No tablet detected!" + FAQ 链接**，所有区域/偏移/旋转/压感控件被隐藏（§1.3）。Windows-Ink 笔**不会**让 OTD 匹配成功（除非它恰好伪造了某个受支持机型的 VID/PID/报告格式）。
* **"Tablet (External)" 小节（SDL3 pen）**：由 `PenHandler` 生成 —— `osu.Game/Overlays/Settings/Sections/Input/PenSettings.cs`

```csharp
protected override LocalisableString Header => PenSettingsStrings.TabletExternal;   // "Tablet (External)"
...
new SettingsItemV2(new FormSliderBar<double> {
    Caption = PenSettingsStrings.PenSensitivity,                                  // "Pen sensitivity"
    Current = handlerSensitivity, KeyboardStep = 0.01f, LabelFormat = v => $@"{v:0.##}x",
})
```

  ⇒ **pen 设备只有一个 "Pen sensitivity" 滑条，没有任何 area / offset / rotation / pressure threshold 选项**。
* 鼠标小节里有一条跨链提示（仅 SDL3 生效）：`MouseSettings.cs:77` → `MouseSettingsStrings.CursorSensitivityForTabletsElsewhere` = *"Looking to change your pen tablet's sensitivity? Search for pen sensitivity instead."*
* 结论：对 Windows-Ink 笔，lazer 只做「绝对位置 + 点击（=笔尖）+ 笔侧键 + 灵敏度」，**没有压感点击阈值、没有映射区域**；这两项只属于 OTD 平板路径。

---

## 6. osu-framework 里 OTD 的版本钉定 + 配置存放位置 + schema

**版本**：`osu.Framework/osu.Framework.csproj:38`

```xml
<PackageReference Include="OpenTabletDriver" Version="0.6.8.1" />
```

（同文件还有 `ppy.SDL3-CS 2026.1002.1`、`ppy.SDL2-CS 1.0.741-alpha`；target `net10.0`。）

**JSON 在哪**：不在 `OpenTabletDriver` 包里，而在其依赖 `OpenTabletDriver.Configurations 0.6.8.1` 的
`lib/net10.0/OpenTabletDriver.Configurations.dll` 里，作为 **嵌入资源**，资源名 `TabletConfigurations/<Vendor>/<Device>.json`（共 363 个；见 §2.3 的实测与 csproj）。

**schema**（`OpenTabletDriver.Plugin/Tablet/TabletConfiguration.cs` + `DeviceIdentifier.cs`）：

```csharp
public class TabletConfiguration
{
    public required string Name { get; set; }
    public required TabletSpecifications Specifications { get; set; }      // Digitizer / Pen / AuxiliaryButtons / Wheels
    public required List<DeviceIdentifier> DigitizerIdentifiers { get; set; }
    public List<DeviceIdentifier>? AuxiliaryDeviceIdentifiers { get; set; }
    public Dictionary<string,string>? Attributes { get; set; }
}

public class DeviceIdentifier
{
    public int VendorID { get; set; }          // [Required, 0..0xFFFF]
    public int ProductID { get; set; }         // [Required, 0..0xFFFF]
    public uint? InputReportLength { get; set; }
    public uint? OutputReportLength { get; set; }
    public uint? FeatureReportLength { get; set; }
    public string ReportParser { get; set; } = typeof(PassthroughReportParser).FullName;
    public List<byte[]>? FeatureInitReport { get; set; }
    public List<byte[]>? OutputInitReport { get; set; }
    public Dictionary<byte,string>? DeviceStrings { get; set; }   // index -> regex
    public List<byte>? InitializationStrings { get; set; }
    public Dictionary<string,string>? Attributes { get; set; }
}
```

**真实条目 1**（`Configurations/XP-Pen/Deco 640 (IT640).json`，完整文件）：

```json
{
  "Name": "XP-Pen Deco 640 (IT640)",
  "Specifications": {
    "Digitizer": { "Width": 159.99, "Height": 89.99, "MaxX": 31998, "MaxY": 17998 },
    "Pen": { "MaxPressure": 16383, "ButtonCount": 2 },
    "AuxiliaryButtons": { "ButtonCount": 8 }
  },
  "DigitizerIdentifiers": [
    {
      "VendorID": 10429,
      "ProductID": 10500,
      "InputReportLength": 12,
      "OutputReportLength": 20,
      "ReportParser": "OpenTabletDriver.Configurations.Parsers.XP_Pen.XP_PenReportParser",
      "OutputInitReport": [ "ArAE" ]
    }
  ]
}
```

**真实条目 2**（`Configurations/Huion/Kamvas 16 (Gen 3).json`，展示 `DeviceStrings` / `InitializationStrings` / `HidReports` usage-page 匹配 / 同一机型双 parser）：

```json
"DigitizerIdentifiers": [
  { "VendorID": 9580, "ProductID": 8201, "InputReportLength": 14,
    "ReportParser": "...Parsers.Huion.GianoReportParser",
    "DeviceStrings": { "201": "HUION_M22d_\\d{6}$" },
    "InitializationStrings": [ 200 ],
    "Attributes": { "HidReports": "08:FF00:0001" } },
  { "VendorID": 9580, "ProductID": 8201, "InputReportLength": 14,
    "ReportParser": "...Parsers.Huion.KamvasOffsetReportParser",
    "DeviceStrings": { "201": "HUION_M22d_\\d{6}$" },
    "InitializationStrings": [ 200 ],
    "Attributes": { "HidReports": "08:000D:0002, 09:0001:0007, AC:0001:0007" } }
],
"Attributes": { "libinputoverride": "1" }
```

**真实条目 3**（`Configurations/Artisul/A1201.json`，展示同 PID 家族靠 `DeviceStrings` 正则区分）：

```json
{ "VendorID": 9580, "ProductID": 109, "InputReportLength": 12,
  "ReportParser": "...Parsers.UCLogic.UCLogicTiltReportParser",
  "DeviceStrings": { "201": "OEM16_T206_\\d{6}$" },
  "InitializationStrings": [ 200 ] }
```

**当前 363 个配置里没有用到 `WinUsage`**（全仓 grep 仅 `Driver.cs:245` 与自测 `AttributesTest.cs` 出现）；`Interface` 只出现在少数机型（如 `AP604.json` 的 `"Interface": "1"`）；`HidReports` 仅 `Kamvas 16 (Gen 3).json` 使用。

---

## 7. 第三方"虚拟 HID 平板"要被 stock lazer 识别，需要满足什么

按代码事实，**必须**同时满足：

1. **出现在 `CompositeDeviceHub.GetDevices()` 里（Windows 普通 HID 路径）**
   即一个真正的 HID 顶层集合，能被 HidSharp 的 `DeviceList.Local.GetHidDevices()` 枚举、且 `CanOpen == true`（`HidSharpDeviceRoot.cs:27-34`、`HidSharpEndpoint.cs:32-35`）。
   若是走 WinUSB（`Zadig`）路线，则必须暴露成 `{dee824ef-729b-4a0e-9c14-b7117d33a817}`（或 Huion 的 `{62f12d4c-...}`）设备接口类的设备（`WinUSBRootHub.cs:19-26`）。
2. **VID/PID 必须精确等于某个内嵌配置的 `DigitizerIdentifiers` 项**（`Driver.cs:177-178`）。
   ⇒ 也就是说，虚拟设备**必须冒充（impersonate）某个已知受支持的机型**；当前不支持"用新 VID/PID 自定义"。
3. **报告长度必须与该 identifier 一致**（凡配置里写了 `InputReportLength` 的，必须完全相等；`Driver.cs:180`）。注意 HidSharp 取的是 `GetMaxInputReportLength()`。
4. **若该 identifier 指定了 `DeviceStrings`（如 `"201": "HUION_M22d_\\d{6}$"`），你的 HID 描述符必须提供对应字符串索引且**匹配该正则**（`Driver.cs:188-229`）。
5. **必须能按匹配到的 `ReportParser` 的字节格式上报**：位置 / 压力 / 笔键（以及 aux 键）。解析器把原始字节转成 `ITabletReport`（pressure 会按配置的 `Pen.MaxPressure` 归一到 0..1），OTD 侧再按 `Digitizer.Width/Height/MaxX/MaxY` 做 mm 区域变换。
   ⇒ 光学/字节层面必须完全复刻该机型（或至少复刻对应 parser 期望的布局）。
6. **若匹配的配置带 `Attributes`（`WinUsage` / `Interface` / `HidReports`）也必须满足**：`WinUsage` 要求设备路径里含 `&colNN`；`Interface` 要求 `USB_INTERFACE_NUMBER` 相符（Windows 上从 `&mi_N` 解析）；`HidReports` 要求报告描述符的 `reportId:usagePage:usageId` 集合匹配正则。
7. **设备不能已被独占占用**（`device.TryOpen` 失败 → 仅 Warning 日志，被忽略，`Driver.cs:159-169`）。
8. **必须持续上报，且 lazer 窗口处于 active**；`OpenTabletDriverHandler.enqueueInput` 在 `!windowActive` 时直接丢弃（`:279-283`）。
9. **不要求管理员权限**（普通 HID 路径）；仅当你选择 WinUSB 路线时需要安装驱动（管理员）。
10. 成功后 UI 表现：Settings → Input 的 **Tablet** 小节从 "No tablet detected!" 变为区域选择器 + 偏移/旋转/尺寸/压感阈值，且该机型名字通过 `TabletInfo.Name`（= 配置 `Name`）显示。

**不满足时的表现**：`No tablet detected!` + FAQ 链接；日志里顶多一条 Verbose `"Detect: No tablets were detected."`（未知 VID 时连热插拔重扫都不会发生）。

---

## 8. 能否"不改 lazer"做运行时/外部配置注入？——不能

按代码逐条排除：

| 设想的手段 | 结论 | 依据 |
|---|---|---|
| `%LOCALAPPDATA%\OpenTabletDriver\Configurations\*.json` | **无效**（只对 OTD daemon/UX 有效） | `DesktopDeviceConfigurationProvider.cs:18-54`；仅在 `OpenTabletDriver.Daemon/Program.cs:190` 注册；lazer 用 `DriverServiceCollection`（`TabletDriver.cs:91-97`） |
| OTD daemon RPC（`RpcClient`/`IpcInterface`） | **无效**（lazer 完全不连 daemon，它直接把 OTD 当**库**内嵌） | `TabletDriver.Create()` 只 new DI 容器并 `Detect()`；仓库内无任何 IPC 引用 |
| 设 `DeviceConfigurationProvider.TabletConfigurations` | **不可能**：属性 get-only，接口只有 `{ get; }` | `IDeviceConfigurationProvider.cs:6-9`；`DeviceConfigurationProvider.cs:24` |
| 环境变量 / framework.ini / input.json 指向外部配置 | **不存在此类开关** | 无相关代码（`grep` 无命中） |
| 扩展/插件机制 | 无（osu-framework 没有 OTD 插件加载点；`DeviceHubsProvider` 只扫 `Assembly.GetExecutingAssembly()`） | `DeviceHubsProvider.cs:16-21` |

**可行的替代路线（都不是"纯运行时配置注入"）**：

1. **设备级冒充**：让虚拟 HID 设备复刻某个受支持机型（VID/PID/报告长度/字符串/报告格式），如上 §7。这是唯一"不改 lazer 文件"的方案。
2. **替换安装目录里的 `OpenTabletDriver.Configurations.dll`**：用源码 + 追加 JSON 重新编译并替换 lazer 安装目录下的同名 DLL。属于**修改 lazer 安装**，且 lazer 自动更新会覆盖；无强名称保护但版本/签名需自行保证（**未实测**）。
3. **让 OTD daemon 独立运行**，由它把笔/平板输出成系统级鼠标/笔事件；此时 lazer 走的是 `WindowsMouseHandler` / `PenHandler` 路径，**拿不到 Tablet 小节**（无区域/压感阈值），且与 `PenHandler` 可能存在输入源优先级竞争。

---

## 9. 明确标注的不确定性

1. `MapAbsoluteInputToWindow` 在**历史版本**中的具体坐标变换逻辑未回溯源（`ppy/osu-framework` 无 2019 年后的 git tag，本次无法按 tag 取证）。**在 master 上它确定无消费者。**
2. §2.4 末尾关于 `"[Tablet] "` 日志前缀与 `InputHandler.Log` 实际前缀（`[OpenTabletDriverHandler]`）不一致的问题，仅通过静态阅读得出，**未在运行中的 lazer 上验证**该通知/自动禁用是否真的会触发。
3. `OpenTabletDriverHandler` 在 **旧版 lazer**（SDL2 时代）里，平板输入是作为鼠标事件进入 framework 的、`CursorSensitivity` 对平板是否生效，取决于版本；本报告仅描述当前 master。
4. lazer 具体发行版（玩家实际安装的 build）可能滞后于 master：`PenHandler` / "Tablet (External)" 小节、`SDL_HINT_PEN_*` 等均为较新改动（本会话未核对发布 tag 的引入时间）。
5. WinUSB 路线"需要管理员安装驱动"是对 Zadig/INF 安装流程的常识性推断（代码层面只能证明按 WinUSB 设备接口 GUID 枚举），已在 OTD `TABLETS.md` 的 Quirks 列间接印证。

---

## 附录：本次会话使用的源码快照位置

* `D:\Project\Touchpad2Tablet\_research\fw`（osu-framework master）
* `D:\Project\Touchpad2Tablet\_research\osu`（ppy/osu master）
* `D:\Project\Touchpad2Tablet\_research\otd`（OTD @ `e5f2eef`，= NuGet 0.6.8.1）
* `D:\Project\Touchpad2Tablet\_research\sdl`（libsdl-org/SDL main 的相关文件）
* `D:\Project\Touchpad2Tablet\_research\otd.nupkg` / `otd-cfg.nupkg` / `otd-plugin.nupkg`
