# Touchpad2Tablet v1.8.60

评审剩下的第一条：v1.8.57 拆出的三个文件**共用同一份 25 行 `using`**，于是纯数据的映射与设置代码
也对 WPF 有编译期依赖。这一版把它们裁到实际用到的部分。

## 一、裁剪结果

| 文件 | 之前 | 之后 |
|---|---|---|
| `CoordinateMapper.cs`（坐标换算，纯函数） | 25 行（共用） | **3 行**（`AsusTouchpad` + `Core.Mapping` + 一个） |
| `SettingsTypes.cs`（配置数据 + 文件读写） | 25 行 | **11 行** |
| `ReportServices.cs`（报告数据 + 序列化 + 提交） | 25 行 | **16 行** |

合计 75 行 → 30 行；`CoordinateMapper` 与 `SettingsTypes` 不再引用任何 `System.Windows*`。
`ReportServices` 仍保留 WPF（报告提交需要 `Application`/`.`），这是它本来的职责。

## 二、怎么做的

先用最小集合替换，让编译器逐个报出缺失（`ActivationPolicy`、`Process`、`UTF8Encoding`、
`RuntimeInformation`、`Registry`），再按需补回——比"读一遍代码猜依赖"可靠。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 203/203 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 报告生成 | 复制报告仍成功：`schemaVersion=10  status=attention` |
| 自洽检查 | `PASS: every verdict matches the data it claims` |

## 四、评审里还剩的一条

`ReportServices` 仍读进程级静态（`TouchpadReceiver.LastRegistration`、`TouchpadDiscovery` 计数），
所以报告是"生成那一刻的全局快照"。评审建议改成入参（`DiscoveryStats` / `RegistrationResult`）——
这是结构性改动，需要同时动窗口与报告两侧，留作单独一轮。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
