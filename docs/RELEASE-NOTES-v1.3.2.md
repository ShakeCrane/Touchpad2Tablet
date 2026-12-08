# Touchpad2Tablet v1.3.2

两轮子代理评审的修复集中在这一版：**别人的触摸板为什么"一个触点都没有"**，以及几处会让界面卡住或静默失效的实现缺陷。

## 一、触点解码：以"真正在接触的槽位"为准

评审指出并已确认的三条：

1. **`ContactCount == 0` 不代表没有手指。** 不少厂商只在多指手势时才填这个字段（单指时给 0）。旧逻辑把
   "count 为 0" 直接当成抬手，于是单指永远是"0 触点帧"——**光标一动不动**，而这正是"Windows 里能用、这里读不到"的形态。
2. **count 比实际在接触的少。** 旧逻辑按 count 截断，多出来的触点被静默丢掉（两指时笔会粘在旧手指上）。
3. **混合模式跨帧累积会被 Scan Time 变化打断。** 两指分两帧落下、或设备每帧都更新扫描时间时，前一帧收到的触点
   被丢弃，永远拼不出帧。

现在 `ContactFrames.Push` 是**无状态**的：只报告"这一帧里真正 in-range 的触点"，`ContactCount` 取观测值，
**永远不为了凑数而等待下一帧**；多指手势会以连续的单触点帧到达（本软件本来就只支持单指）。

## 二、实现缺陷（评审给的行号，逐条修）

| 问题 | 后果 | 修法 |
|---|---|---|
| `_captureStopping` 只在"启动失败"分支复位 | 第一次停止后该标志**恒为 true**：真实输出故障被当"停止期噪声"吞掉、`HandleVMultiOutputFailure` 永不执行、而且**每帧写一次同步日志**压在输入线程上 | 改为"新会话建立时"复位 |
| `receiver.Dispose()` 在 UI 线程做**无超时**的 `thread.Join()` | 读线程卡在内核写里时窗口直接无响应（看门狗也救不回） | 改为 `Join(2000)`，超时记日志 |
| 预览限速只有前沿、没有尾帧补偿 | 抬手那一帧若落在 16 ms 窗口内被丢掉，预览会一直停在"手指还按着" | 被节流时登记一次补渲染 |
| `Stop()` 不幂等，`Dispose()` 又排一次 shutdown | 每次停会话排两个 detach，下一次 attach 因"上次卸载未完成"被拒 → 静默退回 VMulti | `Stop()` 幂等化 |
| 退出时没有人等待队列里的 detach | 进程先走，虚拟设备作为**幽灵 HID** 留在系统里 | 关闭窗口时等待最多 3 秒 |
| 设置保存失败只写状态栏、不重试 | 映射/后端在下次启动时悄悄回滚，日志里没痕迹 | dirty 标记 + 下次重试 + 写日志 |

## 三、读取器：修一个越界隐患 + 补计数

- 第二次 `GetRawInputData` 报告的 `size` 可能比第一次小，`size - header - 8` 在无符号运算下**下溢成几十亿**，
  原本的上界检查反而通过 → `Marshal.Copy` 越界。现在先判 `size < header + 8`。
- 新增计数：`shortPackets`、`handleMismatchDrops`（**报告属于别的 HID 句柄——"Windows 里正常但一条都收不到"的典型**）、
  `malformedReports`、`unexpectedReportLengths`，以及帧装配层的 `impossibleCounts / duplicateContacts / contactCountDisagreements`。
- `FirstRawReport` 改为 `Volatile` 读写（读线程写、UI 线程导出报告时读）。

## 四、诊断报告升到 schema 2

每个设备的 `observed` 现在把**每一条失败路径**都列出来：

```json
"observed": {
  "rawReports": 812, "framesDecoded": 806, "framesWithNoContacts": 775, "maxContactsSeen": 2,
  "shortPackets": 0, "handleMismatchDrops": 0, "malformedReports": 0, "unexpectedReportLengths": 0,
  "noMatchingSlots": 0, "noContactCountField": 0, "noContactCountValue": 0, "reportIdFallbackUsed": 0,
  "impossibleCounts": 0, "duplicateContacts": 0, "contactCountDisagreements": 0
}
```

判读顺序：`rawReports == 0` → 收不到报告；`rawReports > 0` 而 `framesDecoded == 0` → 看
`handleMismatchDrops / noMatchingSlots / noContactCountValue`；两者都有但 `framesWithNoContacts` 高 →
触点没被判为"在接触"；`contactCountDisagreements > 0` → 该设备的 count 不可信（本版已不依赖它）。

## 五、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **117/117**（新增：count=0 仍有触点、count 少报不丢触点、混合模式逐帧交付） |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 报告 | schemaVersion=2，`observed` 含全部失败计数 |

## 六、仍然做不到的

我只有一颗内建触摸板（`27C6:0F9A`），无法在 `2808:0222` 那类设备上实跑。上面的判断来自协议规则与两轮独立评审，
并且现在每一处都有单元测试或计数固定住行为；如果升级后仍无触点，schema 2 的报告会直接指出卡在哪一步。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
