# Touchpad2Tablet v1.15.16

源码重建评审问的是："另一个人拿到源码，能不能一次成功？" 答案是**不能**，卡在三个具体的地方。

## 一、仓库没有 `global.json`

本机 `dotnet --version` 实测 **11.0.100**，而 CI 钉的是 **10.0.x**——同一份源码，两套 SDK band。
现在仓库根有 `global.json` 钉 `10.0.100`（`latestFeature` 允许 10.0.x 内更新）。
实测：加完后 `dotnet --version` 从 11.0.100 变成 **10.0.400**。

## 二、文档从没说过需要 .NET 10 SDK

README 与 `QUICK-VERIFY` 的"前置"只写了 Windows 10/11 x64。照文档走，会在自检的探针构建处看到
`error NETSDK1045: The current .NET SDK does not support targeting .NET 10.0`。

现在两处都写明了：

> Windows 10/11 x64、**.NET 10 SDK**（`net10.0-windows`）、`git clone --recursive`。
> submodule 只影响许可证拷贝与参考源码，**不影响编译**。

（这条也解释了为什么"没初始化 submodule 却能编译"——那两个 OTD 文件是 vendored 拷贝，没有任何项目引用 submodule。）

## 三、本地根本出不了安装包

stage 目录怎么搭只写在 `release.yml` 里，ISCC 没装时也只有 CI 会报错。新增 **`tools\build-installer.ps1`**：

- 检查 `publish\win-x64` 是否就绪（没有就打印该跑的那条 publish 命令）；
- 搭 `stage\`：6 个必需文件 + 有就拷、没有就提示的许可证文本；
- 找到 ISCC 就调用，找不到就说清楚装什么（`choco install innosetup`）并退出。

实测：ISCC 未装时按设计退出并给出提示。

## 四、顺带修正的两处矛盾

- `THIRD-PARTY-NOTICES.md` 写着"从 submodule 编译这两个文件"，而同一文件后面又说它们被 vendored 到 `src/`——
  事实是后者。已改正，并说明 submodule 现在的真实用途（记录上游 commit + 提供 LGPL 文本）。
- 文档里的 `-o staging` 改成 `publish\win-x64`，与 CI 和工具默认值一致（`staging/` 也不在 `.gitignore` 里）。

## 五、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **473**/473 |
| 脚本解析 | **70/70 PASS** |
| SDK 钉住 | `dotnet --version` → 10.0.400 |
| 证据 | 新增 **A128** |

## 六、下一轮

评审还剩一条值得做：submodule 未初始化时发布步骤会在拷 LGPL 文本处失败——考虑把该文本作为普通文件提交，
让"发版"也不再依赖 submodule。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
