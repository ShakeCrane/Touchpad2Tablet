# Touchpad2Tablet v1.14.4

按计划做全量核对：自检、验收，以及"界面说的概念在报告里有没有落点"。

## 一、界面 ↔ 报告 字段对照（真实报告核对）

| 界面用词 | 报告字段 | 存在 |
|---|---|---|
| 输出后端 | `runtime.effectiveBackend` | ✅ |
| 前台程序 | `runtime.foregroundApplication` | ✅ |
| 鼠标过滤 | `runtime.gateAvailable` | ✅ |
| 区域 | `settings.areaWidth` | ✅ |
| 点击语义 | `settings.tipDownOnContact` | ✅ |

`notes` 已覆盖 12 个不易看懂的字段。**没有发现第二份命名。**

## 二、顺手补一条体积检查

报告是要**贴进 GitHub issue** 的，那个表单上限 64 KB。当前 17.1 KB，看起来很安全——
但既然这份文件一直在长（加 `summary`、`action`、`elevated`、`notes`…），就该有个闸门：

```powershell
$sizeKb = [math]::Round($latest.Length / 1KB, 1)
if ($sizeKb -gt 32) { FAIL }
```

取 32 KB = 上限的一半，给玩家通常还会附的截图留空间。实跑：**17.1 KB，通过**。

## 三、自检与验收

- `self-check`：10 项全 PASS
- `acceptance-run`：记录写入 `docs/ACCEPTANCE-RC-20261213-0652.md`

## 四、验证

| 项 | 结果 |
|---|---|
| 自检 / 验收 | 10/10 PASS，记录已生成 |
| 单元测试 | 359/359 |
| 证据 | 新增 **A96** |

## 五、下一轮

5.2 表的清扫告一段落。下一轮换方向：请子代理从**代码可维护性**角度评审（文件长度、职责划分、
`MainWindow` 是否已经太大），因为最近几轮我一直在同一个巨型文件里做手术。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
