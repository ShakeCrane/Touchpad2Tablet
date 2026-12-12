# Touchpad2Tablet v1.8.75

上一轮定下的规则：**界面能说出来的话，报告里就该有字段能复现**。这一版按它反扫了「诊断」页的 24 条检查文案，
补上缺的三处。

## 一、扫描结果

| 界面上能说的 | 报告里原本有没有 |
|---|---|
| 虚拟数位板已挂载 / 尚未挂载 | ✅ `runtime.virtualTablet` |
| VMulti 已连接 / 没连上 | ✅ v1.8.74 补的 `runtime.outputConnected` |
| 运行模式、白名单命中与否 | ❌ **没有白名单内容，也没有前台程序名** |
| 白名单是空的 | ❌ 同上 |
| 接了 N 块显示器 | ❌ 只有 `outputMonitorMode`，没有块数 |
| 点击方式 / 区域比例 / 旋转 | ✅ `settings.*` |
| 单指/多指、帧数与笔写入 | ✅ `runtime.singleFrames` / `multiFrames` / `penWrites` |

## 二、补上的三个字段（schema 仍为 11）

| 字段 | 含义 |
|---|---|
| `settings.whitelist` / `whitelistCount` | 白名单内容与条数 |
| `runtime.foregroundApplication` | 取报告时前台程序的进程名（本程序前台时为 `null`） |
| `settings.monitorCount` | 输出要横跨几块屏 |

实跑确认：

```
schema=11  whitelistCount=4  foreground=  monitors=1  outputConnected=False
PASS: every verdict matches the data it claims
```

（`foreground` 为空是因为复制报告时本程序在前台——这正是"白名单未命中"的那一刻，现在报告能自己说明。）

## 三、还剩一处未补齐（记录在案）

「检测到外接数位板（{foreign}）」这条提示仍没有对应字段：它依赖一次外设探测，而报告目前不采集。
不影响判断（lazer 会优先用外接板，属正常行为），留作后续。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 213/213 |
| 构建 | 6 个项目全部通过 |
| 真报告 | 三个新字段都有值；自洽检查 PASS |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
