# Touchpad2Tablet v1.10.6

继续处理资源评审剩下的两条。

## 一、发行版里根本不存在的那两条警告

`NativeMouseGate` 有两句话很关键：

```csharp
Debug.WriteLine($"NativeMouseGate: hook thread did not stop; hook={_hook} still installed")
Debug.WriteLine($"NativeMouseGate disposed: suppressed={…} passed={…}")
```

`Debug.WriteLine` 在**发行版里被编译掉**。也就是说：钩子线程没停下来、全局钩子还在过滤所有鼠标消息——
**玩家遇到这件事时，日志里一个字都没有**。

而那正是这两行注释自己写的话：「a leaked global hook is invisible until input behaves oddly」。

修法：`NativeMouseGate.Log`（Core 看不到应用日志），应用启动时接上 `AppLog.Write`。
并加测试：全仓不得再出现 `Debug.WriteLine`。

## 二、启动失败的监听器实例

`UsbIpServer.Start()` 抛异常时，那个实例的取消源与套接字**没人释放**。已在该分支里 `DisposeAsync` 后再抛出。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **271**/271（新增 1 例，它当场抓到我漏改的第二条 `Debug.WriteLine`） |
| 冒烟 | 真实程序运行，无帧错误 |
| 证据 | 新增 **A59** |

## 四、关于评审里"端口释放不同步"那条

读下来代码已经处理得比较细：`StartCore` 会先阻塞等上一次卸载（最多 8 秒），
端口被占时按身份 detach 自己的设备而不是别人的，降级到虚拟笔时**日志与报告都会写明**（不是静默）。
所以这一条我不改结构，只补上了上面那个真实存在的泄漏。

## 五、下一轮

评审还剩"鼠标过滤器每次启停重建、Join 超时可能出现两个钩子"。这条要看清楚再动——
真改常驻钩子会影响"停止采集时立刻不再过滤"的语义。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
