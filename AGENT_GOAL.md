# Touchpad2Tablet — 完整首版工程执行指令
日期：2026-11-30。此文件是目标模式 Agent 的执行规范，而非建议清单。先读完，再自主执行；每个阶段以证据为准，不要反复请求用户确认常规操作。

## 0. 唯一最终目标与边界
开发一款独立的 Windows 10/11 x64 软件 Touchpad2Tablet，把用户真实的 Precision Touchpad 手指位置转换成低延迟绝对坐标数位板输入。以 osu! stable 和 osu! lazer 为第一优先级，均须支持窗口、无边框和独占全屏（以各客户端实际提供的模式为准）。游戏能接受真实笔/数位板输入；lazer 内置数位板面积、偏移、旋转等设置应能作用于虚拟设备，stable 按其实际支持的绝对输入设置工作。不得用相对鼠标模拟、移动系统光标、仅 Windows Ink 演示、关闭游戏 Raw Input、强迫窗口化、修改客户端、注入进程、绕过反作弊来冒充目标完成。只传递真人输入，不读取谱面或自动游玩；测试仅本地菜单/离线练习，不提交自动化成绩。
四模式：总开、白名单、黑名单、总关；默认 osu! 白名单，允许自定义，可靠退出和紧急暂停。非激活时原生触摸板与物理鼠标、外接板行为不受影响。单指定位、抬手/多指/断开/退出释放，支持位置与笔尖点击的独立配置（建议默认允许仅移动不点击，适配键盘打击）。压感若无硬件来源就标明无真实压感。可配置映射区域和轴方向，但不能与游戏内部映射重复缩放。托盘、开机启动、日志诊断、独立安装/卸载和安全回滚要完整；不开启未被用户选择的驱动替换。
用户授权使用一直开机的 HONOR MagicBook Pro 16 笔记本作为实验机，可自主修改项目、构建、部署并执行可逆的系统测试；原厂触摸板和高漫外接数位板均要保留兼容性。不得关闭 Secure Boot、HVCI/内存完整性、签名验证、驱动阻止列表；不要测试签名模式或在实体机强行加载未签名内核驱动。不要卸载整套厂商驱动或误删硬件设备。需要重启/管理员交互/真实触点时，先完成其他工作，只在确实需要物理操作时告诉用户具体最短动作。不要远程强制重启或退出有未保存内容的程序。
发布原则：复杂环境通过是很好的压力测试，但不证明全部硬件兼容；目标支持符合标准的 PTP，非标准设备清楚报告限制。一个软件入口，依赖内置或由软件校验后管理；不需要另装完整 OTD 应用，不依赖本机路径、特定型号、已有 Gaomon 驱动。保持现有界面和功能，除非实证要求重构。

## 1. 先接管现场，不从头做
- 仓库 D:\Project\Touchpad2Tablet，远端 https://github.com/ShakeCrane/Touchpad2Tablet；工作在笔记本 Windows 交互用户会话。执行 git status --short --branch、git log -8 --oneline、git remote -v、git submodule status、dotnet --info；阅读已有 AGENTS.md（若有）、README.md、THIRD-PARTY-NOTICES.md、工作流、项目源码和子模块。保护其他未跟踪文件（此前有 assets/）与用户修改，不 reset --hard，不清理未知文件。
- 先前已知本地提交 f3a392e、e917358、cfb5ba4、6420048；6420048 增加 250ms 前台状态校验并重新读取前台。此前本地领先远端，别直接从远端旧版本覆盖。实际 HEAD/文件以现场为准。
- 部署 D:\Project\Touchpad2Tablet\publish\win-x64\Touchpad2Tablet.exe；用户配置 %LOCALAPPDATA%\Touchpad2Tablet\settings.json；已留下 pre-* 备份。此前最新版为 0.2.1 候选，未完成游戏内验收，不是正式版。上一轮发布后 PID 8576 曾正常运行，不能假定目前仍在。
- 已知物理触摸板 Goodix TOPS010、曾见 VID/PID 27C6:0F9A，原生 input.inf / hidi2c.inf；用户重装过系统并重装原厂驱动才恢复。此前原生设备问题码 0 不等于真实输入正常。设备实例号/INF 编号/路径随机器变化，绝不能硬编码。
- 既有 Gaomon/HUION 与 Pentablet VMulti 曾共用 vmulti 服务和 vmulti.sys，曾见 oem74.inf、oem72.inf；核实安装日志时间，不能把旧日志当作新覆盖。当前根节点、驱动文件和已加载服务必须重新取证。历史曾读到 65/65 与 33/65 两类集合；此前代码从前者改后者，但不能凭长度和 Col04/Col05 判定正确性。过去的“已连接”和虚拟报告 WriteFile 成功都不足以说明报告被消费。
- 用户实际失败反馈：AlwaysOn 时桌面光标冻住；进入 osu! 后仍像原生触摸板，移动与灵敏度跟鼠标设置，不像笔。两客户端均须解决。上轮远程脚本 GetForegroundWindow 返回零/Idle，可能是锁屏、非交互桌面、会话隔离或焦点问题，尚无证据表明独占全屏就是根因。
- 当前结构 WPF .NET 10 + tray、Raw Input PTP 采集（third_party/OTD-TouchPad-Support 子模块）、HidSharp、VMultiOutputDevice、VMultiDriverManager、ForegroundApplication / Monitor、MainWindow。读全代码，重点检查 StartBackgroundCapture、Receiver_Frame、StopCapture、HandleVMultiOutputFailure、SettingsStore、LoadSettings、TouchpadControl 及低级鼠标钩子。不要认为现有架构必然正确。

