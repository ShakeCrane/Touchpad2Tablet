# Touchpad2Tablet v1.2.3

修一个**我在 v1.2.1 里自己引入**的回归：状态栏出现

> 输入读取异常：调用线程无法访问此对象，因为另一个线程拥有该对象。

## 原因

v1.2.1 为了给预览限速，在**帧回调里**读了 `WindowState`（判断窗口是否最小化）。帧回调运行在
Raw Input 线程，而 `WindowState` 是 WPF 的依赖属性——跨线程读它就会抛
`InvalidOperationException`，被接收器的错误处理捕获后显示成上面那句。

影响：只要手指在触摸板上移动（也就是每帧），就会触发一次；预览与输入在本会话内都不可用。

## 修法

- 帧回调**不再触碰任何 WPF 状态**，只看一个由 UI 线程维护的 `_previewVisible` 镜像
  （它已经把"最小化"折进去了）；
- 窗口可见性/最小化变化时（UI 线程）更新该镜像；
- `IsVisible` / `IsMinimized` / `DeviceTestTab.IsSelected` 现在只出现在 `Dispatcher.BeginInvoke` 的回调里；
- 接收器错误现在**同时写日志**（`input reading failed: <异常类型>: <消息>`），以后这类问题能从日志一眼定位，
  而不是只在状态栏一闪而过。

## 验证

| 项 | 结果 |
|---|---|
| 静态审计 | 帧回调内对 `WindowState/IsMinimized/IsSelected/IsVisible` 的引用为 **0**（脚本逐项核对，剩余引用全在 Dispatcher 回调里） |
| 单元测试 | 106/106 |
| 构建 | `tools\build-all.ps1`：5 个项目全部通过 |

> 说明：本次"手指划动"的 live 复现我没能做（脚本无法合成 Precision Touchpad 触点），
> 因此以"帧回调不接触 WPF 状态"这一条为判据做了静态审计。你在 1.2.3 上正常用一会儿，
> 若状态栏不再出现那句提示、日志里也没有 `input reading failed`，这条就确认了。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
