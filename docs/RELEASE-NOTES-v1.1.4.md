# Touchpad2Tablet v1.1.4

按你的两点要求改：**默认就是虚拟数位板**，以及**装好即用（安装版把驱动一并装到位）**。

## 一、虚拟数位板成为默认后端

之前默认是 VMulti，虚拟数位板要自己切。现在：

```json
"OutputBackend": "tablet"      // 默认值
```

理由：只有虚拟数位板能让 **lazer 的 Tablet 设置（区域 / 旋转 / 压力阈值）真正生效**——这才是这个软件的意义。
首次运行日志也直说：

```
first run: starting on the virtual tablet backend
```

## 二、从"打开软件"那刻起就齐活

### 1. 安装版安装时就把驱动装好

`tools\install-app.ps1` 现在多一步：装完文件后检查 USB/IP 客户端。

- **已安装** → 一行 `[ok] the USB/IP client driver is already installed`，不打扰；
- **未安装** → 提示"虚拟数位板需要已签名驱动，Windows 会要一次管理员权限"，然后以 `RunAs` 调用
  `tools\install-virtual-tablet.ps1`（会弹 UAC），装完再继续建快捷方式、写卸载条目；
- 想跳过这一步可以用 `-NoDriver`；被拒绝 UAC 也不会中断安装，只是提示之后可以补装。

### 2. 免安装（zip）也不会"沉默不工作"

如果驱动缺失而用户又直接跑 exe，**「开始」页顶部会出现一条黄色提示**：

> **还差一步：安装虚拟数位板驱动**
> 虚拟数位板需要一次管理员授权安装已签名的 USB/IP 客户端驱动…
> 〔安装驱动〕〔改用 VMulti（无需驱动）〕

点「安装驱动」→ 以管理员身份启动随包的安装脚本（UAC 一次），完成后自动复查并刷新界面；
点「改用 VMulti」→ 一键切到免驱动后端并立即重启采集。

实测（把客户端指向不存在的路径模拟未安装）：提示条与两个按钮正常出现；装好驱动后提示条自动消失。

### 3. 便携场景也能自定义

新增环境变量 `T2T_USBIP_PATH`：指定后就用这个 `usbip.exe`（便携版、驱动装在非标准路径时有用）；
指向不存在的位置时，行为等同"驱动未安装"。

## 三、验证

| 项 | 结果 |
|---|---|
| 默认后端 | 生成配置里 `OutputBackend=tablet` |
| 安装器（驱动已装） | 输出 `[ok] the USB/IP client driver is already installed`，继续完成安装 |
| 缺驱动提示 | 用 `T2T_USBIP_PATH` 指向不存在路径 → 提示条与按钮出现；清除后自动消失 |
| 构建 | `tools\build-all.ps1`：5 个项目 + 106/106 单测 |
| CI | Build 与 Release |

## 校验值

发布包的 SHA-256 写在 GitHub 发布页正文末尾。
