# Touchpad2Tablet v1.15.6

性能评审的一条小账，但每秒都在付。

## 一、问题

`UpdateLiveHint` 每 **2 秒**问 4~5 次"驱动装了吗"，而 `VirtualTabletBackend.ClientPath` 每次都：

1. 读环境变量 `T2T_USBIP_PATH`；
2. 两次 `File.Exists`（Program Files / Program Files (x86)）。

全在 **UI 线程**。也就是说：**每 2 秒 15 次文件系统探测**，在整场游戏里持续发生。

## 二、修法

把解析结果缓存起来。关键是**失效点**：装完驱动后文件系统刚变过，缓存必须作废——
`InstallDriver_Click` 里现在先调 `VirtualTabletBackend.ForgetClientPath()`，再问一次。

（不失效就会得到一个最糟的结果：装成功了，程序却说没装。）

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **448**/448（新增 3 例） |
| 证据 | 新增 **A117** |

## 四、下一轮

性能评审剩两条：**每帧 1–3 KB 分配的进一步优化**（`Slots()` 每帧重算三次、`ushort[128]` 每槽分配）与
**URB 跟踪上限**。下轮做前者里风险最低的一处：把 `Slots()` 结果按 reportId 缓存。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
