import io

p = r'docs\RELEASE-NOTES-v1.15.0.md'
s = io.open(p, encoding='utf-8').read()

update = '''
## 二·五、发布前，隐私评审推翻了一条承诺（本版内修复）

子代理逐键核对报告，发现**界面写的"不含"和文件里实际有的东西互相矛盾**：

| 界面曾经承诺不含 | 文件里其实有 |
|---|---|
| 设备完整路径 | `settings.selectedDevicePath`（机器指纹级别） |
| 用户名 | `settings.whitelist[]`——条目是 `C:\\Users\\<用户名>\\…\\osu!.exe` |
| 原始报告内容 | `firstRawReport.hex` / `firstDecodedContactReport.hex`（各最多 64 字节原始 HID） |

同一份文件里的 `privacy` 块还写着 `applicationRuleListsIncluded = false`，**自己否定自己**。

修法（按数据最小化）：

1. 设备路径 → 只写 `devicePathSelected: true/false`；
2. 白名单 → 只写 `whitelistCount`；
3. 原始字节 → 写 `fingerprint`（SHA-256 前 8 字节），够用来判断"是不是同一份报告"；
4. `privacy` 块改成描述**实际写出**的键（并新增 `rawReportFingerprintsIncluded`）；
5. 界面那句话、README、`docs/PRIVACY.md` 三处同步改写；**5 个测试**守住"承诺 vs 负载"。

坐标仍然会写**一个样本**（不是轨迹历史），界面里明说了这一点。
'''

marker = '## 三、仍然没有做到的（如实）'
if '隐私评审' not in s and marker in s:
    s = s.replace(marker, update.strip() + '\n\n' + marker, 1)
    io.open(p, 'w', encoding='utf-8', newline='').write(s)
    print('release notes carry the privacy fix')

# the test count moved
for path in (r'docs\EVIDENCE.md', r'docs\PROJECT-STATUS.md', r'README.md'):
    t = io.open(path, encoding='utf-8').read()
    before = t
    t = t.replace('**418**', '**423**').replace('通过: 418', '通过: 423').replace('418 个单测', '423 个单测')
    t = t.replace('418/418', '423/423')
    if t != before:
        io.open(path, 'w', encoding='utf-8', newline='').write(t)
        print('count updated in', path)

a110 = ('| A110 | 报告的隐私承诺与实际负载一致（子代理逐键核对后修复） | 界面写"不含设备完整路径/用户名/原始报告"，'
        '文件里却有 `selectedDevicePath`、白名单条目（可含 `C:\\Users\\<名字>`）、两份 64 字节原始 HID 的 hex。'
        '现在：只写 `devicePathSelected` 布尔、`whitelistCount` 条数、以及原始报告的 **SHA-256 指纹**；'
        '`privacy` 块改为描述实际负载。界面 / README / `docs/PRIVACY.md` 三处同步；5 个测试守"承诺 vs 负载" | '
        '`dotnet test`（`ReportPrivacyPromiseTests`） |\n')

p = r'docs\EVIDENCE.md'
t = io.open(p, encoding='utf-8').read()
anchor = '\n## B. 仅代码级'
if 'A110' not in t:
    t = t.replace(anchor, a110 + anchor, 1)
    io.open(p, 'w', encoding='utf-8', newline='').write(t)
    print('A110 added')
