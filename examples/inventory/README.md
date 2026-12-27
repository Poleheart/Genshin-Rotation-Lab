# 背包导入样例

全部为离线练习样例，未含玩家 UID、账号令牌、昵称、绝对路径或排轴来源。先新建一个离线档案，每组单独导入。文件夹里的相同装备代表不同工具对同一件装备的记录，不要把整组当作一批不同装备。

| 文件 | 核对目标 | 预期 |
| --- | --- | --- |
| [amenoma.GOOD.json](amenoma.GOOD.json)、[amenoma.genshinart.json](amenoma.genshinart.json)、[amenoma.genmocalc.json](amenoma.genmocalc.json) | Amenoma 公开示例的单件字段复测 | 绝缘之旗印生之花，五星 +20，主生命 4780。生命 11.1%、暴击率 3.9%、暴击伤害 21.0%、攻击力 9.9%。只有 GOOD 记录了装备者和锁定 |
| [amenoma.materials.GOOD.json](amenoma.materials.GOOD.json) | 对照上游独立材料包合成 | 版本 239，5 种材料。大英雄的经验 49 |
| [yas.GOOD.json](yas.GOOD.json)、[yas.mona.json](yas.mona.json) | 按 YAS 导出源码合成，实际扫描文件待验证 | 同一件花，莫娜的 0.039 转成 3.9%，装备者由中文匹配 |
| [kamera.GOOD.json](kamera.GOOD.json) | 按 Inventory Kamera 1.3.17 导出源码合成，实际扫描文件待验证 | 凯亚、精炼 2 的西风剑、6 件圣遗物、4 种材料。其中一个花已装备，一个花闲置。可配合「单人测试」预设试配 |
| [weapons.GOOD.json](weapons.GOOD.json) | 单区合成 | 仅一把武器，其他分区未提供 |
| [optimizer.v3.GOOD.json](optimizer.v3.GOOD.json) | 按 GO v3 字段定义合成，实际扫描文件待验证 | 已激活三条。未激活的充能 6.5% 不进战斗，保留星标 |
| [travelers.GOOD.json](travelers.GOOD.json) | 不同旅行者元素的合成记录 | 两套天赋，共用一把西风剑 |
| [materials.csv](materials.csv) | 工作台补录模板 | 0 表示核实过，空值表示未知，reserved 为预留 |
| [kaeya-budget.csv](kaeya-budget.csv) | 凯亚试配的合成预算 | 接在 kamera.GOOD.json 后导入。摩拉实有 80 万，预留 20 万，可用 60 万。精锻用魔矿预计 200 份不计入现有 50 份 |

上游样本见 [Amenoma 固定版本示例目录](https://github.com/aestilog/Amenoma/tree/4527e706622fa7a14fb03e2c552cb687b89de2a6/AmenomaDevDocs/examples)。随包仅提供用于字段互操作的小型复测输入，不分发扫描器源码或原始完整扫描文件。
