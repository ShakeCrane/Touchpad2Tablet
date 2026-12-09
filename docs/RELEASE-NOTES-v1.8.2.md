# Touchpad2Tablet v1.8.2

这一版给"换一台机器"这件事装了开关：**一条命令跑完所有证据检查**，以及启动时就把环境写进日志。

## 一、一条命令自检

```powershell
powershell -ExecutionPolicy Bypass -File tools\self-check.ps1
```

本机实测输出：

```
Check                      Result Detail
system information         PASS   INTEGRATED_PEN … maxContacts=1 cursorId=106 device=0x60420DD5
touchpad discovery         PASS   HID collections: 30 (failed to inspect: 0)
USB/IP self test           PASS   PASS: 29 checks
VMulti pen latency         PASS   PASS: the VMulti write path stays far below a frame budget (p95 < 2 ms).
absolute pipeline 8 points PASS   PASS: 8 checks landed within 4px of the requested absolute position.
tablet press drag and lift PASS   PASS: press and drag arrived, and the lift left the pen in range …

self-check: everything passed
```

- 全部通过退出码 0，否则为 1 并打印日志目录；
- `-SkipDevices` 可跳过需要虚拟设备的项；
- README（中/英）新增该章节，并注明这是**维护者工具**——普通用户看首屏结论或生成报告即可。

顺带修了自检脚本自身的一个判定缺陷：探针输出里的 `failed to inspect: 0` 会被大小写不敏感的 `-match 'FAIL'`
误判成失败，改成 `-cmatch`。

## 二、启动即写环境摘要

日志里现在有一行（实测）：

```
environment: session=1 dpi=192 screen=(0, 0, 3072, 1920) touchpads=2 backend=vmulti driver=present selected=27C6:0F9A
```

会话号、DPI、虚拟桌面矩形、触摸板数量、当前后端、驱动是否就位、选中的设备——排查时最先要问的七件事，
用户只要发日志就有。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 137/137 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 自检脚本 | 本机 6/6 PASS，退出码 0 |
| 环境日志 | 首次实现时 `selected=none`（在设备选择恢复之前记录），移到刷新末尾后为 `selected=27C6:0F9A` |

## 四、说明

这一版主要是**工具与可观测性**，没有改动输入路径。之所以单独发版：`self-check` 是"拿到新机器"这一步的
唯一入口，它需要和当前代码一起被打包引用，单独留在 dev 分支上不利于后续验证。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
