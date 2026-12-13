# Touchpad2Tablet v1.15.45

极端输入评审里"最容易被触发"的那一条，而且**不需要奇特硬件**。

## 一、改系统时间就能让软件假死一小时

所有 retry 与 deadline 都用墙钟：

```csharp
_receiverRetryAfterUtc = DateTime.UtcNow.AddSeconds(5);
```

把系统时间**往回拨一小时**（手动改、CMOS 电池没电、大跨度 NTP 校正），这些 deadline 就全部落在
"一小时之后"：接收器不重试、数位板不重连、失焦宽限不到期、笔一直挂着。

玩家看到的：**触摸板突然坏了，一小时后自己好了。** 日志里一个字都不会说它在等一个已经过去的时间点。

## 二、改用单调钟

新增 `MonotonicClock`（`Environment.TickCount64`：单调、64 位、约 2.9 亿年不溢出）。

| 字段 | 原来 | 现在 |
|---|---|---|
| 接收器重试 | `DateTime _receiverRetryAfterUtc` | `long _receiverRetryAfterMs` |
| 数位板重连 | `DateTime _tabletRetryAtUtc` | `long _tabletRetryAtMs` |
| 失焦宽限 | `DateTime? _pendingDeactivationAtUtc` | `long _pendingDeactivationMs` |

`0` 表示"未安排"，且**绝不算到期**——否则每次清空都会立刻触发一次重试。

墙钟留在它该在的地方：日志行与诊断报告。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **580**/580（新增 6 例） |
| 自检 | 9/9 |
| 证据 | 新增 **A157** |

## 四、下一轮

极端输入评审剩余项：USB/IP 连接数无上限（僵尸连接会偷走笔报告）、`Environment.TickCount64` 之外还有几处墙钟
（观察窗缓存寿命），以及触摸板 slot 数上限。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
