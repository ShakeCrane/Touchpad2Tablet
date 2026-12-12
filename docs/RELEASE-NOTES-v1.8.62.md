# Touchpad2Tablet v1.8.62

这一版没有改代码：按 `QUICK-VERIFY` 的 **15 分钟清单完整跑了一遍**，把原始结果写进 `docs/ACCEPTANCE-RC.md`。

## 一、按清单执行的结果

| 步骤 | 结果 |
|---|---|
| 自检（10 项） | 全部 PASS；`HID collections: 31`、`HidSharpCore lists 1 device(s) with id 172F:0032`、`links checked: 237, broken: 0` |
| 进游戏 | `tablet backend: ready` 424 ms → `capture start` → **`activation latency: 438 ms`** → `verdict at capture start: devices=2 healthy` |
| lazer 侧 | `Initializing device 'Touchpad2Tablet Virtual Tablet'` / `Detect: Found tablet 'Waltop Slim Tablet 5.8"'` |
| 报告 | `schema=10  status=attention  effective=tablet` |
| 自洽检查 | `PASS: every verdict matches the data it claims` |
| 收尾 | 游戏 0、设置还原为 `vmulti/Whitelist`、残留设备 0 |

## 二、这次跑的意义

清单以前是"我写的"，这次是"照着执行的"。差异在于：**步骤 1 的版本号、步骤 2 的 10 项、步骤 4 的具体时限**都必须对得上，
任何一处对不上都会在记录里暴露——比如第 21 轮那次"清单写 8 项、实际 10 项"的漂移。

现在这类漂移由自检里的 `docs numbers match the build` 与 `docs links resolve` 两项守住。

## 三、记录本身也标明了它的局限

`docs/ACCEPTANCE-RC.md` 明确写了测试机与被测版本（安装版 1.8.61.0），并对照清单列出每步的产物。
它不是"通过所有验收"的声明，而是**一次可复核的执行记录**——换机器重跑会得到不同的数字，那正是它的用途。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 203/203 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 清理 | 游戏已关、设置已还原、无残留设备 |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
