# Touchpad2Tablet v1.0.4

小版本：补上"安装版"这条路，并把它放进发布包。

## 新增

**免管理员的用户级安装器 `tools/install-app.ps1`。**
解压发布包后运行它即可：文件装到 `%LOCALAPPDATA%\Programs\Touchpad2Tablet`、创建开始菜单快捷方式、
在 `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Touchpad2Tablet` 写卸载条目（「设置 → 应用」
里能看到版本号与卸载按钮），并启动软件。全程只动当前用户，**不请求管理员权限、不写 HKLM**。

```powershell
powershell -ExecutionPolicy Bypass -File tools\install-app.ps1            # 安装并启动
powershell -ExecutionPolicy Bypass -File tools\install-app.ps1 -Desktop   # 另建桌面快捷方式
powershell -ExecutionPolicy Bypass -File tools\install-app.ps1 -Uninstall # 卸载（保留设置与日志）
powershell -ExecutionPolicy Bypass -File tools\install-app.ps1 -Purge     # 连设置与日志一起删
powershell -ExecutionPolicy Bypass -File tools\install-app.ps1 -Check     # 只报告，不改动
```

卸载会停掉安装目录里运行的实例、删除快捷方式与注册表条目、清掉指向已删 exe 的开机自启项，并保留
`%LOCALAPPDATA%\Touchpad2Tablet` 里的设置、日志与诊断报告（除非 `-Purge`）。

## 验证

在 v1.0.3 发布包上完整跑过一遍：

| 步骤 | 结果 |
|---|---|
| `-Check` | 正确识别安装目录、数据目录、源 exe、64 位系统 |
| 安装 | 7 个文件到位、开始菜单快捷方式存在（2376 字节）、`HKCU` 条目版本 1.0.3.0、软件从安装目录启动 |
| 卸载 | 进程停止、快捷方式与注册表条目消失、安装目录删除、设置与日志保留 |
| 单元测试 / 构建 | 76/76；本机与 GitHub Actions 均通过 |

## 让安装器随包分发

`build.yml` 与 `release.yml` 现在都会把 `tools/install-app.ps1` 复制进产物，所以从 v1.0.4 起，
发布包的 `tools\` 下同时有：

- `install-app.ps1` —— 用户级安装/卸载；
- `install-virtual-tablet.ps1` —— 可选的、已签名的 USB/IP 驱动安装（供 lazer 的 Tablet 设置使用）。

## 校验值

发布包的 SHA-256 写在 GitHub 发布页正文末尾。
