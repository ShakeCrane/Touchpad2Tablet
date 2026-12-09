# Touchpad2Tablet v1.5.1

v1.5.0 的两份子代理评审（schema 4 字段 / 描述符与发布样本实现）指出的问题修复版。核心是**让报告里的每一个数字都可信**。

## 一、"发布样本"以前不是同一帧的数据

`lastPublished` 里 `normalizedX/Y` 来自被发布的那一帧，而 `rawX/rawY` 取自设备的"最后一次解码值"——
多指帧、抬笔帧、切换设备都会刷新它。也就是说报告里那条"因果链"可能**混了两帧甚至两台设备**。

修法：
- 触点对象 `TouchPoint` 现在自带**原始 usage 值**（`RawX/RawY`），解码时就与归一化值成对产生；
- `PublishedSample` 从 `record struct` 改为**不可变 class**，由帧线程 `Volatile.Write` 一次交换、UI 线程 `Volatile.Read` 读——
  以前跨线程无同步读一个 72 字节的可空结构体，**必然**读到半新半旧的组合；
- 同一采样里再带上后端、按下状态、会话序号与设备路径；
- 会话停止、设备刷新时把样本置空，报告里加 `stale` 标记（会话序号不匹配即视为过期）。
  这样就不会再出现 `capturing:false` 却带着上一会话坐标的自相矛盾。

## 二、"指纹"以前跨机器不可比

旧字段对 **preparsed data**（Windows HID 解析器的内部结构）做 SHA-256。那份数据的布局由 `hidclass/hidparse`
版本决定，同一块触摸板在不同 Windows 上哈希不同——拿来和"已知良好设备"比对是无效的。

现在改用 `fieldSignature`：由**字段列表**派生的 SHA-256（`TouchpadDevice.Signature`，文件里本来就用于设备身份匹配），
跨机器稳定、可直接比对。

## 三、单位与同源字段

- `descriptor`：`linkCollectionNodes`（原 `linkCollections`，明确是**节点总数**，触点链路数仍看 `structure.contactLinks`）、
  `declaredInputBytes`（描述符声明，含 report id）、`observedInputBytes`（**实测**首包长度）、
  `reportIdPrefixPresent`（两者是否相等——不等就说明缓冲区省略了 id 字节，本软件已兼容）；
- `lastPublished`：`rawUsageX/Y`、`normalizedU16X/Y`（0..65535）、`mapped01X/Y`、`published01X/Y`（0..1）——
  单位写进字段名，不再让读者拿 65535 倍的量级去比比例；
- `firstContactReport` 改名 `firstDecodedContactReport`，并升级为**一次性发布**的不可变记录（`Bytes + Points + AtUtc`），
  以前"hex 有值但 points=0"的窗口不再存在；
- `runtime.gateAvailable`：未装鼠标过滤时三个 gate 计数为 `-1`，现在有明确标记说明"不是 0 次，是没安装"。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 117/117 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 报告实测 | `descriptor = {fieldSignature: 64 hex, linkCollectionNodes: 6, declaredInputBytes: 40, observedInputBytes: null(未采集), reportIdPrefixPresent: true}`；`runtime.gateAvailable=false`；`lastPublished/firstDecodedContactReport` 无会话时为 `null` |

## 五、评审确认无问题的部分

`HIDP_CAPS` 偏移（4 = `InputReportByteLength`、44 = `NumberLinkCollectionNodes`）、`Success = 0x110000` 的判定、
`DescribeDescriptor` 的调用时机（`Descriptor` 已完整、`n` 是字节长度）、异常路径不泄漏非托管内存——均经两轮独立核对通过。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
