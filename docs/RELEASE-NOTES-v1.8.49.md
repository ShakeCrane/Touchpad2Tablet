# Touchpad2Tablet v1.8.49

上一版验证了配置层的升级。这一版验证**程序层**：覆盖安装与卸载。

## 一、覆盖安装：先装旧版，再装当前版

```
installed 1.8.40.0, 12 files
installed 1.8.48.0, 12 files
version 1.8.40.0 -> 1.8.48.0
stale files kept from the old install: 0
new files: 0
user settings still present: True
PASS
```

**0 个旧文件残留**是关键：残留文件正是"装完还是旧行为"这类投诉的来源——旧 DLL 或旧脚本留在目录里，
用户以为没更新成功。

## 二、卸载：程序移除、数据保留

```
uninstall exit code: 0
program removed: True
profile kept:    True
logs kept:       True
```

随后重新安装，应用正常启动（`1.8.48.0`）。卸载**不删**用户的 `settings.json` 与 `logs/`——想彻底清理的人
可以手动删目录，但"误删用户配置"是更糟的错误。

## 三、两个脚本

`tools\upgrade-install-test.ps1`（两次覆盖安装并比对清单）、`tools\uninstall-test.ps1`。
两者都会改动本机安装，属于**手动演练**，不进 CI。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 198/198 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 覆盖安装 | 0 残留、0 新增、版本更新、配置保留 |
| 卸载 | 程序移除、配置与日志保留、可重装 |
| 证据清单 | 新增 A23 |

## 五、当前安装状态

本机已恢复为 **1.8.48.0**（重装自最新发布），配置与日志未受影响。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
