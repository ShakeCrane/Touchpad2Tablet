# Touchpad2Tablet v1.0.8

补丁版：修一个"异步启动和用户在抢"的竞态。

## 修了什么

**异步挂载的完成回调没有校验"这还是不是同一次会话"。**
v1.0.7 把数位板后端改成在线程池上启动。如果用户在挂载过程中把后端切回 VMulti（或采集刚停又启），
完成回调仍会把新挂载的后端装进当前会话——而发送路径是**优先用数位板**的，于是笔输出会继续写到一块
用户已经不想要的设备上。

现在每次启动都会递增会话代数（generation），完成回调只有在**代数一致 + 采集仍然激活 + 设置仍然是
数位板**时才采纳结果；否则释放后端并记一行日志
（`tablet backend: result discarded (session changed or backend switched)`）。这正是规格里要求的
"用 generation/cancellation 防止旧回调修改新会话"。

## 验证

| 场景 | 结果 |
|---|---|
| 挂着虚拟数位板时把后端切回 VMulti（UI 实测） | `capture stop` → 设备被卸载（`usbip port` 为空）→ `capture start` 使用 VMulti |
| 代数校验 | 代码路径已加；构建与 86 个单测通过 |
| 构建 | 本机 Release + GitHub Actions |

## 校验值

发布包的 SHA-256 写在 GitHub 发布页正文末尾。
