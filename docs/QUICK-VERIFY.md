# 拿到一台新机器：15 分钟清单

这份清单是给**维护者/协作者**的。玩家不需要它：安装完打开就能用，出问题看首屏结论即可。

---

## 0. 前置（2 分钟）

- Windows 10/11 x64；
- 如果要用「虚拟数位板」（lazer 的 Tablet 设置），需要一个已签名的 USB/IP 客户端驱动——安装程序里的可选任务会处理，需要一次管理员授权；
- 不需要管理员权限即可安装软件本体（装到 `%LOCALAPPDATA%\Programs\Touchpad2Tablet`）。

## 1. 安装并确认版本（2 分钟）

```powershell
# 推荐：从 Releases 下载 setup.exe 安装
# 免安装：解压 zip 后直接运行 Touchpad2Tablet.exe

# 确认装的是哪一版
(Get-Item "$env:LOCALAPPDATA\Programs\Touchpad2Tablet\Touchpad2Tablet.exe").VersionInfo.FileVersion
```

## 2. 跑一条命令自检（3 分钟）

在**源码树**里（需要它来构建探针）：

```powershell
powershell -ExecutionPolicy Bypass -File tools\self-check.ps1
```

它会依次运行仓库里全部证据探针，并给出 PASS/FAIL 表：

| 检查 | 说明 |
|---|---|
| system information | 会话、DPI、虚拟桌面、已有的笔设备 |
| touchpad discovery | 枚举到的 HID 集合与其中的 Precision Touchpad |
| USB/IP self test | 虚拟数位板的 29 项请求/响应自检 |
| VMulti pen latency | 虚拟笔写入路径的延迟（p95） |
| absolute pipeline 8 points | 6 个坐标样本 + 2 项光标检查 |
| tablet press drag and lift | 按下→拖动→抬起后笔是否仍在范围内 |
| virtual tablet visible | 是否被 Windows 枚举为 HID 数字化仪、并出现在 Raw Input 列表里 |
| OpenTabletDriver sees tablet | 用 OTD 真正使用的 HidSharpCore 枚举，确认 lazer 那条链路能认到设备 |

可选阶段（会改变机器状态，默认不跑）：

```powershell
powershell -ExecutionPolicy Bypass -File tools\self-check.ps1 -IncludeLogRotation
powershell -ExecutionPolicy Bypass -File tools\self-check.ps1 -IncludeAppCycle
```

`-SkipDevices` 可跳过需要虚拟设备的项。全部通过时退出码为 0，否则为 1 并提示日志目录。

## 3. 打开软件，读首屏（2 分钟）

打开软件 → 看「开始」页：

- 正常：状态显示就绪，没有橙色提示；
- 有问题：会有一句具体结论 + 一个按钮（开启触点测试 / 重新扫描设备 / 安装驱动并切换 / 查看详细报告）。

## 4. 进游戏验证一次（5 分钟）

1. 打开 osu!（默认白名单已含 `osu!.exe` / `osu!lazer.exe` / `osu-lazer.exe`）；
2. 游戏获得焦点后，日志里应在 **1 秒内**出现 `capture start`；
3. 用触摸板在游戏里画一条线：应当连续、不抖、不中断；
4. 切回桌面：笔应立即释放（`capture stop`）。

日志位置：`%LOCALAPPDATA%\Touchpad2Tablet\logs\app-YYYYMMDD.log`
关键行：`environment:`（环境摘要）、`capture start` / `capture stop`、`activation latency: N ms`、`verdict …`。

## 5. 出问题时（2 分钟）

**最快的一条路**：首屏点「我摸了，但没反应」→ 30 秒后点「复制这段结论」→ 粘贴到 issue。
这段只有五行，包含版本、后端与模式、设备、观察窗实测（帧数/帧形状/报告长度）和结论，
**不含路径与坐标**。

**要完整数据**：「诊断」页 →「生成诊断报告」。报告开头就是自动结论（`verdict[]`），后面是完整原始数据。
把它和日志一起发出来，绝大多数问题不必再问第二轮。

---

## 附：其它工具

| 工具 | 用途 |
|---|---|
| `tools\OtdEnumProbe` | 用 OTD 真正使用的 HidSharpCore 枚举 HID 设备，并与 SetupAPI 对比——回答"设备在系统里，为什么 osu! 找不到" |
| `tools\soak-attach.ps1 [N]` | 连续挂载-卸载 N 次，检查是否留下进程或占用端口 |
| `tools\leak-check.ps1` | 反复刷新设备列表并比较句柄/内存 |
| `tools\session-cycle.ps1` | 反复开始/停止只读会话并比较句柄/内存 |
| `tools\app-cycle-test.ps1 -Cycles N` | 走应用自身的挂载/卸载路径（需要游戏），中断时也会还原设置并关闭游戏 |
| `tools\log-rotation-test.ps1` | 把日志填到 2MB，验证轮转与文件数上限 |
| `tools\crash-mount-test.ps1` | 挂载后强杀进程，确认没有留下幽灵虚拟设备 |
| `tools\upgrade-install-test.ps1` | 先装旧版再装当前版，比对安装目录文件清单（会两次覆盖安装） |
| `tools\uninstall-test.ps1` | 卸载后确认程序移除、配置与日志保留 |
| `tools\upgrade-path-test.ps1` | 拿一份旧版配置实跑迁移（会临时替换配置文件，结束时还原） |
| `tools\corrupt-profile-test.ps1` | 写入损坏配置，确认应用仍能启动并保留备份 |
| `tools\backend-switch-test.ps1` | 测量切换后端造成的中断（从日志时间戳读，避免界面操作误差） |
| `tools\rate-under-load.ps1` | 空闲 vs 游戏运行中对比每帧成本（会启动并关闭游戏） |
| `... frame-pipeline regions` | 四组"区域 / 反转 / 旋转"组合的落点核对（期望值独立计算） |
| `... frame-pipeline rate` | 计时扫描 2000 帧（真实描述符 + 生产解码/映射/写入），给出每帧成本与余量 |
| `tools\verify-verdict.ps1 -FromClipboard` | **交叉核对**：报告里每条结论是否与它自己声称的数据相符 |
| `tools\verify-verdict-negative.ps1` | 上面那个检查器的"反向测试"：故意改坏一个事实，确认它会报错 |

**为什么需要交叉核对**：诊断报告既给结论（`verdict[]`）又给数据（`runtime` / `touchpads`）。
若两者矛盾，整份报告都不可信。规则表在**产品代码里**（`Touchpad2Tablet.Core.Diagnostics.ReportSelfCheck`），
`dotnet test` 一直在跑它；`verify-verdict.ps1` 只是交互包装（内部调用
`Touchpad2Tablet.Diagnostics.exe verify-verdict <report.json>`），所以只有一份规则。每条结论与它依赖的字段比对——
例如 `not-activated` 必须伴随 `capturing=false`、`never-in-contact` 必须伴随
`framesDecoded > 0 且 framesWithNoContacts == framesDecoded`。

如果反馈是"慢"而不是"不动"，先对照 [TIMINGS.md](TIMINGS.md) 的基线再判断是否异常。

结论的证据等级（实测 / 仅代码级 / 已撤回）见 [EVIDENCE.md](EVIDENCE.md)；
锁屏、拔插、多屏等**未人工确认**的条目见 [PROJECT-STATUS.md](PROJECT-STATUS.md)。
