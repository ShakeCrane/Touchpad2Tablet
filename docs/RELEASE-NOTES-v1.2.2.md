# Touchpad2Tablet v1.2.2

这一版来自你对一份诊断报告的实际使用：**报告本身缺了排障最需要的几项**，而且这台机器上出现了
"两个触摸板"的情况。两处都改了。

## 一、诊断报告现在能直接排障

之前报告只有触摸板的 HID 描述符和四个区域设置，拿到手无法判断"为什么没反应"。现在补上：

**每个触摸板**多了两个字段：

```json
"selected": true,
"connection": "integrated (HIDI2C)"     // 或 "usb"
```

**设置段**补上了真正决定行为的部分：

```json
"selectedDevicePath": "\\\\?\\HID#TOPS010&Col03#...",
"OutputBackend": "vmulti",              // 或 tablet
"OutputMonitorMode": "all",
"TipDownOnContact": true,
"SuppressNativeMouseMove": true,
"RotationDegrees": 0,
"PenPressure": 2048,
"usbipClientFound": true                // USB/IP 客户端是否就位
```

实测（本机生成的报告）：两个触摸板分别标为
`0x27C6:0x0F9A selected=True connection=integrated (HIDI2C)` 与
`0x046D:0xC548 selected=False connection=usb`，设置段显示后端 `vmulti`、驱动已就位。

## 二、默认选择优先"内建面板"

罗技 C548 这类 USB 接收器**也会暴露一个 PTP 触摸板集合**（117 × 75.5 mm、29 字节报告、12 位坐标）。
以前"面积最大者优先"只是碰巧选中内建面板（123.952 × 80.01 mm 略大）。现在规则改成：

1. **优先非 USB 设备**（路径里没有 `VID_` 的 HIDI2C 内建面板）；
2. 同为内建或同为 USB 时，再比物理面积；
3. 面积相同再比报告长度。

这样新装或清空选择后，不会绑到一个"看起来像触摸板、实际什么都没报"的接收器集合上。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 106/106 |
| 构建 | `tools\build-all.ps1`：5 个项目全部通过 |
| 报告字段 | 实测生成的 JSON 含 `selected` / `connection` / 后端 / 点击方式 / 过滤状态 / `usbipClientFound` |
| 默认选择 | 本机 2 个触摸板，选中内建 `27C6:0F9A`（路径不含 `VID_`） |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
