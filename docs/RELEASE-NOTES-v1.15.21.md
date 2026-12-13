# Touchpad2Tablet v1.15.21

并发评审给出的结论很直接：**全代码最危险的一处是"帧路径没有会话身份"**。

## 一、两条线程都认为自己拥有这支笔

停止采集时：

```csharp
receiver.Dispose();   // 内部 Join(2000)
```

源码注释自己承认："如果 2 秒内没退出，就**放弃**，让它继续跑"。而此时：

- `Receiver_Frame` 是**无参数回调**，挂在 `_captureStopping`、`_penContactId`、`_vmultiOutput`、`_tablet`
  这些**全局**状态上；
- 新会话开始时 `_captureStopping` 会被**清回 false**。

于是一条被放弃的旧线程可以把新会话的结束判断骗过去：它写一笔、触发一次"输出失败"、让**健康的新会话被拆掉**，
形成 stop/start 风暴；或者把自己的抬笔状态写进新会话，让笔留在按下状态。

## 二、修法：每个会话一个编号

```csharp
var generation = Interlocked.Increment(ref _frameGeneration);
_receiver.Frame   += frame => Receiver_Frame(frame, generation);
_receiver.Error   += error => Receiver_Error(error, generation);
_receiver.Removed += ()     => Receiver_Removed(generation);
```

三个回调首行都是：

```csharp
if (generation != Volatile.Read(ref _frameGeneration)) return;
```

旧线程再醒来，只会发现自己的编号已经过期，**什么也不做**。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **490**/490（新增 3 例） |
| 证据 | 新增 **A133** |
| 行为常量 | 已补进 `TIMINGS.md` 3.47（宽限期、重试、去抖等 8 项及"删掉会怎样"） |

## 四、下一轮

并发评审还有几条：`_areaSnapshot` 结构性撕裂（48 字节 struct 非原子赋值，拖滑块时单帧跳位）、
`NativeMouseGate.IsShutDown` 恒真导致 hook 线程泄漏、`RecoverRemovedDeviceIfAny` 与 `RefreshDevices`
并发跑枚举污染诊断计数。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
