# Touchpad2Tablet 主界面改版说明

> 对照 `docs/UI-DELEGATION-BRIEF.md` 交付。视觉方向按用户追加要求改为 **osu!lazer 风格**（深色页面、粉色强调、大圆角），这一条覆盖委托单 §1 的 slate/teal/浅色基调与 §5 的"本次不做深色主题"；委托单其余约束（无第三方库、功能不变、事件与 `x:Name` 可追溯、性能、语言、安全提示）全部照旧遵守。

## 1. 改动文件

| 文件 | 状态 | 内容 |
|---|---|---|
| `src/Touchpad2Tablet.App/Styles.xaml` | 新增 | 颜色令牌 + 全部控件样式（Button / Slider / ScrollBar / TabItem / CheckBox / ComboBox / ListBox / 卡片 / 排版 / 图标） |
| `src/Touchpad2Tablet.App/MainWindow.xaml` | 重写 | 五个页签的布局与视觉，合并 `Styles.xaml` |
| `src/Touchpad2Tablet.App/MainWindow.xaml.cs` | 修改 | 见 §4，只改状态显示与预览绘制，不碰输入管线 |
| `docs/ui/new-1..5-*.png` | 新增 | 五个页签在 200% DPI 下的真实渲染（2200×1680） |
| `docs/ui/verify-1..8-*.png` | 新增 | 交互验证截图（区域、复位、模式、后端、报告、焦点、反转/旋转） |
| `docs/ui/CHANGES.md` | 新增 | 本文件 |

`Touchpad2Tablet.App.csproj`、`app.manifest`、`Assets/`、settings schema、输入/驱动/后端代码均未改动；没有引入任何 NuGet 包或图标字体，新增图标全部是内联 `Path` 几何，窗口图标沿用 `Assets/icon.png`。

## 2. 视觉设计

- 页面 `#151515`、卡片 `#232323`、下沉区域 `#1A1A1A`，都不是纯黑；正文 `#F2F2F2`，不是纯白。
- 强调色 osu! 粉 `#FF66AA`（悬停 `#FF85BE`、按下 `#E8549A`），粉底上的文字用 `#1A1A1A` 保证对比度。
- 卡片圆角 16，控件圆角 10；分层靠描边（`#303030` / `#3F3F3F`）和明度差，不靠阴影。
- 页签 = 粉色下划线 + 文字变色；焦点框只在键盘操作时出现（见 §4 焦点修复）。
- ComboBox 弹出层保持深色，避免展开时闪白。
- 卷轴改成 8px 细条，减少视觉噪音；报告文本框用等宽字体。

## 3. 控件映射（旧 `x:Name` → 新 `x:Name`）

### 3.1 保留原名

`DeviceCombo`、`AreaPreviewCanvas`、`AreaPreviewRect`、`AreaPreviewUsedLabel`、`AreaPreviewTouchDot`、`AreaPreviewXAxis`、`AreaPreviewYAxis`、`AreaPreviewLabel`、`AreaPreviewDetail`、`AreaLeftSlider`、`AreaTopSlider`、`AreaWidthSlider`、`AreaHeightSlider`、`AreaLeftValue`、`AreaTopValue`、`AreaWidthValue`、`AreaHeightValue`、`InvertXCheckBox`、`InvertYCheckBox`、`RotationSlider`、`RotationValue`、`ActivationModeSummary`、`ActivationStateText`、`CurrentForegroundText`、`ServiceStatusText`、`WhitelistListBox`、`BlacklistListBox`、`BackendCombo`、`BackendDetailText`、`BackendWarningBox`、`BackendWarningText`、`VMultiStatusText`、`VMultiDetailText`、`RefreshVMultiButton`、`InstallVMultiButton`、`TipDownCheckBox`、`SuppressNativeCheckBox`、`StartupCheckBox`、`StartMinimizedCheckBox`、`DeviceSummary`、`InputPreviewText`、`TouchCanvas`、`ReportPreview`、`DeviceTestTab`、`StatusBadge`、`StatusDot`、`FooterStatus`。

`StatusBadge` 的语义从"设备已连接/未检测到设备"改为"工作中/已暂停"，设备状态移到头部右侧的 `HeaderDeviceText`（见 §4）。

### 3.2 替换

