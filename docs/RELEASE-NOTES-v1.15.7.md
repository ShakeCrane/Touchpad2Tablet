# Touchpad2Tablet v1.15.7

性能评审里"每帧 1–3 KB 分配"那条，取风险最低的两处。

## 一、每个报告把轴表走三遍

`Decode` 里三次调用 `Slots(d)`：

```csharp
var slotReportIds = Slots(d).Select(slot => slot.ReportId).Distinct().ToList();
var slots = Slots(d).Where(x => x.ReportId == raw[0]).ToList();
...
slots = Slots(d).Where(x => x.ReportId == onlyId).ToList();   // 回退分支
```

`Slots` 内部是 `d.Axes.Where(... && d.Fields.Any(...) && d.Fields.Any(...))` —— **带嵌套谓词的 LINQ**。
而轴表在枚举之后就不再变化。

现在一次取全（`allSlots`），三处复用。

## 二、每个触点槽分配一个 256 字节缓冲

```csharp
ushort[] buttons = new ushort[128];   // 在 foreach 里
```

内容读完就丢，与下一个槽无关。现在移到循环外，每个报告复用一个。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **450**/450（新增 2 例） |
| 自检 | 9 项（`docs numbers` 一度报 448→450，已同步） |
| 证据 | 新增 **A118** |

## 四、下一轮

性能评审最后一条：**URB 跟踪表的防御性上限**（正常客户端只挂 1 个 URB，但异常客户端可能让它增长）。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
