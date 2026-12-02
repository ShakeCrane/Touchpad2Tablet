import io

p = r'src\Touchpad2Tablet.App\MainWindow.xaml'
s = io.open(p, encoding='utf-8').read()
i = s.find('x:Name="DeviceTestTab"')
print(s[i - 60:i + 3200])
