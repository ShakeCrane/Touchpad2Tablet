# Touchpad2Tablet v1.4.2

第三轮子代理评审（解码器 / 预览与线程 / 报告 schema 3）的修复集中版。其中两条是**会崩或会冻结**的缺陷。

## 一、崩溃与冻结（评审给的路径，已修）

1. **读线程退出时抛未处理异常 → 进程崩溃。** `receiver.Dispose()` 在 `Join(2000)` 超时后仍然释放了
   `ManualResetEvent`，而被放弃的读线程之后在 `finally` 里 `ready.Set()` → `ObjectDisposedException`
   在后台线程上没人接 → 进程直接终止。
   现在：只有 Join 成功才释放，`ready.Set()` 也包了保护，并新增 `DisposedCleanly` 供调用方判断。
2. **UI 线程可能无限期卡住。** 读线程卡在同步 HID 写里并持有输出锁时，旧代码在 UI 线程继续
   `_vmultiOutput.Release()` → 抢同一把锁，2 秒预算形同虚设。
   现在：`DisposedCleanly == false` 时把释放丢到线程池，UI 线程只做状态切换。
3. **预览尾部重绘永久失效。** `ScheduleTrailingPreview` 从**接收线程**创建 `DispatcherTimer`，那个线程没有
   dispatcher 循环，timer 永不触发，`_previewTrailingScheduled` 卡在 `true`——抬手帧落在 16 ms 窗口内时预览
   会永远停在"手指还按着"。现在改到 UI 线程投递并复用同一个 timer。

## 二、触点解码（第二轮评审）

| 问题 | 修法 |
|---|---|
| `count > 127` 时整帧丢弃（与"count 只是参考"自相矛盾，还会丢掉本来能解码的触点） | 只计数，照常返回触点；两个测试改成"不丢触点" |
| 厂商把 Contact ID 恒报 0 → 整帧被判重复而丢弃 | 按 ID 去重保留首个，计数器改名 `duplicateContactsIgnored` |
| `reportIds.Count == 1` 判定用的是**全部字段**，组合设备（同时有鼠标/笔集合）会永久失去 ID 回退 | 改用"真正带触点槽位的 report id"判定 |
| 回退时只换了 id，没把**缺失的 ID 字节补回缓冲区**，之后每个 HidP 调用都读错偏移 → 永远 0 触点 | 前插 ID 字节，用新缓冲区解码 |
| 单个 link 取值失败就丢掉整帧其它可解码触点，且无计数 | 改为跳过该 link 并计 `slotUsagesFailed / slotValueMissing` |

## 三、诊断报告（schema 3 复查）

- `runtime` 补上**为什么没在采集**：`serviceActive / testListening / emergencyPaused / receiverAlive`；
- `captureStartedAtUtc / sessionCpuMs` 在停止时清空，不再让"已结束的会话"读起来像"正在进行"；
- `privacy` 修正为与内容一致：`devicePathsIncluded=true`、`touchCoordinatesIncluded=true`（报告里确实有设备路径与坐标）；
- `lastSample` 只取**真正在接触**的槽位，不再取未接触 link 的陈旧值。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **117/117**（含随语义更新的 2 个） |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 报告实测 | `runtime` 含 19 个字段（含 `serviceActive/testListening/emergencyPaused/receiverAlive/sessionCpuMs`）；`privacy` 与内容一致；`observed` 含 15 个计数 + 时间戳 + `lastSample` |

## 五、仍然存在的已知限制

- `ContactFrames` 现在是"以在接触的触点为准"，混合模式设备的两指捏合会以连续单触点帧到达（本软件只支持单指）；
- 报告评审还提到几项更细的观测（发布前的最终像素值、描述符摘要、枚举时刻），已记录在 `docs/PROJECT-STATUS.md`
  的待办里，留待后续版本。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
