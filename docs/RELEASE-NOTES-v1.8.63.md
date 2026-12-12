# Touchpad2Tablet v1.8.63

上一版手工按清单跑了一遍。这一版把那次过程写成脚本：**一条命令产出带时间戳的验收记录**。

## 一、`tools\acceptance-run.ps1`

它依次完成：

1. **自检**（10 项）并把结果表写进记录；
2. **进游戏**：临时把设置切到 `Whitelist + tablet`，启动游戏、让它获得焦点，等待 `capture start`，
   并抓取 `tablet backend: ready` / `activation latency` / `verdict at capture start` 几行；
3. **lazer 侧**：从 `%APPDATA%\osu\logs\*.input.log` 取 `Found tablet` / `Initializing device`；
4. **报告**：切到「诊断」页点「复制报告」，解析出 `schema / status / effectiveBackend` 与结论列表，
   再跑一次自洽检查；
5. **收尾**：关闭游戏、还原设置（`finally`，中断也生效）。

记录写到 `docs\ACCEPTANCE-RC-<日期-时间>.md`。

## 二、本机实测（本次生成的那份）

```
- capture started: **True**
18:33:11.168 tablet backend: ready (已连接虚拟数位板（端口 1，172F:0032）。)
18:33:11.170 capture start: … output=True … mode=Whitelist
18:33:11.182 activation latency: 468 ms (focus to pen available)
18:33:11.183 verdict at capture start: devices=2 healthy

lazer: Found tablet 'Waltop Slim Tablet 5.8"'
report: schema=10 status=attention effective=tablet
PASS: every verdict matches the data it claims
- 游戏进程：0    - 设置：已还原（vmulti）
```

## 三、过程中遇到的一个坑

第一次生成的记录里日志段是乱码：`Get-Content` 在 PowerShell 5.1 里把无 BOM 的 UTF-8 当 ANSI 读。
已改为 `[System.IO.File]::ReadAllLines($path, $utf8)`，重跑后中文正常。**同一条坑今天已经踩过两次**，
所以这次在记录里保留了这个细节。

## 四、验证

| 项 | 结果 |
|---|---|
| 单测 / 构建 | 203/203；6 个项目全部通过 |
| 自动验收 | 生成记录 1 份，`capture started: True`，自洽检查退出码 0 |
| 清理 | 游戏 0、设置还原 |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
