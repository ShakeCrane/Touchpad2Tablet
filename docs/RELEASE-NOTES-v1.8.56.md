# Touchpad2Tablet v1.8.56

上一版让自检覆盖文档一致性，这一版把"**某项失败该去哪查**"写进 15 分钟清单——让它从"清单"变成"操作手册"。

## 一、新增对照表

| 失败的检查 | 先看什么 | 常见原因 |
|---|---|---|
| system information | 直接跑 `... sysinfo` | 探针没跑起来，不是触摸板问题 |
| touchpad discovery | 设备管理器；`EVIDENCE` 的 B6 | 被禁用、或不是 Precision Touchpad |
| USB/IP self test | 失败项编号、驱动安装日志 | 驱动版本不符/未装 |
| VMulti pen latency | 关掉杀毒实时扫描 | 有东西在拦每一次写入 |
| absolute pipeline 8 points | 「手感」页的区域/旋转/反转 | 设置与预期不符 |
| tablet press drag and lift | 同 USB/IP 自检 + `tablet-visible` | 设备没挂上 |
| virtual tablet visible | 首屏「安装驱动」提示 | 驱动未安装/未生效 |
| OpenTabletDriver sees tablet | 同上 + lazer 的 `*.input.log` | 过滤规则不接受该描述符 |
| docs numbers match the build | 它会打印 "docs say X, actual Y" | 改了版本号/测试数没同步 |
| docs links resolve | 它会打印 `BROKEN <文档> -> <目标>` | 引用了已改名/删除的文件 |

并注明：**前八项失败属于这台机器或这次安装的问题；后两项只影响文档，不影响运行。**

## 二、验证

| 项 | 结果 |
|---|---|
| 链接检查 | 225 条全有效 |
| 数字检查 | 3 项一致 |
| 单测 / 构建 | 198/198；6 个项目全部通过 |
| 文档结构 | 5 个步骤 + 失败对照 + 6 类工具清单，共 182 行 |

## 三、为什么值得写这一张表

清单最容易退化成"跑完看到 PASS/FAIL 就不知道下一步"。把**每条失败对应的第一动作**写死，
别人（或几个月后的我）就不必重新推导一遍；而对一个没有第二台测试机的项目来说，"别人能自己走完这一步"尤其重要。

## 校验值

发布页正文末尾列出两个资产的 SHA-256。
