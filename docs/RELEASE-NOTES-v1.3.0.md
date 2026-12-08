# Touchpad2Tablet v1.3.0

按你的三点要求做的：**兼容性更硬**、**诊断详细到能远程修**、**界面回归简单**。

## 一、别的设备上"读不到触点"：修了两处解码器假设

你给的报告是 `2808:0222`：**30 字节报告、5 个触点 link、逻辑上限只有 1487×1011**——和我这台
（40 字节、4680×3120）几乎处处不同。解码器本来就是按 HID 描述符通用解析的，但有两处**隐含假设**会让
这类设备"一个触点都读不到"：

1. **按 link 顺序取触点。** 有些触摸板每帧只报一个触点（hybrid 模式），而"在接触的那一路"未必是 link 1。
   旧逻辑取前 N 个 slot，于是把未接触的那一路当成了触点，最终得到"0 个触点"的帧 → 光标不动。
   现在**优先取真正处于接触状态的槽位**，不够才用未接触的补。
2. **假定原始报告首字节就是 Report ID。** 少数设备/驱动栈里缓冲区不带 ID 前缀，旧逻辑会因此永远匹配不到
   slot（`Decode` 直接返回 null，一个字都不动）。现在：若设备只声明了一个 Report ID，就回退使用它，
   并把这个"回退"记进计数器。

另外补了运行时计数器（原始报告数、解码成功数、空帧数、各失败原因计数、最大触点数），
这些会直接出现在诊断报告里——下次再有"没反应"，报告能说明是"根本没收到报告"还是"收到了但解码失败、为什么"。

## 二、诊断报告：从"能看"到"能修"

新增两大块：

**每个触摸板**

```json
"structure": { "contactLinks": 5, "reportIds": [4], "fieldCount": 30,
               "hasTipSwitch": true, "hasContactId": true, "hasContactCount": true,
               "hasConfidence": true, "hasScanTime": true },
"observed":  { "rawReports": 812, "framesDecoded": 806, "framesWithNoContacts": 775,
               "maxContactsSeen": 2, "noMatchingSlots": 0, "noContactCountField": 0,
               "noContactCountValue": 0, "reportIdFallbackUsed": 0 }
```

**顶层运行时**

```json
"runtime": { "capturing": true, "outputBackend": "tablet", "virtualTablet": "running",
             "selectedDevice": "HID-compliant touch pad", "deviceCount": 2,
             "mouseFilter": "installed", "frames": 812, "singleFrames": 30,
             "multiFrames": 7, "penWrites": 30, "gateSuppressed": 0, "gatePassed": 41,
             "gatePromoted": 0, "lastInputError": null },
"firstRawReport": { "length": 30, "hex": "04C2..." }
```

`firstRawReport` 是**首帧原始字节**（最多 64 字节），隐私声明的 `rawInputReportsIncluded` 会同步变成
`true`——它正是判断"报告长度/ID/布局对不对"的最后一块拼图。

## 三、界面回到"上手就能用"

- **开始**页只留三样：当前状态、**应用推荐设置**、工作时机四选（"开袋即食"这个说法去掉了）；
- 后端选择、显示器范围、点击方式、压力、原生过滤、开机启动、检查更新 → 全部移进**「高级设置」**；
- 触点测试、检查结果、诊断报告还是单独的**「诊断」**页。

现在的页签是：**开始 / 手感 / 高级设置 / 诊断**，第一屏没有任何"要先懂概念才能点"的东西。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 106/106 |
| 构建 | `tools\build-all.ps1`：5 个项目全部通过 |
| 页签与内容 | UIAutomation 实测：`开始 / 手感 / 高级设置 / 诊断`；「启动与窗口行为」「检查更新」「输出范围」均在「高级设置」；「触点测试/检查结果/诊断报告」在「诊断」 |
| 诊断报告 | 本机生成含 `structure` / `observed` / `runtime` / `firstRawReport` 与 `rawInputReportsIncluded` |

## 五、还没做到的（诚实列出）

- 我手上只有一颗内建触摸板（`27C6:0F9A`），**无法在 `2808:0222` 那台机器上实跑**；上面两处解码器修复是
  基于"这类设备会怎样触发旧假设"的推演 + 代码级论证。
- 因此**下一次的诊断报告才是真正的判据**：如果那台机器升级后 `rawReports > 0` 而 `framesDecoded` 仍为 0，
  报告里的 `noMatchingSlots / noContactCountValue / reportIdFallbackUsed` 会直接指出卡在哪一步。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
