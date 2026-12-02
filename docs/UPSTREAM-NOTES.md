# 上游行为笔记（osu!framework 的 OTD handler）

这份笔记记录的是**读源码得到的事实**，用来解释用户能看到的现象，避免我们凭猜测改代码。
依据：`osu.Framework/Input/Handlers/Tablet/OpenTabletDriverHandler.cs`（ppy/osu-framework，master）。

## 1. lazer 只使用第一块数位板

```csharp
private void handleTabletsChanged(object? sender, IEnumerable<ITablet> tablets)
{
    device = tablets.Any() ? tabletDriver?.InputDevices.First() : null;
```

只要 OTD 检测到多块平板，就取 `InputDevices.First()`，lazer 也没有切换设备的界面。
**结论**：插着实体数位板（例如高漫）时，游戏里只认那块板；想用虚拟数位板必须先拔掉外接板。
我们在「设备测试 → 检查结果」里据此给出提示，而不是假装能替用户选择。

## 2. 没有"笔静默超时"

```csharp
public override bool IsActive => tabletDriver != null;
```

设备枚举存在即视为可用；handler 不会因为笔停止上报而失活，也没有计时器把控制权交回鼠标。
**结论**：不需要"心跳报告"来防止光标回弹——我们曾经据此实现过 16Hz 心跳，读到源码后把它撤掉了。
真正会让光标跳走的是**我们自己发出的报告内容**（例如把笔尖跳到原点或让它离开范围），
所以抬手必须"原地悬停"，这一条已经实现并有单测固定。

## 3. 游戏窗口不在前台时，数位板输入被丢弃

```csharp
private void enqueueInput(IInput input)
{
    if (!windowActive.Value) return;
```

**结论**：如果 lazer 窗口失去焦点（例如被设置面板或其它窗口盖住处于非激活态），笔与点击都不会生效。
用户报的"点击不明显"里，有一部分可能是这个原因，而不是我们的输出有问题。

## 4. 压力阈值带 ±0.02 滞回

```csharp
const float hysteresis_half = 0.02f;
float releaseThreshold = PressureThreshold.Value - hysteresis_half;
float pressThreshold   = PressureThreshold.Value + hysteresis_half;
if (releaseThreshold < 0f) { pressThreshold = hysteresis_half * 2; releaseThreshold = 0f; }
```

阈值 0 时实际按下条件是 `pressure > 0.04`（0..1 归一化），松开条件是 `pressure <= 0`。
**结论**：我们的默认压力（2048/8191 → 0.25）远高于 0.04，足够触发；但把压力滑杆调到最低附近
（例如 0.02）就会点不出来。界面提示里应当避免把压力压得过低。

## 5. 区域默认值来自设备自身尺寸

```csharp
AreaSize.Default = new Vector2(inputWidth, inputHeight);       // 设备整块尺寸
AreaOffset.Default = new Vector2(inputWidth / 2, inputHeight / 2); // 中心
if (AreaSize.Value == Vector2.Zero) AreaSize.SetDefault();
```

我们的虚拟板声明的是 127 × 76.2 mm、逻辑 10000 × 6000，与 OTD 配置里的 Waltop Slim Tablet 5.8" 完全一致。
所以游戏里看到的区域默认应当是整块；若显示成 99.65 × 59.67 mm 之类的值，那是**用户自己改过并保存的**，
不是我们声明错了。

## 6. 只在新状态变化时发输入

```csharp
private void setPressed(bool pressed)
{
    if (pressed == penPressed) return;
```

**结论**：重复发送相同的按下状态没有副作用，但也没有必要；点击必须真正发生"未按下 → 按下"的边沿。
我们的点击控制器正是按边沿工作的（接触即点击 / 两次点击）。
