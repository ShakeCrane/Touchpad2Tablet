# Touchpad2Tablet v1.6.0

诊断报告字段已经足够多，但**没人会去读 400 行 JSON**。这一版让软件自己先给结论。

## 一、报告开头就是结论

打开「诊断」→「生成诊断报告」，第一屏显示的不再是原始 JSON，而是这样几行：

```
结论：
  [注意] 当前没有在采集：前台程序不在白名单里，也没有开启触点测试。打开游戏或切到始终运行即可。
  [信息] 当前用虚拟笔输出：osu!lazer 的 Tablet 设置不会生效，需要虚拟数位板。（本机已具备驱动条件，可一键切换）
```

JSON 里也带同一份结论（`verdict[]`，含 `severity / code / message`），方便直接贴给别人：

```json
"verdict": [
  { "severity": "medium", "code": "not-activated", "message": "当前没有在采集：…" },
  { "severity": "info",   "code": "vmulti-backend", "message": "当前用虚拟笔输出：…" }
]
```

## 二、覆盖的判定（按严重度排序，第一条就是答案）

| code | 触发条件 | 说明 |
|---|---|---|
| `raw-input-registration-failed` | 注册原始输入失败 | 附 Win32 错误码 |
| `emergency-paused` | 按过 Ctrl+Alt+F12 | 输入被吞、不输出笔 |
| `receiver-start-failed` / `input-error` | 读线程起不来 / 读循环报错 | 附真实异常文本 |
| `no-touchpad` | 没有可用的 Precision Touchpad | 附**第一个被拒原因**与被拒总数 |
| `not-activated` | 白名单未命中且未开测试 | 最常见的"没反应" |
| `no-raw-reports` | 采集在跑但收不到报告 | `handleMismatchDrops > 0` 时直接指出"选错了 HID 集合" |
| `decode-failed` | 收到报告但解不出触点 | 指出卡在槽位匹配 / 接触计数 / 字段取值哪一步 |
| `never-in-contact` | 所有帧都被判"没触点在接触" | 有 Confidence 位时点名该位 |
| `tablet-not-mounted` | 选了数位板后端但没挂载 | 游戏里不会出现 Tablet 设备 |
| `stale-sample` / `no-mouse-filter` | 样本过期 / 过滤未装 | — |
| `vmulti-backend` / `count-mismatch` | 信息级提示 | 不依赖接触计数属于正常现象 |
| `healthy` | 一切正常 | — |

## 三、判定逻辑是可单测的

判定放在 `src/Touchpad2Tablet.Core/Diagnostics/DiagnosticAnalyzer.cs`：输入是一个纯记录（`DiagnosticFacts`），
不依赖 WPF、不依赖 HID 类型，因此**12 个单元测试**直接钉住"什么情况说什么话"：

- 正常配置 → 只输出 `healthy`；
- 注册失败 → 它必须排在第一条；
- 报告属于别的 HID 句柄 → 必须点名 `42 次丢弃`；
- 解码失败 → 必须指出是"接触计数"还是"槽位"；
- 开机自启未激活 → 不能报成 `healthy`；
- VMulti 后端 → 必须提示 lazer 的 Tablet 设置不生效；
- `count-mismatch` 必须是 `info`，不能吓人。

单测总数 **117 → 129**。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **129/129**（新增 12 个判定测试） |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 实测 | 本机生成报告，`verdict` 输出两条且都正确：`[medium] not-activated`、`[info] vmulti-backend`；界面同样显示在 JSON 之前 |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
