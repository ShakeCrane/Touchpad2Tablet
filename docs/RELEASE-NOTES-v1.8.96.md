# Touchpad2Tablet v1.8.96

`B2`（触摸板拔插自愈）需要可插拔的触摸板或管理员权限，两样本机都没有。这一版把它的**判定规则抽出来测了**，
并让日志说出"还在重试"。

## 一、抽出的两条规则

新增 `DeviceRecovery`（Core，纯函数）：

| 规则 | 为什么单独测 |
|---|---|
| `Due(removed, now, next)` | 节流必须**不提前触发**——否则每帧都去枚举设备 |
| `Matches(path, selectedPath)` | 只有**同一设备路径**才算重现；同 VID/PID 的不同集合不能悄悄顶替 |

4 个单测，包括"间隔前一个 tick 必须为 false"和"同 VID/PID 不同路径不算同一个设备"。

## 二、让循环可被看见

日志现在会写（限速：首次 + 每 30 秒一次）：

```
device recovery attempt 7: looking for the selected touchpad again
touchpad reappeared after 7 attempt(s): refreshing devices and restarting capture
```

这对一个"拔了触摸板"的用户很关键：**他不需要调试器，就能知道程序没有放弃**。

## 三、B2 的关闭方式因此更具体了

> 拔掉 → 等 5 秒 → 插回；期间日志每 30 秒出现 `device recovery attempt N`；插回后出现 `touchpad reappeared after N attempt(s)`。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **226**/226（新增 4 例） |
| 构建 | 6 个项目全部通过 |
| 证据 | 新增 **A40**；B2 行改为可观察的日志凭据 |

## 五、下一轮

B 栏还剩 B3（usbip 被杀）、B5（干净机）、B6（其它厂商触摸板）。
B6 可以在本机做一部分：**用合成描述符模拟"另一家厂商"的板**，验证解码规则对未知布局的表现——
这比继续写"仅代码级"更有价值。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
