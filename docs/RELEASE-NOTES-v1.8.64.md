# Touchpad2Tablet v1.8.64

v1.8.63 引入自动验收记录后，顺手带来的一个副作用：`docs\check-doc-links.ps1` 的"孤儿文档"检查把
自动生成的 `docs\ACCEPTANCE-RC-<时间>.md` 也当成"没人引用的文档"报了出来。

这些记录与 `RELEASE-NOTES-*` 一样属于**产物**，每跑一次就多一份，本就不该从 README 手工引用。

## 修法

孤儿检查的排除规则从 `RELEASE-NOTES-*` 扩展为 `RELEASE-NOTES-*` **与** `ACCEPTANCE-RC-*`。

## 验证

| 项 | 结果 |
|---|---|
| 链接检查 | `links checked: 242, broken: 0`，孤儿 0 |
| 单元测试 / 构建 | 203/203；6 个项目全部通过 |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
