# Touchpad2Tablet v1.8.28

上一版把"报告能否自洽"做成了 PowerShell 脚本。这一版把**规则表搬进产品代码**，让它跟着 `dotnet test` 一直跑。

## 一、`ReportSelfCheck`：规则只有一份

```
Touchpad2Tablet.Core.Diagnostics.ReportSelfCheck.Verify(json) -> Problem[]
```

- CLI：`Touchpad2Tablet.Diagnostics.exe verify-verdict <report.json>`
- 交互：`tools\verify-verdict.ps1 -FromClipboard`（内部就是调用上面这条命令）
- 单测：**7 个新用例**，随每次构建执行

这样脚本和测试不会各写一套规则、然后悄悄跑偏。

## 二、规则里有一条专门防"新结论漏检"

遇到没有规则的结论，不默认通过，而是明确报出：

```
FAIL: some-new-verdict: this checker has no rule for this verdict
```

将来给分析器加结论却忘了同步检查器时，测试会立刻失败。

## 三、实测（两条方向都过同一条 C# 路径）

```
正向： PASS: every verdict matches the data it claims        exit=0
反向： FAIL: not-activated: capturing=True                   exit=1
       PASS: the checker catches a verdict that contradicts its own data
```

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **154**/154（新增 7 例） |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| CLI | `verify-verdict` 子命令可用，正向/反向行为正确 |
| 脚本 | `verify-verdict.ps1` 已改为薄包装；`verify-verdict-negative.ps1` 仍通过 |

## 五、说明

`verify-verdict.ps1` 保留下来是为了"按一下就查"的场景；它不再持有任何规则，只是把剪贴板里的报告交给产品里的检查器。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
