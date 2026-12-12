# Touchpad2Tablet v1.8.26

上一版让鼠标过滤在日志里说明"为什么拦"，这一版把这些计数**搬进报告**，并加了一条自检规则。

## 一、报告新增过滤明细（schema 6）

`runtime` 段新增三个字段，与原有的 `gateSuppressed` 并列：

```
gateSuppressed, gatePassed, gatePromoted, gateAvailable,
gateAwayFromPen, gatePromotedButtons, gateAtPen
```

约定与报告既有口径一致：**过滤未安装时四个计数都是 `-1`**（而不是"0 次拦截"——那会被读成"拦了 0 次"）。

## 二、新增自检规则 `gate-unexplained`

> 每次拦截都应该有理由。若 `gateSuppressed > gateAwayFromPen + gatePromotedButtons`，
> 说明有消息被丢弃却无对应理由——这正是玩家会感知成"我的鼠标不动了"、而任何计数都看不出来的情况。

命中时给出 Medium 级结论，并写明"另有 N 条来历不明"。

## 三、实测

```
schemaVersion=6
runtime gate fields: gateSuppressed, gatePassed, gatePromoted, gateAvailable,
                     gateAwayFromPen, gatePromotedButtons, gateAtPen
values: suppressed=-1 away=-1 buttons=-1 atPen=-1     ← 未安装过滤时的正确表现
PASS: the report explains every suppression
```

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **147**/147（新增 2 例：能对上时安静、对不上时报出） |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 报告 | `schemaVersion=6`，四个过滤计数齐全；未安装时为 `-1` |
| 工具 | 新增 `tools\verify-gate-report.ps1`（复制报告并核对字段） |
| 文档 | `ACCEPTANCE` / `PROJECT-STATUS` 已同步 schema 6 |

## 五、过程记录

这一版先后遇到两处重复定义（`GateSuppressed` 在记录里已存在）与一次内联 PowerShell 被引号搅乱——
后者再次印证了我自己定的规则：**超过几行的脚本一律写成文件**。`verify-gate-report.ps1` 就是因此产生的。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
