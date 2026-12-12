# Touchpad2Tablet v1.8.78

配置文件的"完全损坏"早有测试，"**中间态损坏**"没有证据。这一版补上实测。

## 一、五种中间态，逐个启动验证

| 情况 | 结果 |
|---|---|
| **截断的 JSON**（写到一半断电） | 正常启动到窗口 ✅，日志 `settings could not be read…` |
| **字段类型错**（`"OutputBackend": 123`） | 正常启动 ✅，日志写明原因 |
| **空文件** | 正常启动 ✅，日志写明原因 |
| **含未知字段** | 正常启动 ✅，**不误报**损坏（这一条很重要：旧版本写的配置不能被当成坏文件） |
| **文件被独占锁定** | 正常启动 ✅（写不回去也不影响运行） |

```
truncated       window=True  survived=True  said-why=True
wrong type      window=True  survived=True  said-why=True
empty file      window=True  survived=True  said-why=True
unknown fields  window=True  survived=True  said-why=False
locked file     window=True  survived=True
```

## 二、损坏的配置能被找回

检测到损坏后程序会用默认值继续，但**原文件内容被完整复制到 `settings.json.bak`**：

```
the broken text is kept in settings.json.bak: True
```

这一点值得单独确认：如果只是"用默认值继续"，用户的自定义区域/旋转/白名单就悄悄没了；
现在至少留有原始文件可以人工恢复。

## 三、留下的脚本

`tools\partial-profile-test.ps1`：一条命令跑完上面六项（含备份检查），`try/finally` 里还原原配置。
脚本对每种情况都断言"窗口出现 + 进程存活"，前三种还断言日志写了原因。

## 四、验证

| 项 | 结果 |
|---|---|
| 脚本 | 6 项全过，`every partial-corruption case survived` |
| 单元测试 / 构建 | 214/214；6 个项目全部通过 |
| 证据 | 新增 **A28**（附复现命令） |

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
