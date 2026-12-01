# Touchpad2Tablet v1.0.2

补丁版。v1.0.1 发布后又对**补丁本身**做了一次审查，下面是审出来并已修掉的问题。全部是行为修复，
没有新功能。

## 会直接导致崩溃或死循环的

**锁屏/休眠回调跑在错误的线程上（会崩）。**
`SystemEvents.SessionSwitch` / `PowerModeChanged` 的委托在 SystemEvents 自己的监听线程上触发，而
我的处理函数里直接调用了 `StopCapture()` / `UpdateActivationStatus()`——它们会写 UI 控件。结果是锁屏
或恢复时可能抛 `InvalidOperationException` 直接杀进程。现在两个回调都先 `Dispatcher.BeginInvoke`，
再在 UI 线程执行；另外加了 `DispatcherUnhandledException` / `AppDomain.UnhandledException` 兜底：
记录日志并让进程活着，而不是让笔留在系统里。

**外部卸载后的重挂载可能变成死循环。**
`IsRunning` 现在要求客户端 socket 仍在，但如果系统里残留一个"存在但没连上"的设备节点，每一轮都会
"停采集 → 1 秒后重挂载"，日志刷屏且每轮都会走一次可能阻塞的 `usbip detach`。现在有明确的尝试上限
（3 次）和递增退避（2/4/6 秒），超过上限就停在"未挂载"，等下一次激活状态变化再试。

**笔输出线程的空引用。**
`Receiver_Frame` 里读了两次 `IsRunning`，如果 socket 在两次读取之间断开，就会走进 `output!` 并解引用
空的 `_vmultiOutput`，触发 `HandleVMultiOutputFailure` 把 VMulti 标记成"需要重连"，之后整段会话只剩
预览。现在只读一次状态、用快照决定分支。

## 行为一致性

**`usbip` 调用不会再卡死或吞掉输出。**
超时后杀进程，再给读取任务最多 1 秒宽限，只取已完成的部分（子进程的子进程占着管道也不会永久阻塞）；
超过 800ms 会记一行日志，方便定位"界面卡了一下"是不是它。

**恢复成功后不再显示"启动失败"。**
`_receiverStartFailed` 以前只在状态变化时清，成功启动后仍留着；之后任何一次停止都会把状态显示成
"启动失败"。现在成功启动即清除。

**模式文案与行为一致。**
配置文件里写成 `whitelist` 时服务是工作的，但界面模式行显示"未知模式"（switch 区分大小写）。现在统一
走 `ActivationPolicy.Normalize`。

**去掉重复的字段与残留的空 `ItemGroup`**，避免两套"前台是不是自己"的标志互相漂移。

## 验证

| 项 | 结果 |
|---|---|
| 单元测试 | 76/76 |
| 构建 | 本机 Release + GitHub Actions（windows-latest）均通过 |
| 外部卸载 → 自动重挂载（含上限与退避） | 之前已实测；上限逻辑为本次新增 |
| 锁屏/休眠 | 代码 + 崩溃兜底，**未实机验证**（需要人解锁，未在无人值守时段执行） |

## 校验值

发布包的 SHA-256 写在 GitHub 发布页正文末尾（打包后才算得出，不写进包内文档）。