| 旧 | 新 | 说明 |
|---|---|---|
| `ActivationModeCombo`（ComboBox） | `ModeAlwaysOn` / `ModeWhitelist` / `ModeBlacklist` / `ModeAlwaysOff`（RadioButton 卡片） | 四种模式同时可见、一次点击切换；每个卡片 `Tag` 存 `ActivationPolicy` 常量，事件从 `SelectionChanged` 改为 `Checked` |
| `AreaPreviewGridH` / `AreaPreviewGridV`（2 条 Line） | 删除 | 网格改由 `AreaPreviewSurface` 的虚线背景绘制，随画布尺寸自适应，不必再单独定位 |
| `Chrome` ×3、`Underline`、`Label`、`PART_Track` ×2 | 删除 | 这些都是旧模板内部的命名元素；新模板在 `Styles.xaml` 里重写，不再需要暴露名字，也不是代码引用点 |

### 3.3 新增

| 名称 | 用途 |
|---|---|
| `HeaderReasonText` | 头部状态卡第二行："为什么现在是工作/暂停"（命中哪个规则、哪个前台程序） |
| `HeaderBackendText` / `HeaderDeviceText` | 头部右侧显示当前输出后端与输入设备，随选择实时更新 |
| `AreaPreviewSurface` | 映射画布内按设备真实宽高比 letterbox 的触摸板整面 |
| `AreaPreviewSurfaceSize` | 图例里的物理尺寸文本（如 `124 × 80 mm`，未知时说明按 3:2 显示） |

## 4. 代码后置改动（`MainWindow.xaml.cs`）

| 方法 / 位置 | 改动 | 原因 |
|---|---|---|
| `using RadioButton = ...` | 新增别名 | 消除 WPF 与 WinForms 同名类型歧义 |
| `OkDotBrush` / `PauseDotBrush` / `OkTextBrush` / `PauseTextBrush` + `Frozen()` | 新增冻结画刷 | 状态色只创建一次、可跨线程安全复用，避免每帧分配 |
| `_previewSurfaceX/Y/Width/Height` | 新增字段 | 记录 letterbox 后触摸板整面在画布中的矩形，坐标换算只做一次 |
| `MainWindow_Loaded` | 调用 `EnableDarkTitleBar()` | 深色窗口配深色标题栏，去掉顶部白色条 |
| `EnableDarkTitleBar()` + `DwmSetWindowAttribute` P/Invoke | 新增 | `DwmSetWindowAttribute(hwnd, 20, ...)` 启用沉浸式深色标题栏；文件缺失时静默失败 |
| `UpdateActivationStatus` | 写入 `StatusBadge`（工作中/已暂停）、`StatusDot.Fill`、`HeaderReasonText`、`ActivationStateText.Foreground`；服务文案链新增"虚拟数位板已挂载"分支并优先判断 | 头部一眼看出状态与原因；修正虚拟数位板运行时文案误报"未连接 VMulti"的问题 |
| `DescribeActivationReason()` | 新增 | 只读取服务实际使用的同一份状态，头部结论不会和输入路径不一致 |
| `ActivationMode_SelectionChanged` | 重命名为 `ActivationModeOption_Checked`，改为读 `RadioButton.Tag`，加 `_loading` 与同值守卫 | 卡片是 RadioButton，`Checked` 对鼠标、键盘、辅助技术等价；守卫让程序化同步不会回环 |
| `SyncActivationModeOptions()` | 新增 | 由 settings 反推四张卡片的选中态，替代旧的 `ComboBox.SelectedValue` |
| `SetActivationMode` | 用 `SyncActivationModeOptions()` 取代设置 ComboBox 值 | 保持"改设置 → 刷新 UI → 保存"的原顺序 |
| `UpdateStatusBadge` | 改为写 `HeaderDeviceText` | 设备信息移到头部固定位置；徽章让位给工作状态 |
| `UpdateAreaPreview` | 使用 `_previewSurface*` 计算矩形；标签追加实际毫米数；轴提示贴到触摸板整面边缘 | 图形跟随真实设备比例；毫米数让"保留 45%"变成可感知的物理尺寸 |
| `UpdatePreviewSurface()` | 新增 | 以设备 `Width/Height` 计算比例并 letterbox 进 340×212 画布，未知尺寸回退 3:2 |
| `UpdateAreaPreviewDot` | 使用 `_previewSurface*` 与 `dotRadius = 6` | 白点落在 letterbox 后的触摸板整面上，而不是旧固定画布 |
| `UpdateBackendDetail` | 增加 `BackendWarningBox.Visibility` 切换、写 `HeaderBackendText` | 原代码只切了内层文本的可见性，警告框本身从未隐藏，属顺手修正；头部同步显示后端 |

