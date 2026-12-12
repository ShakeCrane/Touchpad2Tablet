# Touchpad2Tablet v1.8.21

上一版加了「我摸了，但没反应」的 30 秒观察窗。这一版让它的结论**可追责**：即使只看日志，也能判断是哪一环把触点丢了。

## 一、观察窗现在记录逐帧形状

窗口结束时，日志多一段：

```
diagnose window result: frames=0 framesWithContact=0 empty=0 single=0 multi=0 reportLength=n/a
```

- `empty / single / multi`：30 秒内**0 触点帧 / 单触点帧 / 多触点帧**各有多少；
- `reportLength`：设备实际报上来的报告长度（没收到过就是 `n/a`）。

于是三种情况的区别一眼可见：

| 日志 | 含义 |
|---|---|
| `frames=0` | 一帧都没来：设备没在上报（或本地会话没起来） |
| `frames>0, framesWithContact=0` | 帧来了但都不带触点：Tip/Confidence 位与预期不符 |
| `frames>0, framesWithContact>0` | 输入链路正常，问题在游戏侧 |

## 二、屏幕上也会给出报告长度

"有帧但没触点"这条结论现在会带上 `（报告 N 字节）`——长度不对（比如驱动把报告截短）是一种常见成因，直接写出来省一轮问答。

## 三、实测

```
13:22:00.101 diagnose window result: frames=0 framesWithContact=0 empty=0 single=0 multi=0 reportLength=n/a
```

（本轮实测落在"0 帧"分支；`reportLength=n/a` 正是"没有任何报告到达"的正确表现，而不是缺数据。）

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 138/138 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 观察窗 | 点击后 30 秒给出结论，日志新增形状与长度字段 |
| 清理 | 临时会话已关、osu! 未运行 |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
