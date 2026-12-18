# Touchpad 2 Tablet

把笔记本的 **Windows Precision Touchpad**（触摸板）变成真正可用的**绝对坐标**输入——也就是"落点直接对应屏幕上某个位置"，而不是触摸板那种相对滑动。

面向音游玩家（osu!stable / osu!lazer 优先），也适用于任何接受 Windows HID 笔或数位板的程序。
软件常驻系统托盘，按前台程序自动挂载/卸载输出设备；不工作时对原生触摸板、实体鼠标、外接数位板
没有任何影响。

**English documentation: [README.en.md](README.en.md)**

**下载 / Download: [https://github.com/ShakeCrane/Touchpad2Tablet/releases/latest](https://github.com/ShakeCrane/Touchpad2Tablet/releases/latest)**

---

## 状态

| | |
|---|---|
| 版本 | **v1.28.1** LTS（安装程序 + 虚拟数位板后端；详见发布页） |
| 平台 | Windows 10 / 11 x64（Windows 11 26200 实测） |
| 运行方式 | 单文件自包含 exe，无需安装 .NET；日常使用不需要管理员权限 |
| 许可 | **MIT**，免费开源；第三方组件许可见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) |
| 设备范围 | 任意 **Windows Precision Touchpad**；实机只验证过 Goodix `27C6:0F9A` 一颗（其它厂商属"应当可用但未验证"） |
| 可选驱动 | 虚拟数位板后端需要已签名的 USB/IP 客户端驱动（见下） |
| 实测环境 | 3072×1920 @200% 屏幕、Goodix TOPS010 触摸板（27C6:0F9A）、osu!lazer 2026.1117.0、osu!stable 1.3.3.8 |

逐项验收结果（含 NOT TESTED 项与证据）见 [docs/ACCEPTANCE.md](docs/ACCEPTANCE.md)。

## 已知边界

- **没有真实压感**：触摸板只提供坐标与接触状态，压力是数字常量（在 lazer 里可当"按下阈值"用，但不是笔压）。
- **倾斜恒为 0**，无笔侧键、无橡皮擦。
- **虚拟数位板使用"兼容性身份"**：stock lazer 只接受其内置 OTD 列表里的设备，因此借用已停产厂商 Waltop 的机型标识；产品字符串明确写为虚拟设备。详见 [docs/VIRTUAL-TABLET-IDENTITY.md](docs/VIRTUAL-TABLET-IDENTITY.md)。
  **这不是绕过反作弊**：软件只读触摸板的 HID 报文并合成标准笔输入，不读取游戏内存、不注入进程、不修改游戏文件。
- **独占全屏**：stable 下窗口与独占全屏都实测过（笔点击命中 UI，画面变化 15.1% / 93.1%）；无边框路径与窗口路径同源，未单独记录。
- **多指接触**：为避免把两个接触 ID 混成一支笔，立即释放笔尖。
- **单显示器实测**：多显示器与混合 DPI 组合未验证。


## 它做什么

```
Precision Touchpad（Raw Input 触点）
        │  归一化坐标 + 接触状态
        ▼
区域映射（裁剪 / 反转 / 旋转）
        │
        ▼
前台程序判定（总开 / 白名单 / 黑名单 / 总关）
        │
        ├─→ VMulti 虚拟笔   → Windows HID 笔（WM_POINTER + 提升鼠标）
        └─→ 虚拟数位板后端  → 真实 USB HID 数位板（USB/IP），供 OTD/lazer 识别

```

名词：**OTD** = OpenTabletDriver，osu!lazer 内置的数位板驱动层； **USB/IP** = 把 USB 设备通过网络协议"搬"进本机的机制，这里用来让系统以为插了一块真数位板。**Raw Input** = Windows 把触摸板原始报文交给程序的方式。


## 两个输出后端

| 后端 | 适用 | 你能得到 | 代价 |
|---|---|---|---|
| **VMulti 虚拟笔** | 不需要 USB/IP 驱动，但仍要装一次签名 `vmulti` 驱动（一次管理员授权） | 绝对坐标笔；osu!stable 与 lazer 都能收到，菜单里不会拖拽 | lazer 的 Tablet 设置不会出现（它只认内置 OTD 的数位板） |
| **虚拟数位板**（USB/IP） | 想在 lazer 里用区域 / 旋转 / 笔压阈值 | lazer 会把它识别为 `Waltop Slim Tablet 5.8"`（`GeniusReportParserV2`），Tablet 设置真正生效 | 需要已签名 USB/IP 驱动（一次管理员授权） |

同一时间只会用一个后端。两个后端的笔都只在「激活状态」下存在：失焦后先等 500 毫秒，期间切回来就继续用（不重新挂载设备）；超过 500 毫秒才释放笔尖并卸载虚拟数位板。

**新装默认自动跟随游戏。** 安装向导默认检查虚拟笔和虚拟数位板，缺少时合并请求一次 Windows 管理员授权，完成后自动验证。已有兼容驱动会直接复用，遇到冲突保留现有设备。便携版通过首页安装。

osu! stable、INARI、Estella 和其他游戏默认使用虚拟笔，osu! lazer 自动使用虚拟数位板。旧配置会保留原选择。在「游戏名单」单独设置某款游戏，或在「高级设置」选择自动跟随游戏。

## 功能

- **设备识别**：通过 Raw Input 枚举 Precision Touchpad，读取 VID/PID、HID 轴范围、报告长度、物理尺寸。
- **绝对坐标输出**：单指触点映射为绝对坐标笔；实测落点误差 ≤ 1.4px。压力为**固定值**（默认 2048，15 位量程；数位板输出换算到 0–1023），触摸板本身没有真实压感，界面不提供压力调节。
- **多指接触会立刻抬笔**（避免误拖），并且抬笔后**不会**把笔按到剩下的那根手指上：要重新落笔，需要先把手指全部离开再放下一根。
- **首屏顶部的卡片就是"下一步做什么"**：一句话，需要时一个按钮。没有驱动就说装驱动，没触摸板就说没找到，已就绪就说打开 osu! 即可。
- **两种点击语义**：`仅移动`（默认，用键盘击打、菜单不误拖）与 `接触即点击`（数位板式点按）。
- **区域映射**：左/上边界 + 宽/高百分比、X/Y 反转、±45° 旋转，带**实时预览**（物理尺寸 + 实时落点）。
- **一键对齐**：铺满 / 16:9 / 4:3 / 1:1 / 按当前输出显示器的宽高比——按目标形状在触摸板上取一块居中区域。
- **输出范围**：整张桌面 / 主显示器 / 指定显示器。（仅虚拟笔有效：虚拟数位板的落点由游戏内的数位板区域决定，这条设置在那条路上不起作用。）
- **独立触点测试**：诊断页可单独开启"只读触点"的会话，不输出笔、不装鼠标过滤、与运行模式无关。
- **安全回退**：`--safe` 安全模式（忽略危险设置且不写盘）、区域退化自动回退（有效面积小于整块板的 5% 时按整块板处理）、每次保存留 `settings.json.bak`。
- **原地用法**：只在绝对定位期间尽量让触摸板不移动系统光标；实体鼠标的真实按键永远不会被拦截，但笔活跃时它在别处的移动也会被过滤（按 Alt+Tab 或用触摸板本身即可；一秒钟内没有笔事件时自动失效，fail-open）。
- **四种工作时机**：总是开启 / 程序白名单（默认）/ 程序黑名单 / 总是关闭；托盘右键随时切换。
- **前台判定**：WinEvent + 250ms 看门狗；只按当前前台程序判定，读不到前台时安全暂停。
- **紧急停止**：`Ctrl+Alt+F12` 立即暂停并释放笔；托盘"退出"完全结束服务。
- **开机自启**：只写当前用户 Run 项，可随时关闭。
- **诊断**：一键生成 JSON 诊断报告（本地保存，不自动上传），并附带硬件探针工具。

## 界面

深色、卡片式，信息密度按「一眼看清当前状态」来排：顶部永远是「是否在工作 / 为什么 / 用哪个后端 / 哪个设备」。

界面是五个页签，每页只回答一个问题：

| 页签 | 这一页回答的问题 | 上面有什么 |
|---|---|---|
| **开始** | 现在能不能用？不能用的话下一步点什么？ | 工作时机、触点自检、提交问题（GitHub 预填草稿，确认后发布） |
| **游戏名单** | 哪些游戏生效？ | 按游戏记住输出方式、名单、应用推荐设置 |
| **手感** | 触摸板的哪一块映射到屏幕？ | 实时预览、边界与尺寸四个滑杆、反转与旋转、恢复完整区域 |
| **高级设置** | 两个后端怎么选、点击怎么算？ | 笔输出行为（后端、单指接触是否按下笔尖、是否过滤触摸板自身的移动）、输出范围、日志与更新 |
| **诊断** | 出问题时凭什么判断？ | 检查结果清单、触点测试、诊断报告、提交入口 |

早期版本的截图留在 [docs/ui/README.md](docs/ui/README.md) 里作历史对照；界面以你屏幕上的为准。

> 虚拟数位板与 lazer：osu!lazer 会把它识别为 `Waltop Slim Tablet 5.8"` 并加载 `GeniusReportParserV2`。启动日志里的 `Failed to set device feature: 02-04-00` 是 OTD 初始化报告的 warning（本设备没有 feature report），不影响识别与输入。复验步骤见 `docs/VERIFY.md` §3.10。

## 安装

### 方式一：安装程序（推荐）

