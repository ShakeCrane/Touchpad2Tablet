# Touchpad2Tablet v1.0.3

补丁版。修的是**新用户第一次打开**时的体验，这一类问题只有"干净配置"才暴露出来。

## 修了什么

**全新配置下不会自动选中触摸板，导致"软件看起来是坏的"。**
本机有两份自称 `HID-compliant touch pad` 的集合（117×75.5 mm 的一个和 124×80 mm 的内建面板），旧规则
只在"恰好一个设备"时才自动选中，两个设备时列表保持未选中 → 没有设备就没有采集，新用户打开只看到
一个红色状态和完全没反应的软件。

- 没有保存过选择时，默认选**物理面积最大**的那个（本机即内建 TOPS010 面板），面积相同再比报告长度，
  最后才用第一个；
- **首次运行不再最小化到托盘**，窗口直接打开，让用户看到发生了什么；
- 设备枚举与最终选中的设备写进日志（`devices: found=2 selectedIndex=1 ... using 'HID-compliant touch
  pad' 27C6:0F9A`）——这条日志正是把这个问题定位出来的原因。

已有配置不受影响：保存过的设备仍然优先。

## 验证

| 项 | 结果 |
|---|---|
| 干净配置首启 | PASS：`settings.json` 里 `SelectedDevicePath` 指向 `TOPS010`，`StartMinimized=false` |
| 已有配置 | PASS：仍使用保存的设备，未改动 |
| 单元测试 | 76/76 |
| 构建 | 本机 Release + GitHub Actions（windows-latest）通过 |

顺带一提：`docs/VERIFY.md` 里第 6 节的"干净首启"现在可以照着重现（改名 `%LOCALAPPDATA%\Touchpad2Tablet`
后启动，看 `settings.json` 与日志）。

## 校验值

发布包的 SHA-256 写在 GitHub 发布页正文末尾。
