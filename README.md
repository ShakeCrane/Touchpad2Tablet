# Touchpad 2 Tablet

用笔记本触摸板玩音游。手指落在触摸板的哪个位置，光标就落在屏幕对应的位置。切回桌面，触摸板恢复日常操作。

**v1.28.1** LTS · Windows 10 / 11 x64 · Windows 精密触摸板 · [English](README.en.md)

[**下载安装程序**](https://github.com/ShakeCrane/Touchpad2Tablet/releases/download/v1.28.1/Touchpad2Tablet-v1.28.1-setup.exe)　[便携版与校验值](https://github.com/ShakeCrane/Touchpad2Tablet/releases/tag/v1.28.1)　[使用手册](https://github.com/ShakeCrane/Touchpad2Tablet/blob/release/1.28-lts/docs/GUIDE.md)

## 遇到问题？欢迎提 Issue

**触摸没反应、光标偏移、游戏认错了，或某次更新后才出问题，都欢迎告诉我们。** 偶尔才出现也可以提。你只需要描述当时看到了什么，我们来排查原因。

- **能打开软件**　问题出现后尽快回到「开始」→「提交问题」。软件会在浏览器里打开 GitHub 草稿。补一句当时的操作和现象，检查内容后再提交。
- **装不上、打不开，或想适配其他游戏和设备**　[直接新建 Issue](https://github.com/ShakeCrane/Touchpad2Tablet/issues/new?template=device-compatibility.md)。写下游戏或设备名、卡住的步骤，有错误码就一起贴上。找不到型号也可以先提交。
- **有人遇到了同样的问题**　[在已有 Issue 补充](https://github.com/ShakeCrane/Touchpad2Tablet/issues)，说说你的环境和现象是否相同。

> 例如「osu! lazer 更新后，窗口模式下触摸正常，切到全屏后光标停在左上角。切回窗口就恢复。」
>
> Issue 公开可见。无需附完整 JSON、配置或日志。请遮住截图里的用户名、路径和序列号。[诊断与隐私](https://github.com/ShakeCrane/Touchpad2Tablet/blob/release/1.28-lts/docs/PRIVACY.md)

## 第一次使用

1. 运行安装程序，保留「自动准备游戏驱动」。需要安装驱动时，Windows 会请求授权。
2. 打开游戏，用手指定位、键盘击打。默认 osu! stable、INARI 和 Estella 使用虚拟笔，osu! lazer 使用虚拟数位板。其他游戏可在「游戏名单」添加。
3. 游戏中按 **Ctrl + Alt + F12** 暂停，再按一次恢复。灰点表示暂停，点击悬浮标识可打开主页。独占全屏时标识可能被遮挡。

默认设置适合直接开始。想恢复默认推荐时，点「应用推荐设置」。需要微调时，在「开始」找「工作时机」，在「手感」找「映射区域」，在「高级设置」找「笔输出行为」。

**Estella 有触点但瞄准被鼠标抢走？** 在游戏里开启内置数位板。使用 v1.28.1 时，再到 T2T「游戏名单」→ Estella 选择「虚拟数位板」。原始鼠标输入可以保留。维护分支已支持切回游戏时自动识别该开关。

## 1.28 LTS 支持范围

核心输入和映射逻辑基本冻结。后续只针对特定游戏、设备或系统环境做兼容适配，保持其他玩家的默认行为。每一份具体反馈都能帮助我们判断适配应该覆盖哪些环境。

触摸板不提供真实笔压。已实测的设备和仍待验证的场景见[验证记录](https://github.com/ShakeCrane/Touchpad2Tablet/blob/release/1.28-lts/docs/EVIDENCE.md)。

[适配贡献指南](https://github.com/ShakeCrane/Touchpad2Tablet/blob/release/1.28-lts/CONTRIBUTING.md) · [MIT](LICENSE) · [第三方许可](THIRD-PARTY-NOTICES.md)
