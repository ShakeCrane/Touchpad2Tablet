# Touchpad2Tablet v1.11.1

报告这条线的最后一件小事：**「打开报告目录」打开的是不是报告真正落盘的地方？**

## 一、原本是两份字符串

```csharp
// 写入方
var reportDirectory = Path.Combine(SettingsStore.DirectoryPath, "Reports");
// 按钮
var folder = _reportPath is not null ? Path.GetDirectoryName(_reportPath)
                                     : Path.Combine(SettingsStore.DirectoryPath, "Reports");
```

**两份 `"Reports"` 字面量**。改一处、不改另一处，按钮就会打开一个空目录——而"打开是空的"会被当成"报告没生成"。

现在只有一个来源：`DiagnosticReportService.ReportDirectory`。

## 二、顺手补了一个静默失败

`Process.Start(explorer)` 没包 try/catch：Explorer 拒绝时异常会一路冒到全局处理器，而玩家只看到"没反应"。
现在失败会把**路径本身**写进状态栏——至少玩家知道去复制什么。

## 三、实跑比对

```
expected folder : C:\Users\Administrator\AppData\Local\Touchpad2Tablet\Reports
report written  : C:\Users\Administrator\AppData\Local\Touchpad2Tablet\Reports\Touchpad2Tablet-diagnostic-20261212-182028.json
PASS the report folder and the writer agree
```

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 280/280 |
| 目录脚本 | 报告落盘目录 = 程序所述目录 |
| 证据 | 新增 **A64** |

## 五、下一轮

报告可读性这条线走完了（总结、action、elevated、按钮覆盖、目录一致性）。
下一轮请新的子代理从**另一个角度**评审——我倾向于"首次运行体验"：一个从没接触过这个软件、也没看过 README 的玩家，
打开程序后 60 秒内能不能自己跑起来。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
