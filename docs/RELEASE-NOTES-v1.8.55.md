# Touchpad2Tablet v1.8.55

上一版加了链接检查，前一版加了数字检查。这两个脚本都在 `tools\` 里，但**没人会主动去跑**。
这一版把它们接进自检，让"跑一次"就顺带覆盖文档一致性。

## 一、自检从 8 项变成 10 项

```
docs numbers match the build PASS   checks=3 differences=0
docs links resolve           PASS   links checked: 223, broken: 0
self-check: everything passed (10 checks)
```

两项都是**亚秒到几秒、且不改变机器状态**，所以默认开启；需要跳过时用 `-SkipDocs`
（例如在不是 git checkout 的目录里跑）。

## 二、过程中踩的坑

第一次接进去后，两项结果**没有出现在表里**——因为自检的表格在探测循环之后就打印了，我的阶段追加在它后面。
把文档阶段整体移到表格打印之前才正确显示。这类"数据加了、没显示"的问题，只有真的看一眼输出才会发现。

## 三、验证

| 项 | 结果 |
|---|---|
| 自检 | 10/10 通过（含两项文档检查） |
| 数字检查 | `checks=3 differences=0` |
| 链接检查 | 223 条全有效 |
| 单测 / 构建 | 198/198；6 个项目全部通过 |
| 文档 | `QUICK-VERIFY` 的自检表已补上这两项，并说明 `-SkipDocs` |

## 四、至此的三道一致性闸

| 闸 | 检查什么 | 放在哪 |
|---|---|---|
| `check-evidence-drift.ps1` | 文档里的数字 vs 代码/实测 | 自检（默认） |
| `check-doc-links.ps1` | 文档链接是否还有效、有无孤儿文档 | 自检（默认） |
| `ReportSelfCheck`（单测内） | 报告内部"结论 vs 数据" | `dotnet test` |

前两道管"人写的文档"，第三道管"程序产出的报告"。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
