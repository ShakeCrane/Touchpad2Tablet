# Touchpad2Tablet v1.8.94

上一版发现探针编译的是 upstream 解码器。这一版按同一条线索**把其余探针全扫了一遍**。

## 一、扫描结果

对所有 `tools\**\*.csproj` 检查 `<Compile Include>` 与 `<ProjectReference>`：

| 探针 | 引用 |
|---|---|
| `OtdEnumProbe` | 只引用 `src/Touchpad2Tablet.VirtualTablet` + HidSharpCore 包 |
| `Touchpad2Tablet.Diagnostics` | 引用 `Core`、`VirtualTablet`、**`TouchpadInput`** |

**没有第二个探针在编译 `src/` 之外的源码。**

## 二、顺手把"复制两个文件"改成"引用整个工程"

诊断探针原来是：

```xml
<Compile Include="..\..\src\Touchpad2Tablet.TouchpadInput\TouchpadNative.cs" />
<Compile Include="..\..\src\Touchpad2Tablet.TouchpadInput\GenericTouchpad.cs" />
```

现在：

```xml
<ProjectReference Include="..\..\src\Touchpad2Tablet.TouchpadInput\Touchpad2Tablet.TouchpadInput.csproj" />
```

差别在于**只有一份源码参与编译**：以后那个工程再加文件，探针自动跟上，不会再出现"漏编译半个解码器"。
改完两个探针都重跑过：

```
PASS: 4 synthetic-but-real-descriptor frames decoded and injected at the expected absolute positions.
PASS an undecodable report is refused, counted as a failure, and not counted as a decoded frame
```

## 三、加一道测试防止复发

`ProbeReferenceTests`：

1. 任何探针的 `<Compile Include>` 指向 `src/` 之外的**产品源码**就失败（`tools/` 自己的文件不受限）；
2. 诊断探针必须引用 `TouchpadInput` 工程。

## 四、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **222**/222（新增 2 例） |
| 探针 | `frame-pipeline` / `decode-failure` 均 PASS |
| 证据 | 新增 **A38** |

## 五、下一轮

探针自身的正确性现在有测试守着了。下一轮回到**证据清单里仍是"仅代码级"的 B1**（锁屏/休眠不崩）——
它需要真人解锁，但我可以先把"锁屏后会发生什么"的代码路径写成一份**可被验证的检查表**：
哪些事件、哪些封送、哪些 try/catch，让人类解锁后只需对照确认。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