每帧路径未变：仍是 `ForegroundApplicationMonitor_Changed` → `Dispatcher.BeginInvoke` → `ActivationTimer_Tick`，帧内只做属性写入与可见性切换；新增的两个预览方法只在滑杆/设备变化时执行，毫秒级、无 IO。

事件接线对照：`ActivationMode_SelectionChanged` → `ActivationModeOption_Checked`；其余 `Click=` / `ValueChanged=` / `SelectionChanged=` 全部保持原名、原签名，XAML 已逐一核对。

## 5. 文案调整

沿用原有直白语气，没有功能语义漂移：

- 头部新增一行原因说明，例如"运行模式：总是开启"、"白名单命中：osu!.exe"、"设置窗口在前台 · 白名单模式暂停"。
- 四张模式卡片加了一句话解释（"任何前台程序下都输出，适合只玩一个游戏。"等），把原来要读 ComboBox 选项名才能理解的行为写清楚。
- 服务状态新增"虚拟数位板已挂载：单指触摸=笔尖按下，离开或多指=抬笔。"，避免已挂载时仍提示"未连接 VMulti"。
- "虚拟数位板 + 总是开启"警告原文未删，移入琥珀色警告框并加警示图标，位置紧跟后端说明，满足"必须保留且更醒目"。
- 预览图例改为"触摸板整面 / 使用区 / 被忽略"并与画布颜色对应；区域摘要增加毫米数。

## 6. 设计决策与理由（每条一句）

1. 深色 lazer 基调：用户点名模仿 osu!lazer，目标用户是音游玩家，深色与游戏内环境一致。
2. 页面 `#151515` 而非纯黑：遵守委托单 §4.7，同时保留 OLED 友好的深色观感。
3. 单一粉色强调、不做渐变：延续"轻量工具、克制"的人格，渐变容易变成营销页气质。
4. 粉色底配深色文字：`#FF66AA` 上放白字对比度不足，深色字更清楚。
5. 卡片 16 / 控件 10 圆角：lazer 的卡片层级语言，且大圆角在 200% DPI 下不会显脏。
6. 页签用粉色下划线而非胶囊底：五个页签并排时下划线更轻，不会抢内容区的注意力。
7. 页签焦点框只在键盘操作时出现：鼠标点击页签不应留下一个像"选中框"的粉圈，键盘用户仍需要可见焦点；用 `FocusVisualStyle` 实现（WPF 只在键盘导航时显示），并把矩形内缩 `5,5,5,6` 避开下划线。
8. 顶部固定状态卡：把"在工作吗 / 为什么 / 用什么后端 / 哪个设备"放在一屏内永不滚走的位置，对应委托单 §3.1.3。
9. 状态徽章改为"工作中/已暂停"：用户最先问的是"现在生效吗"，而不是"设备在不在"；设备信息移入右侧同排。
10. 四模式改卡片：原来隐藏在下拉框里的四个互斥选项一次可见，减少一次点击和一次理解成本。
11. 预览按真实宽高比 letterbox：不同触摸板形状不同，固定 3:2 会让"使用区"看起来比实际更方/更扁。
12. 预览追加毫米数：百分比抽象，毫米是玩家能用手感知的量。
13. 警告框用琥珀色 + 图标：危险操作（整个桌面被虚拟笔接管）需要比正文更强的视觉权重。
14. ComboBox 弹出层深色：展开时不闪白，避免 200% DPI 下明显的亮度跳变。
15. 细滚动条：设置页内容长，滚动条常驻，细条减少右侧噪音。
16. 深色标题栏：默认浅色标题栏会在窗口顶部留一条白边，破坏整体。
17. 报告用等宽字体 + 深色代码框：诊断报告是贴给他人看的文本，等宽便于对齐阅读。

## 7. 验收清单结果

