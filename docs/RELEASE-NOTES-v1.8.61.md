# Touchpad2Tablet v1.8.61

评审最后一条：报告表面独立，实际仍读**进程级静态**（`TouchpadReceiver.LastRegistration`、
`TouchpadDiscovery` 的一堆计数），所以它是"生成那一刻的全局快照"——与界面显示可能不一致，也无法单测。

## 一、改成显式快照

新增两个小类型，各自只有一个工厂方法去读静态：

| 类型 | 内容 |
|---|---|
| `RegistrationSnapshot(Attempted, Succeeded, Win32Error)` | `FromReceiver()` |
| `DiscoverySnapshot(Raw, NonHid, Hid, Accepted, DiscoveredAtUtc, RejectedNotListed, Rejected[])` | `Capture()` |

`DiagnosticReportService.Generate(...)` 现在接收它们；窗口在生成报告时**只取一次快照**再传进去：

```csharp
// One snapshot, taken once: the report describes this moment, not whatever the statics say later.
var registration = RegistrationSnapshot.FromReceiver();
var discovery = DiscoverySnapshot.Capture();
```

整份报告里对静态的读取现在**只剩这两个工厂方法内部**，其余 400 行都是纯数据拼装。

## 二、实测

```
schema=10  discovery.raw=30  accepted=2  registered=False
PASS: every verdict matches the data it claims
```

报告内容与改动前一致（`rawDevices=30`、`accepted=2`），自洽检查仍然通过。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 203/203 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 静态读取 | 6 处，全部集中在两个工厂方法内 |
| 报告 | 复制报告成功，字段齐全 |

## 四、这条线到此为止的判断

评审建议的完整形态（`Generate` 完全无静态依赖）已经达到"只剩一个明确的取值点"。
再往前一步是把这两个快照也做成构造函数注入——对当前规模（一个窗口、一份报告）属于过度设计，不做。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
