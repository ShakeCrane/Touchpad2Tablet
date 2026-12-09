# Touchpad2Tablet v1.8.14

上一轮量到"游戏获得焦点 → 笔可用"是 692 ms（含数位板挂载）。这一版把这个数字**变成常驻可观测项**。

## 一、新增：激活/失活延迟

- 状态机决定"该激活"时记下时刻，会话真正起来时算出差值；
- 日志里每次会话都会写一行：

```
activation latency: 50 ms (focus to pen available)
deactivation latency: 37 ms (focus lost to pen released)
```

- 诊断报告的 `runtime` 段新增 `activationLatencyMs` / `deactivationLatencyMs`（未测量时为 `null`，不写 0）；
- 这样将来在别人的机器上出现"要等好几秒才生效"，直接看报告里的数字，不必靠感觉描述。

## 二、本机实测

| 后端 | 激活延迟 | 说明 |
|---|---|---|
| 虚拟笔（VMulti） | **50 ms** | 无需挂载，几乎瞬时 |
| 虚拟数位板（USB/IP） | **692 ms** | 其中 347 ms 是设备挂载（`tablet backend: starting` → `ready`） |

两种后端都远低于人的感知阈值；数位板那 0.7 秒主要花在 USB/IP 挂载上，属于该方案的固有成本。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 137/137 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 日志 | 实测出现 `activation latency: 50 ms (focus to pen available)` |
| 设置安全 | 测试用 `ActivationMode=AlwaysOn` 后已还原原配置 |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
