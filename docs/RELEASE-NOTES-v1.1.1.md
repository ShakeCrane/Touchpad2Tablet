# Touchpad2Tablet v1.1.1

修 issue [#1](https://github.com/ShakeCrane/Touchpad2Tablet/issues/1)：**发布包里没有虚拟数位板所需的驱动**。

## 问题

虚拟数位板后端需要已签名的 USB/IP 客户端驱动（Windows 只加载微软签名的内核驱动，我们无法自带一个）。
之前的包只带了安装脚本，脚本在运行时去 GitHub 下载——于是：

- 离线或公司网络的机器装不上；
- 用户看不出"为什么 lazer 里读不到数位板"，因为脚本根本没跑过。

## 现在

发布包**直接带上驱动安装器** `tools/drivers/USBip-0.9.8.1-x64.exe`（24.9 MB，BSD-2-Clause，微软签名）：

```
Touchpad2Tablet-v1.1.1/
├─ Touchpad2Tablet.exe
├─ tools/
│  ├─ install-app.ps1
│  ├─ install-virtual-tablet.ps1
│  └─ drivers/USBip-0.9.8.1-x64.exe      ← 新增
├─ LICENSE-usbip-win2-BSD-2-Clause.txt    ← 新增
└─ …
```

安装顺序不变：

```powershell
powershell -ExecutionPolicy Bypass -File tools\install-virtual-tablet.ps1   # 需一次管理员权限
powershell -ExecutionPolicy Bypass -File tools\install-app.ps1
```

`install-virtual-tablet.ps1` 现在**优先使用包内那份**，仍然先校验 SHA-256
（`38cad6d4…8518a`）与 Authenticode 签名；只有当包内文件缺失时才回落到下载同一个固定版本。
CI 打包时也会独立校验一次哈希，确保发布出去的一定是指定版本。

包体积因此从约 **68.6 MB** 变成约 **93 MB**（驱动本身 24.9 MB）。不用数位板后端的用户仍然可以不装它。

## 关于"读不到数位板"的排查顺序

1. 设备测试页的「检查结果」会直接说：「已选虚拟数位板后端，但没找到 usbip.exe」或「虚拟数位板尚未挂载」；
2. `usbip.exe port` 应能看到 `172f:0032`；
3. lazer 里必须没有插着实体数位板（lazer 只用检测到的第一块，见 `docs/UPSTREAM-NOTES.md`）。

## 验证

| 项 | 结果 |
|---|---|
| 单元测试 | 89/89 |
| 驱动哈希 | 本机下载实算与固定值一致；CI 打包步骤独立校验 |
| 安装脚本 | 模拟包内布局运行 `-Check` 通过（DriverPresent/DriverRunning 正确） |
| 发布包 | 解包后确认 `tools/drivers/USBip-0.9.8.1-x64.exe` 与许可文本都在 |

## 校验值

发布包的 SHA-256 写在 GitHub 发布页正文末尾。
