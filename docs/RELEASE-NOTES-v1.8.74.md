# Touchpad2Tablet v1.8.74

上一轮子代理指出：**「诊断」页早就写着"没有连上兼容的 VMulti 虚拟笔"，但报告的 `verdict[]` 与 `runtime` 都没有对应字段**。
也就是说，"采集在跑、笔却没连上"这种状态只能靠人眼看界面，报告与自洽检查都发现不了。这一版补上。

## 一、新增结论代码 `output-not-connected`（medium）

判据：`capturing && !testListening && !outputConnected`

> 在采集，但输出没有连上：笔不会动。点「刷新并重连」，或改用另一个后端。

- **只读测试时不报**：触点测试从不写笔，那时没有输出是正常的；
- 报告新增 `runtime.outputConnected`（schema **11**），自洽检查能核对"声称在采集却不该没有输出"。

## 二、改动清单

| 位置 | 改动 |
|---|---|
| `DiagnosticFacts` | 新增 `OutputConnected` |
| `DiagnosticAnalyzer` | 新规则（medium） |
| `ReportServices` | `runtime.outputConnected`，schema 10 → 11 |
| `ReportSelfCheck` | 新规则：`output-not-connected` 必须伴 `outputConnected == false && capturing == true` |
| `PROJECT-STATUS` | 4.6 表新增一行；4.5 字段表新增 `outputConnected`；schema 号更新 |
| `QUICK-VERIFY` | 5c 表新增一行 |
| 测试 | **3 例**：会报 / 只读测试不报 / 已连上不报 |

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **213**/213（新增 3 例） |
| 构建 | 6 个项目全部通过 |
| 漂移检查 | 4 项一致；**18** 个结论代码全部有文档 |

## 四、这一条的模式

「界面知道、报告不知道」已经出现两次（`count-mismatch` 的会话作用域、这次的输出连接状态）。
共同点：界面用**局部状态**判断，而报告只从 `Facts` 取值——**凡是界面上能说出来的话，Facts 里都该有对应字段**。
这条以后按"新增一条界面提示时，同时问：报告里哪个字段能复现它？"来走。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
