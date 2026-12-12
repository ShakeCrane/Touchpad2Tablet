# Touchpad2Tablet v1.8.44

诊断报告里现在混着 `info` 级的解释项（`vmulti-backend`、`backend-fallback`），而"一切正常"要靠人自己数一遍。
这一版给报告加了**一眼可见的总体状态**。

## 一、报告顶层新增 `status` 与 `counts`（schema 8）

实测：

```
schemaVersion=8  status=attention  counts: high=0 medium=1 info=1
verdicts: medium:not-activated, info:vmulti-backend
```

- `status` 只有三个值：`healthy` / `attention` / `problem`，取**列表里最严重的一条**；
- `counts` 给出高/中/信息各级数量，供脚本做汇总；
- 只有信息项时 `status` 就是 `healthy`——这正是原来"看不出正常"的地方。

## 二、自洽检查同步

`ReportSelfCheck` 新增规则：`status` 必须等于 `verdict[]` 里最严重的级别。
声称 `healthy` 却带着 medium、或声称 `attention` 却带着 high，都会被报错。

## 三、单测

- `TheOverallStatusIsTheWorstThingInTheList`（3 种输入）；
- `AnEmptyListIsHealthyRatherThanUnknown`：空列表算 healthy，而不是"未知"。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **191**/191（新增 5 例） |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 报告 | `schemaVersion=8`、`status=attention`、`counts` 与明细一致 |
| 自洽检查 | `PASS: every verdict matches the data it claims` |
| 文档 | `ACCEPTANCE` / `PROJECT-STATUS` 同步到 schema 8 |

## 五、说明

`schemaVersion` 7→8 只**新增**字段，不改动既有结构；旧的检查脚本仍能读。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
