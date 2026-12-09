# Touchpad2Tablet v1.8.1

两件小事，都是"屏幕上写的必须是真的"。

## 一、检查清单不再写死两句话

评审指出「诊断」页的检查清单里有两行是硬编码的结论：

| 行 | 旧行为（会假） | 现在 |
|---|---|---|
| 鼠标过滤 | 后端=虚拟数位板时**无条件**写"过滤已强制启用" | 分三种情况：过滤正在运行 / 设置已开但还没开始采集 / 设置没开（给建议） |
| 实时输入 | 只要在测试模式就写"测试模式不统计笔输出" | 只有**确实没有输出会话**时才这么说；实况输出在跑就照实报"正在输出：N 帧触点 / M 次笔写入" |

本机实测（未采集状态）：`过滤已开启，会在开始采集时生效。` —— 既没有假装它在运行，也没有劝人去打开一个已经打开的开关。

## 二、结论写进日志，不必先导出报告

日志里现在会留下：

```
verdict at capture start: devices=2 not-activated,vmulti-backend
verdict at capture stop : devices=2 none
verdict changed: medium/not-activated
```

- **会话开始/结束**各一行，带设备数（避免"停止发生在枚举之前"被误读成"没有触摸板"）；
- 首屏结论**每次变化**记一行（`severity/code`）；
- 于是用户只要把日志发过来，就能看到当时触发了哪几条判定，不必先去「诊断」页生成 JSON。

实测日志（本机）：

```
13:07:16.815 verdict at capture stop: no-touchpad,not-activated,vmulti-backend
13:07:16.833 verdict changed: medium/not-activated
```

第一条正是"构造期还没枚举设备就停止"的典型，加上 `devices=` 后不会再被误读。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 137/137 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 清单实测 | UIAutomation 读到「过滤已开启，会在开始采集时生效。」（与实际设置一致） |
| 日志实测 | `verdict at capture stop:` / `verdict changed:` 均按预期出现 |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
