# Touchpad2Tablet v1.8.5

**上一版说错了，这一版更正。** v1.8.4 声称"lazer 看不到虚拟数位板"，那是我的取样错误——设备当时并没有真正挂载。
本次用同一进程内"自己挂载 → 立刻枚举 → 启动游戏"的方式复验，结论是**可以**。

## 一、证据（lazer 自己的日志）

`%APPDATA%\osu\logs\*.input.log`：

```
[OpenTabletDriverHandler] Detect: Found tablet 'Waltop Slim Tablet 5.8"'
[OpenTabletDriverHandler] Tablet detected (vid5935), searching for usable configuration...
[OpenTabletDriverHandler] Device: Initializing device 'Touchpad2Tablet Virtual Tablet' \?\hid#vid_172f&pid_0032#...
[OpenTabletDriverHandler] Device: Using report parser type '...Genius.GeniusReportParserV2'
```

同一进程内的枚举对比（新工具 `tools/OtdEnumProbe`）：SetupAPI **31** 个 HID 接口、**HidSharpCore 31** 个
（含 `172F:0032`）——OTD 使用的库确实能看到该设备，两个列表没有差集。

## 二、为什么上一版会错

我先前用"后台探针挂着设备 + 另起进程枚举"的方式取样，那个后台探针中途退出了，于是枚举到的是"没有设备"的状态，
而 `No tablets were detected.` 这句在**没有设备**时同样会出现。教训很具体：

- 结论必须以**同一时刻、同一进程**的证据为准；
- 我把"没挂载"的日志当成了"挂载了也看不到"。

## 三、新增：可复现的复验工具

```
tools\OtdEnumProbe\bin\Release\net10.0-windows\OtdEnumProbe.exe --attach --hold 150
```

它自己起 USB/IP 服务、自己 `attach`、然后**用 OTD 真正使用的 HidSharpCore** 与 SetupAPI 各枚举一次并对比；
`--hold` 保持设备挂载，好让你在这段时间里启动游戏。步骤已写进 `docs/VERIFY.md` §3.10。

## 四、已知无害现象

lazer 启动日志里会有：

```
Device: Failed to set device feature: 02-04-00   （以及 02-02-00、02-10-01）
```

那是 Waltop 配置里的 `FeatureInitReport`。我们的描述符没有 feature report，Windows 的 `HidD_SetFeature`
因此失败，OTD 只按 warning 处理，不影响识别与输入。文档里已注明，避免被当成故障。

## 五、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 137/137 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| lazer 识别 | 实测通过（上面的日志） |
| 清理 | 无 `usbip` 进程、端口 3240 空闲、设备已卸载、lazer 已关闭 |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
