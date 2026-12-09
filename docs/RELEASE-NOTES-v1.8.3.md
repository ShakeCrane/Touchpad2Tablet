# Touchpad2Tablet v1.8.3

这一版补上了一条我一直没验证过的链路：**虚拟数位板到底有没有真的出现在 Windows 里、游戏能不能枚举到它**。

## 一、新探针 `tablet-visible`

它自己起 USB/IP 服务器、用签名客户端 attach，然后**像游戏那样**去看设备。本机实测：

```
server: listening on 127.0.0.1:3240 busid=1-1
  device present      PASS  172F:0032 Touchpad2Tablet Virtual Tablet
  digitizer           PASS  interface=0x0D/0x01 (0x01=Digitizer by design, 0x02=Pen)
  raw input visible   PASS  usage page 0x0D (this is what a game enumerates)
  report length       PASS  8B (expected 8B)
  endpoint delivery   PASS  3 report(s) handed to the host, submits=26
PASS: the virtual tablet is visible to Windows as a pen digitizer and streams reports
```

四件事一次说清：

1. **Windows 真的枚举到它了**（HID `172F:0032`，产品名 `Touchpad2Tablet Virtual Tablet`）；
2. **顶层是 `Digitizer(0x0D/0x01)` 而不是 `Pen(0x0D/0x02)`——这是刻意的**：用泛型 Digitizer 可以避免 Windows
   把它当成自己的笔设备、抢走游戏的手势；
3. **Raw Input 设备列表里能看到它**（`usage page 0x0D`）——这才是游戏真正枚举的东西；
4. **中断端点真的在送数据**（3 条报告被交给宿主，submits=26）。

## 二、自检现在是 7 项

```
system information / touchpad discovery / USB/IP self test / VMulti pen latency
absolute pipeline 8 points / tablet press drag and lift / virtual tablet visible
```

本机 7/7 PASS，退出码 0。

## 三、写探针时发现的三个自己的错误（都已修）

| 错误 | 现象 | 修正 |
|---|---|---|
| 服务器监听随机端口 | `attach` 报"远程计算机拒绝网络连接"——`usbip.exe` **只能**连默认端口 | 固定 3240，并给出"端口被占用"的明确提示 |
| 期望报告长度 `Length + 1` | 9B vs 实测 8B | `TabletPenReport.Length` 已含 report id，按它比较 |
| 要求 `Pen(0x02)` 集合 | 报 FAIL，但设备实际正常 | 判据改为 `Digitizer(0x0D)`，并在输出里注明设计意图 |

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 137/137 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 自检 | 7/7 PASS（含新探针） |
| 残留 | 探针结束后无 `usbip` 进程残留、无挂载设备 |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
