# Touchpad2Tablet v1.15.13

支援评审逐条核对 70 条日志行，问了一个很具体的问题：**玩家说"游戏里光标不动"，只看日志能不能定位？**

答案是**不能**，而且原因很讽刺：

> 日志能证明"采集开始了、我们调用了多少次写笔"，却**分不清"触摸板一条都没报"和"报了很多条但一条都没解出来"**。

## 一、零帧会话 = 全空白

```csharp
if (frames == _lastStatsFrames && penWrites == _lastStatsPenWrites)
    return;   // 什么都没发生，就什么都不写
```

而"什么都没发生"正是要查的那种会话。现在：

- 取消这个提前返回；
- `stats:` 行加入 **`raw=`（设备上报数）与 `decoded=`**——这两个数摆在一起，一眼就能分层；
- 顺带把 `longestGap`、`slowWrites` 也放进每一行。

实测（没有人碰触摸板时跑 8 秒触点测试）：

```
stats: raw=0 frames=0 decoded=0 single=0 multi=0 empty=0 penWrites=0 longestGap=0ms slowWrites=0 …
```

以前这里**一行都没有**。

## 二、"白名单为什么没命中"从不进日志

界面上有 `白名单未命中：xxx`，日志里一个字都没有。现在状态**变化时**写：

```
activation: -> inactive mode=Whitelist fg=somegame.exe self=0 suspended=0 whitelist=3 reason=…
```

`reason` 与界面那句同源，不会各说各的。

## 三、停止采集时把要看的数字清掉了

`capture stop` 行写完之后几行才清零 `_longestPenGapMs` / `_slowPenWrites`，于是**停止之后再生成的报告一律显示 0**。
现在这两个数（和 `raw`）写进 `capture stop` 行，位置在清零之前。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **465**/465（新增 4 例） |
| 实测 | `tools\log-exercise.ps1` 跑 8 秒触点测试，`stats:` 行如期出现 |
| 证据 | 新增 **A125** |

## 五、下一轮

评审还列了 5 条（首次报告/首次触点时间戳、`output first write`、后端队列丢样本计数、
日志前缀加日期+pid+会话号、白名单增删无日志）。下一轮继续。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
