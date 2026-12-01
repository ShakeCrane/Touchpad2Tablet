# Touchpad2Tablet v1.0.9

小版本：补上规格要求的**延迟统计**，并把"输出写入有多快"这件事测成数字。

## 新增

**应用日志里会有帧处理延迟。**
每一帧从进入窗口到把报告交给后端的时间会被记录成滚动 256 帧的 p50/p95，写进 `logs/app-*.log`：

```
latency: frame p50=<N>us p95=<N>us
```

真实手指使用时，你的日志里就会带上这行——这就是规格里"采集时间→发送时间"那一半（上游 `TouchFrame`
不带采集时间戳，所以只能从"帧到达窗口"算起；另一半是游戏侧的显示延迟，需要摄像机或游戏内计时）。

**新增诊断命令 `vmulti-latency`：只测写入路径。**
发送 800 条笔报告（位置带 2 单位抖动，避免被合并），报告 min/p50/p95/max：

```
$probe vmulti-latency 800
write latency (us): min=1.9 p50=2.1 p95=2.5 max=8.1
PASS: the VMulti write path stays far below a frame budget (p95 < 2 ms).
```

实测 **p50 2.1 微秒 / p95 2.5 微秒**——输出写入本身完全不是瓶颈（一帧预算按 8ms 算，它占 0.03%）。

## 验证

| 项 | 结果 |
|---|---|
| 单元测试 | 86/86 |
| 构建 | 本机 Release + GitHub Actions |
| `vmulti-latency` | 实测 p50 2.1µs / p95 2.5µs / max 8.1µs |
| 帧延迟日志 | 代码已接；需要真人手指才会产生帧，届时日志里会出现 `latency: frame p50=…us` |

## 校验值

发布包的 SHA-256 写在 GitHub 发布页正文末尾。
