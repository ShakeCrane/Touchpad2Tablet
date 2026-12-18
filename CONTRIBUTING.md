# 1.28 LTS 维护约定

[反馈使用问题](https://github.com/ShakeCrane/Touchpad2Tablet/issues/new?template=device-compatibility.md) · [已有 Issue](https://github.com/ShakeCrane/Touchpad2Tablet/issues) · [使用手册](docs/GUIDE.md)

玩家只需说明遇到了什么。定位原因、确定适用范围和设计回归测试由维护者负责。

## 什么改动进入 LTS

维护分支为 `release/1.28-lts`。核心输入、坐标映射和输出流程基本冻结。产品代码只接受有明确命中条件的特例适配，例如某款游戏的客户端识别、特定触摸板的报告差异或特定 Windows 环境的驱动兼容。文档和对应的回归测试可以随时完善。

- 优先沿用已有预设或设备识别机制。未命中时行为保持原样，保留用户手动选择。
- 如果只能通过更改全局默认值、重写核心或增加通用功能解决，先在 Issue 里说明影响，留在 LTS 之外讨论。
- 不在输入热路径里增加文件读取、网络访问或逐帧分配。

## 如何验证和交付

1. 在 Issue 中记录复现条件，区分真机结果和模拟结果。公开示例去掉路径、设备序列号与账号。
2. 从维护分支创建短期分支，使用约定式提交。每个适配覆盖一个命中样例和一个相近但不应命中的对照样例。
3. 在 Windows 上运行 `dotnet test tests/Touchpad2Tablet.Tests -c Release`，按需参考[真机检查清单](docs/QUICK-VERIFY.md)。在 PR 中注明未验证项。
4. 合并到维护分支只触发构建验证。累积适配经统一验收后再打版本标签，单个 Issue 或文档更新不触发发版。

## English

Target `release/1.28-lts`. Keep the core stable. Only narrowly scoped compatibility changes for specific games, devices or system environments belong in this line. Include a matching case and a near miss, preserve manual overrides and defaults, and distinguish simulated results from hardware tests. Use conventional commits. Batch verified adaptations before tagging a release.
