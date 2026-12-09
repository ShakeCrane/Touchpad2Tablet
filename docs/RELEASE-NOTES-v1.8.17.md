# Touchpad2Tablet v1.8.17

这一版补上证据清单里缺的两条实测，并因此**发现一个真 bug**。

## 一、真 bug：日志轮转后目录里有 6 个文件

`AppLog` 的轮转是"当日文件超过 2MB → 归档 → 修剪到最多 5 个"。但修剪发生在**当日新文件被重建之前**，
所以每次轮转实际留下 **6 个** `app-*.log`。

实测方式（新脚本 `tools\log-rotation-test.ps1`）：把当日日志填到 2,119,402 字节，触发一次写入，然后数文件：

```
after: 6 file(s), 1 rotated, today's log 998 bytes     ← 修复前
after: 5 file(s), 3 rotated, today's log 998 bytes     ← 修复后
```

修法：轮转发生后，在**追加完这一行之后**再修剪一次（只在真的轮转时执行，代价是每 2MB 一次）。

## 二、新证据：应用**自身**能反复挂载/卸载

以前的浸泡测试（`soak-attach.ps1`）只覆盖独立探针进程的 usbip 层；只读会话循环（`session-cycle.ps1`）
又根本不挂载数位板。这次补上了应用自身的路径（新脚本 `tools\app-cycle-test.ps1`）：

```
cycle 1/4: attach=True detach=True
cycle 2/4: attach=True detach=True
cycle 3/4: attach=True detach=True
cycle 4/4: attach=True detach=True
cycles: 4 attaches, 4 detaches, device still attached: 0, listener on 3240: 0
```

句柄在 812→865 之间波动、无单调增长；**样本只有 4 轮**，在证据清单里被标注为"指示性证据"而非证明。

写这个脚本时也踩到一个坑，值得记下来：脚本原来先写设置再关应用——而**运行中的实例在退出时会把内存里的设置写回**，
把我的修改覆盖掉了，于是第一次跑出来 0/4 且后端仍是虚拟笔。改为"先关应用再改设置"后立刻通过。

## 三、证据清单更新

| 条目 | 变化 |
|---|---|
| A14（新） | 日志轮转实测：5 个文件、当日文件重置、归档生成 |
| A15（新） | 应用自身 4 轮挂载/卸载全成功（指示性） |
| B7 | 收窄为"跨日修剪未实测"（轮转本身已进 A 栏） |

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 138/138 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 轮转 | 修复后 5 个文件（脚本退出码 0） |
| 应用循环 | 4/4 attach + 4/4 detach，无残留 |
| 设置 | 测试后已还原（`vmulti` + `Whitelist`） |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