1. 在 [Releases](https://github.com/ShakeCrane/Touchpad2Tablet/releases/latest) 下载 `Touchpad2Tablet-<版本>-setup.exe`。
2. 双击，一路下一步。保留默认的「自动准备游戏驱动」，即使安装结束时没有启动应用，也会完成准备。
3. 装完自动启动；开始菜单有快捷方式；「设置 → 应用」里可卸载（卸载会保留设置与日志）。

安装目标是当前用户（`%LOCALAPPDATA%\Programs\Touchpad2Tablet`），装软件本身**不需要管理员**。

### 方式二：免安装

1. 下载 `Touchpad2Tablet-<版本>-win-x64.zip`，解压到任意目录（不要放 `Program Files`）。
2. 直接运行 `Touchpad2Tablet.exe`。
3. 想让它出现在开始菜单、并能在「设置 → 应用」里卸载：

```powershell
powershell -ExecutionPolicy Bypass -File tools\install-app.ps1            # 装到 %LOCALAPPDATA%\Programs\Touchpad2Tablet
powershell -ExecutionPolicy Bypass -File tools\install-app.ps1 -Desktop   # 另外建桌面快捷方式
powershell -ExecutionPolicy Bypass -File tools\install-app.ps1 -Uninstall # 卸载（保留设置与日志）
powershell -ExecutionPolicy Bypass -File tools\install-app.ps1 -Purge     # 连设置与日志一起删
```

两种方式都只动当前用户：安装目录 + 开始菜单快捷方式 + `HKCU\...\Uninstall` 条目，**不写 `HKLM`**（可选的内核驱动除外：安装驱动会用到内核级组件，需要一次管理员授权）。

### 第一次打开会看到什么

- **默认跟随游戏选择输出**。osu! lazer 使用虚拟数位板，其他游戏优先使用虚拟笔。
- 如果驱动还没装，「开始」页顶部会出现橙色提示条，点「安装驱动」即可（一次 UAC）；或改用 VMulti——它同样需要一次 vmulti 驱动安装，界面内可一键完成；
- 白名单已内置 `osu!.exe`、`osu!lazer.exe`、`osu-lazer.exe`——**只有这些程序在前台时才会输出**；
- 想一键回到推荐配置：「游戏名单」页的「应用推荐设置」。

### 虚拟数位板（lazer 的 Tablet 设置）需要一次管理员操作

驱动是 [usbip-win2](https://github.com/vadimgrn/usbip-win2)（WHLK 认证、微软签名、BSD-2-Clause），
Windows 只加载微软签名的内核驱动，所以这一项无法随应用本体免管理员完成：

```powershell
# 安装程序里勾选那个可选任务即可；手动执行也行
powershell -ExecutionPolicy Bypass -File tools\install-virtual-tablet.ps1
```

脚本会：下载已验证版本 → 校验 SHA-256 与 Authenticode 签名 → 静默安装（可能需要重启）。
**不会**关闭 Secure Boot / 内存完整性 / 驱动签名强制，也不会启用测试签名。卸载：同一脚本加 `-Uninstall`。

## 快速上手

1. 安装时保留自动准备，按 Windows 提示授权。程序会选择触摸板并使用整块区域。
2. 打开 osu! stable、osu! lazer、INARI 或 Estella。用手指定位，用键盘击打。切回桌面后恢复普通触摸板。
3. 如果没有反应，回到「开始」点「我摸了，但没反应」。需要反馈时点「提交问题」，核对草稿再发布。无需附上完整 JSON。

默认无需调整。想自定义时，可在首页调整「工作时机」，在「手感」调整「映射区域」，在「高级设置」修改「笔输出行为」。

只有命中当前规则时，右上角才显示状态和 **Ctrl+Alt+F12**。绿点旁标明实际输出模式，黄点表示等待。按一次临时全局关闭并释放笔，命中时显示灰点。再按一次或点击主页的恢复按钮即可回到原模式，临时关闭不会改写配置。拖动可记住位置，单击打开主页。快捷键被占用时，可从托盘暂停或恢复。游戏命中或临时暂停期间，程序每两秒自动重试注册快捷键。独占全屏可能遮挡悬浮标识，可使用无边框窗口。其他游戏在主页添加一次即可，程序会记住每款游戏的输出选择。

Windows 可能把无线接收器也列为触摸板。新装优先选择内置板，开始采集时按第一份有效触点确认来源，直到本次采集结束。手动选择可固定设备。旧版保存的设备选择会保留，可在「手感」开启自动识别。

## osu! 使用建议

**osu!lazer**

- 想用游戏内 Tablet 区域/旋转/压力阈值：新配置会自动选择「虚拟数位板」， `设置 → 输入 → Tablet` 会列出设备。
- 只要绝对定位、不要拖拽：保持"仅移动"，用键盘击打；或"接触即点击"配合压力阈值。
- lazer 的 Pen 路径（需要虚拟笔驱动）从 v0.3.0 起也可用，但没有区域/旋转。

**osu!stable**

- 保持默认：`RawInput = 0`、`MouseSpeed = 1`、`AbsoluteToOsuWindow = 0`、`Tablet = 0`、`SkipTablet = 0`。
- stable 走「虚拟笔」这一条路（它的点击来自被提升的鼠标事件，虚拟数位板对它不可见）；lazer 两条路都能用，其中虚拟数位板是唯一能用游戏内数位板设置的。
- 不要为了让光标动而打开 RawInput，那会绕开绝对坐标。

## 配置与文件位置

| 内容 | 路径 |
|---|---|
| 设置 | `%LOCALAPPDATA%\Touchpad2Tablet\settings.json` |
| 日志 | `%LOCALAPPDATA%\Touchpad2Tablet\logs\app-*.log` |
| 诊断报告 | `%LOCALAPPDATA%\Touchpad2Tablet\Reports\` |

设置写入是原子的（临时文件 + 替换），并带 schema 迁移；升级不会丢掉你的选择。

## 换机器 / 排查时

维护者与协作者请看 [docs/QUICK-VERIFY.md](docs/QUICK-VERIFY.md) 的 **15 分钟清单**：
安装 → `tools\self-check.ps1` 一条命令自检 → 打开软件看首屏 → 进游戏验证一次 → 出问题生成报告。

普通用户不需要跑这些：打开软件看首屏结论，或到「诊断」页点检查与生成报告即可。

## 证据清单

哪些结论是**实测过**的、哪些只是**代码推断**、哪些已被**撤回**——见 [docs/EVIDENCE.md](docs/EVIDENCE.md)。每条都附了可重跑的命令。

### 首屏那句话长什么样

顶部徽标只有三种：**● 正常 / ● 需注意 / ● 有问题**（`healthy` / `attention` / `problem`）。
旁边那句结论就是诊断报告 `verdict[]` 的第一条 High/Medium，所以"界面说的"和"报告说的"永远同一条。

下面是**程序里真实的文案**（不是示意）：

| 界面会显示 | 什么时候 |
|---|---|
| 当前是「始终关闭」：这是设置里的选择，所以不会采集。要生效请在开始页切到白名单或始终开启。 | 运行模式 = 始终关闭 |
| 当前没有在采集：前台程序不在白名单里。打开游戏就会生效；想先确认触点能不能进来，就点下面的按钮。 | 白名单模式、游戏不在前台 |
| 没有找到任何 Precision Touchpad（0x0D/0x05）设备。／ 没有可用的 Precision Touchpad：最近一次枚举里被拒的第一个原因是「…」。 | 枚举不到设备 |
| 后端选了虚拟数位板，但它此刻没有挂载：游戏里不会出现 Tablet 设备。 | 数位板未挂上 |
| 配置的后端是「X」，当前实际使用「Y」 | 降级后仍显示真实后端 |
| 触点测试已运行 N 秒，所有帧都被判为「没有触点在接触」： | 帧有、触点没有 |
| 触点测试已运行 N 秒，收到的报告却都属于别的 HID 句柄 | 报告来自别的设备 |
| 收到报告但解不出触点： | 解码失败 |
| 无法注册触摸板原始输入（Win32 错误 N）：本机其它程序可能已独占，或会话权限不足。 | 注册失败 |

### 三件容易被误会的事

1. **首屏从不显示"一切正常"这句话。** 只有 high/medium 级的结论会占那一行；一切正常时那一行整个收起，
   正常只以顶栏的 `● 正常` 表示。所以"没看到任何一句话"本身就是好消息。
2. **白名单模式下，你自己打开这个窗口时它会停采。** 前台从这个窗口切走（到游戏）才会开始输出；
   盯着窗口看时，首屏常驻"当前没有在采集：前台程序不在白名单里"，这是设计而不是故障。

3. **连点两次图标只会开一个窗口。** 第二次启动会让**已经打开的窗口**跳到前台并退出，
   不会出现两个实例抢端口、装两个鼠标钩子。想开第二个窗口是做不到的——这是有意的。

另外：观察窗（30 秒）得出的结论**只保留 10 分钟**，之后不再影响首屏与报告——免得一次"收不到帧"
让徽标永远停在"有问题"。

> 文案会随运行模式变化（例如同在「没有在采集」，白名单与始终关闭给的是不同的话）。
> 想知道某句话对应的代码，看 `DiagnosticAnalyzer.cs` 里同名的 `code`。

### 命令行开关

| 开关 | 作用 | 什么时候用 |
|---|---|---|
| `--prepare-pen` | 启动时检查虚拟笔，遇到驱动冲突则跳过 | 兼容旧安装器 |
| `--verify-driver-packages` | 在独立临时目录下载两份驱动包并检查哈希和签名 | 发布检查使用，不安装、不提权，成功返回 0 |
| `--check-game-drivers` | 仅检查驱动 | 安装器内部使用，不打开界面 |
| `--install-game-drivers` | 按检查结果准备驱动 | 安装器授权后使用，结果由 `--setup-result` 传递 |
| `--safe` | 安全模式：忽略区域/点击等映射设置，只用白名单 + 虚拟笔，**且不写回配置文件** | 设置改坏了、指针不听话时先这样启动 |
| `--trace-reports` | 把真正发给虚拟数位板的每一份报告写进日志（限速 20/秒） | 排查"位置不对" |
| `--probe` | 只做一次设备探测并把结果写成 `Reports\device-probe.json`（不打开窗口）后自己退出 | 提 issue 时附上这个文件即可 |
| `--minimized` | 启动后直接收进托盘（只在「启动时最小化」为开时生效；开机自启就是这样启动的） | 想让开机自启安静地待在托盘 |

示例：`"C:\...\Touchpad2Tablet.exe" --safe`

## 排查

| 现象 | 检查 |
|---|---|
| 光标只动一点或像原生触摸板 | 确认处于工作状态（头部状态卡）；保持"过滤触摸板自身的相对鼠标移动"开启 |
| 游戏里没有笔输入 | 头部是否显示后端已挂载；换后端试一次；看日志 `capture start` 一行 |
| lazer Tablet 设置里没有设备 | 后端是否切到"虚拟数位板"；驱动是否安装（`usbip.exe port` 能运行）；`%APPDATA%\osu\logs\*.input.log` 应出现 `Found tablet` |
| 桌面光标被虚拟笔带动 | 说明处于"总是开启"或"虚拟数位板 + 总是开启"；改成程序白名单 |
| 想立刻停 | `Ctrl+Alt+F12`，或托盘 → 总是关闭 / 退出 |
| **关了窗口鼠标还是被接管** | 默认"关闭到托盘"：窗口关了但**程序还在跑**。再双击图标打开窗口，或右键托盘图标 → 退出 |

诊断报告：「诊断」页 →「生成诊断报告」。报告含型号、VID/PID、轴范围、当前设置、白名单**条数**、一批计数与耗时，以及最近一个坐标样本和首帧报告的**指纹**（不含字节、不含轨迹历史）；不含设备完整路径、白名单里的程序名、序列号、用户名、计算机名与网络信息。

## 隐私

不联网、不上传、不读取谱面或游戏内存。详见 [docs/PRIVACY.md](docs/PRIVACY.md)。

## 许可证与第三方

本项目 MIT（[LICENSE](LICENSE)）。第三方组件、许可证与源码义务见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)：
触摸板解析复用 OpenTabletDriver（LGPL-3.0）代码，虚拟笔驱动为 vmulti，虚拟数位板依赖 usbip-win2（BSD-2-Clause，由安装脚本下载并校验）。

## 从源码构建

**前提**：Windows 10/11 x64，**.NET 10 SDK**（`net10.0-windows`），以及
`git clone --recursive`（`third_party/OTD-TouchPad-Support` 是 submodule；只影响许可证拷贝与参考源码，
不影响编译）。

**一条命令**（构建 6 个项目 + 跑全部单测）：

```powershell
powershell -ExecutionPolicy Bypass -File tools\build-all.ps1
```

手动分步（等价）：

```powershell
dotnet build src\Touchpad2Tablet.App\Touchpad2Tablet.App.csproj -c Release
dotnet test  tests\Touchpad2Tablet.Tests\Touchpad2Tablet.Tests.csproj -c Release
dotnet publish src\Touchpad2Tablet.App\Touchpad2Tablet.App.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish\win-x64
```

构建完想做一次完整自我检查（10 项，含文档一致性；在没有交互桌面的机器上，「绝对管线」那一项会显示 SKIP 而不是 FAIL）：`tools\self-check.ps1`（见 [QUICK-VERIFY](docs/QUICK-VERIFY.md) 第 2 步）。

想自己做安装包：`tools\build-installer.ps1` 会先 `dotnet publish` 到 `publish\win-x64`、搭好 `stage\`，再调用 Inno Setup 的 `ISCC.exe`（需要 `choco install innosetup`；`third_party` 的许可证文本要 `git submodule update --init --recursive` 才有）。

**注意**：仓库里没有 `.sln`；用上面的脚本或显式指定 `.csproj`，不要指望 `dotnet build` 在根目录直接可用。

## 文档（按你是谁排）

### 我是玩家

只需要 [README](README.md) 本身：装好就能用；出问题先看首屏那句话，再对照 README 里的[「排查」表](README.md#排查)（五个常见现象各一句话）。

### 我出问题了，想要一份能贴出去的证据

| 文档 | 用途 |
|---|---|
| [docs/QUICK-VERIFY.md](docs/QUICK-VERIFY.md) | **15 分钟清单**：自检、读首屏、进游戏、出问题时怎么办（第 3 与第 5 步就是给你准备的） |
| [docs/PROJECT-STATUS.md](docs/PROJECT-STATUS.md) | 报告的 34 个字段与 19 条结论各是什么意思（4.5 / 4.6 两节） |
| [docs/PRIVACY.md](docs/PRIVACY.md) | 报告里有什么、没有什么 |

### 我是维护者 / 要接手这个项目

先看这份顺序，从"它现在是否可信"读起：

| 顺序 | 文档 | 为什么 |
|---|---|---|
| 1 | [docs/PROJECT-STATUS.md](docs/PROJECT-STATUS.md) | 声称支持什么、实测过什么、明确不支持什么、还差什么 |
| 2 | [docs/EVIDENCE.md](docs/EVIDENCE.md) | 每条结论的证据等级（实测 / 仅代码级 / 已撤回）＋ 复现命令 |
| 3 | [docs/VERIFY.md](docs/VERIFY.md) | 自己复核每一条验收 |
| 4 | [docs/TIMINGS.md](docs/TIMINGS.md) | 时序与体积基线，含"什么算异常" |
| 5 | [docs/HISTORY.md](docs/HISTORY.md) | **为什么代码长这样**：按主题归并的"问题 → 修法"，含我踩过的坑 |

### 我要改代码

| 文档 | 用途 |
|---|---|
| [QUICK-VERIFY 第 2 步](docs/QUICK-VERIFY.md) | 一条命令跑完 10 项自检（含文档一致性检查） |
| [`tools/`](tools/README.md) | 40 多个验证脚本；按用途分六类，每类的作用与副作用在 [QUICK-VERIFY 附录](docs/QUICK-VERIFY.md#附工具清单按用途分) |
| [docs/UPSTREAM-NOTES.md](docs/UPSTREAM-NOTES.md) | 从 osu!framework 源码读到的上游行为 |
| [docs/VIRTUAL-PEN-PROTOCOL.md](docs/VIRTUAL-PEN-PROTOCOL.md) · [docs/VIRTUAL-TABLET-IDENTITY.md](docs/VIRTUAL-TABLET-IDENTITY.md) | 两条输出后端的协议与身份选择 |
| [docs/ACCEPTANCE.md](docs/ACCEPTANCE.md) · [docs/ACCEPTANCE-RC.md](docs/ACCEPTANCE-RC.md) | 逐项验收表；一次完整跑清单的原始记录 |
| [docs/research/](docs/research/) | osu!lazer / stable 输入链与绝对笔注入的调研 |
| [docs/UI-DELEGATION-BRIEF.md](docs/UI-DELEGATION-BRIEF.md) | （历史）界面设计约束：状态可见优先、深色 slate 配色 |

---

## 发布说明（按版本）

- [docs/RELEASE-NOTES-v1.16.0.md](docs/RELEASE-NOTES-v1.16.0.md) — 1.15.x 系列收尾：八个角度的评审、一百多处修复、首次真正进游戏的验收
- [docs/RELEASE-NOTES-v1.15.56.md](docs/RELEASE-NOTES-v1.15.56.md) — "已经在输出"现在要求真的有输出
- [docs/RELEASE-NOTES-v1.15.55.md](docs/RELEASE-NOTES-v1.15.55.md) — 首屏先看「工作时机」，再谈"切到 osu! 就会生效"
- [docs/RELEASE-NOTES-v1.15.54.md](docs/RELEASE-NOTES-v1.15.54.md) — 不再把 lazer 当成 stable（撤掉一条阻塞式错误指引）
- [docs/RELEASE-NOTES-v1.15.53.md](docs/RELEASE-NOTES-v1.15.53.md) — 停止采集不再顺手取消紧急暂停
- [docs/RELEASE-NOTES-v1.15.52.md](docs/RELEASE-NOTES-v1.15.52.md) — 托盘"暂停映射"现在真的会松开笔
- [docs/RELEASE-NOTES-v1.15.51.md](docs/RELEASE-NOTES-v1.15.51.md) — 激活状态机不再卡在"自称激活、实际空转"
- [docs/RELEASE-NOTES-v1.15.50.md](docs/RELEASE-NOTES-v1.15.50.md) — 修复按钮终于能重装驱动（脚本新增 -Repair）
- [docs/RELEASE-NOTES-v1.15.49.md](docs/RELEASE-NOTES-v1.15.49.md) — 第二个实例会说明是哪个版本占了位置
- [docs/RELEASE-NOTES-v1.15.48.md](docs/RELEASE-NOTES-v1.15.48.md) — 老存档升级后不再被静默换掉触摸板
- [docs/RELEASE-NOTES-v1.15.47.md](docs/RELEASE-NOTES-v1.15.47.md) — 解码器给每帧工作量设上限，超限写进报告
- [docs/RELEASE-NOTES-v1.15.46.md](docs/RELEASE-NOTES-v1.15.46.md) — 连接数设上限；观察窗结论改用单调钟老化
- [docs/RELEASE-NOTES-v1.15.45.md](docs/RELEASE-NOTES-v1.15.45.md) — 重试与宽限改用单调钟，改系统时间不再让软件假死
- [docs/RELEASE-NOTES-v1.15.44.md](docs/RELEASE-NOTES-v1.15.44.md) — 堵住唯一"凭空按下一笔"的路径；设置加载拒绝 NaN
- [docs/RELEASE-NOTES-v1.15.43.md](docs/RELEASE-NOTES-v1.15.43.md) — 人称统一：软件自称 Touchpad2Tablet
- [docs/RELEASE-NOTES-v1.15.42.md](docs/RELEASE-NOTES-v1.15.42.md) — "后端"改叫"输出方式"，并从界面上消失
- [docs/RELEASE-NOTES-v1.15.41.md](docs/RELEASE-NOTES-v1.15.41.md) — 界面不再用"挂载/失活/链路"这类内部词
- [docs/RELEASE-NOTES-v1.15.40.md](docs/RELEASE-NOTES-v1.15.40.md) — 文案评审：说错界面用词的一句、两段"一句塞五件事"
- [docs/RELEASE-NOTES-v1.15.39.md](docs/RELEASE-NOTES-v1.15.39.md) — 后端回退锁能自己解开了
- [docs/RELEASE-NOTES-v1.15.38.md](docs/RELEASE-NOTES-v1.15.38.md) — 回归评审：最近几版互相拆台的六处一次修掉
- [docs/RELEASE-NOTES-v1.15.37.md](docs/RELEASE-NOTES-v1.15.37.md) — 「应用推荐设置」不再把玩家推进一条回不去的第一屏
- [docs/RELEASE-NOTES-v1.15.36.md](docs/RELEASE-NOTES-v1.15.36.md) — 首屏那个「安装驱动」以前是死键
- [docs/RELEASE-NOTES-v1.15.35.md](docs/RELEASE-NOTES-v1.15.35.md) — 驱动"装了但没在跑"不再被当成装好了
- [docs/RELEASE-NOTES-v1.15.34.md](docs/RELEASE-NOTES-v1.15.34.md) — 崩溃/断电后能自愈：设置落盘、读备份、清残留设备
- [docs/RELEASE-NOTES-v1.15.33.md](docs/RELEASE-NOTES-v1.15.33.md) — 「仅显示器 N」记住显示器本身，拔插后不再静默换屏
- [docs/RELEASE-NOTES-v1.15.32.md](docs/RELEASE-NOTES-v1.15.32.md) — 混合 DPI 下「整个桌面」的输出范围按屏幕物理尺寸均匀分配
- [docs/RELEASE-NOTES-v1.15.31.md](docs/RELEASE-NOTES-v1.15.31.md) — 窗口能塞进缩放后的屏幕，内容不再被裁掉
- [docs/RELEASE-NOTES-v1.15.30.md](docs/RELEASE-NOTES-v1.15.30.md) — trace 行补限速、报告目录自动修剪、诊断页新增「打开日志目录」
- [docs/RELEASE-NOTES-v1.15.29.md](docs/RELEASE-NOTES-v1.15.29.md) — 日志不再写设备路径与带用户名的异常原文；`PRIVACY.md` 新增「Logs」
- [docs/RELEASE-NOTES-v1.15.28.md](docs/RELEASE-NOTES-v1.15.28.md) — 开关表补齐，并加"每个开关都必须在两份 README 里出现"的守卫
- [docs/RELEASE-NOTES-v1.15.27.md](docs/RELEASE-NOTES-v1.15.27.md) — 文档承诺改成与代码一致（12 处）
- [docs/RELEASE-NOTES-v1.15.26.md](docs/RELEASE-NOTES-v1.15.26.md) — USB/IP 数据通路第一次端到端跑通（import → 报告 → 完成）
- [docs/RELEASE-NOTES-v1.15.25.md](docs/RELEASE-NOTES-v1.15.25.md) — 把解码器里"报告属于哪些槽"的规则挖出来并测了
- [docs/RELEASE-NOTES-v1.15.24.md](docs/RELEASE-NOTES-v1.15.24.md) — 五处"永远为真"的测试改成真的（或删掉）
- [docs/RELEASE-NOTES-v1.15.23.md](docs/RELEASE-NOTES-v1.15.23.md) — 设备枚举计数改为每趟一份，报告不再自相矛盾
- [docs/RELEASE-NOTES-v1.15.22.md](docs/RELEASE-NOTES-v1.15.22.md) — 区域快照原子发布；鼠标过滤不再谎报"已经停了"
- [docs/RELEASE-NOTES-v1.15.21.md](docs/RELEASE-NOTES-v1.15.21.md) — 帧路径加上会话编号（并发评审最危险的一条）
- [docs/RELEASE-NOTES-v1.15.20.md](docs/RELEASE-NOTES-v1.15.20.md) — 切走再切回不再重新挂载虚拟数位板（500 ms 宽限）
- [docs/RELEASE-NOTES-v1.15.19.md](docs/RELEASE-NOTES-v1.15.19.md) — 虚拟笔失败会先自动重试 3 次；「铺满」说明它不清反转/旋转
- [docs/RELEASE-NOTES-v1.15.18.md](docs/RELEASE-NOTES-v1.15.18.md) — osu!stable 玩家不再被告知"正在输出"；白名单被改过时不再谎称已含 osu!
- [docs/RELEASE-NOTES-v1.15.17.md](docs/RELEASE-NOTES-v1.15.17.md) — 发版不再依赖 submodule；缺 ISCC 时仍能拿到 stage
- [docs/RELEASE-NOTES-v1.15.16.md](docs/RELEASE-NOTES-v1.15.16.md) — 钉住 .NET 10 SDK、补齐构建前提、本地可出安装包
- [docs/RELEASE-NOTES-v1.15.15.md](docs/RELEASE-NOTES-v1.15.15.md) — 日志点名"首个解码帧 / 首个触点 / 首笔写出"
- [docs/RELEASE-NOTES-v1.15.14.md](docs/RELEASE-NOTES-v1.15.14.md) — 日志带日期、后端丢样本计数、白名单与模式改动有记录
- [docs/RELEASE-NOTES-v1.15.13.md](docs/RELEASE-NOTES-v1.15.13.md) — 日志现在能区分"没上报"与"上报了但没解出"
- [docs/RELEASE-NOTES-v1.15.12.md](docs/RELEASE-NOTES-v1.15.12.md) — 安装包只装给当前用户；68 个工具脚本纳入解析检查
- [docs/RELEASE-NOTES-v1.15.11.md](docs/RELEASE-NOTES-v1.15.11.md) — 开机自启项换目录后自愈；卸载保留的数据写进文档；驻留曲线确认无泄漏
- [docs/RELEASE-NOTES-v1.15.10.md](docs/RELEASE-NOTES-v1.15.10.md) — 脚本安装器能卸载自己；不再与安装包混装；安装包不再递归删目录
- [docs/RELEASE-NOTES-v1.15.9.md](docs/RELEASE-NOTES-v1.15.9.md) — 七处常驻开销记账进 `TIMINGS.md`；全量自检与验收重跑
- [docs/RELEASE-NOTES-v1.15.8.md](docs/RELEASE-NOTES-v1.15.8.md) — 挂起 URB 表加上防御性上限（异常客户端不能无限排队）
- [docs/RELEASE-NOTES-v1.15.7.md](docs/RELEASE-NOTES-v1.15.7.md) — 解码路径：轴表只走一遍、按钮缓冲只分配一次
- [docs/RELEASE-NOTES-v1.15.6.md](docs/RELEASE-NOTES-v1.15.6.md) — "驱动装了吗"不再每 2 秒探测文件系统
- [docs/RELEASE-NOTES-v1.15.5.md](docs/RELEASE-NOTES-v1.15.5.md) — 拔线后的重连探测移出 UI 线程
- [docs/RELEASE-NOTES-v1.15.4.md](docs/RELEASE-NOTES-v1.15.4.md) — 日志改为入队落盘：帧线程不再等磁盘
- [docs/RELEASE-NOTES-v1.15.3.md](docs/RELEASE-NOTES-v1.15.3.md) — 长跑负载：4 Hz 空转重绘、每秒 4 次设备枚举、每帧一条同步日志
- [docs/RELEASE-NOTES-v1.15.2.md](docs/RELEASE-NOTES-v1.15.2.md) — 报告 schema 17：轴字段统一命名，并在真实报告上核对隐私声明
- [docs/RELEASE-NOTES-v1.15.1.md](docs/RELEASE-NOTES-v1.15.1.md) — "触摸板已断开"接进首屏、清单与托盘
- [docs/RELEASE-NOTES-v1.15.0.md](docs/RELEASE-NOTES-v1.15.0.md) — **稳定版**：v1.14.x 把"界面说的每句话都能追到一次真实判定"
- [docs/RELEASE-NOTES-v1.14.16.md](docs/RELEASE-NOTES-v1.14.16.md) — README 不再展示已经不存在的五页签界面
- [docs/RELEASE-NOTES-v1.14.15.md](docs/RELEASE-NOTES-v1.14.15.md) — 验证手册点名的控件全部与屏幕对齐（5 处名字不一致已改）
- [docs/RELEASE-NOTES-v1.14.14.md](docs/RELEASE-NOTES-v1.14.14.md) — 首屏四处状态文案统一读同一个事实（实跑核对）
- [docs/RELEASE-NOTES-v1.14.13.md](docs/RELEASE-NOTES-v1.14.13.md) — 实跑发现空闲结论仍在断言"不在白名单里"，已按"知道什么说什么"改写
- [docs/RELEASE-NOTES-v1.14.12.md](docs/RELEASE-NOTES-v1.14.12.md) — 首屏只剩一张驱动卡；README 控件名与界面一致
- [docs/RELEASE-NOTES-v1.14.11.md](docs/RELEASE-NOTES-v1.14.11.md) — 首次使用者评审提出的 5 处文案已修（含"按钮不存在"与"暂停像坏了"）
- [docs/RELEASE-NOTES-v1.14.10.md](docs/RELEASE-NOTES-v1.14.10.md) — "观察窗结论 10 分钟后过期"变成可测规则
- [docs/RELEASE-NOTES-v1.14.9.md](docs/RELEASE-NOTES-v1.14.9.md) — 报告 runtime 的拼装搬出窗口，会话秒数/CPU 两处算术可测
- [docs/RELEASE-NOTES-v1.14.8.md](docs/RELEASE-NOTES-v1.14.8.md) — 结论文本与报告文件名抽成纯函数并加测试（文件名排序 = 时间排序）
- [docs/RELEASE-NOTES-v1.14.7.md](docs/RELEASE-NOTES-v1.14.7.md) — 诊断清单的 190 行文案搬进 Core，每条规则都有测试
- [docs/RELEASE-NOTES-v1.14.6.md](docs/RELEASE-NOTES-v1.14.6.md) — 报告相关的 7 个类型拆成「模型 + 服务」两个文件
- [docs/RELEASE-NOTES-v1.14.5.md](docs/RELEASE-NOTES-v1.14.5.md) — 修掉每 2 秒一次的多余显示器枚举；附可维护性评审结论
- [docs/RELEASE-NOTES-v1.14.4.md](docs/RELEASE-NOTES-v1.14.4.md) — 全量自检 10 项 + 验收通过；报告体积纳入检查（≤32 KB）
- [docs/RELEASE-NOTES-v1.14.3.md](docs/RELEASE-NOTES-v1.14.3.md) — 鼠标过滤只剩一个名字、一套说明（第六例）
- [docs/RELEASE-NOTES-v1.14.2.md](docs/RELEASE-NOTES-v1.14.2.md) — "没找到触摸板"三处合并；拒绝原因不再对玩家说 `0x0D/0x05`
- [docs/RELEASE-NOTES-v1.14.1.md](docs/RELEASE-NOTES-v1.14.1.md) — "装驱动"这句话在三处只剩一份（第五例）
- [docs/RELEASE-NOTES-v1.14.0.md](docs/RELEASE-NOTES-v1.14.0.md) — 把"同一决定写两遍"这个模式写进文档，并挂上四个守卫
- [docs/RELEASE-NOTES-v1.13.9.md](docs/RELEASE-NOTES-v1.13.9.md) — "首次默认"与"应用推荐设置"合并成一份数据（第四例"同一决定写两遍"）
- [docs/RELEASE-NOTES-v1.13.8.md](docs/RELEASE-NOTES-v1.13.8.md) — 用 7 种状态的矩阵守住"首屏与诊断页不互相矛盾"
- [docs/RELEASE-NOTES-v1.13.7.md](docs/RELEASE-NOTES-v1.13.7.md) — 诊断页那条结论也不再猜"不在白名单里"
- [docs/RELEASE-NOTES-v1.13.6.md](docs/RELEASE-NOTES-v1.13.6.md) — 首屏不再把"已在白名单"的程序说成"不在白名单"
- [docs/RELEASE-NOTES-v1.13.5.md](docs/RELEASE-NOTES-v1.13.5.md) — 配置写坏时的自救路径实测走通（程序能开、提示出现、`.bak` 保留）
- [docs/RELEASE-NOTES-v1.13.4.md](docs/RELEASE-NOTES-v1.13.4.md) — 驻留采样写进 `TIMINGS.md`：6 分钟窗口内无增长趋势（句柄/线程反而下降）
- [docs/RELEASE-NOTES-v1.13.3.md](docs/RELEASE-NOTES-v1.13.3.md) — 四个开关实测按文档行为；驻留采样改为"锁定单个进程"
- [docs/RELEASE-NOTES-v1.13.2.md](docs/RELEASE-NOTES-v1.13.2.md) — 四个命令行开关写进文档，并用测试双向核对
- [docs/RELEASE-NOTES-v1.13.1.md](docs/RELEASE-NOTES-v1.13.1.md) — 会话的「最长间隔/慢写笔」也写进报告（这次没动构造函数）
- [docs/RELEASE-NOTES-v1.13.0.md](docs/RELEASE-NOTES-v1.13.0.md) — 状态文档新增一节，讲清"哪一节能引用、哪一节不能"
- [docs/RELEASE-NOTES-v1.12.9.md](docs/RELEASE-NOTES-v1.12.9.md) — 写笔成本实测 p95 = 2.8 µs；文档区分"已测"与"未测"
- [docs/RELEASE-NOTES-v1.12.8.md](docs/RELEASE-NOTES-v1.12.8.md) — 「最长间隔」有了可对照的基准（125 Hz → 8 ms）
- [docs/RELEASE-NOTES-v1.12.7.md](docs/RELEASE-NOTES-v1.12.7.md) — 诊断页显示本次会话的帧数、写笔次数与最长间隔
- [docs/RELEASE-NOTES-v1.12.6.md](docs/RELEASE-NOTES-v1.12.6.md) — 报告自带 10 条字段解释（schema 16）
- [docs/RELEASE-NOTES-v1.12.5.md](docs/RELEASE-NOTES-v1.12.5.md) — 状态栏消息 8 秒后自动消失，不再跨页签挂着
- [docs/RELEASE-NOTES-v1.12.4.md](docs/RELEASE-NOTES-v1.12.4.md) — 报告与界面不再互相矛盾（后端、前台程序两处）
- [docs/RELEASE-NOTES-v1.12.3.md](docs/RELEASE-NOTES-v1.12.3.md) — 按钮名与动作 id 放在一起，结论里的"点下面的按钮"不再靠巧合
- [docs/RELEASE-NOTES-v1.12.2.md](docs/RELEASE-NOTES-v1.12.2.md) — 结论文案不再出现 "HID 集合/Win32 错误" 这类内部名词
- [docs/RELEASE-NOTES-v1.12.1.md](docs/RELEASE-NOTES-v1.12.1.md) — 采集中点"退出"会先确认（默认"否"）
- [docs/RELEASE-NOTES-v1.12.0.md](docs/RELEASE-NOTES-v1.12.0.md) — 托盘悬停提示显示当前状态（工作中/已暂停/仅预览/未在采集）
- [docs/RELEASE-NOTES-v1.11.9.md](docs/RELEASE-NOTES-v1.11.9.md) — 托盘菜单补上「暂停映射/恢复映射」（热键被占用时的提示终于指向真东西）
- [docs/RELEASE-NOTES-v1.11.8.md](docs/RELEASE-NOTES-v1.11.8.md) — 全量自检 10 项 + 验收通过；文档同步首屏的当前行为
- [docs/RELEASE-NOTES-v1.11.7.md](docs/RELEASE-NOTES-v1.11.7.md) — 首屏只剩一句话说"下一步"，重复的首次运行说明收回到只在异常状态出现
- [docs/RELEASE-NOTES-v1.11.6.md](docs/RELEASE-NOTES-v1.11.6.md) — "下一步做什么"提到首屏最上方：一张卡、一句话、一个按钮
- [docs/RELEASE-NOTES-v1.11.5.md](docs/RELEASE-NOTES-v1.11.5.md) — 默认"仅移动"现在会说清"笔尖不会按下，osu! 用键盘击打"
- [docs/RELEASE-NOTES-v1.11.4.md](docs/RELEASE-NOTES-v1.11.4.md) — 橙色提示与驱动框统一到同一个判定，不再互相打脸
- [docs/RELEASE-NOTES-v1.11.3.md](docs/RELEASE-NOTES-v1.11.3.md) — "下一步做什么"收敛成一个判定，首屏提示不再互相矛盾
- [docs/RELEASE-NOTES-v1.11.2.md](docs/RELEASE-NOTES-v1.11.2.md) — 首屏不再出现"改用 VMulti（无需驱动）"这类误导；切换后端会刷新提示框
- [docs/RELEASE-NOTES-v1.11.1.md](docs/RELEASE-NOTES-v1.11.1.md) — 报告目录只有一个来源；打开失败会把路径写进状态栏
- [docs/RELEASE-NOTES-v1.11.0.md](docs/RELEASE-NOTES-v1.11.0.md) — 加测试保证"结论建议的按钮"在界面上真的存在
- [docs/RELEASE-NOTES-v1.10.9.md](docs/RELEASE-NOTES-v1.10.9.md) — 报告里能看出结论建议了哪个按钮，以及会话是否已提权（schema 16）
- [docs/RELEASE-NOTES-v1.10.8.md](docs/RELEASE-NOTES-v1.10.8.md) — 诊断报告开头新增一句中文总结（schema 16）
- [docs/RELEASE-NOTES-v1.10.7.md](docs/RELEASE-NOTES-v1.10.7.md) — 反复开关映射不会叠出第二个鼠标钩子
- [docs/RELEASE-NOTES-v1.10.6.md](docs/RELEASE-NOTES-v1.10.6.md) — 只在 debug 流里的两条关键警告改为写入应用日志；失败的监听器实例会被释放
- [docs/RELEASE-NOTES-v1.10.5.md](docs/RELEASE-NOTES-v1.10.5.md) — **重要**：修掉 v1.10.0 引入的"抬笔定时器建错线程"（会让笔一直按住），并修三处资源问题
- [docs/RELEASE-NOTES-v1.10.4.md](docs/RELEASE-NOTES-v1.10.4.md) — 修掉 5 处"指错控件"的提示（页面名、按钮名、模式名）与一处 16:9/3:2 笔误
- [docs/RELEASE-NOTES-v1.10.3.md](docs/RELEASE-NOTES-v1.10.3.md) — 写笔超过 4 ms 会留日志，队列上限有测试
- [docs/RELEASE-NOTES-v1.10.2.md](docs/RELEASE-NOTES-v1.10.2.md) — 切区域预设时不再可能出现一帧"新左边界 + 旧宽度"的瞬移
- [docs/RELEASE-NOTES-v1.10.1.md](docs/RELEASE-NOTES-v1.10.1.md) — 手指静止不再被当成掉帧：一秒只记日志、三十秒才抬笔
- [docs/RELEASE-NOTES-v1.10.0.md](docs/RELEASE-NOTES-v1.10.0.md) — 笔画中间的空帧不再把一笔切成两段（接触即点击不再多一次点击）
- [docs/RELEASE-NOTES-v1.9.9.md](docs/RELEASE-NOTES-v1.9.9.md) — 笔会记住按在哪根手指上：多指擦过之后不再误按到剩下的手指
- [docs/RELEASE-NOTES-v1.9.8.md](docs/RELEASE-NOTES-v1.9.8.md) — 修掉高危问题：卸载不再递归删除安装目录；脚本卸载器遇到安装包安装的目录会拒绝执行
- [docs/RELEASE-NOTES-v1.9.7.md](docs/RELEASE-NOTES-v1.9.7.md) — "丢帧后一秒抬笔"的规则抽成可测函数：边界被钉住（含从未写笔的会话不触发）
- [docs/RELEASE-NOTES-v1.9.6.md](docs/RELEASE-NOTES-v1.9.6.md) — 核对异步操作的失败反馈：两个 `async void` 都兜住了，并加测试防退化
- [docs/RELEASE-NOTES-v1.9.5.md](docs/RELEASE-NOTES-v1.9.5.md) — 「移除」按钮在未选中时改为禁用，消除"点了没反应"
- [docs/RELEASE-NOTES-v1.9.4.md](docs/RELEASE-NOTES-v1.9.4.md) — 迁移保存失败不再被吞掉；每个静默 catch 要么是清理、要么写明理由（有测试）
- [docs/RELEASE-NOTES-v1.9.3.md](docs/RELEASE-NOTES-v1.9.3.md) — 把"哪些失败该致命"写进代码注释，并用测试与反向验证守住
- [docs/RELEASE-NOTES-v1.9.2.md](docs/RELEASE-NOTES-v1.9.2.md) — 读线程里的可选钩子失败不再拖垮输入；"鼠标过滤没装"现在告诉用户笔仍可用、该怎么做
- [docs/RELEASE-NOTES-v1.9.1.md](docs/RELEASE-NOTES-v1.9.1.md) — 热键被别的程序占用时不再让整个输入失效，改为如实说明（schema 16）
- [docs/RELEASE-NOTES-v1.9.0.md](docs/RELEASE-NOTES-v1.9.0.md) — "10 项自检"与"29 项协议检查"也接进自动核对（后者靠实际跑探针）
- [docs/RELEASE-NOTES-v1.8.99.md](docs/RELEASE-NOTES-v1.8.99.md) — 四个文档硬数字与代码常量互相核对，附反向验证
- [docs/RELEASE-NOTES-v1.8.98.md](docs/RELEASE-NOTES-v1.8.98.md) — 没装驱动时报告会直说（`driver-missing`），干净机器不再"看起来没问题"
- [docs/RELEASE-NOTES-v1.8.97.md](docs/RELEASE-NOTES-v1.8.97.md) — 把四类厂商差异写成测试：单指计数 0、计数重复、扫描拆两份、slot 不从 0 开始
- [docs/RELEASE-NOTES-v1.8.96.md](docs/RELEASE-NOTES-v1.8.96.md) — 拔插自愈的规则抽出来可测，并让日志说出"还在重试"
- [docs/RELEASE-NOTES-v1.8.95.md](docs/RELEASE-NOTES-v1.8.95.md) — `B1`（锁屏）有了两段式取证脚本；没真锁屏时返回 INCONCLUSIVE 而不是 PASS
- [docs/RELEASE-NOTES-v1.8.94.md](docs/RELEASE-NOTES-v1.8.94.md) — 扫遍所有探针：没有第二个在编译 `src/` 之外的源码；诊断探针改为引用工程
- [docs/RELEASE-NOTES-v1.8.93.md](docs/RELEASE-NOTES-v1.8.93.md) — 发现探针一直在编译 **upstream** 的解码器而非产品那份；已改正并验证落点不变
- [docs/RELEASE-NOTES-v1.8.92.md](docs/RELEASE-NOTES-v1.8.92.md) — 给 `gate-unexplained` 加静态哨兵：每条抑制路径都必须有专属计数，附反向验证
- [docs/RELEASE-NOTES-v1.8.91.md](docs/RELEASE-NOTES-v1.8.91.md) — `B4`（多显示器）现在有一条可跑的脚本，单屏机器上会明确说"无法验证"
- [docs/RELEASE-NOTES-v1.8.90.md](docs/RELEASE-NOTES-v1.8.90.md) — 修掉工具表 15 行错位/空描述、补 `tools/README.md`、清掉 `VERIFY.md` 里过期的单测数
- [docs/RELEASE-NOTES-v1.8.89.md](docs/RELEASE-NOTES-v1.8.89.md) — 文档索引按"你是玩家 / 出问题的人 / 维护者 / 改代码的人"重排
- [docs/RELEASE-NOTES-v1.8.88.md](docs/RELEASE-NOTES-v1.8.88.md) — 清单开头新增"能确认什么 / 不能确认什么"，并加测试防止文档里混入西里尔字母
- [docs/RELEASE-NOTES-v1.8.87.md](docs/RELEASE-NOTES-v1.8.87.md) — 清单第 1 步改成"两种装法 + 版本号该怎么读"的表，并加测试盯住示例版本
- [docs/RELEASE-NOTES-v1.8.86.md](docs/RELEASE-NOTES-v1.8.86.md) — 把 8 条"未验证"逐条写清：缺什么条件、换机器怎么补、关掉后应看到什么
- [docs/RELEASE-NOTES-v1.8.85.md](docs/RELEASE-NOTES-v1.8.85.md) — 实测跨日日志修剪：13 个文件一次修剪到 5 个，先删最旧（B7 转实测）
- [docs/RELEASE-NOTES-v1.8.84.md](docs/RELEASE-NOTES-v1.8.84.md) — 触摸板被拔掉/禁用时，报告里现在有 `device-disappeared`（schema 12）
- [docs/RELEASE-NOTES-v1.8.83.md](docs/RELEASE-NOTES-v1.8.83.md) — 用修好的安装包实测卸载：自启项消失、程序移除、用户数据保留（B10 转为实测）
- [docs/RELEASE-NOTES-v1.8.82.md](docs/RELEASE-NOTES-v1.8.82.md) — 实测开机自启的注册表值；发现并修掉"卸载后自启项残留"的问题
- [docs/RELEASE-NOTES-v1.8.81.md](docs/RELEASE-NOTES-v1.8.81.md) — 实测"关闭窗口=收进托盘"，排查表写明怎么真正退出
- [docs/RELEASE-NOTES-v1.8.80.md](docs/RELEASE-NOTES-v1.8.80.md) — 三个命令行开关实测按文档工作；README 补上开关表
- [docs/RELEASE-NOTES-v1.8.79.md](docs/RELEASE-NOTES-v1.8.79.md) — 实测"连点两次图标"：第二个实例退出、已开窗口跳到前台
- [docs/RELEASE-NOTES-v1.8.78.md](docs/RELEASE-NOTES-v1.8.78.md) — 实测配置文件的五种中间态损坏：全部能启动，损坏内容保存在 `.bak`
- [docs/RELEASE-NOTES-v1.8.77.md](docs/RELEASE-NOTES-v1.8.77.md) — 报告的 34 个运行时字段全部写成文档：哪些是结论依据、哪些只是测量值
- [docs/RELEASE-NOTES-v1.8.76.md](docs/RELEASE-NOTES-v1.8.76.md) — 量清体积与内存构成；实测 R2R 更大且无收益，不采用
- [docs/RELEASE-NOTES-v1.8.75.md](docs/RELEASE-NOTES-v1.8.75.md) — 报告补上白名单内容、前台程序与显示器数
- [docs/RELEASE-NOTES-v1.8.74.md](docs/RELEASE-NOTES-v1.8.74.md) — 新增 `output-not-connected`：界面早就知道输出没连上，报告现在也知道了（schema 11）
- [docs/RELEASE-NOTES-v1.8.73.md](docs/RELEASE-NOTES-v1.8.73.md) — "没有找到触摸板"不再在退出时误报（要求枚举真的跑过），并修正清单三处
- [docs/RELEASE-NOTES-v1.8.72.md](docs/RELEASE-NOTES-v1.8.72.md) — 清单第 5 步改成"拿到结论 → 看三个字段 → 按 code 找动作"的表
- [docs/RELEASE-NOTES-v1.8.71.md](docs/RELEASE-NOTES-v1.8.71.md) — 清单第 4 步改成"应看到哪几行日志 / 没看到说明什么"的对照表
- [docs/RELEASE-NOTES-v1.8.70.md](docs/RELEASE-NOTES-v1.8.70.md) — 清单第 3 步改成"徽标 + 那句话 → 下一步动作"的分支表，并加测试保证按钮名真的存在
- [docs/RELEASE-NOTES-v1.8.69.md](docs/RELEASE-NOTES-v1.8.69.md) — 审遍 17 条结论的"触发计数器"，并加两个测试保证结论必须被记录
- [docs/RELEASE-NOTES-v1.8.68.md](docs/RELEASE-NOTES-v1.8.68.md) — 把两条"永远不可能触发"的诊断规则接上真实计数器
- [docs/RELEASE-NOTES-v1.8.67.md](docs/RELEASE-NOTES-v1.8.67.md) — 修"观察窗结论永不过期"、给 5 个无规则代码补规则、未知代码降为提示
- [docs/RELEASE-NOTES-v1.8.66.md](docs/RELEASE-NOTES-v1.8.66.md) — 修掉 10 处文档自相矛盾，并补上"报告字段速查"与真实首屏文案
- [docs/RELEASE-NOTES-v1.8.65.md](docs/RELEASE-NOTES-v1.8.65.md) — 新增 `docs/HISTORY.md`：按主题归并 64 个版本的"问题 → 修法 → 证据"
- [docs/RELEASE-NOTES-v1.8.64.md](docs/RELEASE-NOTES-v1.8.64.md) — 自动验收记录不再被当成孤儿文档（排除 `ACCEPTANCE-RC-*`）
- [docs/RELEASE-NOTES-v1.8.63.md](docs/RELEASE-NOTES-v1.8.63.md) — 新增 `tools\acceptance-run.ps1`：一条命令跑完清单第 2/4/5 步并生成验收记录
- [docs/RELEASE-NOTES-v1.8.62.md](docs/RELEASE-NOTES-v1.8.62.md) — 按 15 分钟清单完整跑一遍并留下原始结果（`docs/ACCEPTANCE-RC.md`）
- [docs/RELEASE-NOTES-v1.8.61.md](docs/RELEASE-NOTES-v1.8.61.md) — 报告不再隐式读进程级静态：注册/枚举改为显式快照入参
- [docs/RELEASE-NOTES-v1.8.60.md](docs/RELEASE-NOTES-v1.8.60.md) — 尾部：三个新文件的 `using` 从共用 25 行裁到 16/11/3，映射与设置不再依赖 WPF
- [docs/RELEASE-NOTES-v1.8.59.md](docs/RELEASE-NOTES-v1.8.59.md) — 报告自洽检查原本读的键名与真实报告不符（会误判）；已补齐字段并改读真实键
- [docs/RELEASE-NOTES-v1.8.58.md](docs/RELEASE-NOTES-v1.8.58.md) — 修评审指出的 1 处硬回归（漂移门禁读错文件）与 8 处文档事实错误
- [docs/RELEASE-NOTES-v1.8.57.md](docs/RELEASE-NOTES-v1.8.57.md) — 把 660 行附属类型从 `MainWindow` 搬进三个新文件（4550 → 3887 行），行为不变
- [docs/RELEASE-NOTES-v1.8.56.md](docs/RELEASE-NOTES-v1.8.56.md) — 15 分钟清单新增"某项失败去哪查"对照表
- [docs/RELEASE-NOTES-v1.8.55.md](docs/RELEASE-NOTES-v1.8.55.md) — 自检增至 10 项：数字漂移与文档链接成为默认阶段
- [docs/RELEASE-NOTES-v1.8.54.md](docs/RELEASE-NOTES-v1.8.54.md) — 新增文档链接检查（221 条全有效、0 孤儿）并修掉一个没人引用的文档
- [docs/RELEASE-NOTES-v1.8.53.md](docs/RELEASE-NOTES-v1.8.53.md) — 新增"文档数字漂移"检查（schema / 单测数），附反向测试
- [docs/RELEASE-NOTES-v1.8.52.md](docs/RELEASE-NOTES-v1.8.52.md) — 证据清单 A 栏 24 条逐条复核，更正测试数与每帧成本两处
- [docs/RELEASE-NOTES-v1.8.51.md](docs/RELEASE-NOTES-v1.8.51.md) — `QUICK-VERIFY` 的工具清单按用途分成六类，并核对了"文档提到的脚本都存在、磁盘上的脚本都有说明"
- [docs/RELEASE-NOTES-v1.8.50.md](docs/RELEASE-NOTES-v1.8.50.md) — 挂载中强杀不留幽灵虚拟设备（实测 1→0），重启后自动重挂
- [docs/RELEASE-NOTES-v1.8.49.md](docs/RELEASE-NOTES-v1.8.49.md) — 覆盖安装 0 残留、卸载不动用户数据（两项实测）
- [docs/RELEASE-NOTES-v1.8.48.md](docs/RELEASE-NOTES-v1.8.48.md) — 升级路径实测：旧配置被正确翻译并保留备份；损坏配置不影响启动
- [docs/RELEASE-NOTES-v1.8.47.md](docs/RELEASE-NOTES-v1.8.47.md) — 观察窗发现问题后，首屏按钮变成「复制这段结论」而不是「重新扫描」
- [docs/RELEASE-NOTES-v1.8.46.md](docs/RELEASE-NOTES-v1.8.46.md) — 观察窗结论进入首屏徽标与报告（schema 9 新增 `diagnose` 段）
- [docs/RELEASE-NOTES-v1.8.45.md](docs/RELEASE-NOTES-v1.8.45.md) — 首屏新增状态徽标（正常/需注意/有问题），与报告 `status` 同源
- [docs/RELEASE-NOTES-v1.8.44.md](docs/RELEASE-NOTES-v1.8.44.md) — 报告升到 schema 8：顶层 `status` + `counts`，一眼可见"正常/需注意/有问题"
- [docs/RELEASE-NOTES-v1.8.43.md](docs/RELEASE-NOTES-v1.8.43.md) — 紧急暂停只在真正抑制输出时才报；6 种组合矩阵 + 真实热键实测
- [docs/RELEASE-NOTES-v1.8.42.md](docs/RELEASE-NOTES-v1.8.42.md) — 组合矩阵纳入"测试会话"（6 种）；钉住"不把用户的选择说成故障"
- [docs/RELEASE-NOTES-v1.8.41.md](docs/RELEASE-NOTES-v1.8.41.md) — 组合矩阵单测抓出"未激活"文案写死白名单；改为按模式分支，始终关闭时首屏保持安静
- [docs/RELEASE-NOTES-v1.8.40.md](docs/RELEASE-NOTES-v1.8.40.md) — 区域/反转/旋转四组组合的落点核对（期望值独立计算），并加入单测
- [docs/RELEASE-NOTES-v1.8.39.md](docs/RELEASE-NOTES-v1.8.39.md) — 两个 `async void` 安装处理器加护栏；新增源码卫生测试（可空委托、async void）并附反向验证
- [docs/RELEASE-NOTES-v1.8.38.md](docs/RELEASE-NOTES-v1.8.38.md) — 修端口冲突时的 NullReferenceException（应为 10048）；降级链路四处一致并附实测
- [docs/RELEASE-NOTES-v1.8.37.md](docs/RELEASE-NOTES-v1.8.37.md) — 报告升到 schema 7：`runtime.effectiveBackend` 说明实际生效的后端，并新增 `backend-fallback` 结论
- [docs/RELEASE-NOTES-v1.8.36.md](docs/RELEASE-NOTES-v1.8.36.md) — 修"术语解释落进代码块"；直接回答"要不要装驱动"；补"借用型号标识不等于绕过反作弊"
- [docs/RELEASE-NOTES-v1.8.35.md](docs/RELEASE-NOTES-v1.8.35.md) — 「从源码构建」移到文末；绝对坐标 / OTD / USB-IP 在首次出现处加了白话解释
- [docs/RELEASE-NOTES-v1.8.34.md](docs/RELEASE-NOTES-v1.8.34.md) — 修 README 事实错误（VMulti 也要装驱动）、补许可与设备范围、把已知边界提到前面
- [docs/RELEASE-NOTES-v1.8.33.md](docs/RELEASE-NOTES-v1.8.33.md) — 修"临时失败永久改掉后端选择"；README 版本行不再漂移（新增单测）
- [docs/RELEASE-NOTES-v1.8.32.md](docs/RELEASE-NOTES-v1.8.32.md) — 新增 `docs/TIMINGS.md`：把激活/挂载/切换/每帧成本集中成基线表，附异常判读
- [docs/RELEASE-NOTES-v1.8.31.md](docs/RELEASE-NOTES-v1.8.31.md) — 切换后端的中断实测：切到数位板 0.37s（挂载成本），切回虚拟笔 0.05s
- [docs/RELEASE-NOTES-v1.8.30.md](docs/RELEASE-NOTES-v1.8.30.md) — 游戏运行中的每帧成本实测：p95 22.2µs，仍有 360 倍余量
- [docs/RELEASE-NOTES-v1.8.29.md](docs/RELEASE-NOTES-v1.8.29.md) — `frame-pipeline rate` 量出每帧成本 p95=16.6µs，是 125Hz 报告间隔的 482 倍余量
- [docs/RELEASE-NOTES-v1.8.28.md](docs/RELEASE-NOTES-v1.8.28.md) — 报告自洽规则搬进 C# 并纳入 `dotnet test`（154 例）；脚本只是薄包装
- [docs/RELEASE-NOTES-v1.8.27.md](docs/RELEASE-NOTES-v1.8.27.md) — 新增"报告自洽检查"：每条结论 vs 它声称的数据；附反向测试证明它会报错
- [docs/RELEASE-NOTES-v1.8.26.md](docs/RELEASE-NOTES-v1.8.26.md) — 报告升到 schema 6：过滤明细进 `runtime`，新增 `gate-unexplained` 自检规则
- [docs/RELEASE-NOTES-v1.8.25.md](docs/RELEASE-NOTES-v1.8.25.md) — 鼠标过滤按理由计数并写进日志：能看出每次拦截是否正当
- [docs/RELEASE-NOTES-v1.8.24.md](docs/RELEASE-NOTES-v1.8.24.md) — "首屏那句话必定是报告里的一条"从隐含约束变成 3 个单测守卫的 `TopForHint`
- [docs/RELEASE-NOTES-v1.8.23.md](docs/RELEASE-NOTES-v1.8.23.md) — 核对摘要与报告发现两处不一致：版本串与 `settings` 段键名；报告升到 schema 5，新增核对脚本
- [docs/RELEASE-NOTES-v1.8.22.md](docs/RELEASE-NOTES-v1.8.22.md) — 观察窗新增「复制这段结论」：五行自我诊断可直接贴进 issue（不含路径与坐标）
- [docs/RELEASE-NOTES-v1.8.21.md](docs/RELEASE-NOTES-v1.8.21.md) — 观察窗记录逐帧形状与报告长度，日志即可区分"没上报""帧无触点""链路正常"
- [docs/RELEASE-NOTES-v1.8.20.md](docs/RELEASE-NOTES-v1.8.20.md) — 首屏新增「我摸了，但没反应」：30 秒观察窗直接区分"没上报触点"与"问题在游戏侧"
- [docs/RELEASE-NOTES-v1.8.19.md](docs/RELEASE-NOTES-v1.8.19.md) — 新增 `docs/QUICK-VERIFY.md`（新机器 15 分钟清单）；README 瘦身，维护者内容下沉
- [docs/RELEASE-NOTES-v1.8.18.md](docs/RELEASE-NOTES-v1.8.18.md) — 自检新增 `-IncludeLogRotation` / `-IncludeAppCycle` 两个可选阶段；A15 扩到 12 轮；测试脚本中断也会还原设置并关游戏
- [docs/RELEASE-NOTES-v1.8.17.md](docs/RELEASE-NOTES-v1.8.17.md) — 修日志轮转后残留 6 个文件；新增"应用自身反复挂载/卸载"与"日志轮转"两项实测
- [docs/RELEASE-NOTES-v1.8.16.md](docs/RELEASE-NOTES-v1.8.16.md) — 按评审重写证据清单：9 条判据表述收紧、日志上限移入"仅代码级"、单测更正为 138
- [docs/RELEASE-NOTES-v1.8.15.md](docs/RELEASE-NOTES-v1.8.15.md) — 新增 `docs/EVIDENCE.md`（实测/推断/撤回分开登记）；修掉空闲会话的三处首屏误报
- [docs/RELEASE-NOTES-v1.8.14.md](docs/RELEASE-NOTES-v1.8.14.md) — 激活/失活延迟成为常驻可观测项（日志 + 报告）；实测虚拟笔 50ms、数位板 692ms
- [docs/RELEASE-NOTES-v1.8.13.md](docs/RELEASE-NOTES-v1.8.13.md) — 端到端回归数据（激活 <0.7s）；修掉首屏提示先闪"还没发现触摸板"的问题
- [docs/RELEASE-NOTES-v1.8.12.md](docs/RELEASE-NOTES-v1.8.12.md) — 钩子线程卡住会上报、会话回调加兜底、UI 异常按签名限速；一条评审误报经核实不成立
- [docs/RELEASE-NOTES-v1.8.11.md](docs/RELEASE-NOTES-v1.8.11.md) — 修锁屏崩溃回归、读线程超时后的 use-after-free、数位板放弃后不兜底、拔插不自愈与统计定时器空转
- [docs/RELEASE-NOTES-v1.8.10.md](docs/RELEASE-NOTES-v1.8.10.md) — 挂载浸泡/会话循环/刷新泄漏三个可重跑脚本与实测数字；日志计数不再留空
- [docs/RELEASE-NOTES-v1.8.9.md](docs/RELEASE-NOTES-v1.8.9.md) — 发布样本受会话序号保护；首启提示按实际运行模式与白名单内容说话
- [docs/RELEASE-NOTES-v1.8.8.md](docs/RELEASE-NOTES-v1.8.8.md) — 修评审指出的 6 处代码风险（含 Windows 端口抢占、假抬手释放笔）与 10 条文档事实错误
- [docs/RELEASE-NOTES-v1.8.7.md](docs/RELEASE-NOTES-v1.8.7.md) — 产品自身的数位板后端实测挂载成功（日志为证）；端口重试收窄到真正该等的错误
- [docs/RELEASE-NOTES-v1.8.6.md](docs/RELEASE-NOTES-v1.8.6.md) — 自检扩到 8 项（含"OTD 是否认得虚拟数位板"）；修端口 TIME_WAIT 导致的下一次挂载失败
- [docs/RELEASE-NOTES-v1.8.5.md](docs/RELEASE-NOTES-v1.8.5.md) — 更正上一版：lazer 确实能识别虚拟数位板（附日志与可复现步骤）
- [docs/RELEASE-NOTES-v1.8.4.md](docs/RELEASE-NOTES-v1.8.4.md) — 查穿并更正：lazer 目前仍看不到虚拟数位板；探针新增 OTD 接受规则与打开路径检查（该结论已在 v1.8.5 撤回：当时设备并未真正挂载）
- [docs/RELEASE-NOTES-v1.8.3.md](docs/RELEASE-NOTES-v1.8.3.md) — 新探针 `tablet-visible`：验证虚拟数位板真的被 Windows 与游戏枚举到；自检扩到 7 项
- [docs/RELEASE-NOTES-v1.8.2.md](docs/RELEASE-NOTES-v1.8.2.md) — `tools\self-check.ps1` 一条命令跑完全部证据检查；启动时把环境摘要写进日志
- [docs/RELEASE-NOTES-v1.8.1.md](docs/RELEASE-NOTES-v1.8.1.md) — 检查清单不再写死"过滤已启用/测试不统计"；结论写入日志，只发日志也能定位
- [docs/RELEASE-NOTES-v1.8.0.md](docs/RELEASE-NOTES-v1.8.0.md) — 首启提示改用显式标记（不再被自动保存吃掉/重复），配置损坏直接显示在首屏
- [docs/RELEASE-NOTES-v1.7.3.md](docs/RELEASE-NOTES-v1.7.3.md) — 首屏结论不再在组合状态下误导：测试态/暂停/重扫/点击归属全部修正；首启提示按驱动状态说真话
- [docs/RELEASE-NOTES-v1.7.2.md](docs/RELEASE-NOTES-v1.7.2.md) — 修掉空闲时必然出现的"数位板未挂载"误报；证据类问题改为打开报告；拒绝原因取样改进
- [docs/RELEASE-NOTES-v1.7.1.md](docs/RELEASE-NOTES-v1.7.1.md) — 没装驱动也能一键开始安装；首次启动直接说明"已经准备好了"
- [docs/RELEASE-NOTES-v1.7.0.md](docs/RELEASE-NOTES-v1.7.0.md) — 首屏结论旁直接给修复按钮；端到端测试发现并修掉两个误报
- [docs/RELEASE-NOTES-v1.6.1.md](docs/RELEASE-NOTES-v1.6.1.md) — 结论常驻首屏：不能用时直接说明原因与下一步，与报告的 verdict 同源
- [docs/RELEASE-NOTES-v1.6.0.md](docs/RELEASE-NOTES-v1.6.0.md) — 诊断报告开头的自动结论（verdict）：软件自己指出卡在哪一步，12 个单测钉住判定
- [docs/RELEASE-NOTES-v1.5.1.md](docs/RELEASE-NOTES-v1.5.1.md) — 发布样本改为同帧同源、线程安全；指纹换成跨机器稳定的字段签名；单位与过期标记补齐
- [docs/RELEASE-NOTES-v1.5.0.md](docs/RELEASE-NOTES-v1.5.0.md) — 诊断报告 schema 4：描述符摘要与指纹、首条含触点报告、发布前最终像素样本、枚举时刻
- [docs/RELEASE-NOTES-v1.4.2.md](docs/RELEASE-NOTES-v1.4.2.md) — 修读线程退出崩溃、UI 无界冻结、预览尾部重绘失效；解码器再修 5 处；报告补"为什么没在采集"
- [docs/RELEASE-NOTES-v1.4.1.md](docs/RELEASE-NOTES-v1.4.1.md) — 游戏前台时彻底停止预览绘制；诊断报告记录自身 CPU/内存，可直接判断是否影响帧率
- [docs/RELEASE-NOTES-v1.4.0.md](docs/RELEASE-NOTES-v1.4.0.md) — 诊断报告 schema 3：注册返回码、被丢弃设备及理由、时间戳、原始坐标样本
- [docs/RELEASE-NOTES-v1.3.2.md](docs/RELEASE-NOTES-v1.3.2.md) — 触点解码改为"以在接触的槽位为准"；修 6 处卡顿/静默失效；诊断报告 schema 2
- [docs/RELEASE-NOTES-v1.3.1.md](docs/RELEASE-NOTES-v1.3.1.md) — 混合模式触摸板永远拼不出触点（新单测抓出）；解码器变成可测项目，单测 115
- [docs/RELEASE-NOTES-v1.3.0.md](docs/RELEASE-NOTES-v1.3.0.md) — 其他设备兼容性（触点解码两处假设）、诊断报告可远程定位、界面回归简单
- [docs/RELEASE-NOTES-v1.2.3.md](docs/RELEASE-NOTES-v1.2.3.md) — 热修：帧线程读 WPF 状态导致「输入读取异常」
- [docs/RELEASE-NOTES-v1.2.2.md](docs/RELEASE-NOTES-v1.2.2.md) — 诊断报告补上后端/选中设备/驱动状态；默认选择优先内建面板
- [docs/RELEASE-NOTES-v1.2.1.md](docs/RELEASE-NOTES-v1.2.1.md) — 多角度评审后的十项修复：钩子未启用、启动失败泄漏、停止顺序、后端互斥、UI 线程阻塞
- [docs/RELEASE-NOTES-v1.2.0.md](docs/RELEASE-NOTES-v1.2.0.md) — **安装版**：双击 Setup.exe 一路下一步，驱动作为可选任务一并装好
- [docs/RELEASE-NOTES-v1.1.4.md](docs/RELEASE-NOTES-v1.1.4.md) — 虚拟数位板成为默认后端；安装版顺带装驱动；缺驱动时页内一键安装
- [docs/RELEASE-NOTES-v1.1.3.md](docs/RELEASE-NOTES-v1.1.3.md) — 界面归一为四个页签、新增「一键配置」、首次运行自动配好
- [docs/RELEASE-NOTES-v1.1.2.md](docs/RELEASE-NOTES-v1.1.2.md) — 绝对笔与触摸板不再抢光标（强制过滤）、钩子去锁、预览不再每帧投递
- [docs/RELEASE-NOTES-v1.1.1.md](docs/RELEASE-NOTES-v1.1.1.md) — 驱动改为自动取 GitHub 最新版（解决 issue #1）、新增「检查更新」、双屏刷新与提示
- [docs/RELEASE-NOTES-v1.1.0.md](docs/RELEASE-NOTES-v1.1.0.md) — **第一个稳定版**：失活不再冻结界面，附稳定版证据矩阵
- [docs/RELEASE-NOTES-v1.0.14.md](docs/RELEASE-NOTES-v1.0.14.md) — 修「输出范围」与虚拟数位板同时使用时的过滤坐标不一致
- [docs/RELEASE-NOTES-v1.0.13.md](docs/RELEASE-NOTES-v1.0.13.md) — `--trace-reports`、手势回放探针、上游机制笔记
- [docs/RELEASE-NOTES-v1.0.12.md](docs/RELEASE-NOTES-v1.0.12.md) — 空闲不再每 250ms 重绘：GC 对象停止增长、内存持平
- [docs/RELEASE-NOTES-v1.0.11.md](docs/RELEASE-NOTES-v1.0.11.md) — 触点测试独立开关、设备页左右分栏+智能检查、对齐预设、多屏输出范围
- [docs/RELEASE-NOTES-v1.0.10.md](docs/RELEASE-NOTES-v1.0.10.md) — 改为不压缩单文件：多 1.5MB 下载，换回 80MB 内存
- [docs/RELEASE-NOTES-v1.0.9.md](docs/RELEASE-NOTES-v1.0.9.md) — 延迟统计：把"输出写入有多快"测成数字
- [docs/RELEASE-NOTES-v1.0.8.md](docs/RELEASE-NOTES-v1.0.8.md) — 异步启动与用户操作的竞态（会话代数校验）
- 更早的发布说明：`docs/RELEASE-NOTES-v1.0.0.md` … `v1.0.7.md`
