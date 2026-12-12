# Touchpad2Tablet v1.8.93

上一轮说要用合成输入把 `B8`（`decode-failed`）从"仅代码级"推进。做这件事时发现了一个**更严重的问题**。

## 一、探针一直在测试 upstream 的解码器，不是产品里那份

`Touchpad2Tablet.Diagnostics` 通过 `<Compile Include>` 直接引了：

```
third_party/OTD-TouchPad-Support/upstream/…/AsusTouchpad/GenericTouchpad.cs    (266 行，无计数器)
```

而产品用的是打过补丁的那份：

```
src/Touchpad2Tablet.TouchpadInput/GenericTouchpad.cs                            (468 行，带计数器)
```

**两者不是同一份代码。** 也就是说，A1（"8 个落点、最大偏差 1.4px"）此前验的是 upstream 行为，
不是发货代码的行为。

**修法**：把探针的两条 `<Compile Include>` 指向产品源码。改完立刻重跑：

```
top-right    distance=1.0px PASS
centre       distance=0.0px PASS
bottom-left  distance=1.0px PASS
PASS: 4 synthetic-but-real-descriptor frames decoded and injected at the expected absolute positions.
```

**落点行为没有变化**——补丁只加了计数器，没动解码几何。这个结论现在有证据了。

## 二、`B8` 现在能用合成数据测了

新增探针命令 `decode-failure`：拿本机真实描述符，喂一条不可解码的报告。

```
decode(bogus id 0xEE)      = null
counters that moved: NoContactCountValue 0 -> 1
FramesDecoded    0 -> 0
PASS an undecodable report is refused, counted as a failure, and not counted as a decoded frame
```

三件事同时成立：**拒绝**、**计为解码失败**、**不计为已解码帧**——这正是 `decode-failed` 结论所需的前提。
`B8` 从"仅代码级"改为实测（A36）。

## 三、证据

- **A36**：合成输入证明"上报了但解不出"会分开计数；
- **A37**：探针编译的是产品那份解码器，且落点行为与 upstream 一致。

## 四、验证

| 项 | 结果 |
|---|---|
| 探针 | `decode-failure` PASS；`frame-pipeline` 4/4 PASS（≤1.0px） |
| 单元测试 / 构建 | 220/220；6 个项目全部通过 |

## 五、这条教训

"探针引用了同名文件"不等于"探针测的是产品"。这次是子代理追问"探针到底测哪份代码"才翻出来的——
**验证工具的自身成分也该被验证**。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
