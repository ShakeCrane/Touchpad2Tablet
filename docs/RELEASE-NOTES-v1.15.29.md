# Touchpad2Tablet v1.15.29

隐私评审的核心发现是一句对比：

> 报告有**被 5 个测试钉住的书面承诺**；日志只有一句写在注释里的承诺，而那句承诺已经不符合实际。

## 一、日志里有报告承诺"绝不写"的东西

```
devices: found=2 selectedIndex=1 savedPath=\?\HID#TOPS010&Col03#5&8aeb8b7&0&0002#{...}
```

每次启动都写**完整设备接口路径**。它是稳定的机器指纹（某些设备里直接含序列号），而 `PRIVACY.md` 明写
"不含完整设备路径"。用户读了那句承诺，会以为日志也干净，然后原样贴到公开 issue。

现在写 `savedPathSelected=true/false`——和报告完全一致的口径。

## 二、异常原文带用户名

本程序最常见的失败是文件失败，而 `IOException` 的 `Message` 必然包含 `C:\Users\<用户名>\…`。

新增 `LogSafeException.Describe`：

```
IOException hr=0x80070020 at SettingsStore.LoadSettings
```

**类型 + HResult + 抛出方法**——足够定位，不带路径。原文只在 `--trace-reports` 下输出。已替换 **11 处**调用，
并加了一条测试：扫全部 `src/Touchpad2Tablet.App/*.cs`，`AppLog.Write` 里出现 `ex.Message` 就红。

## 三、驱动安装那行也带用户名

便携/解压运行时脚本路径就在用户目录下。现在只写文件名。

## 四、注释与文档

- `AppLog` 顶部那句"从不记录触摸坐标或前台路径"**两处都不成立**（每会话写一个坐标点；`--trace-reports` 下 20/秒），
  改成逐条列出真实内容；
- `PRIVACY.md` 新增 **「Logs」**：写入/不写入对照表、2 MB × 5 的留存上限、路径、**如何删除**、
  以及 `--trace-reports` 会写出可回放的坐标轨迹这件事。

## 五、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **514**/514（新增 6 例） |
| 实跑 | 新日志行是 `savedPathSelected=True` |
| 证据 | 新增 **A141** |

## 六、下一轮

评审还剩三条：`--trace-reports` 下"out of range"那一处**没有限速**（能把缓冲冲空）、
`Reports\` 目录**只增不减**（日志会修剪，报告不会）、界面没有"打开日志目录/清空日志"入口。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
