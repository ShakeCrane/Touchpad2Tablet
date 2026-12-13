# Touchpad2Tablet v1.15.22

并发评审剩下的两条，都属于"不崩、不报错，但会静默出错"。

## 一、48 字节的 struct，赋值不是一次完成

```csharp
private AreaSnapshot _areaSnapshot;   // 7 个字段，48 字节
_areaSnapshot = CoordinateMapper.Snapshot(_settings);
```

README 里我一直说"一次写入一个不可变值"，**这句是错的**：.NET 对 48 字节结构的赋值不是原子操作。
帧线程可能读到"新左边界 + 旧宽度"——拖滑块时**单帧跳到屏幕另一处**。osu! 按笔尖位置判瞄准，这就是**静默的错点**。

现在快照是**引用类型**，由 `AreaSnapshotHolder` 通过 `Volatile.Write/Read` 做**引用交换**（写引用是原子操作）。

新增一个并发测试：一个线程连续发布 **2 万次**，另一个线程持续读取，断言**从不读到"既是 A 又不是 A/B"的值**。

## 二、过滤线程"已经停了"是个谎

```csharp
if (!thread.Join(TimeSpan.FromSeconds(2))) { Log(...); }
_thread = null;          // ← 超时了也照样清空
```

而 `IsShutDown => _thread is null || !_thread.IsAlive` —— 于是**恒为 true**，调用方里"保留幸存的过滤线程"
那个分支**永远走不到**（死代码），每次停止都**泄漏一个全局钩子线程**。

现在：钩子线程自己在退出前置 `_exited`，`IsShutDown` 读它；`Join` 超时就**不清空字段**，
调用方的"保留"分支第一次真正可达。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **495**/495（新增 5 例，含 2 万次发布的并发读） |
| 实跑 | 发布版启动正常 |
| 证据 | 新增 **A134** |

## 四、下一轮

并发评审最后一条：设备探测线程与 `RefreshDevices` **并发跑枚举**，会互相清零 `TouchpadDiscovery` 的静态计数，
导致诊断报告显示"发现 0 个设备被拒"这种自相矛盾的结果。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
