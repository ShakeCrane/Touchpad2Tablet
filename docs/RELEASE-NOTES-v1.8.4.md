# Touchpad2Tablet v1.8.4

这一版没有新功能。它做了一件更重要的事：**把一条我一直当作"已验证"的说法查穿了，并把证据和更正一起发出来**。

## 一、查穿的东西：lazer 其实还看不到虚拟数位板

我在设备挂载期间启动 osu!lazer，读它自己的日志（`%APPDATA%\osu\logs\*.input.log`），只有一行：

```
[OpenTabletDriverHandler] Detect: No tablets were detected.
```

也就是说：**"切到虚拟数位板就能让 lazer 的 Tablet 设置生效"这句话目前不成立。**

## 二、排除掉的假设（新探针 `tablet-visible`，7 项全 PASS）

| 条件 | 结果 |
|---|---|
| Windows 枚举到 HID 设备 | PASS `172F:0032 Touchpad2Tablet Virtual Tablet` |
| 顶层 usage 不在 OTD 的 `RestrictedHIDs` 名单 | PASS `0x0D/0x01`（`Pen 0x02` 反而会被过滤） |
| `InputReportByteLength` | PASS 8（Report ID 1 + 数据 7） |
| 像 OTD 那样打开设备（CreateFile 无权限 + 共享读写 → `HidD_GetAttributes` → `HidD_GetPreparsedData`） | PASS |
| Raw Input 列表可见（游戏枚举的就是这个） | PASS usage page `0x0D` |
| 中断端点有数据 | PASS 3 条/3 秒 |

顺带得到了一个**硬约束**（上游源码取证）：OpenTabletDriver 的 HID 层把
`Pen(0x02)` / `TouchScreen(0x04)` / `TouchPad(0x05)`、以及 Generic Desktop 的指针/键盘类
放进"不可用"名单（`CanOpen=false`）并直接过滤。所以虚拟数位板顶层**必须**保持 `Digitizer(0x01)`——
这条已经写进 `TabletDescriptors.cs` 的描述符注释里，防止将来有人"顺手改成 Pen"把整条路堵死。

## 三、因此改掉的对外说法

- README 的后端对比表：虚拟数位板一栏从"lazer 的 Tablet 设置真正生效"改为
  "设备确实被 Windows 枚举为数字化仪；**但 osu!lazer 目前仍未识别到它**，正在排查"；
- 表格上方加了一段说明：在查清之前，虚拟数位板视为**实验特性**，日常（含 lazer）用 VMulti 虚拟笔是稳定的；
- `docs/PROJECT-STATUS.md` 记录了 P0 现象、排除表与下一步（用 HidSharpCore 复现 OTD 的枚举）。

## 四、自检工具的增强

- `tablet-visible` 新增两项检查：**OTD 接受规则**与**像 OTD 一样打开设备**；
- 新增 `--hold <秒>`：自检通过后把设备留在系统里，好让游戏在设备存在时启动（复验用）。

## 五、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 137/137 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 自检 | 7 项全 PASS（含新增两项） |
| 清理 | 无 `usbip` 进程、端口 3240 空闲、设备已卸载、lazer 已关闭 |

## 六、下一版要做的（已记录）

在诊断工具里直接引用 **HidSharpCore**（OTD 真正使用的库）复现枚举，定位"SetupAPI 看得见、HidSharpCore 列不出"
的那一步；确认后再决定是否需要更换 attach 方式（本地物理 HID / VHF 变体）。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
