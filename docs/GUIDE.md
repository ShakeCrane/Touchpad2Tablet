# Touchpad 2 Tablet · 使用手册

[返回首页与问题反馈](../README.md) · [English](GUIDE.en.md)

## 状态

| | |
|---|---|
| 版本 | **v1.28.1** LTS（安装程序 + 虚拟数位板后端；详见发布页） |
| 平台 | Windows 10 / 11 x64（Windows 11 26200 实测） |
| 运行方式 | 单文件自包含 exe，无需安装 .NET；日常使用不需要管理员权限 |
| 许可 | **MIT**，免费开源；第三方组件许可见 [THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md) |
| 设备范围 | 任意 **Windows Precision Touchpad**；实机只验证过 Goodix `27C6:0F9A` 一颗（其它厂商属"应当可用但未验证"） |
| 可选驱动 | 虚拟数位板后端需要已签名的 USB/IP 客户端驱动（见下） |
| 实测环境 | 3072×1920 @200% 屏幕、Goodix TOPS010 触摸板（27C6:0F9A）、osu!lazer 2026.1117.0、osu!stable 1.3.3.8 |

逐项验收结果（含 NOT TESTED 项与证据）见 [docs/ACCEPTANCE.md](ACCEPTANCE.md)。

## 已知边界

- **没有真实压感**：触摸板只提供坐标与接触状态，压力是数字常量（在 lazer 里可当"按下阈值"用，但不是笔压）。
- **倾斜恒为 0**，无笔侧键、无橡皮擦。
- **虚拟数位板使用"兼容性身份"**：stock lazer 只接受其内置 OTD 列表里的设备，因此借用已停产厂商 Waltop 的机型标识；产品字符串明确写为虚拟设备。详见 [docs/VIRTUAL-TABLET-IDENTITY.md](VIRTUAL-TABLET-IDENTITY.md)。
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

早期版本的截图留在 [docs/ui/README.md](ui/README.md) 里作历史对照；界面以你屏幕上的为准。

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

维护者与协作者请看 [docs/QUICK-VERIFY.md](QUICK-VERIFY.md) 的 **15 分钟清单**：
安装 → `tools\self-check.ps1` 一条命令自检 → 打开软件看首屏 → 进游戏验证一次 → 出问题生成报告。

普通用户不需要跑这些：打开软件看首屏结论，或到「诊断」页点检查与生成报告即可。

## 证据清单

哪些结论是**实测过**的、哪些只是**代码推断**、哪些已被**撤回**——见 [docs/EVIDENCE.md](EVIDENCE.md)。每条都附了可重跑的命令。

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
| `--probe` | 只做一次设备探测并把结果写成 `Reports\device-probe.json`（不打开窗口）后自己退出 | 用于本地排查，公开反馈请优先使用「提交问题」草稿 |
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

输入处理在本机完成，不读取谱面或游戏内存。下载驱动和打开 GitHub 草稿需要联网。详见 [docs/PRIVACY.md](PRIVACY.md)。

## 许可证与第三方

本项目 MIT（[LICENSE](../LICENSE)）。第三方组件、许可证与源码义务见 [THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md)：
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

构建完想做一次完整自我检查（10 项，含文档一致性；在没有交互桌面的机器上，「绝对管线」那一项会显示 SKIP 而不是 FAIL）：`tools\self-check.ps1`（见 [QUICK-VERIFY](QUICK-VERIFY.md) 第 2 步）。

想自己做安装包：`tools\build-installer.ps1` 会先 `dotnet publish` 到 `publish\win-x64`、搭好 `stage\`，再调用 Inno Setup 的 `ISCC.exe`（需要 `choco install innosetup`；`third_party` 的许可证文本要 `git submodule update --init --recursive` 才有）。

**注意**：仓库里没有 `.sln`；用上面的脚本或显式指定 `.csproj`，不要指望 `dotnet build` 在根目录直接可用。

## 文档（按你是谁排）

### 我是玩家

请从[首页](../README.md)开始。出问题时可直接提交反馈，也可先看[「排查」表](GUIDE.md#排查)（五个常见现象各一句话）。

### 我出问题了，想要一份能贴出去的证据

| 文档 | 用途 |
|---|---|
| [docs/QUICK-VERIFY.md](QUICK-VERIFY.md) | **15 分钟清单**：自检、读首屏、进游戏、出问题时怎么办（第 3 与第 5 步就是给你准备的） |
| [docs/PROJECT-STATUS.md](PROJECT-STATUS.md) | 报告的 34 个字段与 19 条结论各是什么意思（4.5 / 4.6 两节） |
| [docs/PRIVACY.md](PRIVACY.md) | 报告里有什么、没有什么 |

### 我是维护者 / 要接手这个项目

先看这份顺序，从"它现在是否可信"读起：

| 顺序 | 文档 | 为什么 |
|---|---|---|
| 1 | [docs/PROJECT-STATUS.md](PROJECT-STATUS.md) | 声称支持什么、实测过什么、明确不支持什么、还差什么 |
| 2 | [docs/EVIDENCE.md](EVIDENCE.md) | 每条结论的证据等级（实测 / 仅代码级 / 已撤回）＋ 复现命令 |
| 3 | [docs/VERIFY.md](VERIFY.md) | 自己复核每一条验收 |
| 4 | [docs/TIMINGS.md](TIMINGS.md) | 时序与体积基线，含"什么算异常" |
| 5 | [docs/HISTORY.md](HISTORY.md) | **为什么代码长这样**：按主题归并的"问题 → 修法"，含我踩过的坑 |

### 我要改代码

| 文档 | 用途 |
|---|---|
| [QUICK-VERIFY 第 2 步](QUICK-VERIFY.md) | 一条命令跑完 10 项自检（含文档一致性检查） |
| [`tools/`](../tools/README.md) | 40 多个验证脚本；按用途分六类，每类的作用与副作用在 [QUICK-VERIFY 附录](QUICK-VERIFY.md#附工具清单按用途分) |
| [docs/UPSTREAM-NOTES.md](UPSTREAM-NOTES.md) | 从 osu!framework 源码读到的上游行为 |
| [docs/VIRTUAL-PEN-PROTOCOL.md](VIRTUAL-PEN-PROTOCOL.md) · [docs/VIRTUAL-TABLET-IDENTITY.md](VIRTUAL-TABLET-IDENTITY.md) | 两条输出后端的协议与身份选择 |
| [docs/ACCEPTANCE.md](ACCEPTANCE.md) · [docs/ACCEPTANCE-RC.md](ACCEPTANCE-RC.md) | 逐项验收表；一次完整跑清单的原始记录 |
| [docs/research/](research/) | osu!lazer / stable 输入链与绝对笔注入的调研 |
| [docs/UI-DELEGATION-BRIEF.md](UI-DELEGATION-BRIEF.md) | （历史）界面设计约束：状态可见优先、深色 slate 配色 |

---


[历史版本](https://github.com/ShakeCrane/Touchpad2Tablet/releases)
