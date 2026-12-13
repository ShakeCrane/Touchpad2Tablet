# Touchpad2Tablet v1.15.26

测试评审指出：`UsbIpServer` 的传输路径、`UrbTracker`、`VirtualTabletState` **各自被孤立测过，但从未连起来**——
而这条链路正是游戏拿到笔的路径。

## 一、现在它跑起来了

两个新测试（回环随机端口，真实 TCP）：

```
import  →  提交 interrupt-IN URB  →  Publish(1000, 2000, tip=true, pressure=500)  →  收到 RET_SUBMIT
```

断言：命令是 `RET_SUBMIT`、状态 0、`ActualLength=8`、载荷**逐字节等于** `TabletPenReport.Build(...)`。

第二个测试：提交后再 `unlink`，断言服务端按协议语义回 **`RET_UNLINK`**（状态 0），而不是伪造一份带数据的完成。

## 二、写测试时被真实协议纠正了两次

这两点以前**没有任何测试触碰过**：

1. 完成报文是 **URB 联合体**（48 字节），不是操作头——按操作头解析会得到 `command=4, status=7` 这种垃圾；
2. 取消的应答是 `RET_UNLINK`，不是 `RET_SUBMIT`。我第一版断言错了，测试立刻纠正了我。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **507**/507（新增 2 例，真实网络回环） |
| 证据 | 新增 **A138** |

## 四、下一轮

评审剩下的缺口：`MainWindow`（3960 行）与设备枚举仍从未被真正执行。下一轮继续把可测的部分往外挖。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
