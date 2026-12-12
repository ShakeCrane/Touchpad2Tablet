# Touchpad2Tablet v1.8.38

这一轮本来只想验证"降级时报告会不会说谎"，结果**挖出一个我自己在 v1.8.8 埋下的空引用**。

## 一、真 bug：端口被占时抛 NullReferenceException

`UsbIpServer.Start()` 的重试日志写成了 `Trace(...)`，而 `Trace` 是**可能为 null 的静态委托**——
产品路径上它始终是 null，于是"端口被占用"这个很具体的故障被伪装成：

```
启动虚拟数位板失败：Object reference not set to an instance of an object.
```

现在改为 `Trace?.Invoke(...)`，同一个场景报出的是真正的原因：

```
virtual tablet start failed: System.Net.Sockets.SocketException (10048): 通常每个套接字地址只允许使用一次。
```

并加了**回归测试**：占住端口后 `Start()` 必须抛异常，且**不能**是 `NullReferenceException`。

## 二、降级链路现在四处一致

| 位置 | 结果 |
|---|---|
| 顶部状态 | `虚拟笔（数位板暂不可用）` |
| 报告 | `configured=tablet effective=vmulti` |
| 结论 | `tablet-not-mounted, backend-fallback` |
| 设置文件 | **仍是 `tablet`**（临时失败不写盘） |

为了做到这一点，修了三处：

1. 启动失败的回退以前只写日志、不设会话覆盖 → 现在设置覆盖（日志措辞也从"falling back to VMulti"改成
   "using the virtual pen meanwhile"，说的是它真做的事）；
2. 状态栏的"变化检测"里没有覆盖值 → 头部在降级/恢复时不会刷新；已加入，并改用 `volatile` 字段
   （工作线程写、UI 线程读）；
3. 覆盖值原先在**每次重试前**就被清掉，导致重试那 5 秒里界面又说回"数位板"；
   现在**只有 attach 真正成功时才清除**。

## 三、实测（`tools/fallback-loop-test.ps1 -Exe <build>`）

```
header: 虚拟笔（数位板暂不可用）
report: configured=tablet effective=vmulti
verdict: tablet-not-mounted, backend-fallback
profile after the fallback: tablet
PASS: the profile still says tablet
```

## 四、一个诚实的限制

这次用的"占住 3240 端口"手段在**部分运行里没能阻止 attach**（本机 v4/v6 绑定行为不同），
所以上面的实测并非每次都能复现降级。稳定可复现的是**回归测试**（进程内占端口）与**报告断言**；
`fallback-loop-test.ps1` 保留为手动演练脚本，不作为 CI 判据。

## 五、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **158**/158（新增 1 例回归测试） |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 异常信息 | 端口冲突报 10048，不再是 NullReferenceException |
| 设置安全 | 演练后 `settings.json` 未变 |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
