# Touchpad2Tablet v1.15.10

安装/升级/卸载评审的结论：**数据安全面写得比多数项目好**（不动用户配置、不递归删 `{app}`、`--safe` 不写回、
`.bak` 兜底），但**"装了两套就卸载不掉"**和**"换了目录开机自启静默失效"**会真绊倒人。这版先修六条。

## 一、脚本安装器：卸载自己 = 死循环

```powershell
$registryEntry = "HKCU:\…\Uninstall\Touchpad2Tablet"
if ((Test-Path $uninstaller) -or (Test-Path $registryEntry)) { … exit 2 }
```

`$registryEntry` 正是**它自己安装时写的那个键**。所以用 zip 里的 `tools\install-app.ps1` 装完，
`-Uninstall` 和"设置→应用→卸载"都会打印"请用 设置→应用 卸载"然后退出——**互相指向，永远卸不掉**。

现在只认 `unins000.exe`（那是安装包的所有物）。

## 二、反向混装没有任何拦截

先装 setup、再跑脚本安装器 → "应用和功能"里出现**两条** Touchpad2Tablet，脚本那条还卸不掉
（按第一条的逻辑），setup 那条卸载后脚本那条**永久残留、点击报错**。

现在脚本安装器在发现 `unins000.exe` 时直接 `exit 3`，并告诉用户该怎么做。

## 三、安装包递归删 `{app}\tools`

`[InstallDelete]` 与 `[UninstallDelete]` 都用 `filesandordirs`。而 `.iss` 自己允许用户把 `{app}`
指到一个已有目录——那里如果刚好有 `tools\`，会被**整棵删掉**。改成逐个具名文件 + `dirifempty`。

## 四、文档让人怀疑自己装错版本

`QUICK-VERIFY` 第 43 行写"应看到 `1.8.x.0`"，而发布是 1.15.x。照它核对会以为装错，然后反复重装。

## 五、CI 其实没在测

```yaml
- run: dotnet build src/Touchpad2Tablet.App/…          # 只 build App
- run: dotnet test … --no-build                        # 干净 runner 上没有测试程序集
```

本地能过，是因为 `tests\bin` 里有 12 月 1 日的旧产物。已去掉 `--no-build`。

## 六、`CurrentSchema` 有两份

`SettingsTypes.cs` 与 `SettingsMigration.cs` 各写 `1`，没有任何守卫。下次只改一处，迁移要么永不执行、
要么每次启动重跑并覆盖用户的值。现在只有一份。

## 七、验证

| 项 | 结果 |
|---|---|
| 新增守卫 | `tools\install-app-uninstall-check.ps1` PASS（脚本实跑） |
| 原有守卫 | `install-app-guard-test.ps1` PASS |
| 单元测试 | 454/454 |
| 证据 | 新增 **A121** |

## 八、下一轮

评审里还剩两条用户能撞上的：**换目录后开机自启项不跟随**（旧值指向已删的 exe，登录静默失败）、
**卸载没有清数据的入口**（数据留在 `%LOCALAPPDATA%`，文档也没说）。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
