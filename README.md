# Touchpad 2 Tablet

**把笔记本触摸板变成音游数位板。** 手指点在哪里，光标就到屏幕对应的位置。切回桌面，触摸板恢复日常操作。

**v1.28.2** LTS · Windows 10 / 11 x64 · Windows 精密触摸板 · [简体中文](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

开发版默认跟随 Windows 显示语言。可在顶部选择语言，确认后应用会重启。已发布的 v1.28.2 仍为中文界面。

[**下载安装程序**](https://github.com/ShakeCrane/Touchpad2Tablet/releases/download/v1.28.2/Touchpad2Tablet-v1.28.2-setup.exe)　[便携版与校验值](https://github.com/ShakeCrane/Touchpad2Tablet/releases/tag/v1.28.2)　[使用手册](https://github.com/ShakeCrane/Touchpad2Tablet/blob/release/1.28-lts/docs/GUIDE.md)　[反馈问题](https://github.com/ShakeCrane/Touchpad2Tablet/issues/new?template=device-compatibility.md)

## 第一次用，先试一次定位

1. **安装**　保留「自动准备游戏驱动」，按 Windows 提示授权。升级前请先右键托盘图标，选择「退出」。
2. **打开游戏**　桌面上显示「等待游戏」是正常的。先用默认设置，无需调整映射区域或输出方式。
3. **验证定位**　在游戏菜单里，单指轻触触摸板左侧，抬手再触右侧。光标应直接跳到对应位置。游玩时用手指瞄准、键盘击打。

**Ctrl + Alt + F12** 暂停或恢复定位。灰点表示暂停，单击悬浮标识可打开主页。独占全屏可能遮挡标识。

| 你玩的游戏 | 需要做什么 |
| --- | --- |
| osu! stable · INARI | 直接进入游戏，T2T 自动使用虚拟笔。 |
| osu! lazer | 自动使用虚拟数位板，可在游戏「设置 → 输入 → Tablet」查看设备。 |
| Estella | 在游戏中开启内置数位板，再切回游戏。原始鼠标输入可以保留。若手动指定过虚拟笔，请到「游戏名单」选择 Estella，改回「推荐」。 |
| 其他游戏 | 在「开始」点「添加游戏」，选择实际运行的游戏程序，避开启动器。 |

## 遇到问题？欢迎提 Issue

**偶发问题也欢迎提交，不用先找出原因。** 装不上、打不开，或希望适配新游戏和设备，都可以[直接新建 Issue](https://github.com/ShakeCrane/Touchpad2Tablet/issues/new?template=device-compatibility.md)。看到[相同问题](https://github.com/ShakeCrane/Touchpad2Tablet/issues)也可以直接补充。

游戏里出问题时，请在切出后 **2 分钟内**点「提交问题」。v1.28.2 在「开始」页下方，带「使用引导」的版本在窗口右下角。先打开草稿，再做触摸测试。补充游戏版本和现象，核对后提交。

> 例如「Estella 里能看到触点，但准星仍跟着鼠标走。完全不碰鼠标也会发生。」

Issue 公开可见。无需附完整 JSON、配置或日志。截图请遮住用户名、路径和序列号。[诊断与隐私](https://github.com/ShakeCrane/Touchpad2Tablet/blob/release/1.28-lts/docs/PRIVACY.md)

<details>
<summary>没反应、光标偏移或想调整手感？</summary>

| 你看到的现象 | 可以先试这一步 |
| --- | --- |
| 触摸完全没反应 | 看「开始」顶部是否提示安装驱动。想单独检查触摸板，点「我摸了，但没反应」，用单指画圈 30 秒。 |
| 有触点，但瞄准不跟手 | 先看上表的游戏说明。反馈时请写明光标是偏移、被拉回，还是完全不动。 |
| 桌面也被接管 | 在「开始」的「工作时机」选「程序白名单」，只在名单中的游戏启用。 |

在「手感」调整「映射区域」，在「高级设置」修改「笔输出行为」。想恢复推荐的映射和游戏规则，到「游戏名单」点「应用推荐设置」。

</details>

## 1.28 LTS 支持范围

核心输入和映射逻辑基本冻结。后续只针对特定游戏、设备或系统环境做兼容适配，保持其他玩家的默认行为。每一份具体反馈都能帮助我们判断适配应该覆盖哪些环境。

触摸板不提供真实笔压。已实测的设备和仍待验证的场景见[验证记录](https://github.com/ShakeCrane/Touchpad2Tablet/blob/release/1.28-lts/docs/EVIDENCE.md)。

[适配贡献指南](https://github.com/ShakeCrane/Touchpad2Tablet/blob/release/1.28-lts/CONTRIBUTING.md) · [MIT](LICENSE) · [第三方许可](THIRD-PARTY-NOTICES.md)
