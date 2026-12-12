# Touchpad2Tablet v1.8.25

鼠标过滤（`SuppressNativeMouseMove`）以前只报两个总数：拦了多少、放了多少。这回答不了唯一重要的问题——
**它有没有把用户真正的鼠标操作也拦掉**。这一版让过滤说出理由。

## 一、过滤现在按理由计数

`MouseGatePolicy.ShouldSuppress` 拆成 `Decide`，返回"拦/放"加上理由：

| 理由 | 含义 |
|---|---|
| `AwayFromPen` | 触摸板自己的相对移动（正是要拦的） |
| `AtPen` | 恰好落在笔位置的移动（必须放行，否则光标冻结） |
| `PromotedButton` | 笔点升成的按键，仅 pen-only 模式拦 |
| `RealButton` | 真实鼠标按键（**永不拦**） |
| `PenIdle` / `Injected` / `Ignored` | 笔未书写 / 系统注入 / 不关心 |

`ShouldSuppress` 保留为 `Decide(...).Suppress`，原有单测与行为都不变。

## 二、日志实测

会话结束时（以及每 2 秒的 stats 行）现在是这样：

```
capture stop: frames=0 single=0 multi=0 penWrites=0 gateSuppressed=0 gatePassed=0 gatePromoted=0
              gateAwayFromPen=0 gatePromotedButtons=0 gateAtPen=0
```

读到 `gateSuppressed == gateAwayFromPen + gatePromotedButtons` 就说明**每一次拦截都有正当理由**；
`gateAtPen` 是"为了不冻结光标而放行"的次数。若将来出现 `gateSuppressed` 大于两者之和，就说明有一条未经说明的拦截路径——这正是这套计数要暴露的东西。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **145**/145（新增 4 例理由测试） |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 运行时 | 用开发构建跑一轮真实挂载/卸载，日志出现上述完整字段 |
| 工具 | `tools\app-cycle-test.ps1` 新增 `-Exe`，可以针对任意构建跑（本轮就是靠它验证到未安装的新字段） |

## 四、说明

`AtPen`/`RealButton` 这类"放行"的理由目前只计数、不写进报告；报告里的 `runtime` 仍是原有字段。
如果后续需要，可以把这三个计数一并放进 `runtime`（属于 schema 变更，届时会再升版本号）。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
