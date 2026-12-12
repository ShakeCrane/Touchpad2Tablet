# Touchpad2Tablet v1.8.24

上一轮核对"摘要 vs 报告"，这一轮核对**首屏那"一句话" vs 报告里的 `verdict[]`**。

## 一、结论：两者本就同源

- 两条路径都调用**同一个** `BuildLiveFacts()` 和**同一个** `DiagnosticAnalyzer.Analyze()`；
- 唯一差别是报告会传 `sampleStale:`（判断发布样本是否过期），首屏不传——这是对的，首屏本来就是实时的。

所以不是"修一个 bug"，而是**把一个隐含约束变成可测的**。

## 二、把"取哪一条"从界面里提出来

原来界面里写死：

```csharp
var top = findings.FirstOrDefault(f => f.Severity is High or Medium);
```

现在改为 `DiagnosticAnalyzer.TopForHint(findings)`，并新增 3 个单测：

| 测试 | 守的是什么 |
|---|---|
| `TheFirstPageLineIsAlwaysOneOfTheReportedFindings` | 首屏显示的那条，必定能在完整列表里按 code + message 找到 |
| `InformationalFindingsNeverTakeOverTheFirstPage` | 正常配置下只有 info 项时，首屏保持安静 |
| `TheFirstPagePrefersTheFirstSeriousFindingInReportOrder` | 有 Medium 也有 High 时，按报告顺序取第一条"值得打断用户"的 |

第三条特意固定了"按报告顺序"而不是"按严重度排序"——这是现有行为，改动它会让首屏跳变，属于产品决定，不该被顺手改掉。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **141**/141（新增 3 例） |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 运行时 | 首屏仍显示 `注意：当前没有在采集：前台程序不在白名单里。…`，日志 `verdict changed: medium/not-activated` 一致 |
| 证据清单 | 新增 A17 |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
