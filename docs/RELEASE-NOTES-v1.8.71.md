# Touchpad2Tablet v1.8.71

第 4 步原来写"进游戏验证一次"，却没说**看什么才算验证过**。这一版把它拆成四张对照表。

## 一、4a 软件侧：日志里应出现这三行

```
… tablet backend: ready (已连接虚拟数位板（端口 1，172F:0032）。)
… capture start: device=… output=True detail=… mode=Whitelist tipDown=True
… activation latency: 438 ms (focus to pen available)
```

每行都配了"含义"与"出现不了的常见原因"；时限写明**虚拟笔 ≤1 秒、数位板 ≤2 秒**（本机实测 0.44–1.1 s）。

## 二、4b 游戏侧：lazer 应认到设备

```
[OpenTabletDriverHandler] Device: Initializing device 'Touchpad2Tablet Virtual Tablet'
[OpenTabletDriverHandler] Detect: Found tablet 'Waltop Slim Tablet 5.8"'
```

并给出三种情况（两行都有 / 只有第一行 / 一行都没有）分别意味着什么。

## 三、4c 切回桌面应看到 `capture stop` 与 `deactivation latency`

**没有 `capture stop` 才是问题**——说明离开游戏后仍在输出。

## 四、4d 分出"不准"与"没反应"

落点偏或手感怪不算没反应，去「手感」页核对区域/反转/旋转。

## 五、又加了一道机械检查

`ChecklistLogMarkerTests`：文档里出现的日志标记（行内反引号与代码块里的行首标记）**必须在
`MainWindow.xaml.cs` 里真的被写出**。改日志文案却忘改文档时，测试会失败。

顺带发现：`capture stop` 那两行原本写成 `… capture stop: …`（以省略号开头），
既让读者不知道标记从哪开始，也让检查抓不到——已按程序真实写法改正。

## 六、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **207**/207（新增 1 例） |
| 构建 | 6 个项目全部通过 |
| 清单结构 | 5 步，第 3/4 步均为对照表 |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
