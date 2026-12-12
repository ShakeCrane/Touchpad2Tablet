# Touchpad2Tablet v1.9.3

前两轮修了"可选失败拖垮整个输入"。这一版把那条判断**写成规矩并守住**。

## 一、`Run()` 上方现在有两列清单

```
致命（throw）：窗口类 / 隐藏窗口 / Raw Input 注册
    —— 没有它们就没有任何输入，必须响亮失败，让上层带冷却重试

可容忍（记录后继续）：紧急热键 / 可选相对移动钩子
    —— 它们是便利功能，失去它们只该失去那项便利
```

并写明："加新的 `throw` 之前，先决定它属于哪一列——有测试盯着这张表。"

## 二、测试怎么盯

`ReaderFailurePolicyTests`：

1. 解析 `Run()` 方法体里的每个 `throw`，要求它**紧邻**一个声明的致命调用（`RegisterClass` / `CreateWindowEx` /
   `RegisterRawInputDevices` / `GetMessage`），否则失败并提示"请先决定它是否该致命"；
2. 断言两个可容忍失败**只记录不抛**（`HotkeyRegistered = false`、`HookInstalled = false`）。

## 三、反向验证（实跑）

把热键失败改回 `throw`：

```
with the hotkey made fatal again, the guard fails: True
source restored
```

脚本 `tools\reader-policy-negative.ps1` 保留了这个反向验证。

## 四、顺带确认的一件事

`_receiverStartFailed` 与设备恢复循环**不会打架**：启动失败后有 5 秒冷却、同一原因只记一次日志，
并且数位板降级后会 60 秒重试一次——这些都在代码里，不需要改。

## 五、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **240**/240（新增 2 例） |
| 构建 | 6 个项目全部通过 |
| 证据 | 新增 **A47** |

## 六、下一轮

这份"哪些该致命"的清单可以直接推广：`MainWindow` 里也有若干 `catch` 会静默吞掉异常。
下一轮统计这些 catch，确认每一个都有明确的理由（而不是"防止崩溃"这种糊弄），并给没写理由的补上注释。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
