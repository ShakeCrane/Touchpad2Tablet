# Touchpad2Tablet v1.15.2

评审里最后一条 schema 卫生问题，外加一次真实报告核对。

## 一、`axes[]` 里两种命名风格

```json
{ "Link": "…", "usage": "0x0030", "Min": 0, "Max": 32767, "PhysicalMin": … }
```

十个键里九个 PascalCase、一个 `usage` 小写——按键名解析的脚本一定会踩坑。现在统一小驼峰，
`schemaVersion` 升到 **17**（形状变了，数字要跟着变）。

## 二、在真实报告上核对

生成一份新报告并逐项检查：

| 检查 | 结果 |
|---|---|
| `schemaVersion` | **17** |
| 轴键 | `link/usage/min/max/physicalMin/physicalMax/units/exponent/reportId/bitSize` |
| `privacy` 里为 true 的项 | 只剩 `touchCoordinatesIncluded` |
| `settings` 里有没有 `whitelist` | **没有**（只有 `whitelistCount`） |
| `settings` 里有没有 `selectedDevicePath` | **没有**（只有 `devicePathSelected`） |

后两条是上一版隐私修复的结果，这次确认了它们**在真实文件里**确实生效，而不是只改了源码。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | 433/433 |
| 真实报告 | 上述五项全部符合 |
| 证据 | 新增 **A113** |

## 四、下一轮

两份评审的清单到这里清空。下一轮重跑全量自检 + 验收，并再发一轮新角度的评审（性能与长跑）。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
