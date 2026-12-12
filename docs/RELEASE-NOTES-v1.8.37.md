# Touchpad2Tablet v1.8.37

上一版把"临时降级"改成了会话内覆盖——但**报告里看不出来**：它只写配置值，于是报告说"用数位板"、
实际在跑虚拟笔。这一版补上。

## 一、报告新增 `runtime.effectiveBackend`（schema 7）

实测：

```
schemaVersion=7
effectiveBackend=vmulti configured=vmulti
```

两者一致时不产生任何结论；**不一致时**（配置数位板、实际虚拟笔）会出现一条 info 级结论：

> 配置的后端是「tablet」，当前实际使用「vmulti」（临时降级，配置未被改写；恢复后会自动切回）。

措辞刻意写清"配置未被改写"，因为读者最担心的是"我的设置被偷偷改了"——那正是上一版修掉的行为。

## 二、自洽检查同步

`ReportSelfCheck` 新增 `backend-fallback` 规则：该结论必须伴随"两个后端确实不同"。如果某份报告声称降级、
数据却是同一个后端，检查器会报错。

另有两条边界行为被固定下来：

- 两个后端相同时 → 不产生该结论；
- 报告里**没有** `effectiveBackend` 字段（旧版产出）→ 不产生该结论，而不是猜。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **157**/157（新增 2 例） |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 报告 | `schemaVersion=7`，`effectiveBackend=vmulti`，与 `settings.outputBackend` 一致 |
| 自洽检查 | `PASS: every verdict matches the data it claims` |
| 文档 | `ACCEPTANCE` / `PROJECT-STATUS` 同步到 schema 7 |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
