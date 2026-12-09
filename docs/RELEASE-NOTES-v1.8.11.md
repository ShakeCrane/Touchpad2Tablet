# Touchpad2Tablet v1.8.11

两份子代理评审（长时运行 / 异常恢复）共 16 条，这一版把**会导致崩溃或卡死的 4 条**与**长期运行的 3 条**修掉。

## 一、最重要的一条：锁屏/休眠会崩（回归）

`SystemEvents.SessionSwitch` 与 `PowerModeChanged` 在**工作线程**上触发，而处理函数直接调用 `StopCapture()`、
写 `InputPreviewText`——跨线程碰 WPF 会抛 `InvalidOperationException`，进程直接终止。锁屏之后进程消失，
用户只会以为"软件自己退了"。（仓库 v1.0.2 的说明里写过这个修复，现码里丢了，属于回归。）

现在两个回调都先 `Dispatcher.BeginInvoke`，与早就正确的 `DisplaySettingsChanged` 保持一致。

## 二、潜在崩溃：读线程超时后释放描述符

`RefreshDevices()` 会 `device.Dispose()` 释放非托管描述符，而 `StopCapture()` 只是 `Join(2000)`——超时后读线程
仍然活着，还会拿已释放的描述符调 `HidP_*`（use-after-free，一次就够崩）。
现在只有**上次停止确认干净**时才释放；否则按日志记录一次并跳过（宁可泄漏几个描述符）。

## 三、异常恢复

| 场景 | 旧行为 | 现在 |
|---|---|---|
| 虚拟数位板重挂 3 次仍失败 | **彻底停采集、不兜底**，只有改模式/后端才能恢复 | 回退到免驱动的虚拟笔，并在 **60 秒**后自动重试数位板；手动「刷新设备」也会清掉这个闩锁 |
| 触摸板被拔掉/禁用 | 必须人工点「刷新设备」；日志里**没有任何记录** | 每 2 秒静默重扫，同一个设备回来就自动重建会话；移除与恢复都写日志 |

## 四、长时运行

- `_statsTimer` 以前在停止采集后**继续每 2 秒 tick**（跑分析器、分配对象）；现在随会话停止；
- `AppLog` 的目录不再每条都解析（原来一行日志要调两次 `Environment.GetFolderPath`）；
- 日志文件数改为**每天修剪一次**——以前只有单文件超过 2MB 才修剪，每天只开十几分钟的用户永远到不了阈值。

## 五、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 137/137 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 会话循环 | 8 次开始/停止：句柄 +17（≈2/次，阈值 8/次） |
| 日志 | `capture stop: … gateSuppressed=n/a gatePassed=n/a gatePromoted=n/a` |

## 六、评审确认无问题的部分

定时器全部是单实例、没有"每会话新建且不停止"；`MainWindow` 的集合全部有界；
`TouchpadDiscovery.Rejected` 有 24 条上限且每次枚举重置；`HidDeviceConnection`/`VMultiPenOutput`/`UsbIpServer`
的释放路径对称；`_captureStopping` 不会卡在"停止中"。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
