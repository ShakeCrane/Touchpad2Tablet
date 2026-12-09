# Touchpad2Tablet v1.5.0

把上一轮评审剩下的报告缺口补齐，诊断报告升到 **schema 4**。"看到就能修"这条，到这里算是完整了。

## 一、新增：设备描述符摘要与指纹

```json
"descriptor": { "linkCollections": 6, "inputReportBytes": 40, "fingerprint": "7525E2C57B87B90E" }
```

- `linkCollections`（`HidP_GetCaps` 的 `NumberLinkCollectionNodes`）说明触点字段是集中在一个集合里还是分散在多个
  ——这正是"同一个名字、不同行为"的设备之间的关键差别；
- `inputReportBytes` 与实测报告长度对照，能立刻看出"描述符说 40 字节，实际收到 30 字节"这类不一致；
- `fingerprint` 是描述符的 SHA-256 前 16 位：两台外观相同、行为不同的触摸板从此可以区分，也能做已知兼容设备库。

## 二、新增：首帧改为"第一条真正含触点的报告"

```json
"firstContactReport": { "length": 40, "points": 1, "hex": "04C2…" }
```

以前存的是**会话的第一条报告**，那通常是空闲帧（全 0），拿它当证据会把人引向"收到帧但全是 0"的错误结论。
现在只在真的解码出触点时才存，并附上解码出的触点数。

## 三、新增：发布前最终像素样本

```json
"lastPublished": {
  "rawX": 812, "rawY": 402,
  "normalizedX": 38124, "normalizedY": 21311,
  "mappedX": 0.3811, "mappedY": 0.2130,
  "publishedX": 0.3811, "publishedY": 0.2130,
  "backend": "tablet", "tip": true,
  "outputMonitorMode": "index", "outputMonitorIndex": 1,
  "atUtc": "2026-12-09T03:52:10Z"
}
```

四段链路一次看全：**原始 usage → 归一化 → 区域映射 → 实际发布值**，并带上后端、按下状态与显示器模式。
"只有左上能动""上下颠倒""多屏时落在另一块屏"这三类问题，现在不必再猜。

## 四、新增：枚举时刻

```json
"discovery": { "discoveredAtUtc": "2026-12-09T03:51:26Z", "rawDevices": 29, … }
```

报告生成用的是上一次枚举的结果，没有时间戳就无法判断"这份 discovery 是不是几小时前的、设备可能已经热插拔过了"。

## 五、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 117/117 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 报告实测（本机） | `schemaVersion=4`；顶层含 `lastPublished / firstContactReport`；`discovery.discoveredAtUtc` 有值；`observed.descriptor = {linkCollections:6, inputReportBytes:40, fingerprint:"7525E2C57B87B90E"}` |

## 六、读报告的最短路径（现在）

1. `inputRegistration.succeeded` → 注册失败看 `win32Error`；
2. `runtime.serviceActive / emergencyPaused / testListening / receiverAlive` → 为什么没在采集；
3. `discovery.accepted == 0` → 看 `rejected[].Reason`；
4. `observed.rawReports` → 有没有报告；`handleMismatchDrops` 说明是不是选错了集合；
5. `framesDecoded` / `framesWithNoContacts` / `slotValueMissing` → 解码卡在哪一步；
6. `lastPublished` → 位置/方向/多屏问题一次看全。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
