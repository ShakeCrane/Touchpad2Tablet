# Touchpad2Tablet v1.8.6

这一版把"换机器自检"补齐到 8 项，并修掉一个会让自检（以及真实使用）间歇性失败的端口问题。

## 一、自检扩展到 8 项，含"OTD 是否认得虚拟数位板"

```
system information / touchpad discovery / USB/IP self test / VMulti pen latency
absolute pipeline 8 points / tablet press drag and lift / virtual tablet visible
OpenTabletDriver sees tablet        ← 新增
```

新增的那一项用 **OpenTabletDriver 真正使用的 HidSharpCore** 枚举设备，并与 SetupAPI 的结果对比：

```
setupapi:    31 HID interface(s)
hidsharpcore: 31 HID device(s) OTD's library accepted
PASS: HidSharpCore lists 1 device(s) with id 172F:0032
```

它自己完成挂载、比对与卸载，不需要手动两步。本机连续跑两次都是 8/8 PASS、退出码 0。

## 二、修掉端口 TIME_WAIT 导致的"下一次挂载失败"

现象：刚结束一次虚拟数位板会话，紧接着再挂载会报 `Address already in use`（10048），要等一分钟左右才好。
这既是自检间歇失败的原因，也会影响真实使用（连续进出游戏）。

修法：`UsbIpServer` 绑定前设置 `SO_REUSEADDR`，并在冲突时做最多 10 次、每次 200ms 的短重试。
连续两次自检通过即为验证。

## 三、自检脚本自身的两个缺陷

- `$ErrorActionPreference = 'Stop'` 会把探针写到 stderr 的诊断信息当成终止错误 → 整个自检中断。
  现在调用期间改为 `Continue`，探针报告 FAIL 仍会被正确记录为 FAIL；
- 脚本现在会同时构建两个探针（诊断探针与 OTD 枚举探针），任一缺失会自动构建。

## 四、一个被撤回的实验（诚实记录）

我试着在报告描述符里补一个 vendor **feature report**，好让 OTD 初始化时的
`Failed to set device feature: 02-04-00` 不再出现。但挂载后宿主报告的 `MaxFeatureReportLength` 仍是 **0**
（Windows 复用了旧的描述符缓存），改动没有达到目的，于是**回退**，并把原因写在描述符原位注释里——
不把未验证的改动留在工作路径上。

那三条 warning 本身无害（OTD 只按 warning 处理），已在文档里注明。

## 五、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 137/137 |
| 构建 | `tools\build-all.ps1`：6 个项目全部通过 |
| 自检 | **8/8 PASS**，且连续两次都通过（验证端口复用） |
| 描述符 | 与 v1.8.5 完全一致（实验已回退） |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
