import io

p = r'src\Touchpad2Tablet.App\MainWindow.xaml.cs'
s = io.open(p, encoding='utf-8').read()

fixes = [
    ('$"检测到 {monitors.Count} 块显示器。选定范围后，触摸板的整块映射区域都会落在该范围内。"',
     '$"检测到 {monitors.Count} 块显示器。选定后，VMulti/系统级输出只会落在该范围内；"\n'
     '                    + "虚拟数位板后端仍由游戏内的 Tablet 区域决定落点。"'),
    ('"输出范围已更新；触摸板的落点会按新的范围重新计算。"',
     '"输出范围已更新：VMulti/系统级输出会按新范围重新计算。"'),
]

for old, new in fixes:
    assert old in s, old[:60]
    s = s.replace(old, new, 1)
    print('aligned:', old[:40])

io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('output-range wording now matches the behaviour')
