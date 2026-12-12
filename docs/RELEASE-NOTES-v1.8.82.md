# Touchpad2Tablet v1.8.82

这一轮验证开机自启，顺带发现一个**卸载残留**。

## 一、自启写的是对的

勾选「登录 Windows 时自动启动」后，注册表值恰为：

```
"C:\Users\...\Programs\Touchpad2Tablet\Touchpad2Tablet.exe" --minimized
```

- **路径带引号**（安装目录含空格时也不会被拆开）；
- 带 `--minimized`，且只有同时勾选「开机启动时最小化到托盘」才会真的最小化（这是刻意的：手动打开时总要看窗口）。

取消勾选后该值**不存在**。

```
registry value after enabling:  "...\Touchpad2Tablet.exe" --minimized
registry value after disabling: <absent>
```

## 二、发现的问题：卸载后自启项残留

安装脚本的 `[Registry]` 段只清理了旧版遗留的卸载条目，**没有清理自启项**。于是：

> 用户勾选自启 → 卸载程序 → `HKCU\...\Run\Touchpad2Tablet` 仍指向一个已被删除的 exe，每次登录静默失败。

已修：加一行

```
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; \
  ValueType: none; ValueName: "Touchpad2Tablet"; Flags: uninsdeletevalue
```

本机没有装 Inno Setup，所以**这一行还没被安装包实际执行过**——按证据规矩记为 **B10**，
下一版发布后补一次"勾选自启 → 卸载 → 查注册表"的实机确认。

## 三、留下的脚本

`tools\autostart-test.ps1`：通过 UI 自动化真正去点那个复选框，断言「值存在且带引号且指向本 exe」与「取消后消失」，
`finally` 里还原原来的注册表值。

## 四、验证

| 项 | 结果 |
|---|---|
| 自启脚本 | 2/2 断言通过 |
| 单元测试 / 构建 | 214/214；6 个项目全部通过 |
| 证据 | A32（实测）+ **B10**（待实机确认） |

## 五、为什么这条值得修

它不是崩溃、不是性能问题，但属于"用户永远查不出来的怪事"：一个指向不存在文件的启动项，
Windows 不一定报错，用户只会觉得"这软件卸了还在偷偷开机启动"。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
