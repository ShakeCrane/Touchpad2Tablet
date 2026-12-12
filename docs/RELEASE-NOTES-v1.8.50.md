# Touchpad2Tablet v1.8.50

这一版检查一个真实的泄漏风险：**应用在虚拟设备挂载期间被强杀，会不会留下幽灵设备**。

## 一、为什么值得查

如果 172F:0032 在进程消失后仍留在系统里，lazer 会把它当成一块"插着但永远不动的数位板"——
玩家看到的是"设备在、笔不动"，而这在日志里什么都不会出现（软件已经死了）。

## 二、实测

```
before start, our device count: 0
attached: True, device count while running: 1
after the hard kill, our device count: 0
device after restart: 1
PASS: the kill left nothing behind
```

`Stop-Process -Force` 之后查询 `172F:0032` 的命中数从 **1 变 0**，重启后正常重新挂载。

## 三、结论与其边界

- **结论**：该 USB/IP 栈在服务端套接字关闭时会把设备一并撤销，所以"幽灵设备"在这条链路上不会出现；
- **边界**：这条结论依赖 usbip-win2 客户端的行为，换驱动或换版本需重测；脚本保留，随时可复跑。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 198/198 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 强杀 | 设备计数 1 → 0，无残留 |
| 重启 | 重新挂载成功 |
| 证据清单 | 新增 A24 |

## 五、脚本

`tools\crash-mount-test.ps1`：会临时切到 `AlwaysOn + tablet`，结束时还原设置并清理 `usbip` 进程。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
