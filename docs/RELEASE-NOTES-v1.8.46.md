# Touchpad2Tablet v1.8.46

「我摸了，但没反应」的结论以前只写在结果区：它不影响首屏徽标，也不进报告——于是可能出现
**报告说 `healthy`、屏幕上却写着"没反应"** 的矛盾。

## 一、观察窗结论现在参与判定

窗口结束时生成一条结论：

| 实测 | 结论代码 | 级别 |
|---|---|---|
| 30 秒 0 帧 | `diagnose-no-frames` | high |
| 有帧但无一帧带触点 | `diagnose-no-contact` | high |
| 有帧且有触点 | `diagnose-link-ok` | info |

这条结论**同时进入首屏徽标与报告**，并保留到本次会话结束（报告里带时间戳，读者能看出它有多旧）。

## 二、报告新增 `diagnose` 段（schema 9）

实测输出：

```
schemaVersion=9  status=problem  counts: high=1 medium=1 info=1
diagnose: code=diagnose-no-frames frames=0 withContact=0
```

`diagnose` 里是**原始数字**（帧数、带触点帧数、0/1/多触点帧数、报告长度）+ 时间 + 结论，
读者可以自己核对结论，而不只是读一句人话。

## 三、首屏实测

```
status badge after diagnose = [● 有问题]
```

（本轮我无法用程序触摸触摸板，所以落在"0 帧"分支；徽标与报告同时转为 `problem`，正是想要的效果。）

## 四、自洽检查

`ReportSelfCheck` 新增三条规则：`diagnose-no-frames` 必须伴随 `frames == 0`、`diagnose-no-contact` 必须
`frames > 0 && withContact == 0`、`diagnose-link-ok` 必须 `withContact > 0`；若报告里没有 `diagnose` 段却出现这些结论，
直接报错。

## 五、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **198**/198（新增 7 例） |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 首屏 | 徽标 `● 有问题`，与 `status=problem` 一致 |
| 报告 | `schemaVersion=9`，`diagnose` 段完整 |
| 自洽检查 | `PASS: every verdict matches the data it claims` |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