- [x] `dotnet build src/Touchpad2Tablet.App/Touchpad2Tablet.App.csproj -c Release`：0 error。全量编译时会出现 2 条既有警告（`WFO0003` 来自 `app.manifest` 的高 DPI 设置与 WinForms 目标，`CA2216` 来自 `third_party/OTD-.../TouchpadNative.cs`），两者都与本次 UI 改动无关，也未新增警告。
- [ ] `dotnet test`：**57/58**。失败项是 `TabletDescriptorTests.ReportDescriptorDeclaresTheEightBytePenReport`，与本次 UI 无关：测试期望报告 ID `0x02`，而 `VirtualTablet` 的描述符声明 `0x01`。把本次 UI 改动全部暂存后重跑，结果仍是同一条失败；本轮未修改 `VirtualTablet` 或该测试。
- [x] 五个页签 200% DPI 截图：`new-1..5-*.png`，2200×1680，无裁切、无重叠；文字在 200% 下清晰。
- [ ] 100% DPI：无法验证，见 §8。
- [x] 区域滑杆：`verify-1-area-changed.png` 显示矩形、数值、标签、毫米数同步变化；`verify-2-area-reset.png` 显示"恢复完整区域"复位。
- [x] 反转与旋转：`verify-8-area-invert-rotate.png` 中"反转 X 轴"勾选后轴提示变为 `X ←`，旋转 35° 后方块倾斜，摘要文本同步。
- [x] 实时落点白点：逻辑沿用原实现，只改为映射到 letterbox 后的整面矩形；真实手指触摸未验证（§8）。
- [x] 运行模式切换：`new-2`、`verify-3-mode-active.png` 显示头部"工作中"、原因行、`当前状态：允许工作` 即时更新；白/黑名单列表渲染正常。
- [x] 后端切换：`verify-4-backend-tablet.png` 显示头部"输出后端"格与详情文本即时更新。
- [ ] "虚拟数位板 + 总是开启"警告：**未实机触发**，原因见 §8；警告框本身在 XAML 中存在，显示逻辑由 `UpdateBackendDetail` 控制。
- [x] 设备测试：`verify-5-report.png`；生成按钮写出约 7300 字符的报告到 `%LOCALAPPDATA%\Touchpad2Tablet\Reports`。
- [ ] 托盘最小化 / 托盘退出 / 单实例 / 最小化启动：本轮未重跑，相关代码未改；验证需要操作正在使用的发布副本，见 §8。
- [x] 键盘焦点：`verify-6-keyboard-focus.png` 用 Tab 键进入页签时出现粉色焦点框；`verify-7-mouse-focus.png` 用鼠标点击同一页签时焦点框不出现（UIA 确认焦点确实在 TabItem 上）。
- [x] 文案语义：逐项对照 §2 表格，未发现功能语义漂移。

## 8. 无法验证 / 已知问题

- **100% DPI**：本机只有一块 3072×1920 @200% 的屏幕，改系统缩放会打断用户正在使用的会话，而且单屏环境下无法同时对比。布局全部使用 DIP 与自适应宽度，但 100% 下的实际渲染未截图。
- **真实手指触摸**：无法用脚本模拟 Precision Touchpad 触点。白点绘制代码路径保留，本次只改坐标基准；需要用户实际触摸确认。
- **"虚拟数位板 + 总是开启"警告的实机画面**：本机存在 USB/IP 虚拟数位板驱动，切到该组合会把虚拟笔挂到整个桌面并可能影响用户正在使用的实例，因此没有实机触发；只验证了对应 XAML 与显隐逻辑。
- **托盘/单实例/最小化启动**：验证需要运行 `publish\win-x64\` 的发布副本或占用单实例互斥量，本轮刻意未触碰用户正在运行的实例；这些代码路径未修改。
- **截图来源**：截图由独立的 `UiShot` 外部进程加载真实 `MainWindow` 渲染，不是用户正在运行的发布副本；发布目录未被覆盖。
- **设置文件**：交互验证经过应用正常的持久化路径，会写 `settings.json`；期间检测到用户同时在编辑该文件，为避免覆盖用户改动，验证结束后没有回滚设置。
- **既有测试失败**：见 §7 第 2 条，属 `VirtualTablet` 报告描述符与测试期望值不一致，与 UI 改版无关，未在本轮修复。
