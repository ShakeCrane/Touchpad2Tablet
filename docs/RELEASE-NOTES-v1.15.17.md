# Touchpad2Tablet v1.15.17

源码重建评审的最后一条，也是唯一带**法律义务**的一条。

## 一、LGPL 文本以前只存在于 submodule 里

两个 workflow 都从这里拷：

```
third_party/OTD-TouchPad-Support/upstream/LICENSE
```

submodule 没初始化时，**发版会在拷许可证那一步失败**（`Copy-Item: Cannot find path …`），
而"随包提供 LGPL 文本"是使用上游代码的义务，不该依赖一个 `git submodule update`。

现在该文本作为**普通文件**提交在仓库里：

```
third_party/OTD-TouchPad-Support-LGPL-3.0.txt   (7817 字节, LGPL-3.0)
```

两个 workflow 与本地 `build-installer.ps1` 都改用它；`THIRD-PARTY-NOTICES.md` 也写明：
它随每个版本分发，submodule 只是"上游 commit 的记录"与同名文本的另一份拷贝。

## 二、没有 Inno Setup 的人也能拿到 stage

原来 `build-installer.ps1` 先检查 ISCC 再搭 stage——**没装 Inno Setup 就什么都拿不到**。
现在顺序反过来：先 `dotnet publish` → 搭 `stage\` → 再找 ISCC。

实测（本机确实没装 Inno Setup）：

```
staging into D:\Project\Touchpad2Tablet\stage
stage is ready at D:\Project\Touchpad2Tablet\stage
ISCC.exe was not found. Install Inno Setup 6 (choco install innosetup) or pass -InnoSetup <path>.
```

`stage\` 里 12 个文件就位（exe、两个 README、LICENSE、第三方声明、安装脚本、三份许可证文本、发布说明）。

## 三、验证

| 项 | 结果 |
|---|---|
| 单元测试 | **476**/476（新增 3 例） |
| 脚本实跑 | stage 就位；缺 ISCC 时按设计退出 |
| 证据 | 新增 **A129** |

## 四、下一轮

源码重建评审清空。下一轮换新角度，并把"没有交互桌面时截图不可用"这条 B 项在 `PROJECT-STATUS` 写清。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
