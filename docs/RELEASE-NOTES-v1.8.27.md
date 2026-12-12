# Touchpad2Tablet v1.8.27

诊断报告既给结论（`verdict[]`）又给数据（`runtime` / `touchpads`）。**若两者矛盾，整份报告都不可信**——
这一版把"报告能否自洽"变成一条可执行的检查。

## 一、新增 `tools\verify-verdict.ps1`

对报告里的每条结论，核对它声称的数据条件：

| 结论 | 必须同时成立的数据 |
|---|---|
| `no-touchpad` | `touchpads` 为空 |
| `not-activated` | `runtime.capturing == false` |
| `no-raw-reports` | `rawReports == 0` 且 `captureSeconds ≥ 15` |
| `never-in-contact` | `framesDecoded > 0` 且 `framesWithNoContacts == framesDecoded` |
| `decode-failed` | `noMatchingSlots + noContactCountValue + slotValueMissing > 0` |
| `gate-unexplained` | `gateSuppressed > gateAwayFromPen + gatePromotedButtons` |
| `no-mouse-filter` | 未安装过滤 + 正在采集 + 非测试 + 后端为 tablet |
| `tablet-not-mounted` | 采集 + 服务激活 + 非测试 + 数位板未运行 |
| `emergency-paused` | `emergencyPaused` 且正在采集 |
| `vmulti-backend` | `outputBackend == vmulti` |
| `healthy` | 没有非 info 的结论 |

遇到没有对应规则的结论，会明确打印"no data rule"，而不是默认通过。

## 二、它能抓错（反向测试）

`tools\verify-verdict-negative.ps1` 拿一份真实报告，把 `runtime.capturing` 从 `false` 改成 `true`
（于是 `not-activated` 变成假话），再跑一次检查：

```
--- honest report ---                       checked=2 mismatches=0   exit=0
--- capturing flipped to true ---
WRONG not-activated   verdict implies True, data says False (capturing=True)
                                            checked=2 mismatches=1   exit=1
PASS: the checker catches a verdict that contradicts its own data
```

这条反向测试很重要：它证明检查器**不是橡皮图章**。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 147/147 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 正向 | 真实报告：`checked=2 mismatches=0` |
| 反向 | 改坏一个事实后：`mismatches=1`、退出码 1 |
| 文档 | `QUICK-VERIFY.md` 工具表与说明已更新 |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
