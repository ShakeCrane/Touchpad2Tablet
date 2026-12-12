# Touchpad2Tablet v1.8.48

这一版补一个我一直回避的角度：**升级路径**。从旧版覆盖安装时，配置文件是否被正确翻译。

## 一、实测：旧配置迁移

写入一份**没有 `SchemaVersion`、`TipDownOnContact=true`** 的旧配置（即"触点即按下"时代），启动应用后：

```
migrated: SchemaVersion=1  TipDownOnContact=False
backup kept: True
log: settings migrated to schema 1: tipDown True -> False (move-only)
```

- 语义被正确翻译：触摸板没有悬停，"每个触点都按下"会让每次移动变成拖拽，因此旧配置一律改为"仅移动"，
  想恢复由用户在界面里勾选；
- 原文件被保留为 `settings.json.bak`，迁移不是"改完就跑"。

## 二、实测：配置文件损坏

写入一段无法解析的 JSON：

```
app running: True
log: first-run note: created=True acknowledged=False corrupt=True
backup kept: True
```

应用照常启动、状态标为"损坏"、坏文件保留。这正是"不是驱动没装就是读不到触点"那类投诉里最容易踩的坑——
如果损坏的配置让程序起不来，用户只会说"装完打不开"。

## 三、两个脚本

`tools\upgrade-path-test.ps1` 与 `tools\corrupt-profile-test.ps1`：都临时替换配置文件、结束时还原，
可以随时重跑。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 198/198 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 迁移 | `SchemaVersion 0 → 1`，`TipDownOnContact true → false` |
| 损坏 | 应用启动、`corrupt=True`、备份保留 |
| 证据清单 | 新增 A22 |

## 五、说明

这两个脚本会**临时覆盖** `settings.json` 并在结束时还原；如果你在运行中改过设置，请先关闭应用再跑它们。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
