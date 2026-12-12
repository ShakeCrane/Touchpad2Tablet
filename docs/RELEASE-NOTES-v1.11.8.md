# Touchpad2Tablet v1.11.8

这一版没有功能改动，只做两件事：**确认前面几版没有互相踩到**，以及**把文档同步到现在的行为**。

## 一、全量自检（10 项）

```
system information           PASS
touchpad discovery           PASS   HID collections: 31
USB/IP self test             PASS   29 checks
VMulti pen latency           PASS   p95 < 2 ms
absolute pipeline 8 points   PASS   8 checks within 4px
tablet press drag and lift   PASS
virtual tablet visible       PASS
OpenTabletDriver sees tablet PASS
docs numbers match the build PASS   checks=7 differences=0
docs links resolve           PASS   links verified
self-check: everything passed (10 checks)
```

## 二、验收流程

按 `tools\acceptance-run.ps1` 完整跑了一遍，记录写入 `docs/ACCEPTANCE-RC-20261213-0321.md`（含自检、日志、报告摘录）。

## 三、文档同步

`PROJECT-STATUS` 与 README 里关于"首屏提示"的描述还停留在旧行为（"首屏那句话就是 verdict 的第一条"）。
现在写清：

- 首屏顶部的卡片由 `FirstStep` 决定：**没驱动 > 没触摸板 > 已在输出 > 前台不在白名单 > 打开 osu!**；
- 需要时附带一个按钮；
- 下方说明只在**配置损坏**与**安全模式**时出现。

## 四、验证

| 项 | 结果 |
|---|---|
| 自检 | 10/10 PASS |
| 单元测试 | 299/299 |
| 漂移检查 | 7 项一致 |

## 五、下一轮

继续找可以量化改进的地方。下一步打算审"托盘图标的右键菜单"——它是我唯一还没系统检查过的交互面。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
