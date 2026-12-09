# Touchpad2Tablet v1.4.0

按"诊断要详细到能远程修"的要求，把评审指出的最后几块证据补上：**注册结果、被丢弃的设备、时间戳、原始坐标样本**。
报告升到 **schema 3**。

## 一、新增：`inputRegistration`

```json
"inputRegistration": { "attempted": true, "succeeded": false, "win32Error": 87 }
```

`RegisterRawInputDevices` 是"能不能收到触摸板报告"的第一道门。它失败时界面只会显示"未在监听"，
现在连**Win32 错误码**一起进报告（`87` = 参数错误、`5` = 拒绝访问等）。

## 二、新增：`discovery`（含被丢弃的设备与理由）

```json
"discovery": {
  "rawDevices": 29, "nonHidDevices": 6, "hidDevices": 23, "accepted": 2,
  "rejectedCount": 21, "rejectedNotListed": 0,
  "rejected": [
    { "Vendor": 0, "Product": 0, "UsagePage": 13, "Usage": 2, "Reason": "usage page/usage is not 0x0D/0x05" },
    { "Vendor": 255, "Product": 47820, "UsagePage": 65280, "Usage": 2, "Reason": "usage page/usage is not 0x0D/0x05" },
    { "Vendor": 0, "Product": 0, "UsagePage": 13, "Usage": 5, "Reason": "no complete contact slots (…)" }
  ]
}
```

这才解释得了"设备在 Windows 里正常、应用里连列表都没有"：以前枚举的 5 条丢弃路径只写调试输出。
现在每个被丢弃的 HID 集合都带着 VID/PID、usage 页/用途与理由（列表上限 24 条，其余只计数）。

## 三、新增：每个设备的时间戳与原始坐标样本

```json
"firstReportAtUtc": "2026-12-09T00:12:31Z",
"lastReportAtUtc":  "2026-12-09T00:14:02Z",
"lastSample": { "rawX": 812, "rawY": 402, "normalizedX": 38124, "normalizedY": 21311,
                "declaredAxisMinX": 0, "declaredAxisMaxX": 1487 }
```

- 首/末报告时间 → 判断"从来没收到过"还是"收到过又断了"；
- `lastSample` 把**原始 usage 值**和**归一化后的值**并列：C 类故障（位置/方向不对、只有左上能动）从此可以只看报告定位，
  不用再猜是描述符读错还是映射错。
- `runtime` 里还补了 `captureStartedAtUtc` 与 `receiverStartupError`（读线程启动失败的真实异常文本，
  以前只写日志）。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 117/117 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 报告（本机实测） | `schemaVersion: 3`；顶层键含 `inputRegistration / discovery / runtime / firstRawReport`；`discovery` 记录 29 个原始设备、23 个 HID、2 个接受、21 个被拒并逐条给出理由 |

## 五、读报告的固定顺序（写进发布说明，也写进 docs）

1. `inputRegistration.succeeded == false` → 注册失败，看 `win32Error`；
2. `runtime.capturing == false` → 会话没起来，看 `sleep/easy` 的 `receiverStartupError`；
3. `discovery.accepted == 0` → 设备没被接受，看 `rejected[].Reason`；
4. `rawReports == 0` → 收不到报告，看 `handleMismatchDrops / shortPackets`；
5. `rawReports > 0` 而 `framesDecoded == 0` → 解码失败，看 `noMatchingSlots / noContactCountField / noContactCountValue`；
6. 有帧但位置不对 → 看 `lastSample` 的 raw 与 normalized 是否与 `declaredAxis*` 相符。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
