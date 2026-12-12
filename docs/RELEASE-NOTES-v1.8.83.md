# Touchpad2Tablet v1.8.83

上一版修了"卸载后自启项残留"，但没法当场验证（本机没有 Inno Setup）。这一版用**已发布的安装包**把它验证掉了。

## 一、实测过程

1. 用 v1.8.82 的安装包装上；
2. 写入一条自启项（模拟用户勾选）：
   `"...\Touchpad2Tablet.exe" --minimized`；
3. 静默卸载；
4. 查注册表与文件。

## 二、结果

```
before uninstall: "C:\Users\...\Programs\Touchpad2Tablet\Touchpad2Tablet.exe" --minimized
uninstaller exit: 0
autostart entry after uninstall: <absent>
program files removed: True
user settings kept:    True
```

三条同时成立：

| 断言 | 结果 |
|---|---|
| 自启项消失 | ✅ |
| 程序文件移除 | ✅ |
| **用户数据保留**（`settings.json` 还在） | ✅ |

第三条是刻意的：卸载不该顺手删掉用户调好的区域/白名单——重装后还能接着用。

## 三、证据清单的变化

`B10`（仅代码级）→ **`A33`（实测）**。现在证据清单里 33 条实测、9 条仅代码级。

## 四、留下的脚本

`tools\uninstall-autostart-check.ps1`：装上 → 写自启项 → 卸载 → 三条断言；`finally` 里恢复原来的注册表值。

## 五、验证

| 项 | 结果 |
|---|---|
| 卸载脚本 | 3/3 通过 |
| 单元测试 / 构建 | 214/214；6 个项目全部通过 |
| 链接 / 漂移 | 267 条链接全有效；4 项一致 |

## 六、这一条的意义

"代码里加了 `uninsdeletevalue`"和"卸载后它真的没了"是两件事。上一版只能保证前者，这一版把后者测了——
**证据等级的区别就在这里**。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