## 2. 阶段 A：安全基线、交互会话与证据（先做，不改驱动）
1. 确认当前账户、SessionId、活动控制台会话、锁屏/输入桌面状态、应用和两款游戏的实际路径及版本；用 query user、Get-Process、WTSGetActiveConsoleSessionId、OpenInputDesktop 等交叉检查。测试程序要在同一个登录用户交互桌面运行。GetForegroundWindow==0 是无有效测量，不是成功切换；不要通过模拟 Alt、持续抢焦点或解除锁屏规避。远程截图黑屏不证明输入失败；优先日志、窗口句柄及公开 API。
2. 停止本项目实例（仅匹配实际 exe 路径），备份本项目配置并临时设 AlwaysOff，核实无低级钩子残留。查 HKCU/HKLM Run 与本项目自启，避免多个版本同起。用户选择的常规自启动在最终验收后恢复，测试阶段保持安全关闭。
3. 用 Get-PnpDevice、Get-PnpDeviceProperty、pnputil /enum-devices /instanceid ... /drivers、pnputil /enum-drivers、SetupAPI.dev.log、Kernel-PnP、CodeIntegrity 核实触摸板物理父子设备、上下层过滤器、每个虚拟根节点、INF、Provider、Service、驱动签名/哈希和驱动仓库对应关系。只收集必要字段，不扫描无关隐私文件。若确需更换本项目虚拟设备，先 pnputil /export-driver 指定包到临时恢复目录、记下实例ID和哈希；不碰物理触摸板或其他厂商设备。不能只从服务 DisplayName 推断已加载文件版本。
4. 建独立诊断探针（纳入 tests 或 tools，具有超时和清理逻辑），注册 Raw Input 触摸板页 0x0D usage 0x05，记录时间戳、设备身份、触点 ID、数量、X/Y、tip/置信字段与归一化值；测试实际移动、边角、抬手、多指。读取 HID descriptor 与逻辑/物理范围，解析多报告帧并验证真实硬件。无需持续记录坐标，只在诊断模式启用并限量。先证明原生输入可用，再逐层开启输出；若当前无人触摸，记录为未测，不能以合成报告代替真人触点。

