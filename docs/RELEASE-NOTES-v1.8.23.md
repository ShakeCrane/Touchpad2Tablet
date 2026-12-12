# Touchpad2Tablet v1.8.23

上一轮我说要核对"复制的摘要"与"诊断报告"里的同一批数字——**核对过程本身发现了两处不一致**，这一版修掉，并把核对做成脚本。

## 一、发现的不一致

| 字段 | 摘要 | 报告 | 处理 |
|---|---|---|---|
| 版本 | `1.8.22`（三段） | `1.8.22.0`（四段） | 两者改用同一个表达式，现在都是 `1.8.22.0` |
| 报告键名 | camelCase（`backend=`） | **`settings` 段是 PascalCase**，其余段 camelCase | `settings` 段整体改为 camelCase，报告升到 **schema 5** |

第二条是真正的可用性问题：一个按文档写脚本读报告的人，会在 `settings` 上遇到 `OutputBackend` 而不是 `outputBackend`，
与其它所有字段的命名规则相反。

## 二、核对脚本

新增 `tools\artefact-consistency.ps1`：走一遍用户的实际操作（点「我摸了，但没反应」→ 等 30 秒 → 复制结论 →
切到诊断页复制报告），然后逐字段比对。实测输出：

```
OK    version      summary=1.8.22.0         report=1.8.22.0
OK    backend      summary=vmulti           report=vmulti
OK    mode         summary=Whitelist        report=Whitelist
OK    reportLength summary=n/a              report=
shared fields compared: 4, mismatches: 0
```

（`reportLength` 的 `n/a` 与报告里的空值语义相同：本次观察窗内没有任何报告到达。）

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 138/138 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 报告 schema | 实测 `schemaVersion=5`，`settings.activationMode` / `settings.outputBackend` 为 camelCase |
| 两份产物 | 4 个共享字段 0 处不一致 |
| 文档 | `ACCEPTANCE` / `PROJECT-STATUS` 的 schema 版本已同步为 5 |

## 四、说明

`schemaVersion` 从 4 升到 5，仅影响 `settings` 段的键名；报告其余结构与设置文件（`settings.json`）的 schema 都未变。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
