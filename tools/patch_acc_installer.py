import io

p = r'docs\ACCEPTANCE.md'
s = io.open(p, encoding='utf-8').read()

old = 'GitHub Actions `windows-latest`：86/86 单测通过 → 自包含发布 → 打包上传（`Build` 与 `Release` 两个工作流均 success）'
new = ('GitHub Actions `windows-latest`：106/106 单测通过 → 自包含发布 → 打包上传；v1.2.0 起 `Release` 工作流'
       '还会用 Inno Setup 产出 `*-setup.exe`，两个资产随发布上传（`Build` 与 `Release` 均 success）')
assert old in s
s = s.replace(old, new, 1)

# the setup installer is a shipped artifact now: record the round trip that was actually run
anchor = '| 用户级安装/卸载 |'
idx = s.find(anchor)
assert idx >= 0
line_end = s.find('\n', idx)
row = ('\n| 安装程序（Setup.exe）安装/卸载往返 | **PASS（仪器）** | 用 CI 产出的 `Touchpad2Tablet-v1.2.0-setup.exe` 静默安装：'
       '退出码 0、exe 版本 1.2.0.0、开始菜单出现 `Touchpad2Tablet` 分组（含卸载快捷方式）、`HKCU` 卸载条目仅一条'
       '（安装时清掉了旧脚本安装遗留的那条与旧根目录快捷方式）；静默卸载后安装目录、开始菜单分组、注册表条目'
       '**全部消失**，`%LOCALAPPDATA%\\Touchpad2Tablet` 的设置与日志保留 |')
s = s[:line_end] + row + s[line_end:]

io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('acceptance updated for the installer')
