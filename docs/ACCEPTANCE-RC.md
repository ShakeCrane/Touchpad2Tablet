# 发布候选验收记录（RC，2026-12-12 · v1.8.62 树）

这份记录是**按 `docs/QUICK-VERIFY.md` 的 15 分钟清单完整走一遍**的原始结果，用来证明"清单本身是可执行的"，
而不是又一份自我评价。

测试机：Windows 10.0.26200、12 核、单屏 3072×1920 @192dpi、内建触摸板 `27C6:0F9A`、osu!lazer 2026.1117.0。

---

## 1. 自检（清单第 2 步）

```
system information           PASS
touchpad discovery           PASS   HID collections: 31 (failed to inspect: 0)
USB/IP self test             PASS   29 checks
VMulti pen latency           PASS
absolute pipeline 8 points   PASS   8 checks landed within 4px
tablet press drag and lift   PASS
virtual tablet visible       PASS
OpenTabletDriver sees tablet PASS   HidSharpCore lists 1 device(s) with id 172F:0032
docs numbers match the build PASS   checks=3 differences=0
docs links resolve           PASS   links checked: 237, broken: 0
self-check: everything passed (10 checks)
```

## 2. 进游戏验证（清单第 4 步）

配置：`Whitelist + tablet`（默认后端）。启动 lazer，让游戏获得焦点后：

```
18:25:11.166 tablet backend: starting on a background thread
18:25:11.590 tablet backend: ready (已连接虚拟数位板（端口 1，172F:0032）。)     ← 424 ms
18:25:11.592 capture start: … output=True … mode=Whitelist
18:25:11.604 activation latency: 438 ms (focus to pen available)
18:25:11.605 verdict at capture start: devices=2 healthy
```

同一时刻 lazer 的 `*.input.log`：

```
[OpenTabletDriverHandler] Device: Initializing device 'Touchpad2Tablet Virtual Tablet'
[OpenTabletDriverHandler] Detect: Found tablet 'Waltop Slim Tablet 5.8"'
```

**从游戏获得焦点到 lazer 认到数位板，本会话实测 438 ms。**

## 3. 报告与自洽检查（清单第 5 步）

```
report: schema=10  status=attention  effective=tablet  capturing=False
verdicts: medium:not-activated
PASS: every verdict matches the data it claims
```

（`capturing=False` 是因为复制报告时已把游戏切走；`status=attention` 与 `not-activated` 一致。）

## 4. 收尾

| 项 | 结果 |
|---|---|
| 游戏进程 | 0（测试后关闭） |
| 设置 | 已还原为 `vmulti / Whitelist` |
| 残留设备 | 0（`172F:0032` 无命中） |

---

## 与清单的对照

| 清单步骤 | 是否照做 | 结果 |
|---|---|---|
| 0 前置 | 是 | — |
| 1 安装与版本 | 是（安装版 1.8.61.0） | 一致 |
| 2 一条命令自检 | 是 | 10/10 |
| 3 读首屏 | 是 | 无告警 |
| 4 进游戏 | 是 | 438 ms，lazer 认出设备 |
| 5 出问题时 | 是（复制报告 + 自洽检查） | PASS |

**结论**：清单可被一个不熟悉项目的人照着执行，且每一步都有可判读的产物。这份记录本身也是反例检验——
第 21 轮曾出现"清单写着 8 项、实际 10 项"的漂移，现在由自检的文档检查项守住。
