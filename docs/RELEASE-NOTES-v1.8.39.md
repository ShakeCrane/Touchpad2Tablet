# Touchpad2Tablet v1.8.39

上一版修的是"可空委托被当方法调用"造成的空引用。这一版把**同类隐患扫了一遍**，并把能自动检查的变成测试。

## 一、审计结果

| 检查项 | 结果 |
|---|---|
| 可空委托声明 | 3 处：`TouchpadNative.Error`、`TouchpadNative.Frame`、`UsbIpServer.Trace` |
| 触发点 | **全部**已是 `?.Invoke`（修好后无遗漏） |
| `async void` | 2 处，都是安装流程的按钮处理器 |
| 阻塞等待 | 2 处 `GetAwaiter().GetResult()`（见下） |

## 二、修：两个 `async void` 安装处理器会让进程直接死

`InstallVMulti_Click`（下载并安装 VMulti 驱动）与 `InstallDriver_Click`（安装 USB/IP 驱动）都是 `async void`——
没有调用方能观察异常，**下载失败、UAC 取消、脚本报错**任一情况都可能把整个进程带走，而用户看到的只是"软件消失了"。

现在两处都包了 try/catch：写完整异常到日志，并在底部状态栏显示"安装出错：类型：消息"。

## 三、加：源码卫生测试（2 例）

`SourceHygieneTests`：

1. `NullableDelegatesAreNeverCalledAsMethods`：`UsbIpServer.cs` 里不允许出现 `Trace(`，且必须存在 `Trace?.Invoke(`；
2. `AsyncVoidHandlersGuardTheirBody`：扫描 `MainWindow.xaml.cs` 里所有 `async void`，要求函数体第一句是 `try`。

这两条挡的是"编译干净、运行时才炸"的模式，正是上一版那个 bug 的类别。

## 四、证明测试不是橡皮图章

新增 `tools\hygiene-negative-test.ps1`：把 `Trace("…")` 写回去 → 期望测试失败 → 还原 → 期望测试通过。实测：

```
with the pattern reintroduced, the test failed: True
source restored
after restoring, the test passed: True
```

## 五、两处阻塞等待：保留，但写明理由

`VirtualTabletBackend` 里对旧监听器执行 `StopAsync().GetAwaiter().GetResult()`。`StartCore` 始终在后台线程上跑
（日志里有 "starting on a background thread"），不存在 UI 线程死锁；而"不等旧监听器释放就继续"会让两个服务抢同一个固定端口。
已把这段理由写进代码注释，避免后来者以为是疏忽。

## 六、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **160**/160（新增 2 例卫生测试） |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 反向测试 | 重新引入违规后测试失败、还原后通过 |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