## 3. 阶段 B：研究 osu! 两条输入链，确定设备契约
禁止盲目猜测或反复改白名单。先查 installed client 对应版本（不要默认 master 与本地一致），在 README 或 docs 的持久技术决策章节记录版本、源码链接、关键函数、证据及结论。
- stable 是闭源客户端，没有可供完整审计的官方 stable 源码。查 https://github.com/ppy/osu-wiki 和 https://osu.ppy.sh/wiki/en/Client/Options 的 Raw Input/绝对输入文档，以本机真实行为测试确认其鼠标/笔处理；不反编译或篡改游戏。区分 raw mouse absolute、relative 与系统 pen 事件，分别记录效果，不假设所有路径等价。
- lazer 源码 https://github.com/ppy/osu；framework https://github.com/ppy/osu-framework。必读 osu.Game/Overlays/Settings/Sections/Input/TabletSettings.cs；framework 的 osu.Framework/Input/Handlers/Tablet/{OpenTabletDriverHandler,TabletDriver,AbsoluteTabletMode,ITabletHandler}.cs、Input/Handlers/Pen/PenHandler.cs、鼠标处理器、SDL3Window 的全屏/相对鼠标/pen 路径。查本机 osu 日志（路径按安装版本确认）、输入设置和窗口模式。已读源码确认 TabletSettings 绑定 ITabletHandler 的 AreaSize/AreaOffset/Rotation/PressureThreshold；OTD handler 依赖设备配置、报告解析器、InputDeviceTree，而 SDL pen handler 是另一条链。普通 Windows Pen 不保证出现在内置数位板设置中。
- 查 https://github.com/OpenTabletDriver/OpenTabletDriver 对应内置版本的配置表、VID/PID、InputReportLength、ReportParser、初始化 FeatureReport、设备接口打开权限、Digitizer 物理尺寸和逻辑最大值、识别与多设备选择。查 https://github.com/saffroncarp1106/OTD-TouchPad-Support 及锁定子模块实现，确认是否已有可复用 PTP 处理方法。查 https://github.com/djpnewton/vmulti 的 inc/vmulticommon.h、sys、client/client.c 和实际使用的驱动分支，不拿不同版本协议混用。
- 关键验收：同一点在不同先前光标位置下落点相同；调整游戏内区域/偏移/灵敏度时按其真实数位板路径变化。lazer 的 OTD 设置须识别设备并消费绝对 ITabletReport。若普通 SDL pen 路径仅提供笔灵敏度而无数位板区域，属于不完整，不许宣布目标完成。
- 研究现有 OTD 是否存在已支持且合法可复用的虚拟数位板协议/配置。允许为自有虚拟设备向 OTD 上游贡献配置；禁止假冒任意真实厂商 VID/PID、伪造硬件身份或绕过反作弊/设备保护。若设备配置只能通过上游合并并随游戏更新分发，明确这是产品发布依赖，不能修改本机游戏配置或客户端来假装其他人也可用。实验性自有配置可仅在独立 OTD 测试 harness 验证解析，不能作为 stock lazer 验收。不得把“等待上游”变成停止其他实现的理由。

