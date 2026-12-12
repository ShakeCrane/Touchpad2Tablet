# Touchpad2Tablet v1.14.6

上一轮的可维护性评审指出：除了那个 4399 行的窗口，**唯一真实的文件结构问题是"一个文件多个类型"**。
这一版按它给的"零行为风险"建议先做最小的一步。

## 一、拆了什么

`ReportServices.cs` 原来 **525 行、7 个类型**：

| 类型 | 性质 |
|---|---|
| `PublishedSample` / `RegistrationSnapshot` / `DiscoverySnapshot` / `DiagnosticDiagnoseSample` / `DiagnosticRuntime` | 数据模型 |
| `DiagnosticReportService` / `ReportSubmissionService` | 服务 |

拆成：

- **`ReportModels.cs`**（142 行）—— 5 个模型
- **`ReportServices.cs`**（400 行）—— 2 个服务

## 二、为什么这是安全的

评审特意点出：**测试项目不引用 App 工程**，18 个守卫靠"读文件文本"来断言。
它们读的是 `ReportServices.cs` 里的**序列化区块**（`runtime = new { … }`、`summary = …`），
不是模型定义——所以模型搬家不影响它们。拆完实测：**364 个测试全绿**。

## 三、加了形状守卫

3 个新测试：模型必须在 `ReportModels.cs`、服务文件不得再有 `record`、
**两个文件都不得长回原来的大小**（200 / 450 行上限）。最后一条是为了防止"拆完又慢慢长回去"。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **364**/364（新增 3 例） |
| 证据 | 新增 **A98** |

## 五、下一轮

按评审顺序，下一步是 **#1 `ChecklistComposer`**（190 行几乎全是文案，可单测，且处在 250 ms 刷新路径上）。
它的难点不是代码而是那 3 个"要求 MainWindow 里出现某字面量"的守卫——需要一并指向新文件。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
