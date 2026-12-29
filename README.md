# 原神排轴 · Genshin Rotation Lab

由粉丝制作的战斗模拟工具。在手机上拖动技能、调整配装，在桌面上逐帧核对命中、附着和增益。两端可以通过排轴 JSON 交换方案。

[**Windows 安装版**](https://github.com/Poleheart/Genshin-Rotation-Lab/releases/download/v0.10.1/Genshin-Rotation-Lab-v0.10.1-win-x64-setup.exe)　·　[**Windows 便携版**](https://github.com/Poleheart/Genshin-Rotation-Lab/releases/download/v0.10.1/Genshin-Rotation-Lab-v0.10.1-win-x64-portable.zip)　·　[**安卓 APK**](https://github.com/Poleheart/Genshin-Rotation-Lab/releases/download/v0.10.1/Genshin-Rotation-Lab-android-0.10.0-dev.9.apk)　·　[全部版本与校验文件](https://github.com/Poleheart/Genshin-Rotation-Lab/releases)　·　[中文手册](docs/README.md)

![二维战场中的三目标命中判定](docs/images/battlefield.png)

> 第 256 帧，班尼特的元素战技同时命中三个木桩。拖动播放头，右侧会列出当前帧的目标、伤害与技能范围。

Windows 安装版和便携版适用于 Windows 10 / 11 x64，均含运行库。安卓触控版支持具有系统 WebView 的 Android 8.0 及以上 64 位设备（ARM64、x86_64）。解压或安装后即可离线模拟，无需启动游戏或登录账号。GitHub 自动生成的 Source code 压缩包供自行编译使用。

## 连点了五下，打出了几次普攻？

在「交互排轴」打开[练习 25](examples/交互排轴/25%20宵宫%20·%20冲刺后的箭.json)。看到 F53 的冲刺打断后，再看到 F63。箭仍然命中，记录保留在原来的那次出手上。左栏区分待定与实际出手，点「详情 → 记录 → 未出手」还能查到过期的输入。[普攻与连段](docs/使用/交互排轴.md)

- 练习 21 至 23 分开显示冲鸭机关的受击、回撞，以及浪涛锚定者的蓝盾和退盾反噬。练习 24 至 26 可以对照普攻命中、打断与保段。
- 安卓逐步试演加入段数提示、技能剩余次数、冷却与能量。圣遗物支持调整强化等级。

## 第 70 帧倒下，已经出手的战技能命中吗？

打开「交互排轴」练习 **20 倒下后换人接招**，先模拟一次，再把第一步从 F120 提前到 F60。两个方案里雷电将军都会在 F70 倒下。提前出手后，已提交的攻击会继续结算，行秋在 F162 接手。可以对照[逐帧说明](docs/使用/敌人行动.md)和[练习文件](examples/交互排轴/20%20倒下后换人接招.json)复算。

- [敌人行动与蓝图](docs/使用/敌人行动.md)覆盖 29 种幽境敌人和 56 组地方传奇的代表性行动。可以先只看判定，再开启受击扣血。招式帧数、范围和攻击强度使用可编辑的模拟参数。
- [练度与背包](docs/使用/练度库与背包.md)按 UID 分档，角色列表中选好配装即可入队。也可以用[匿名背包](examples/inventory/README.md)练习。
- [比较角色配装](docs/使用/练度库与背包.md)支持试补空位、只看 +20、分部位复算和副本保存。只有小部分词条被扫描出来时，重扫会提示核对归属。
- [排轴与复盘](docs/使用/排轴与逐帧.md)能查看未命中原因、比较两次模拟、定位出现差异的帧，也能试着在空档补招。随附[试排报告](examples/review/keqing-gaps.html)和[比较报告](examples/review/keqing-difference.html)，请下载后离线打开。
- [本机 MCP 助手](docs/使用/MCP本机助手.md)和桌面共用操作命令。默认关闭，首次连接默认只读。重连和切换方案保留手动选择的档位。「完全同意」允许连续编辑并自动保存，只用于可信客户端。点「只读」撤权。
- [7.4 V2 独立示例](examples/7.4/README.md)包含 12 名可编辑角色和 6 份排轴。数据来自社区资料，未确认的参数仍可能变化。示例保留版本后缀，可与原角色并存。

## 选择版本

| 版本 | 启动 | 个人资料与更新 |
| --- | --- | --- |
| 安装版 · EXE | 按向导安装，从开始菜单打开「原神排轴」 | 资料位于 `%LOCALAPPDATA%\GenshinRotationLab\Desktop`。升级前关闭程序，在原位置安装。卸载保留个人资料。 |
| 便携版 · ZIP | 完整解压到可写目录，打开「原神排轴.exe」 | 资料位于程序旁的 `Data`。更新时解压到新目录，关闭程序后将旧版的 `Data` 复制过去。保留 `portable.flag`。 |
| 安卓触控版 · APK | 在手机上安装，首次打开可以直接模拟 | 测试版 0.10.0-dev.9。先导出重要资料，再用同签名的安装包覆盖更新。 |

安装版与便携版的存档独立，能用方案、模组包和布局文件互相导入。Windows 程序与安装器未做发布者数字签名。安卓 APK 使用本项目的测试签名。可用 PowerShell 的 `Get-FileHash -Algorithm SHA256` 核对下载文件与 [SHA256SUMS.txt](https://github.com/Poleheart/Genshin-Rotation-Lab/releases/download/v0.10.1/SHA256SUMS.txt)。

## 安卓触控版

<p>
  <img src="docs/使用/安卓触控版/27-逐步列表.png" width="210" alt="松烟朱印，逐步列表">
  <img src="docs/使用/安卓触控版/28-按上场分组.png" width="210" alt="青瓷花窗，按上场分组">
  <img src="docs/使用/安卓触控版/29-头像顺序.png" width="210" alt="枫红账簿，头像顺序">
</p>

长按单个动作排序，拖动分组手柄移动整段。点动作改次数、角色或施放参数。战斗时间轴、逐击表和战场可以全屏查看。武器和圣遗物按每件装备的星级显示底色。

[读手机手册](docs/使用/安卓触控版.md) · [下载离线图文指南](https://github.com/Poleheart/Genshin-Rotation-Lab/releases/download/v0.10.1/Genshin-Rotation-Lab-android-0.10.0-dev.9-guide.html) · [安卓构建说明](android/tooling/README.md)

手机可导入、查看和运行桌面制作的蓝图。节点编辑、网络同步和本机 MCP 服务在桌面使用。安卓端不申请联网权限。

## 桌面端从一次命中开始

1. 在「帮助 → 交互教程 → 第一次排轴」打开 6 秒示例。按 **Ctrl + 回车** 运行模拟，在「逐击伤害」里点选一次命中。
2. 保持当前帧，按 **Shift + V** 查看目标位置和元素附着，再按 **Shift + G** 勾选要对照的能量、增益和角色资源。
3. 想试另一种操作，在工作区左上角选择「交互排轴」，点「打开练习 → 01 双桩走位与定向」。点「下次命中」，观察第 59 帧凯亚击中了哪一座木桩。
4. 返回动作表，按住 **Shift** 扩展选择，按 **Shift + D** 复制动作。将只放一次的技能留在起手区，重复操作放入循环区。

| 想做什么 | 入口 |
| --- | --- |
| 修改角色、武器、圣遗物和敌人，查看逐帧数据 | [排轴与逐帧](docs/使用/排轴与逐帧.md) · [二维战场](docs/使用/二维战场.md) |
| 录制走位、瞄准、扫动，测试多目标命中 | [交互排轴练习](docs/使用/交互排轴.md) |
| 比较充能、伤害和增益随时间的变化 | [数据曲线](docs/使用/数据曲线.md) |
| 导入背包、分 UID 管理练度、给一帧或一段时间设优化目标 | [练度库与背包](docs/使用/练度库与背包.md) · [圣遗物优化](docs/使用/圣遗物优化.md) |
| 用节点制作技能、装备效果与元素反应 | [制作角色课程](docs/使用/制作角色课程.md) · [蓝图与调试](docs/使用/蓝图与调试.md) · [元素与反应](docs/使用/元素与反应.md) |
| 导入整套蓝图或试算一份只读回放 | [模组迁移与发布](docs/使用/模组迁移与发布.md) · [四份示例](examples/08/README.md) |
| 授权桌面 AI 客户端查看与试算方案 | [本机 MCP 助手](docs/使用/MCP本机助手.md) |

按 **F1** 查当前控件或节点的说明。按 **Ctrl + Shift + P** 搜索命令。界面布局和键位可以在[首选项](docs/使用/首选项与项目声明.md)中调整。

<details>
<summary>查看曲线与蓝图示例</summary>

![奈芙尔草露与生成倒计时的同帧对照](docs/images/curves.png)

![创建 Buff 时捕获初值，在蓝图中定义变化规律](docs/images/blueprint.png)

</details>

## 模型范围与隐私

- 内置节点库含 138 个角色条目、256 件武器、65 套圣遗物。旅行者按元素分别计入。10 件武器仅含基础属性。探索专有效果不计入战斗。Windows 发行包提供 `examples/08/all-mods.zip` 和同目录的分卷索引。
- 部分出手帧、攻击范围、转向与特殊位移仍使用估算值。原生模型与节点副本之间的一致性不能代替实机验证。可查阅[模型资料](docs/校准/机制与资料.md)、[估算动作](examples/全量节点/估算动作核对.md)与[角色动作清单](examples/全量节点/角色动作.md)。
- 模拟和背包文件导入在本机完成。主动同步公开展柜时会将输入的 UID 发送给 Enka.Network。MCP 默认关闭，首次连接为只读。后续会保留你手动选择的权限。
- [米游社扫码](docs/使用/练度库与背包.md#米游社扫码同步)通过第三方库 genshin.py 连接米游社，凭据只在本次同步期间使用。部分账号在战绩验证时仍可能遇到错误码 10306。可改用公开展柜，或通过 ADB 读取已授权安卓手机上打开的单个角色详情。
- 分享时请导出所需方案。个人资料目录可能包含 UID、练度、历史路径和排轴，勿将整个目录作为示例上传。

## 源码和许可

[从源码构建](docs/开发/构建与复测.md) · [桌面界面](native/) · [安卓触控版](android/) · [方案和计算桥接](core/) · [修改版 gcsim](engine/source/) · [第三方组件](third_party/components.json)

图标与游戏资料归各自权利人所有，参见[安卓图标声明](android/art/notice.txt)。工作台自有代码沿用 [MIT 许可](LICENSE.txt)。修改版 gcsim 及相应衍生部分按 [AGPL-3.0-or-later](engine/LICENSE) 提供，并保留[历史 MIT 声明](engine/LICENSE-MIT)。其他组件见各自许可。发行包中的 `engine/source.zip` 附有引擎源码与构建说明。

本工具由粉丝制作。米哈游及其关联公司未参与制作或发行。游戏名称、角色名称及相关标识归各自权利人所有。模拟结果仅供参考，请以游戏内表现为准。
