# Touchpad2Tablet v1.14.9

上一版说"分两步搬报告"，这是第一步：**把事实收集与映射分开**。

## 一、搬了什么

`GenerateReport_Click` 里 59 行的 `DiagnosticRuntime(...)` 构造，包含两处容易错的算术：

```csharp
CaptureSeconds: _captureStartedAtUtc is { } s ? Math.Max(0, (Now - s).TotalSeconds) : 0,
SessionCpuMs: _captureStartedCpuMs is { } c ? Math.Max(0, process.TotalProcessorTime - c) : -1,
```

现在：

- 窗口只收集 **`RuntimeSnapshot`**（38 个只读字段，一个对象）；
- **`ReportRuntimeFactory.Build(snapshot, published)`** 负责映射；
- 两处算术进 **`SessionTiming`**（Core）。

## 二、新增 6 个测试，专门守"不该出现的负数"

| 场景 | 期望 |
|---|---|
| 没有会话 | 0 秒 |
| 有会话 | 差 10 秒 |
| **时钟回拨** | 0，不是 -30 |
| 没有会话（CPU） | **-1**（与真实的 0 区分） |
| 有会话（CPU） | 差 250 ms |
| **进程重启** | 0，不是 -4990 |

第三行和第六行是真实可能出现的：报告正是玩家遇到问题时生成的，而那时系统时间/进程都可能刚被动过。

## 三、实跑验证

生成一份真实报告并检查：**17 KB**、摘要存在、体积合格——换实现没有改变输出。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **385**/385（新增 6 例） |
| 证据 | 新增 **A101** |

## 五、下一轮

第二步：把 `GenerateReport_Click` 剩下的"取数 + 生成 + 预览"整段搬进 `DiagnosticReportAssembler`。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
