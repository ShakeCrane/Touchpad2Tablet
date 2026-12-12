# Touchpad2Tablet v1.8.59

评审指出的最危险一条：**报告自洽检查读的键名，真实报告里根本不存在**，所以拿真报告去查会误判成"说谎"。

## 一、问题

| 规则 | 检查器读的 | 真实报告里是 |
|---|---|---|
| `no-raw-reports` | `runtime.rawReports` | **不存在**（是 `runtime.frames`） |
| `never-in-contact` | `runtime.framesDecoded` / `framesWithNoContacts` | 前者不存在；后者**根本没有** |
| `tablet-not-mounted` | `runtime.virtualTabletRunning`（布尔） | **不存在**（是 `virtualTablet`，字符串 `"not mounted"`） |
| `decode-failed` | `runtime.noMatchingSlots…` | 在 `touchpads[].observed` 下，不在 runtime |

之前几次实跑"通过"，只是因为当时报告里只有 `not-activated` 与 `vmulti-backend` 两条结论——它们恰好用的是存在字段。
**规则从未被真实数据检验过。**

## 二、修法：让报告带上它自己声称的证据（schema 10）

- `runtime` 新增 `framesWithNoContacts`（本会话空帧数）与 `captureSeconds`（会话时长）；
- 检查器改读真实键：`frames`、`framesWithNoContacts`、`captureSeconds`、字符串形式的 `virtualTablet`，
  解码失败计数从 `touchpads[].observed` 累加；
- 测试模板同步改成真实形状（此前用的是手写的、与生成器不一致的键）。

## 三、实测

```
schemaVersion=10  frames=0  framesWithNoContacts=0  captureSeconds=0  virtualTablet=not mounted
PASS: every verdict matches the data it claims
```

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 203/203 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 真报告 | 自洽检查 PASS（修复后第一次在真实数据上跑通） |
| 漂移检查 | 3 项一致（schema 10） |
| 证据清单 | 新增 A25，记录这次"规则从未被真实数据检验"的教训 |

## 五、这条教训

一个检查器如果只用**自己造的样本**验证，就会同时错两次：样本错了，它还显得通过。
这次两条规则读的字段在真实报告里根本不存在，而我一直以为"自洽检查已通过"。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
