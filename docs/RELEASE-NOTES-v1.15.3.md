# Touchpad2Tablet v1.15.3

性能评审的结论很干脆：**结构上安全**（没有无界集合、没有 LOH 分配、没有随时间的 O(n)、跨线程只用 `BeginInvoke`、
钩子无锁无分配）。真正的风险集中在几处"只有跑几小时才看得出来"的开销——这一版先修掉四处。

## 一、4 Hz 全量重绘，在最常见的状态下

`UpdateActivationStatus` 的短路条件是：

```csharp
if (current == _renderedStatus && SelectedDevice is not null) return;
```

**只要没识别到触摸板，这个短路永远不成立**——而那正是"挂机几小时"的机器的状态。于是每 250 ms 重绘整页
（15 个 TextBlock + 清单 + 诊断分析）。注释里写"已修"，但那个 `&&` 把修复在关键时刻关掉了。

现在把设备名并入快照比较，没设备也能短路。

## 二、每秒四次 SetupAPI 全量枚举

清单组装里有 `ForeignPen = FindForeignPen()`，而它是逐设备 `CreateFile` + `HidP_GetCaps` 的**全量 HID 枚举**。
它在"这一帧有没有变化"的比较**之前**执行——等于每秒四次白白枚举。

现在挪到比较之后：只有真的要重绘清单时才枚举。

## 三、每帧一条同步日志

`--trace-reports` 下 "tablet report: out of range" **每个空帧写一行**（手指静止就会持续产生空帧），
而 `AppLog.Write` 是**同步 open/append/close + 进程级锁**，UI 线程也在抢这把锁。
现已按 **1 秒一次**节流（`Interlocked.CompareExchange`，无锁）。

## 四、关闭时漏解绑一个系统事件

`DisplaySettingsChanged` 只订阅没解绑。已补。

## 五、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **437**/437（新增 4 例） |
| 证据 | 新增 **A114** |

## 六、下一轮

评审里更大的两项留到下一轮：**日志队列化**（帧线程只入队，单线程落盘）与**拔线后的 2 秒枚举移到线程池**。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
