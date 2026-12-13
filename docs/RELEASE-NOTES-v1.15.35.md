# Touchpad2Tablet v1.15.35

评审说这是**最可能让用户"重装才能修"的场景**，而它由三个各自看起来合理的判断叠成。

## 一、安装脚本：存在即"已安装"

```powershell
if ($state.UsbipExe -and $state.DriverPresent) { "already installed"; exit 0 }
```

**服务没在运行也不管**。现在三个条件都满足才跳过：

```powershell
if ($state.UsbipExe -and $state.DriverPresent -and $state.DriverRunning) { ... exit 0 }
```

否则写 `the driver files are present but the service is not running; repairing` 并继续。

## 二、界面：文件在就算装好

步骤卡用 `ClientPath is null` 判定，于是**「安装驱动」按钮不再出现**——恰好堵死唯一能修的路。

现在启动检查真的向客户端问一句（`usbip port`），得不到回答就置 `DriverUnresponsive`，
首屏与步骤卡改用同一条规则：

```csharp
driverMissing: ClientPath is null || DriverUnresponsive
```

（有一条测试专门断言这条规则**只出现两次且完全一致**——这正是"同一个决定写两遍"那类 bug 的守卫。）

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **544**/544（新增 3 例） |
| 脚本解析 | 70 个脚本全部可解析 |
| 实跑 | 发布版启动正常 |
| 证据 | 新增 **A147** |

## 四、下一轮

崩溃恢复评审清空。下一轮换新角度评审。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
