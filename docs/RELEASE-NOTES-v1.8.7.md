# Touchpad2Tablet v1.8.7

这一版验证了一件之前只用探针验证过的事：**产品自己的虚拟数位板后端**（含 v1.8.6 的端口复用改动）能正常挂载，
并顺手把端口重试收窄到真正该等的错误。

## 一、产品路径实测（不经过探针）

把设置改成"虚拟数位板 + 始终运行"、重启软件，日志给出：

```
tablet backend: starting on a background thread
tablet backend: ready (已连接虚拟数位板（端口 1，172F:0032）。)
capture start: device=HID-compliant touch pad output=True detail=已连接虚拟数位板（端口 1，172F:0032）。 mode=AlwaysOn tipDown=True
verdict at capture start: devices=2 healthy
```

同一时刻 `Diagnostics.exe hidsharp` 能看到 `172F:0032 Touchpad2Tablet Virtual Tablet`。
验证完已把设置还原（`backend=vmulti mode=Whitelist`），设备与 `usbip` 进程均无残留。

顺带确认：采集启动时自动结论是 **`healthy`**——说明首屏判定在正常工作状态下不会误报。

## 二、端口重试收窄

v1.8.6 的重试对所有 `SocketException` 都等 2 秒；现在只对
`AddressAlreadyInUse` / `AccessDenied` 这两类"上一次会话遗留"的情况重试，其它错误立即上报，
不会把真实故障拖成两秒的黑箱。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 137/137 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 自检 | 8/8 PASS |
| 产品路径 | 实测挂载成功（上面的日志），设置已还原 |
| 清理 | 无设备残留、无 `usbip` 进程、lazer 未运行 |

## 四、下一步

已派出两份子代理评审（近 6 个提交的回归风险、文档与版本一致性），结果会在下一版体现。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
