# Touchpad2Tablet v1.0.13

这一版**没有改变任何输入行为**，加的是"下次出问题能一次说清"的工具，以及把上游机制写成可查的笔记。

## 一、新增：`--trace-reports`

现场排障用。开启后应用会把**真正发出去的每条虚拟数位板报告**写进日志（限速 20 条/秒），
并在离开感应范围时单独记一条：

```powershell
& "$env:LOCALAPPDATA\Programs\Touchpad2Tablet\Touchpad2Tablet.exe" --trace-reports
Get-Content "$env:LOCALAPPDATA\Touchpad2Tablet\logs\app-*.log" -Tail 60
```

```
launched with --trace-reports: every pen report sent to the virtual tablet is logged
tablet report: x=8100 y=4900 tip=0 inRange=1
tablet report: out of range
```

判据：移动/抬手期间 `inRange` 必须始终为 1；只有停用或卸载设备时才应出现 `out of range`。
用法见 `docs/VERIFY.md` §3.8。

## 二、新增：`tablet-gesture` 手势回放探针

不需要游戏、不需要真实手指，直接看 HID 层：

```powershell
& $probe tablet-gesture
```

```
t+ 203ms x= 4000 y= 2200 inRange=1 tip=0 pressure=0     悬停
t+ 326ms x= 4000 y= 2200 inRange=1 tip=1 pressure=512   按下
t+ 451ms x= 8100 y= 4900 inRange=1 tip=1 pressure=512   拖动
t+ 578ms x= 8100 y= 4900 inRange=1 tip=0 pressure=0     抬手：停在原处、仍在范围内、无压力
PASS
```

它会因为"任何报告出现在 (0,0)"而失败——那正是历史上让准心跳走的形状。见 `docs/VERIFY.md` §3.7。

## 三、新增：`docs/UPSTREAM-NOTES.md`

把 osu!framework 的 `OpenTabletDriverHandler` 读明白后写下的六条事实，用来解释用户能看到的现象：

| 事实 | 影响 |
|---|---|
| `device = tablets.Any() ? tabletDriver?.InputDevices.First() : null;` | lazer **只用第一块数位板**，插着外接板时游戏里只认外接板 |
| `IsActive => tabletDriver != null` | **没有静默超时**，笔安静不会让游戏把光标交还鼠标（我们据此撤掉了多余的"心跳"） |
| `enqueueInput` 里 `if (!windowActive.Value) return;` | 游戏窗口失焦时笔与点击**整段丢弃** |
| 压力阈值 ±0.02 滞回 | 阈值设 0 时实际需要 `pressure > 0.04` |
| `AreaSize.Default = (digitizer.Width, digitizer.Height)` | 区域默认取设备整块尺寸，与我们的声明一致 |
| `setPressed` 仅状态变化时发输入 | 点击必须真正产生"未按下 → 按下"的边沿 |

另一条也已写入：`MouseState.Position` 是**持久状态**，只有新输入才会改变它——所以准心回弹必然来自
"某条新输入"，而不是框架自己还原。

## 四、文档

`docs/PROJECT-STATUS.md` 重新对齐到 v1.0.13：支持矩阵补上"输出范围（整个桌面 / 主屏 / 指定屏）"，
已实测清单补上触点测试、对齐预设、左右分栏智能检查、安全回退、抬手不回弹与锁屏休眠，
并把"锁屏"这一行按证据拆成"锁定态启动已验证 / 运行中→锁屏未实测"。

## 五、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 89/89 |
| `tablet-gesture` | PASS（四条报告，抬手停在拖动终点） |
| `--trace-reports` | 启动日志确认开关生效 |
| 构建 | 本机 Release + GitHub Actions |

## 校验值

发布包的 SHA-256 写在 GitHub 发布页正文末尾。