## 4. 阶段 C：架构决策（按以下顺序执行，不另起多套产品）
推荐核心流水线：PhysicalTouchpadSource → ContactFrameAssembler → CoordinateNormalizer → ActivationController → PenOutputBackend → OS/游戏。独立原生输入仲裁 NativeInputGate，由 ActivationController 控制。UI 只发配置与显示状态，不处理每帧。分层接口、可独立测试，现有实现满足时直接复用；不为抽象而抽象。
- 输入：标准 HID descriptor 动态解析，不用固定厂商 ID。采用归一化高精度坐标并保留原始尺寸；单指有效、明确接触切换、抬手及超时；多指释放，不把不同接触 ID 混接成一个笔。采集与输出线程不要等待 UI；有界队列只合并移动帧，按下/释放不可丢，避免积压、过多分配与日志 I/O。
- 输出先核验当前兼容 VMulti：根据实际设备 PnP 父级、真实 HID usage page/usage、报告 ID、输入/输出/feature 长度、descriptor 与签名包身份选通道；验证同一根设备的 pen collection 与 control collection，避免 Col 序号/单一长度判断。逐字节对照协议（外层 0x40、内层 ID/长度、flag、坐标端序、压力/tilt 以实测分支为准）。用独立接收器分别记录原始 HID 报告、WM_POINTER/实际消费者事件；测试多个已知坐标和完整释放。仅打开句柄、WriteFile 返回成功、GetPointerDevices=PT_PEN、鼠标移动都不是充分证据。多个 VMulti 根节点时按所有权、协议和可用性选择；若共享服务不一致或厂商进程竞争，明确拒绝接管，绝不再覆盖厂商驱动。
- 若已存在的 VMulti 能完整支持 stable 和 stock lazer，并且无冲突、可在干净机安装签名包，继续复用，避免重造驱动。否则将 VMulti 仅保留为经过验证的通用输出后端，不把它当唯一产品架构。主路线实现自有隔离虚拟 HID 数位板后端：调研微软 VHF/KMDF（https://learn.microsoft.com/en-us/windows-hardware/drivers/hid/virtual-hid-framework--vhf-），使用独立服务名、INF、二进制、设备接口 GUID、合法自有硬件身份及适当 report descriptor；可供系统笔和 OTD 读取的集合根据阶段 B 的消费者契约设计。用户态控制通道采用最小权限 ACL、长度/范围校验、唯一所有者、断开即释放、超时 watchdog；核实 Windows 支持与发行签名成本。禁止把改名后的原签名 INF/sys 当作签名仍有效。若正式签名/硬件身份/上游配置需外部权限，列出精确阻塞，完成独立源码、构建和可复用验证，不在实体机禁用安全策略强装。只有有证据满足完整契约的路线才能作为主发布路径。
- NativeInputGate：必须针对选中的物理触摸板，保留 USB 鼠标、其他数位板、键盘与虚拟笔。先研究 PTP 原生鼠标提升/Raw Input 路径；现有 WH_MOUSE_LL 钩子没有可靠的物理设备身份，单靠触点时间和 injected flag 可能吞掉真实虚拟笔或实体鼠标。不能把全局低级 hook 当作最终源隔离方案。先在不屏蔽原生输入时验证输出，再使用可逆、来源可验证的机制消除双路输入；RIDEV_NOLEGACY 只影响注册进程，不能假定可屏蔽其他游戏进程。如果需要源特异过滤驱动，须有正式签名、明确设备范围、fail-open 和卸载回滚；不禁用物理 HID 设备导致采集断开。无可靠来源隔离时保留原生输入并标明未达验收，不以全局吞鼠标冒充修复。
- 状态机 Off → Armed（规则匹配）→ Probing（采集和输出健康）→ Active（已验证链路、允许源仲裁）→ Fault（立即解除拦截并释放笔）→ Off/可控重连。正常时只接管选中源；无目标、前台不可读、屏幕锁定、切换用户、休眠、拔插、读写异常、超时、程序退出立即恢复原生。输出失败须在实际输入线程及时解除 gate，不只把错误排队到 UI。用 generation/cancellation 防止旧回调修改新会话；关闭时先解除原生输入拦截，再释放笔、取消读写、销毁句柄；有界等待，避免互锁。异常日志不可无限刷。紧急 Ctrl+Alt+F12 及托盘总关须可靠，进程崩溃不遗留全局屏蔽。
- 前台：保留 WinEvent hook + 250ms watchdog，但采样必须来自交互桌面；事件仅触发重新获取当前 HWND/PID。缓存 PID/path（处理 PID 复用）；使用进程名与完整路径分别匹配，路径规则不能降级匹配同名 exe；stable/lazer 实际常都叫 osu!.exe。焦点未知时安全暂停，不能自动将最后一次 osu 前台状态无限延长；全屏不是通过截图或窗口大小推断。验证锁屏、Alt+Tab、覆盖层、窗口重建、分辨率变化。不要把“游戏进程存在”当成“游戏前台”。避免每次轮询重新打开全部 HID/驱动。
- 配置：原子持久化、schema 迁移、默认安全白名单；区分初始化 UI 事件和用户操作，防止默认 AlwaysOn/自启意外回写；设置刷新和设备热插拔不应覆盖用户选择。输出与 UI 更新分离。游戏侧原生区域控制模式默认完整物理区域，仅在需要时才应用本软件映射；清楚说明两者叠加关系。

