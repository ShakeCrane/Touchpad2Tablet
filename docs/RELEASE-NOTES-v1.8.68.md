# Touchpad2Tablet v1.8.68

上一版记下两条"死规则"：代码里有，但**永远不可能被触发**。这一版把它们接上真实数据。

## 一、`decode-failed` 曾不可能触发

`BuildLiveFacts` 里两个字段赋的是同一个计数器：

```csharp
RawReports   = Interlocked.Read(ref _frameCount),   // 解码出的帧
FramesDecoded = Interlocked.Read(ref _frameCount),  // 同一个值
```

而规则要求 `RawReports > 0 && FramesDecoded == 0` —— 恒为假。

**修法**：`TouchpadReceiver` 新增 `RawReportCount`（**收到**的原始报告，包含解不出来的那些），
窗口在会话开始时记下基线，`RawReports` 取差值。现在两者可以不同，规则才真正可达。

## 二、`gate-unexplained` 的输入从来没被填过

`facts.GateSuppressed` 是 `init` 属性，默认 0，而 `BuildLiveFacts` 里**没有赋值**——
于是"拦下的数量 > 已知理由之和"永远不成立。

**修法**：填上 `_mouseGate?.SuppressedCount`。

接之前先确认了它不会误报：策略只对 `AwayFromPen` 与 `PromotedButton` 返回"抑制"，
而这两种**各有专属计数**，所以 `Suppressed = 两者之和`。它现在只在"新增了一条没人计数的抑制路径"时才亮，
这正是它的用途。

## 三、证据登记

- **A26**：过滤"拦下的每一条都有理由"——写成可核对的不变式；
- **B8/B9**：这两条规则在真实设备上的触发条件，诚实地标为"仅代码级"（本机没有能解不出触点的设备，
  也没有未计数的抑制路径）。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 203/203（两条规则都有分支覆盖） |
| 构建 | 6 个项目全部通过 |
| 真报告 | `schema=10 frames=0 gateSuppressed=-1`（未装过滤时为 -1，符合预期） |
| 自洽检查 | `PASS: every verdict matches the data it claims` |
| 漂移检查 | 4 项一致（17 个结论代码全部有文档） |

## 五、这两条的共性

"死规则"比"没有规则"更糟：它让人们以为监控覆盖了某个场景，实际永远沉默。
以后新增诊断代码时，应同时回答：**哪个计数器能让它亮？**——答不出来就说明它不该存在。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
