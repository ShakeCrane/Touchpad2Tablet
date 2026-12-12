# Touchpad2Tablet v1.8.57

上一轮说要做一次"代码可维护性"梳理。这一版先量，再动刀——**只搬代码，不改行为**。

## 一、先量：`MainWindow.xaml.cs` 的职责分布

| 类别 | 数量 |
|---|---|
| UI 事件处理器（Click/Changed/Tick/Closing…） | 36 |
| 激活与会话 | 13 |
| 诊断文案与结论 | 10 |
| 预览与绘制 | 7 |
| 观察窗 | 6 |
| 后端与数位板编排 | 5 |
| 报告相关 | 4 |

文件 4550 行里，**约 660 行是九个附属类型**（设置、报告数据、报告服务、坐标映射），它们与被搬进 UI 文件的窗口本身关系不大。

## 二、再搬：三个新文件

| 新文件 | 内容 | 行数 |
|---|---|---|
| `ReportServices.cs` | `PublishedSample` / `DiagnosticRuntime` / `DiagnosticDiagnoseSample` / `DiagnosticReportService` / `ReportSubmissionService` | 418 |
| `SettingsTypes.cs` | `AppSettings` / `SettingsStore` / `StartupManager` | 290 |
| `CoordinateMapper.cs` | 把触摸板点换算成桌面点的那一段 | 47 |

`MainWindow.xaml.cs`：**4550 → 3887 行**（−663）。

## 三、为什么只是搬

这些类型没有一处依赖窗口的可变状态：报告是同构数据 + 静态序列化，设置是纯数据 + 文件读写，坐标映射是纯函数。
把它们留在 UI 文件里没有技术理由，只有"当时顺手写在这里"的历史原因。

**没有做**的：把 MainWindow 本身拆成多个 partial 或抽 ViewModel——那会动到状态归属，风险与收益不成比例。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 198/198（与搬动前一致） |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 冒烟 | 应用启动、状态徽标 `● 需注意`、日志无异常 |
| 行数 | 4550 → 3887 |

## 五、下一步（如果还有余力）

剩下能独立的是 UI 事件处理器里的**状态编排**（激活判定 + 会话启停），但它与窗口字段耦合最紧，
搬动需要先引入一个显式状态对象，属于"值得做但要单独一轮"。这一版不做。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