## 5. 阶段 D：验证顺序和工程实施
每轮只改一个可归因的组件，按下列顺序，失败先定位到具体层，修正后再进入下一层。优先利用已有代码与上游，不写一堆一次性脚本污染仓库。允许并行阅读源码和检查现状，驱动安装、游戏启动、部署等机器全局变更必须串行。
1. 单元测试：HID 描述符解析、归一化、映射四角/中心/反向、接触 ID 切换、抬手多指、报告黄金字节（按后端版本）、白黑名单路径与进程名、状态机、异常/超时/退出、配置迁移。先复现旧错误再修。dotnet test 或仓库已有框架；建立可运行回归用例，不用 mock 代替全部硬件。
2. 原生输入基线：软件退出、AlwaysOff、无输出、输出失败各态，物理触摸板仍正常；外接鼠标与高漫不被全局 hook 吞掉。检查真实手指位置和抬手。
3. 独立输出验证：诊断探针输入固定点，仅隔离测试窗口/离线应用内，不触发用户操作，不向在线游戏注入测试坐标。确认接收者类型及绝对坐标，不只看光标。至少两个不同点、重复同点、tip/release、真实输入。统计报告吞吐和延迟（采集时间→发送/接收时间，区别软件延迟与端到端显示延迟）。目标不引入人为平滑等待，实际数值据测量报告。
4. stable 端到端：逐一窗口/无边框/独占（支持时），Raw Input 按游戏正常设置，真实手指点到不同位置验证绝对定位，验证设置变化与退出恢复。菜单/离线练习，不自动游玩、不上传成绩；记录本机版本、模式、输入配置、消费者路径及实测结果。禁止“切回鼠标”“关闭 Raw Input”作为通过条件。
5. lazer 端到端：同上；特别核对内置 Tablet 设置实际识别设备、区域/偏移/旋转生效，区别 SDL pen handler 与 OTD tablet handler；有条件读取官方日志确认选择的设备与 handler。仅 Pen handler 移动成功不等于 OTD 识别。
6. 回归：游戏切换、Alt+Tab、启动/退出、运行模式切换、热插拔、错误注入、锁屏、重启恢复（需用户允许重启且时间合适）、多显示器/DPI、低延迟/长时间运行。验证无游戏时正常触摸板、高漫和实体鼠标可共存。若设备不在场，明确 pending。
7. 便携包测试：临时目录新配置（保留并恢复用户原文件，避免多进程竞争），确认没有硬编码源码路径/NuGet；干净 Windows 10/11 x64 或隔离 VM 可检验安装/卸载/签名/无既有厂商 VMulti 的流程，但不能用 VM 代替真实触摸板测试。不同 PTP 芯片/设备有条件扩展测试矩阵；不要虚构其他机器测试。
8. 完成一项记一项，区分代码完成、构建通过、模拟验证、硬件验证、客户端端到端验证。仅实际观察才算 PASS，缺失一律 NOT TESTED/BLOCKED，不准输出虚假“已经修好”。

## 6. 阶段 E：打包、安装、提交
- 每个有效修复做约定式提交，保留用户未提交修改。检查 git diff --check、dotnet build -c Release、dotnet test；CI 运行对应测试。保留第三方许可证与源码义务，不复制 GPL 代码进 MIT 项目而忽略许可证。
- 自包含 win-x64 发布（现有 dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true，核对项目原有参数），可搬移 exe/必要资源；驱动和签名包由同一产品管理，若合法可分发则随安装器，若必须下载则锁定来源/版本/SHA256、验证签名与架构、提供清晰异常和卸载。无管理员权限时仅安全诊断，不偷偷降级成鼠标。不要在普通软件中内置下载执行任意未校验驱动的能力。
- 构建到 staging，校验 hash，停止旧部署（只匹配本项目），保存设置与必要回滚材料，原子替换 publish/win-x64 并启动，检查进程、窗口、设置、单实例和故障恢复；失败立即回滚并重启旧安全版本。旧部署确认无须回滚后清理，保留唯一必要回滚版本；不删源码与未知文件。保持现有桌面快捷方式/自启动路径一致，开机自启由用户配置决定，未通过验收保持关闭。
- 用户希望快速实际迭代：完成可安全测试的阶段就本地更新并打开新版本，不要反复让用户手动解压、改配置或确认权限。不要每改一行都构建安装；按完整功能阶段批量验证。记录紧急恢复方式（托盘总关/退出，或结束本项目进程；必要时原驱动回滚）。
- 验收未齐时可生成 RC，不发正式 Release，不把现有分支强行 reset，不把用户机器日志/序列号/账号/私密信息推远端。提交代码与持久文档；仅在授权和实际通过发布条件后推送正式版本。移除过程性临时文件和重复报告，保留真正可复用的测试、技术决策和最终验收表。

## 7. 汇报和停止条件
目标模式不是聊天模式。自主研究→实现→测试→修复→部署循环，能做的直接做。遇到困难先查上游源码、Windows 官方文档、已有经验，再做最小对照实验；不要换一个降低目标的方案逃避。不要反复轮询同一结果、不要在不改变变量时重跑失败命令。对临时环境问题按证据修复。
每个有意义里程碑汇报：变更、证据、commit、实际运行路径、PASS/FAIL/NOT TESTED、下一步最短动作；最终报告说明支持边界和未验证项，尤其 stock stable/lazer、独占全屏、物理触摸板恢复与共存、正式签名、干净机。禁止承诺“所有电脑都能跑”而没有矩阵。
只有遇到确实必须由人完成的签名、管理员安全桌面、物理触点/设备插拔，或无法读取交互会话等外部依赖时，才提出一次具体请求；其余可继续的工作先完成。用户只需最终真实体验反馈，不承担架构决策和日常调试。任何未完成目标不可标为完成。
