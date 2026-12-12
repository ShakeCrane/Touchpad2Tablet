# Touchpad2Tablet v1.9.8

这一轮派了两位子代理做新角度评审（输入路径时序、安装器与升级路径）。安装器那位抓到一个**高危**问题。

## 一、高危：卸载会递归删除整个安装目录

```ini
[UninstallDelete]
Type: filesandordirs; Name: "{app}"
```

`{app}` 默认是 `%LOCALAPPDATA%\Programs\Touchpad2Tablet`，但**用户可以在安装时改掉**。
如果有人把它指到 `D:\Tools`、`C:\Program Files` 或某个游戏目录，卸载时这一行会**连带删掉不属于本程序的文件**，
而且不可逆。

**修法**：删掉这一行，只显式清理 `{app}\tools`，其余交给 Inno 自己按安装清单删除。

## 二、高危：两套卸载器会互相打架

脚本卸载器 `install-app.ps1 -Uninstall` 会 `Remove-Item` 整个目录——**包括安装包生成的 `unins000.exe`**。
后果是"设置 → 应用"里留下一个永远删不掉的条目。

**修法**：脚本卸载器发现 `unins000.exe` 或卸载注册表项时**拒绝执行**，并指向系统卸载入口：

```
exit code: 2
it told the user to use Apps & features: True
the setup installation is untouched:    True
PASS the script installer refuses to delete a setup-owned folder
```

## 三、顺手修的三处

| 位置 | 问题 | 修法 |
|---|---|---|
| `[Run]` 启动行 | 提权安装后会以管理员身份启动，把配置写进管理员 profile | 加 `runasoriginaluser` |
| `[InstallDelete]` | 升级不清理旧的 `tools\`，而程序**真的会执行**里面的脚本 | 加一条删 `{app}\tools` |
| `RELEASE-NOTES.md` 那行 | 某个 tag 忘写发布说明时，ISCC 会因缺文件整体失败 | 加 `skipifsourcedoesntexist` |

## 四、写测试时踩的两个小坑

1. `& script 2>&1 | Out-String` **抓不到 `Write-Host`**（它在 information 流）——用 `*>&1`；
2. 用中文做断言在默认代码页下不可靠——断言只用 ASCII（`unins000`）。

## 五、验证

| 项 | 结果 |
|---|---|
| 守卫脚本 | exit 2、提示正确、安装完好 |
| 单元测试 / 构建 | 247/247；6 个项目全部通过 |
| 证据 | 新增 **A52** |

## 六、下一轮

输入路径评审的结果还没回来，下一轮处理它的发现。另外安装器还剩两条中危待决：
卸载后 USB/IP 驱动无处移除、便携版自启项会指向被移动的路径。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
