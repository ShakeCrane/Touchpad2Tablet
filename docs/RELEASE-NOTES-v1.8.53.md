# Touchpad2Tablet v1.8.53

上一版人工复核了证据清单，发现两处数字过时。这一版把"数字漂移"变成**可自动检查**的事。

## 一、新增 `tools\check-evidence-drift.ps1`

它比对三处：

| 检查 | 文档来源 | 权威来源 |
|---|---|---|
| 报告 schema 版本 | `ACCEPTANCE.md` | `MainWindow.xaml.cs` 里的 `schemaVersion = N` |
| 报告 schema 版本 | `PROJECT-STATUS.md` | 同上 |
| 单元测试数 | `EVIDENCE.md` 的 A13 | `dotnet test` 实际输出 |

实测：

```
OK   report schema in docs\ACCEPTANCE.md 9
OK   report schema in docs\PROJECT-STATUS.md 9
OK   unit test count              198
checks=3 differences=0
```

## 二、证明它会报错

`tools\drift-negative-test.ps1`：把 A13 的 198 改成 190，跑检查器，期望出现 `DIFF`：

```
with a wrong number in the docs, the checker reported a difference: True
docs restored
after restoring, the checker is clean: True
```

## 三、没纳入自动检查的那一条

`EVIDENCE.md` 说"**8 项**自检"，描述的是**默认**自检（含需要虚拟设备的探针）。自动比对它要么跑 20 秒硬件检查、
要么退化成 `-SkipDevices` 的 2 项，两种都不诚实——所以这条**不半吊子检查**，仍在 A14 自己的复现命令里。

## 四、过程中修的三处自身问题

- PowerShell 5.1 把无 BOM 的 UTF-8 当 ANSI 读，中文字被吞 → 改用 `[System.IO.File]::ReadAllText(...)` 显式指定 UTF-8；
- 文档里"schema"出现多次（含历史版本），正则误匹配 → 改为优先取 `schemaVersion=`，失败再退回 `schema N`；
- `Write-Host` 在 5.1 里不进入普通管道，导致反向测试拿不到输出 → 改用 `*>&1` 合并所有流。

## 五、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 198/198 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 漂移检查 | 3 项全 OK |
| 反向测试 | 改错数字会被报出，还原后恢复干净 |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
