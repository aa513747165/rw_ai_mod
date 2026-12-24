# 当前 MOD（MMT）资源生产链路 与 HSK 对比

- MMT 数据源：`1.7/Defs`（本 MOD）；HSK 数据源：[hsk-resource-production-paths.md](hsk-resource-production-paths.md)（`Hardcore-SK` 分支 `1.7-super-unstable`，提交 `b99b17d2`）。
- 由 `tools/build_mmt_chains_compare.js` 自动生成；MMT 侧使用 MOD 实际中文 label，HSK 侧沿用 MMT 对应物的中文名并附 defName。
- 匹配规则：产出物的 HSK 对应 def 相同，且首选投入/建筑别名一致者优先；`MMT 新增` 表示 HSK 无该资源或对应配方。
- 矿脉说明：原版钢/银/金/玻璃钢矿脉已由 `1.7/Patches/MMT_Patch_VanillaVeins.xml` 改造为 MMT 铁矿/银矿/金矿/钛铁矿（HSK 做法），不再作为 MMT def 出现在下表；零件矿脉照 HSK 保留原版。
- 第 5 节建筑造价的 HSK 侧直接解析 `Hardcore-SK/Mods/Core_SK/Defs/ThingDefs_Buildings`（沿 ParentName 链合并字段），不经 paths 文档。

## 1. 汇总

| 项 | 数量 |
| --- | --- |
| MMT 矿脉 | 12 |
| MMT 配方 | 522 |
| 与 HSK 数值一致 | 122 |
| 与 HSK 有数值差异 | 57 |
| HSK 有对应资源但无对应配方 | 9 |
| MMT 新增（HSK 无对应资源） | 334 |

### 1.1 按家族统计

| 家族 | 配方数 | 一致 | 差异 | 无对应配方 | MMT 新增 |
| --- | --- | --- | --- | --- | --- |
| 高级合金（AdvancedAlloys） | 13 | 13 | 0 | 0 | 0 |
| 农业（Agriculture） | 5 | 5 | 0 | 0 | 0 |
| ApparelEnhance（ApparelEnhance） | 24 | 0 | 0 | 0 | 24 |
| 仿生（Bionics） | 86 | 0 | 0 | 0 | 86 |
| 仿生移除（BionicsRemove） | 30 | 0 | 0 | 0 | 30 |
| 陶瓷（Ceramics） | 4 | 2 | 2 | 0 | 0 |
| 充能护盾（ChargeShield） | 1 | 0 | 0 | 0 | 1 |
| 混凝土（Concrete） | 5 | 4 | 1 | 0 | 0 |
| 药品（Drugs） | 10 | 1 | 5 | 2 | 2 |
| DrugsExt（DrugsExt） | 17 | 0 | 1 | 3 | 13 |
| Dungeon（Dungeon） | 3 | 0 | 0 | 0 | 3 |
| 电动金属（Electric） | 12 | 7 | 5 | 0 | 0 |
| 电动电子（ElectricElectronics） | 3 | 0 | 3 | 0 | 0 |
| 电动石化（ElectricPetrochem） | 5 | 0 | 5 | 0 | 0 |
| 电动木材（ElectricWood） | 5 | 5 | 0 | 0 | 0 |
| 电子（Electronics） | 4 | 0 | 4 | 0 | 0 |
| EnergyCrystal（EnergyCrystal） | 2 | 0 | 0 | 0 | 2 |
| 玻璃（Glass） | 11 | 5 | 6 | 0 | 0 |
| MagicModules（MagicModules） | 11 | 0 | 0 | 0 | 11 |
| 物质（Matter） | 14 | 14 | 0 | 0 | 0 |
| 医药（Medicine） | 11 | 2 | 6 | 0 | 3 |
| 金属（Metal） | 5 | 5 | 0 | 0 | 0 |
| 核能（Nuclear） | 1 | 0 | 0 | 0 | 1 |
| 矿粉（OrePowder） | 5 | 0 | 0 | 0 | 5 |
| 零件（Parts） | 14 | 8 | 6 | 0 | 0 |
| 石化（Petrochem） | 6 | 0 | 5 | 0 | 1 |
| 石化扩展（PetrochemExt） | 11 | 7 | 4 | 0 | 0 |
| 贵金属（Precious） | 2 | 0 | 2 | 0 | 0 |
| 处理机模块（ProcessorModules） | 3 | 0 | 0 | 0 | 3 |
| 灵能护盾（PsychicShield） | 1 | 0 | 0 | 0 | 1 |
| 机器人（Robotics） | 4 | 3 | 1 | 0 | 0 |
| 护盾（Shield） | 1 | 0 | 0 | 0 | 1 |
| ShieldTiers（ShieldTiers） | 3 | 0 | 0 | 0 | 3 |
| 筛网（SieveMeshes） | 3 | 0 | 0 | 0 | 3 |
| 状态备份（StateBackup） | 1 | 0 | 0 | 0 | 1 |
| TeleportModules（TeleportModules） | 1 | 0 | 0 | 0 | 1 |
| 纺织（Textiles） | 13 | 12 | 0 | 0 | 1 |
| 顶级材料（TopMaterials） | 11 | 7 | 0 | 4 | 0 |
| 炮塔弹药（TurretAmmo） | 4 | 0 | 0 | 0 | 4 |
| 炮塔箱（TurretCrates） | 4 | 4 | 0 | 0 | 0 |
| WeaponEnhance（WeaponEnhance） | 47 | 0 | 0 | 0 | 47 |
| 武器部件（WeaponParts） | 14 | 14 | 0 | 0 | 0 |
| 古代武器（Weapons_Archaic） | 10 | 0 | 0 | 0 | 10 |
| 常规武器（Weapons_Conventional） | 58 | 0 | 0 | 0 | 58 |
| 未来武器（Weapons_Futuristic） | 15 | 0 | 0 | 0 | 15 |
| 木材（Wood） | 5 | 4 | 1 | 0 | 0 |
| MMT_Items_NaturalOrgans（MMT_Items_NaturalOrgans） | 4 | 0 | 0 | 0 | 4 |

## 2. 矿脉对比

| MMT 矿脉 | 产出 | MMT 单格产量 | MMT 矿团/散布/耐久 | HSK 对应矿脉 | HSK 单格产量 | HSK 矿团/散布/耐久 | 对比 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 镍矿矿藏(MMT_MineableNickelOre) | 镍矿 | 50 | 5~10 / 0.4 / 10000 | Nickel Ore Deposits(`MineableNickel`) | 50 | 5~10 / 0.4 / 10000 | 产量一致 |
| 钛铁矿(MMT_MineableIlmenite) | 钛铁矿 | 75 | 3~9 / 0.25 / 13000 | Ilmenite Ore Deposits(`MineableTitanium`) | 75 | 3~9 / 0.25 / 13000 | 产量一致 |
| 黑钨矿(MMT_MineableWolframite) | 黑钨矿 | 50 | 3~9 / 0.15 / 20000 | Wolframite Ore Deposits(`MineableTungsten`) | 50 | 3~9 / 0.15 / 20000 | 产量一致 |
| 压实的盐(MMT_MineableSalt) | 盐 | 150 | 5~10 / 1.2 / 900 | Compacted salt(`MineableSalt`) | 150 | 5~10 / 1.2 / 900 | 产量一致 |
| 粘土矿脉(MMT_MineableSoftClay) | 软粘土 | 75 | 8~15 / 0.7 / 1400 | — | — | — | MMT 新增资源 |
| 煤矿(MMT_MineableCoal) | 原煤 | 75 | 11~18 / 1.2 / 1500 | Coal Ore Deposits(`MineableCoal`) | 75 | 11~18 / 1.2 / 1500 | 产量一致 |
| 铜矿(MMT_MineableCopperOre) | 铜矿 | 75 | 15~25 / 1.425 / 1800 | Copper Ore Deposits(`MineableCopper`) | 75 | 15~25 / 0.95 / 1800 | 产量一致 |
| 锡矿(MMT_MineableTinOre) | 锡矿 | 75 | 9~17 / 1.1 / 1300 | Tin Ore Deposits(`MineableTin`) | 75 | 9~17 / 1.1 / 1300 | 产量一致 |
| 铅矾矿脉(MMT_MineableAnglesite) | 铅矾矿 | 75 | 6~13 / 0.8 / 1600 | Anglesite Deposits(`MineableLead`) | 75 | 6~13 / 0.8 / 6000 | 产量一致 |
| 铝土矿脉(MMT_MineableAluminium) | 铝土矿 | 75 | 11~19 / 0.65 / 1600 | Bauxite Ore Deposits(`MineableAluminium`) | 75 | 11~19 / 0.65 / 5500 | 产量一致 |
| 硝石矿脉(MMT_MineableNitre) | 硝石 | 75 | 8~16 / 1.05 / 1800 | Nitre Deposits(`MineableNitre`) | 75 | 8~16 / 1.05 / 1800 | 产量一致 |
| 硫磺矿脉(MMT_MineableSulfur) | 硫磺 | 75 | 10~16 / 0.8 / 1500 | — | — | — | HSK 无矿脉（仅深钻等） |

## 3. 配方对比（按 MMT 家族分组）

### 3.1 高级合金（AdvancedAlloys）

#### 提炼镍合金（15个）（`MMT_SmeltNickelBar`）

- **MMT**：镍矿×15 -> 镍合金×15 @ 电弧炉 ｜ 工作量=1500 ｜ 研究:高级金属精炼(MMT_AdvancedMetalRefining)，技能:Crafting≥13
- **HSK** `ProcessNickelOre`：镍矿(Nickel)×15 -> 镍合金(NickelBar)×15 @ 电弧炉(EAF) ｜ 工作量=1500 ｜ 研究:Metals_C3，技能:Crafting≥13
- **对比**：数值一致

#### 提炼钴合金（15个）（`MMT_ExtractCobalt`）

- **MMT**：镍矿×30 -> 钴合金×15 @ 电弧炉 ｜ 工作量=1300 ｜ 研究:高级金属精炼(MMT_AdvancedMetalRefining)，技能:Crafting≥14
- **HSK** `ProcessCobalt`：镍矿(Nickel)×30 -> 钴合金(Cobalt)×15 @ 电弧炉(EAF) ｜ 工作量=1300 ｜ 研究:Metals_C3，技能:Crafting≥14
- **对比**：数值一致

#### 提炼铬合金（10个）（`MMT_ExtractChromium`）

- **MMT**：铁矿石×25 -> 铬合金×10 @ 电弧炉 ｜ 工作量=1200 ｜ 研究:高级金属精炼(MMT_AdvancedMetalRefining)，技能:Crafting≥11
- **HSK** `ProcessForChromium`：铁矿石(Iron)×25 -> 铬合金(Chromium)×10 @ 电弧炉(EAF) ｜ 工作量=1200 ｜ 研究:Metals_C3，技能:Crafting≥11
- **对比**：数值一致

#### 提炼钨合金（15个）（`MMT_SmeltTungsten`）

- **MMT**：黑钨矿×15 -> 钨合金×15 @ 电弧炉 ｜ 工作量=3000 ｜ 研究:高级合金(MMT_AdvancedAlloys)，技能:Crafting≥17
- **HSK** `ProcessTungsten`：黑钨矿(Wolframite)×15 -> 钨合金(Tungsten)×15 @ 电弧炉(EAF) ｜ 工作量=3000 ｜ 研究:Metals_D1，技能:Crafting≥17
- **对比**：数值一致

#### 提炼钛合金（15个）（`MMT_SmeltTitanium`）

- **MMT**：钛铁矿×15 -> 钛合金×15 @ 电弧炉 ｜ 工作量=3300 ｜ 研究:高级合金(MMT_AdvancedAlloys)，技能:Crafting≥16
- **HSK** `ProcessTitanium`：钛铁矿(Ilmenite)×15 -> 钛合金(Titanium)×15 @ 电弧炉(EAF) ｜ 工作量=3300 ｜ 研究:Metals_D1，技能:Crafting≥16
- **对比**：数值一致

#### 冶炼司太立合金（20个）（`MMT_MakeStellite`）

- **MMT**：钴合金×5 + 铬合金×13 + 钨合金×2 -> 司太立合金（钨铬钴合金）×20 @ 电弧炉 ｜ 工作量=2100 ｜ 研究:高级合金(MMT_AdvancedAlloys)，技能:Crafting≥17
- **HSK** `MakeStelliteAlloy`：钴合金(Cobalt)×5 + 铬合金(Chromium)×13 + 钨合金(Tungsten)×2 -> 司太立合金（钨铬钴合金）(StelliteAlloy)×20 @ 电弧炉(EAF) ｜ 工作量=2100 ｜ 研究:Metals_D1，技能:Crafting≥17
- **对比**：数值一致

#### 冶炼镍钛合金（15个）（`MMT_MakeNitinol`）

- **MMT**：钛合金×4 + 镍合金×11 -> 镍钛合金×15 @ 电弧炉 ｜ 工作量=2600 ｜ 研究:高级合金(MMT_AdvancedAlloys)，技能:Crafting≥16
- **HSK** `MakeNitinolAlloy`：钛合金(Titanium)×4 + 镍合金(NickelBar)×11 -> 镍钛合金(NitinolAlloy)×15 @ 电弧炉(EAF) ｜ 工作量=2600 ｜ 研究:Metals_D1，技能:Crafting≥16
- **对比**：数值一致

#### 冶炼钨钴合金（10个）（`MMT_MakePobedite`）

- **MMT**：钨合金×3 + 碳纤维锭×3 + 钴合金×3 -> 钨钴合金×10 @ 电弧炉 ｜ 工作量=2700 ｜ 研究:高级合金(MMT_AdvancedAlloys)，技能:Crafting≥18
- **HSK** `MakePobediteAlloy`：钨合金(Tungsten)×3 + 碳纤维锭(CarbonAlloy)×3 + 钴合金(Cobalt)×3 -> 钨钴合金(PobediteAlloy)×10 @ 电弧炉(EAF) ｜ 工作量=2700 ｜ 研究:Metals_D1，技能:Crafting≥18
- **对比**：数值一致

#### 冶炼钛铁合金（15个）（`MMT_MakeFerrotitanium`）

- **MMT**：钛合金×5 + 钢(Steel)×12 + 碳纤维锭×3 -> 铁钛合金(Plasteel)×15 @ 电弧炉 ｜ 工作量=2400 ｜ 研究:高级合金(MMT_AdvancedAlloys)，技能:Crafting≥15
- **HSK** `MakeFerrotitaniumAlloy`：钛合金(Titanium)×5 + 钢(Steel)×12 + 碳纤维锭(CarbonAlloy)×3 -> 铁钛合金(Plasteel)×15 @ 电弧炉(EAF) ｜ 工作量=2400 ｜ 研究:Metals_D1，技能:Crafting≥15
- **对比**：数值一致

#### 冶炼梅尔基奥合金（30个）（`MMT_MakeCupronickelAlloy`）

- **MMT**：铜×24 + 镍合金×6 -> 梅尔基奥合金×30 @ 电弧炉 ｜ 工作量=1600 ｜ 研究:高级金属精炼(MMT_AdvancedMetalRefining)，技能:Crafting≥12
- **HSK** `MakeCupronickelAlloy`：铜(CopperBar)×24 + 镍合金(NickelBar)×6 -> 梅尔基奥合金(CupronickelAlloy)×30 @ 电弧炉(EAF) ｜ 工作量=1600 ｜ 研究:Metals_C2，技能:Crafting≥12
- **对比**：数值一致

#### 冶炼贫铀合金（10个）（`MMT_MakeDepletedUranium`）

- **MMT**：Uranium×10 -> 贫铀合金×10 @ 电弧炉 ｜ 工作量=1700 ｜ 研究:高级合金(MMT_AdvancedAlloys)，技能:Crafting≥11
- **HSK** `MakeDepletedUraniumAlloy`：Uranium×10 -> 贫铀合金(DepletedUranium)×10 @ 电弧炉(EAF) ｜ 工作量=1700 ｜ 研究:Metals_C3，技能:Crafting≥11
- **对比**：数值一致

#### 冶炼斯坦合金（20个）（`MMT_MakeSteelBar`）

- **MMT**：钢(Steel)×15 + 镍合金×5 -> 斯坦合金×20 @ 电弧炉 ｜ 工作量=1800 ｜ 研究:高级合金(MMT_AdvancedAlloys)，技能:Crafting≥11
- **HSK** `MakeFerronickelAlloy`：钢(Steel)×15 + 镍合金(NickelBar)×5 -> 斯坦合金(SteelBar)×20 @ 电弧炉(EAF) ｜ 工作量=1800 ｜ 研究:Metals_C3，技能:Crafting≥11
- **对比**：数值一致

#### 冶炼亚力可合金（20个）（`MMT_MakeAlnicoAlloy`）

- **MMT**：钢(Steel)×8 + 铝合金×3 + 钴合金×3 + 镍合金×6 -> 亚力可合金×20 @ 电弧炉 ｜ 工作量=1650 ｜ 研究:高级合金(MMT_AdvancedAlloys)，技能:Crafting≥13
- **HSK** `MakeAlnicoAlloy`：钢(Steel)×8 + 铝合金(AluminiumBar)×3 + 钴合金(Cobalt)×3 + 镍合金(NickelBar)×6 -> 亚力可合金(AlnicoAlloy)×20 @ 电弧炉(EAF) ｜ 工作量=1650 ｜ 研究:Metals_C3，技能:Crafting≥13
- **对比**：数值一致

### 3.2 农业（Agriculture）

#### 制作堆肥（`MMT_MakeCompost`）

- **MMT**：[MeatRaw] 或 [AnimalProductRaw]×25 + Hay 或 灰烬 或 [PlantFoodRaw]×5 -> 堆肥料×5 @ — ｜ 工作量=625 ｜ 研究:农业 I(MMT_AgricultureBasic)
- **HSK** `MakeCompost`：RottedMeat 或 [MeatRaw] 或 [AnimalProductRaw] 或 [Waste]×25 + Hay 或 RottedMush 或 灰烬(Ash) 或 [PlantFoodRaw]×5 -> 堆肥料(Compost)×5 @ ButcherSpot, TableButcher, TableKitchen ｜ 工作量=625 ｜ 研究:SewageSludgeComposting
- **对比**：数值一致

#### 制作肥料（`MMT_MakeFertilizer`）

- **MMT**：堆肥料×10 -> 肥料×10 @ — ｜ 工作量=10000 ｜ 研究:农业 I(MMT_AgricultureBasic)
- **HSK** `MakeFertilizer`：堆肥料(Compost)×10 -> 肥料(Fertilizer)×10 ｜ 工作量=10000
- **对比**：数值一致

#### 拌制土堆（`MMT_MakeDirt`）

- **MMT**：沙×2 + 肥料×1 -> 土堆×3 @ — ｜ 工作量=300 ｜ 研究:农业 I(MMT_AgricultureBasic)
- **HSK** `make_dirt`：沙(SandResource)×2 + 肥料(Fertilizer)×1 -> 土堆(Dirt)×3 @ ButcherSpot ｜ 工作量=300 ｜ 研究:Craft_0
- **对比**：数值一致

#### 拌制土堆（`MMT_MakeDirt_Hand`）

- **MMT**：沙×20 + 肥料×10 -> 土堆×30 @ 手动混凝土搅拌器 ｜ 工作量=3000 ｜ 研究:混凝土技术(MMT_ConcreteBasic)
- **HSK** `make_dirt_hand`：沙(SandResource)×20 + 肥料(Fertilizer)×10 -> 土堆(Dirt)×30 @ 手动混凝土搅拌器(ConcreteMixer) ｜ 工作量=3000 ｜ 研究:Concrete_C1
- **对比**：数值一致

#### 挖掘盐（`MMT_MineSalt`）

- **MMT**：— -> 盐×5 @ 挖盐点 ｜ 工作量=1800
- **HSK** `VG_Minesalt`：— -> 盐(Salt)×5 @ VG_SaltMine ｜ 工作量=1800
- **对比**：数值一致

### 3.3 ApparelEnhance（ApparelEnhance）

#### 制作强固模块（`MMT_MakeApparelModFortify`）

- **MMT**：淬火油×2 + 能量结晶×3 -> 强固模块×1 @ 装备强化台 ｜ 工作量=2400 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作御刃模块（`MMT_MakeApparelModBladeWard`）

- **MMT**：淬火油×2 + 能量结晶×3 -> 御刃模块×1 @ 装备强化台 ｜ 工作量=2400 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作壁垒模块（`MMT_MakeApparelModBulwark`）

- **MMT**：淬火油×2 + 能量结晶×3 -> 壁垒模块×1 @ 装备强化台 ｜ 工作量=2400 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作保暖模块（`MMT_MakeApparelModWarmth`）

- **MMT**：淬火油×2 + 能量结晶×3 -> 保暖模块×1 @ 装备强化台 ｜ 工作量=2400 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作隔温模块（`MMT_MakeApparelModCooling`）

- **MMT**：淬火油×2 + 能量结晶×3 -> 隔温模块×1 @ 装备强化台 ｜ 工作量=2400 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作御热模块（`MMT_MakeApparelModHeatWard`）

- **MMT**：淬火油×3 + 钛合金×8 -> 御热模块×1 @ 装备强化台 ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作吸收模块（`MMT_MakeApparelModAbsorb`）

- **MMT**：淬火油×3 + 钛合金×8 -> 吸收模块×1 @ 装备强化台 ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作灵巧模块（`MMT_MakeApparelModEvasion`）

- **MMT**：淬火油×3 + 钛合金×8 -> 灵巧模块×1 @ 装备强化台 ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作疾行模块（`MMT_MakeApparelModSwift`）

- **MMT**：淬火油×3 + 钛合金×8 -> 疾行模块×1 @ 装备强化台 ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作负重模块（`MMT_MakeApparelModPorter`）

- **MMT**：淬火油×3 + 钛合金×8 -> 负重模块×1 @ 装备强化台 ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作复苏模块（`MMT_MakeApparelModRecovery`）

- **MMT**：淬火油×4 + 远古合金×10 -> 复苏模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作法拉第模块（`MMT_MakeApparelModEmpShield`）

- **MMT**：淬火油×4 + 远古合金×10 -> 法拉第模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作勤勉模块（`MMT_MakeApparelModDiligent`）

- **MMT**：淬火油×4 + 远古合金×10 -> 勤勉模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作荆棘模块（`MMT_MakeApparelModThorns`）

- **MMT**：淬火油×4 + 远古合金×10 -> 荆棘模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作放电模块（`MMT_MakeApparelModDischarge`）

- **MMT**：淬火油×4 + 远古合金×10 -> 放电模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作神佑模块（`MMT_MakeApparelModAegis`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 神佑模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作轻羽模块（`MMT_MakeApparelModFeather`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 轻羽模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作毒雾模块（`MMT_MakeApparelModToxicCloud`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 毒雾模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作镇痛模块（`MMT_MakeApparelModNumbing`）

- **MMT**：淬火油×3 + 钛合金×8 -> 镇痛模块×1 @ 装备强化台 ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作稳手模块（`MMT_MakeApparelModSteady`）

- **MMT**：淬火油×3 + 钛合金×8 -> 稳手模块×1 @ 装备强化台 ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作硬撑模块（`MMT_MakeApparelModGrit`）

- **MMT**：淬火油×3 + 钛合金×8 -> 硬撑模块×1 @ 装备强化台 ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作免疫模块（`MMT_MakeApparelModImmunity`）

- **MMT**：淬火油×3 + 钛合金×8 -> 免疫模块×1 @ 装备强化台 ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作灵壁模块（`MMT_MakeApparelModMindWard`）

- **MMT**：淬火油×4 + 远古合金×10 -> 灵壁模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作再生模块（`MMT_MakeApparelModRegen`）

- **MMT**：淬火油×4 + 远古合金×10 -> 再生模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

### 3.4 仿生（Bionics）

#### 制造人造骨骼（`MMT_MakeArtificialBone`）

- **MMT**：生物质×5 + 高级零部件×4 + 石蜡×2 + 塑料×10 -> 人造骨头×1 @ 人造器官组装台 ｜ 工作量=200 ｜ 研究:义肢制造 VI(MMT_Prosthesis_D3)，技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制造人造骨骼（x4）（`MMT_MakeArtificialBoneBulk`）

- **MMT**：生物质×20 + 高级零部件×16 + 石蜡×8 + 塑料×40 -> 人造骨头×4 @ 人造器官组装台 ｜ 工作量=720 ｜ 研究:义肢制造 VI(MMT_Prosthesis_D3)，技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 安装眼罩（`MMT_InstallEyePatch`）

- **MMT**：[Medicine]×1 + 眼罩×1 -> — @ — ｜ 工作量=950
- **HSK**：无对应资源（MMT 新增）

#### 安装钩手（`MMT_InstallHookHand`）

- **MMT**：[Medicine]×1 + 钩手×1 -> — @ — ｜ 工作量=950 ｜ 研究:Prosthetics(Prosthetics)，技能:Medicine≥1
- **HSK**：无对应资源（MMT 新增）

#### 安装玻璃眼（`MMT_InstallGlassEye`）

- **MMT**：[Medicine]×1 + 玻璃眼×1 -> — @ — ｜ 工作量=2200 ｜ 研究:Prosthetics(Prosthetics)，技能:Medicine≥2
- **HSK**：无对应资源（MMT 新增）

#### 安装人造鼻（`MMT_InstallArtificialNose`）

- **MMT**：[Medicine]×1 + 人造鼻×1 -> — @ — ｜ 工作量=2100 ｜ 研究:义肢安装 III(MMT_ProsthesisInstall_C2)，技能:Medicine≥4
- **HSK**：无对应资源（MMT 新增）

#### 安装简易的假手（`MMT_InstallSimpleProstheticHand`）

- **MMT**：[Medicine]×1 + 简易的假手×1 -> — @ — ｜ 工作量=2400 ｜ 研究:义肢安装 III(MMT_ProsthesisInstall_C2)，技能:Medicine≥3
- **HSK**：无对应资源（MMT 新增）

#### 安装简易的假足（`MMT_InstallSimpleProstheticFoot`）

- **MMT**：[Medicine]×1 + 简易的假足×1 -> — @ — ｜ 工作量=2400 ｜ 研究:义肢安装 III(MMT_ProsthesisInstall_C2)，技能:Medicine≥3
- **HSK**：无对应资源（MMT 新增）

#### 安装人造骨盆（`MMT_InstallArtificialPelvis`）

- **MMT**：[Medicine]×1 + 人造骨盆×1 -> — @ — ｜ 工作量=2600 ｜ 研究:义肢安装 III(MMT_ProsthesisInstall_C2)，技能:Medicine≥5
- **HSK**：无对应资源（MMT 新增）

#### 安装仿生手（`MMT_InstallBionicHand`）

- **MMT**：[Medicine]×1 + 仿生手×1 -> — @ — ｜ 工作量=3300 ｜ 研究:义肢安装 VII(MMT_ProsthesisInstall_D3)，技能:Medicine≥11
- **HSK**：无对应资源（MMT 新增）

#### 安装仿生足（`MMT_InstallBionicFoot`）

- **MMT**：[Medicine]×1 + 仿生足×1 -> — @ — ｜ 工作量=3000 ｜ 研究:义肢安装 VII(MMT_ProsthesisInstall_D3)，技能:Medicine≥12
- **HSK**：无对应资源（MMT 新增）

#### 安装仿生脖颈（`MMT_InstallBionicNeck`）

- **MMT**：[Medicine]×1 + 仿生脖颈×1 -> — @ — ｜ 工作量=3600 ｜ 研究:义肢安装 VII(MMT_ProsthesisInstall_D3)，技能:Medicine≥12
- **HSK**：无对应资源（MMT 新增）

#### 安装脑激励器（`MMT_InstallBrainStimulator`）

- **MMT**：[Medicine]×1 + 脑激励器×1 -> — @ — ｜ 工作量=3600 ｜ 研究:义肢安装 VIII(MMT_ProsthesisInstall_D4)，技能:Medicine≥6
- **HSK**：无对应资源（MMT 新增）

#### 安装AI芯片（`MMT_InstallAIChip`）

- **MMT**：[Medicine]×1 + AI芯片×1 -> — @ — ｜ 工作量=4600 ｜ 研究:义肢安装 VIII(MMT_ProsthesisInstall_D4)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

#### 安装合成肺（`MMT_InstallBionicLung`）

- **MMT**：[Medicine]×1 + 合成肺×1 -> — @ — ｜ 工作量=3200 ｜ 研究:义肢安装 VI(MMT_ProsthesisInstall_D2)，技能:Medicine≥13
- **HSK**：无对应资源（MMT 新增）

#### 安装合成肝（`MMT_InstallBionicLiver`）

- **MMT**：[Medicine]×1 + 合成肝×1 -> — @ — ｜ 工作量=3200 ｜ 研究:义肢安装 VI(MMT_ProsthesisInstall_D2)，技能:Medicine≥13
- **HSK**：无对应资源（MMT 新增）

#### 安装合成肾（`MMT_InstallBionicKidney`）

- **MMT**：[Medicine]×1 + 合成肾×1 -> — @ — ｜ 工作量=3200 ｜ 研究:义肢安装 VI(MMT_ProsthesisInstall_D2)，技能:Medicine≥13
- **HSK**：无对应资源（MMT 新增）

#### 安装肌肉刺激器（`MMT_InstallMuscleStimulatorArms`）

- **MMT**：[Medicine]×1 + 肌肉刺激器×1 -> — @ — ｜ 工作量=1500 ｜ 研究:义肢安装 VI(MMT_ProsthesisInstall_D2)，技能:Medicine≥13
- **HSK**：无对应资源（MMT 新增）

#### 安装肌肉刺激器（`MMT_InstallMuscleStimulatorLegs`）

- **MMT**：[Medicine]×1 + 肌肉刺激器×1 -> — @ — ｜ 工作量=1500 ｜ 研究:义肢安装 VI(MMT_ProsthesisInstall_D2)，技能:Medicine≥13
- **HSK**：无对应资源（MMT 新增）

#### 安装医疗肋骨（`MMT_InstallMedicalRib`）

- **MMT**：[Medicine]×1 + 医疗肋骨×1 -> — @ — ｜ 工作量=1700 ｜ 研究:义肢安装 V(MMT_ProsthesisInstall_D1)
- **HSK**：无对应资源（MMT 新增）

#### 安装迷幻肋骨（`MMT_InstallDruggedRib`）

- **MMT**：[Medicine]×1 + 迷幻肋骨×1 -> — @ — ｜ 工作量=1700 ｜ 研究:义肢安装 V(MMT_ProsthesisInstall_D1)
- **HSK**：无对应资源（MMT 新增）

#### 安装肾上腺素肋骨（`MMT_InstallAdrenalineRib`）

- **MMT**：[Medicine]×1 + 肾上腺素肋骨×1 -> — @ — ｜ 工作量=1700 ｜ 研究:义肢安装 V(MMT_ProsthesisInstall_D1)
- **HSK**：无对应资源（MMT 新增）

#### 安装止痛肋骨（`MMT_InstallPainkillerRib`）

- **MMT**：[Medicine]×1 + 止痛肋骨×1 -> — @ — ｜ 工作量=1700 ｜ 研究:义肢安装 V(MMT_ProsthesisInstall_D1)
- **HSK**：无对应资源（MMT 新增）

#### 安装加热肋骨（`MMT_InstallHeaterRib`）

- **MMT**：[Medicine]×1 + 加热肋骨×1 -> — @ — ｜ 工作量=1700 ｜ 研究:义肢安装 V(MMT_ProsthesisInstall_D1)
- **HSK**：无对应资源（MMT 新增）

#### 安装冷却肋骨（`MMT_InstallCoolerRib`）

- **MMT**：[Medicine]×1 + 冷却肋骨×1 -> — @ — ｜ 工作量=1700 ｜ 研究:义肢安装 V(MMT_ProsthesisInstall_D1)
- **HSK**：无对应资源（MMT 新增）

#### 安装止血肋骨（`MMT_InstallCoagulatorRib`）

- **MMT**：[Medicine]×1 + 止血肋骨×1 -> — @ — ｜ 工作量=1700 ｜ 研究:义肢安装 V(MMT_ProsthesisInstall_D1)
- **HSK**：无对应资源（MMT 新增）

#### 安装神经机械仿生耳（`MMT_InstallGTEar`）

- **MMT**：[Medicine]×1 + 神经机械仿生耳×1 -> — @ — ｜ 工作量=2700 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥16
- **HSK**：无对应资源（MMT 新增）

#### 安装神经机械心（`MMT_InstallGTHeart`）

- **MMT**：[Medicine]×1 + 神经机械心×1 -> — @ — ｜ 工作量=4200 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥19
- **HSK**：无对应资源（MMT 新增）

#### 安装神经机械肺（`MMT_InstallGTLung`）

- **MMT**：[Medicine]×1 + 神经机械肺×1 -> — @ — ｜ 工作量=3800 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥17
- **HSK**：无对应资源（MMT 新增）

#### 安装神经机械肾（`MMT_InstallGTKidney`）

- **MMT**：[Medicine]×1 + 神经机械肾×1 -> — @ — ｜ 工作量=3800 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥17
- **HSK**：无对应资源（MMT 新增）

#### 安装神经机械肝（`MMT_InstallGTLiver`）

- **MMT**：[Medicine]×1 + 神经机械肝×1 -> — @ — ｜ 工作量=3800 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥17
- **HSK**：无对应资源（MMT 新增）

#### 安装神经机械胃（`MMT_InstallGTStomach`）

- **MMT**：[Medicine]×1 + 神经机械胃×1 -> — @ — ｜ 工作量=3800 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥17
- **HSK**：无对应资源（MMT 新增）

#### 安装神经机械仿生手（`MMT_InstallGTHand`）

- **MMT**：[Medicine]×1 + 神经机械仿生手×1 -> — @ — ｜ 工作量=3500 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥16
- **HSK**：无对应资源（MMT 新增）

#### 安装神经机械仿生足（`MMT_InstallGTFoot`）

- **MMT**：[Medicine]×1 + 神经机械仿生足×1 -> — @ — ｜ 工作量=3500 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥16
- **HSK**：无对应资源（MMT 新增）

#### 安装神经机械颌（`MMT_InstallGTDentures`）

- **MMT**：[Medicine]×1 + 神经机械颌×1 -> — @ — ｜ 工作量=3400 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥16
- **HSK**：无对应资源（MMT 新增）

#### 安装神经机械仿生脊柱（`MMT_InstallGTSpine`）

- **MMT**：[Medicine]×1 + 神经机械仿生脊柱×1 -> — @ — ｜ 工作量=4800 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥19
- **HSK**：无对应资源（MMT 新增）

#### 神经机械仿生脖颈（`MMT_InstallGTNeck`）

- **MMT**：[Medicine]×1 + 神经机械仿生脖颈×1 -> — @ — ｜ 工作量=4100 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥17
- **HSK**：无对应资源（MMT 新增）

#### 安装外骨骼（`MMT_InstallExoskeletonSuit`）

- **MMT**：[Medicine]×1 + 外骨骼×1 -> — @ — ｜ 工作量=2500 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥18
- **HSK**：无对应资源（MMT 新增）

#### 安装防护性外骨骼（`MMT_InstallProtectiveExoskeleton`）

- **MMT**：[Medicine]×1 + 防护性外骨骼×1 -> — @ — ｜ 工作量=3500 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

#### 安装战术角膜植入物（`MMT_InstallTacticalCorneaImplant`）

- **MMT**：[Medicine]×1 + 战术角膜植入体×1 -> — @ — ｜ 工作量=2500 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥8
- **HSK**：无对应资源（MMT 新增）

#### 安装辅助AI（建造）（`MMT_InstallConstructorCore`）

- **MMT**：[Medicine]×1 + 辅助AI（建造）×1 -> — @ — ｜ 工作量=2500 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥8
- **HSK**：无对应资源（MMT 新增）

#### 安装辅助AI（种植）（`MMT_InstallFarmerCore`）

- **MMT**：[Medicine]×1 + 辅助AI（农业）×1 -> — @ — ｜ 工作量=2500 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥8
- **HSK**：无对应资源（MMT 新增）

#### 安装辅助AI（采矿）（`MMT_InstallMinerCore`）

- **MMT**：[Medicine]×1 + 辅助AI（采矿）×1 -> — @ — ｜ 工作量=2500 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥8
- **HSK**：无对应资源（MMT 新增）

#### 安装辅助AI（医疗）（`MMT_InstallDoctorCore`）

- **MMT**：[Medicine]×1 + 辅助AI（医疗）×1 -> — @ — ｜ 工作量=2500 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥8
- **HSK**：无对应资源（MMT 新增）

#### 安装辅助AI（社交）（`MMT_InstallDiplomatCore`）

- **MMT**：[Medicine]×1 + 辅助AI（外交）×1 -> — @ — ｜ 工作量=2500 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥8
- **HSK**：无对应资源（MMT 新增）

#### 安装辅助AI（射击）（`MMT_InstallAuxiliaryAI_Sharpshooter`）

- **MMT**：[Medicine]×1 + 辅助AI（射击）×1 -> — @ — ｜ 工作量=2500 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥8
- **HSK**：无对应资源（MMT 新增）

#### 安装辅助AI（作战）（`MMT_InstallAuxiliaryAI_Commando`）

- **MMT**：[Medicine]×1 + 辅助AI（作战）×1 -> — @ — ｜ 工作量=2500 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥8
- **HSK**：无对应资源（MMT 新增）

#### 安装辅助AI（格斗）（`MMT_InstallAuxiliaryAI_Brawler`）

- **MMT**：[Medicine]×1 + 辅助AI（格斗）×1 -> — @ — ｜ 工作量=2500 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥8
- **HSK**：无对应资源（MMT 新增）

#### 安装血泵（`MMT_InstallLifeSupportHeart`）

- **MMT**：[Medicine]×1 + 生命维持系统×1 -> — @ — ｜ 工作量=3600 ｜ 研究:义肢安装 II(MMT_ProsthesisInstall_C1)，技能:Medicine≥5
- **HSK**：无对应资源（MMT 新增）

#### 安装呼吸机（`MMT_InstallLifeSupportLung`）

- **MMT**：[Medicine]×1 + 生命维持系统×1 -> — @ — ｜ 工作量=3600 ｜ 研究:义肢安装 II(MMT_ProsthesisInstall_C1)，技能:Medicine≥5
- **HSK**：无对应资源（MMT 新增）

#### 安装尿液过滤器（`MMT_InstallLifeSupportKidney`）

- **MMT**：[Medicine]×1 + 生命维持系统×1 -> — @ — ｜ 工作量=3600 ｜ 研究:义肢安装 II(MMT_ProsthesisInstall_C1)，技能:Medicine≥5
- **HSK**：无对应资源（MMT 新增）

#### 安装血液过滤器（`MMT_InstallLifeSupportLiver`）

- **MMT**：[Medicine]×1 + 生命维持系统×1 -> — @ — ｜ 工作量=3400 ｜ 研究:义肢安装 II(MMT_ProsthesisInstall_C1)，技能:Medicine≥5
- **HSK**：无对应资源（MMT 新增）

#### 安装喂食管（`MMT_InstallLifeSupportStomach`）

- **MMT**：[Medicine]×1 + 生命维持系统×1 -> — @ — ｜ 工作量=3600 ｜ 研究:义肢安装 II(MMT_ProsthesisInstall_C1)，技能:Medicine≥5
- **HSK**：无对应资源（MMT 新增）

#### 安装年龄加速器（`MMT_InstallSenexium`）

- **MMT**：[Medicine]×1 + 年龄加速器×1 -> — @ — ｜ 工作量=2500 ｜ 研究:义肢安装 VI(MMT_ProsthesisInstall_D2)，技能:Medicine≥14
- **HSK**：无对应资源（MMT 新增）

#### 优化自然身体部件（`MMT_OrganicOptimizing`）

- **MMT**：[Medicine]×1 + 机体优化纳米机器人×1 -> — @ — ｜ 工作量=3000 ｜ 技能:Medicine≥7
- **HSK**：无对应资源（MMT 新增）

#### 安装机械眼（`MMT_InstallCONN_IndependentEye`）

- **MMT**：[Medicine]×1 + 机械眼×1 -> — @ — ｜ 工作量=3500 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

#### 安装能量连接（`MMT_InstallCONN_EnergyLink`）

- **MMT**：[Medicine]×3 + 能量连接×1 -> — @ — ｜ 工作量=10000 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

#### 安装外刃（`MMT_InstallCONN_OuterBlade`）

- **MMT**：[Medicine]×2 + 外刃×1 -> — @ — ｜ 工作量=6000 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

#### 安装动力臂（`MMT_InstallCONN_PowerArms`）

- **MMT**：[Medicine]×2 + 动力臂×1 -> — @ — ｜ 工作量=3500 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥14
- **HSK**：无对应资源（MMT 新增）

#### 安装暗影行者（`MMT_InstallCONN_Shadowrunner`）

- **MMT**：[Medicine]×2 + 暗影行者×1 -> — @ — ｜ 工作量=6500 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

#### 安装外骨骼装甲（`MMT_InstallCONN_ExoskeletonArmor`）

- **MMT**：[Medicine]×4 + 外骨骼装甲×1 -> — @ — ｜ 工作量=12000 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

#### 安装皮肤装甲板（`MMT_InstallCONN_Dermalplating`）

- **MMT**：[Medicine]×3 + 皮肤装甲板×1 -> — @ — ｜ 工作量=9000 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

#### 安装狮心（`MMT_InstallCONN_Lionheart`）

- **MMT**：[Medicine]×3 + 狮心×1 -> — @ — ｜ 工作量=4000 ｜ 研究:义肢安装 VI(MMT_ProsthesisInstall_D2)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

#### 安装变焦眼（`MMT_InstallCONN_Zoom`）

- **MMT**：[Medicine]×1 + 变焦眼×1 -> — @ — ｜ 工作量=6000 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥14
- **HSK**：无对应资源（MMT 新增）

#### 安装能量拳（`MMT_InstallCONN_EnergyFist`）

- **MMT**：[Medicine]×2 + 能量拳×1 -> — @ — ｜ 工作量=5000 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

#### 安装弹性跟腱（`MMT_InstallCONN_ElasticAchilles`）

- **MMT**：[Medicine]×2 + 弹性跟腱×1 -> — @ — ｜ 工作量=6000 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥16
- **HSK**：无对应资源（MMT 新增）

#### 安装独眼巨人目镜（`MMT_InstallCONN_CyclopsVisor`）

- **MMT**：[Medicine]×1 + 独眼巨人目镜×1 -> — @ — ｜ 工作量=8500 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥14
- **HSK**：无对应资源（MMT 新增）

#### 安装激光侦测器（`MMT_InstallCONN_LaserDetection`）

- **MMT**：[Medicine]×2 + 激光侦测器×1 -> — @ — ｜ 工作量=4200 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥12
- **HSK**：无对应资源（MMT 新增）

#### 安装传感耳侧（`MMT_InstallCONN_SensoricEarside`）

- **MMT**：[Medicine]×2 + 传感耳侧×1 -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥11
- **HSK**：无对应资源（MMT 新增）

#### 安装狂战士芯片（`MMT_InstallCONN_BerserkerChip`）

- **MMT**：[Medicine]×3 + 狂战士芯片×1 -> — @ — ｜ 工作量=5000 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥16
- **HSK**：无对应资源（MMT 新增）

#### 安装心灵扭曲（`MMT_InstallCONN_Mindtwist`）

- **MMT**：[Medicine]×2 + 心灵扭曲×1 -> — @ — ｜ 工作量=9000 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥16
- **HSK**：无对应资源（MMT 新增）

#### 安装缪斯芯片（`MMT_InstallCONN_MuseChip`）

- **MMT**：[Medicine]×2 + 缪斯芯片×1 -> — @ — ｜ 工作量=8000 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥14
- **HSK**：无对应资源（MMT 新增）

#### 安装神经增强器（`MMT_InstallCONN_NeuroEnhancer`）

- **MMT**：[Medicine]×3 + 神经增强器×1 -> — @ — ｜ 工作量=8000 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥17
- **HSK**：无对应资源（MMT 新增）

#### 安装战斗AI（`MMT_InstallCONN_CombatAI`）

- **MMT**：[Medicine]×3 + 战斗AI×1 -> — @ — ｜ 工作量=5000 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥17
- **HSK**：无对应资源（MMT 新增）

#### 安装高能肺（`MMT_InstallCONN_EnergeticLung`）

- **MMT**：[Medicine]×2 + 高能肺×1 -> — @ — ｜ 工作量=9500 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

#### 安装高能肾（`MMT_InstallCONN_EnergeticKidney`）

- **MMT**：[Medicine]×2 + 高能肾×1 -> — @ — ｜ 工作量=9500 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

#### 安装能量核心（`MMT_InstallCONN_EnergyCore`）

- **MMT**：[Medicine]×3 + 能量核心×1 -> — @ — ｜ 工作量=5000 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

#### 安装自主病毒杀手（`MMT_InstallCONN_AutonomicViruskiller`）

- **MMT**：[Medicine]×2 + 自主病毒杀手×1 -> — @ — ｜ 工作量=2000 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

#### 安装奥鲁姆（`MMT_InstallCONN_Aurum`）

- **MMT**：[Medicine]×1 + 奥鲁姆×1 -> — @ — ｜ 工作量=6000 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

#### 安装黑珍珠（`MMT_InstallCONN_BlackPearl`）

- **MMT**：[Medicine]×1 + 黑珍珠×1 -> — @ — ｜ 工作量=6000 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥10
- **HSK**：无对应资源（MMT 新增）

#### 安装悬浮脚（`MMT_InstallCONN_HoverFeet`）

- **MMT**：[Medicine]×1 + 悬浮脚×1 -> — @ — ｜ 工作量=8500 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥14
- **HSK**：无对应资源（MMT 新增）

#### 安装绿拇指（`MMT_InstallCONN_Greenthumb`）

- **MMT**：[Medicine]×2 + 绿拇指×1 -> — @ — ｜ 工作量=4500 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥12
- **HSK**：无对应资源（MMT 新增）

#### 安装压缩颚（`MMT_InstallCONN_CompressionJaw`）

- **MMT**：[Medicine]×2 + 压缩颚×1 -> — @ — ｜ 工作量=5000 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥10
- **HSK**：无对应资源（MMT 新增）

#### 安装压缩胃（`MMT_InstallCONN_CompressionStomach`）

- **MMT**：[Medicine]×2 + 压缩胃×1 -> — @ — ｜ 工作量=6000 ｜ 研究:义肢安装 X(MMT_ProsthesisInstall_E2)，技能:Medicine≥10
- **HSK**：无对应资源（MMT 新增）

#### 安装手电（`MMT_InstallCONN_FlashLight`）

- **MMT**：[Medicine]×2 + 手电×1 -> — @ — ｜ 工作量=2000 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥10
- **HSK**：无对应资源（MMT 新增）

#### 安装肌肉线（`MMT_InstallCONN_Musclewire`）

- **MMT**：[Medicine]×1 + 肌肉线×1 -> — @ — ｜ 工作量=7500 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)，技能:Medicine≥13
- **HSK**：无对应资源（MMT 新增）

### 3.5 仿生移除（BionicsRemove）

#### 移除脑激励器（`MMT_RemoveBrainStimulator`）

- **MMT**：— -> — @ — ｜ 工作量=3700 ｜ 研究:义肢安装 VII(MMT_ProsthesisInstall_D3)，技能:Medicine≥6
- **HSK**：无对应资源（MMT 新增）

#### 移除AI芯片（`MMT_RemoveAIChip`）

- **MMT**：— -> — @ — ｜ 工作量=3700 ｜ 研究:义肢安装 VII(MMT_ProsthesisInstall_D3)，技能:Medicine≥6
- **HSK**：无对应资源（MMT 新增）

#### 移除医疗肋骨（`MMT_RemoveMedicalRib`）

- **MMT**：— -> — @ — ｜ 工作量=0
- **HSK**：无对应资源（MMT 新增）

#### 移除迷幻肋骨（`MMT_RemoveDruggedRib`）

- **MMT**：— -> — @ — ｜ 工作量=0
- **HSK**：无对应资源（MMT 新增）

#### 移除肾上腺素肋骨（`MMT_RemoveAdrenalineRib`）

- **MMT**：— -> — @ — ｜ 工作量=0
- **HSK**：无对应资源（MMT 新增）

#### 移除止痛肋骨（`MMT_RemovePainkillerRib`）

- **MMT**：— -> — @ — ｜ 工作量=0
- **HSK**：无对应资源（MMT 新增）

#### 移除加热肋骨（`MMT_RemoveHeaterRib`）

- **MMT**：— -> — @ — ｜ 工作量=0
- **HSK**：无对应资源（MMT 新增）

#### 移除冷却肋骨（`MMT_RemoveCoolerRib`）

- **MMT**：— -> — @ — ｜ 工作量=0
- **HSK**：无对应资源（MMT 新增）

#### 移除止血肋骨（`MMT_RemoveCoagulatorRib`）

- **MMT**：— -> — @ — ｜ 工作量=0
- **HSK**：无对应资源（MMT 新增）

#### 移除外骨骼（`MMT_RemoveExoskeletonSuit`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除防护性外骨骼（`MMT_RemoveProtectiveExoskeleton`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 VIII(MMT_ProsthesisInstall_D4)
- **HSK**：无对应资源（MMT 新增）

#### 移除战术角膜植入体（`MMT_RemoveTacticalCorneaImplant`）

- **MMT**：— -> — @ — ｜ 工作量=0
- **HSK**：无对应资源（MMT 新增）

#### 移除辅助AI（建造）（`MMT_RemoveConstructorCore`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除辅助AI（农业）（`MMT_RemoveFarmerCore`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除辅助AI（采矿）（`MMT_RemoveMinerCore`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除辅助AI（医疗）（`MMT_RemoveDoctorCore`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除辅助AI（外交）（`MMT_RemoveDiplomatCore`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除辅助AI（射击）（`MMT_RemoveAuxiliaryAISharpshooter`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除辅助AI（作战）（`MMT_RemoveAuxiliaryAICommando`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除辅助AI（格斗）（`MMT_RemoveAuxiliaryAIBrawler`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除外骨骼装甲（`MMT_RemoveCONN_ExoskeletonArmor`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除镀层皮肤（`MMT_RemoveCONN_Dermalplating`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除激光探测装置（`MMT_RemoveCONN_LaserDetection`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除狂战士芯片（`MMT_RemoveCONN_BerserkerChip`）

- **MMT**：— -> — @ — ｜ 工作量=0
- **HSK**：无对应资源（MMT 新增）

#### 移除心灵钝化装置（`MMT_RemoveCONN_Mindtwist`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除灵感激发芯片（`MMT_RemoveCONN_MuseChip`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除神经增强器（`MMT_RemoveCONN_NeuroEnhancer`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除战斗AI（`MMT_RemoveCONN_CombatAI`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除手电装置（`MMT_RemoveCONN_FlashLight`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

#### 移除机械肌肉（`MMT_RemoveCONN_Musclewire`）

- **MMT**：— -> — @ — ｜ 工作量=0 ｜ 研究:义肢安装 IX(MMT_ProsthesisInstall_E1)
- **HSK**：无对应资源（MMT 新增）

### 3.6 陶瓷（Ceramics）

#### 烧制陶瓷（10个）（`MMT_MakeCeramics`）

- **MMT**：软粘土×20 + 玻璃生料×5 -> 陶瓷×10 @ 电弧炉, 窑炉 ｜ 工作量=1200 ｜ 研究:基础金属冶炼(MMT_BasicMetalworking)，技能:Crafting≥8
- **HSK** `MakeCeramics`：SoftClay×20 + 玻璃生料(GlassBatch)×5 -> 陶瓷(Ceramics)×10 @ ElectricSmelter, Kiln ｜ 工作量=1200 ｜ 研究:Craft_B1，技能:Crafting≥8
- **对比**：数值一致

#### 烧制粘土砖（15个）（`MMT_MakeClayBricks`）

- **MMT**：软粘土×15 -> 粘土砖×15 @ 电弧炉, 窑炉 ｜ 工作量=800 ｜ 研究:基础金属冶炼(MMT_BasicMetalworking)，技能:Crafting≥6
- **HSK** `MakeClayBricks`：SoftClay×15 -> 粘土砖(ClayBrick)×15 @ ElectricSmelter, Kiln ｜ 工作量=800 ｜ 研究:Craft_B1，技能:Crafting≥6
- **对比**：数值一致

#### 焚烧材料（`MMT_BurnThings`）

- **MMT**：原木(WoodLog) 或 [Textiles] 或 [Leathers]×20 -> 灰烬×3 @ 窑炉 ｜ 工作量=400
- **HSK** `BurnApparel`：— -> 灰烬(Ash)×2 @ Campfire, ElectricCrematorium, Kiln ｜ 工作量=200 ｜ 研究:Craft_0
- **对比**：产出 3 vs HSK 2；工作量 400 vs HSK 200

#### 火化尸体（`MMT_CremateCorpseCampfire`）

- **MMT**：[Corpses]×1 -> 灰烬×4 @ — ｜ 工作量=800
- **HSK** `BurnApparel`：— -> 灰烬(Ash)×2 @ Campfire, ElectricCrematorium, Kiln ｜ 工作量=200 ｜ 研究:Craft_0
- **对比**：产出 4 vs HSK 2；工作量 800 vs HSK 200

### 3.7 充能护盾（ChargeShield）

#### 组装充能护盾腰带（`MMT_MakeChargeShieldPack`）

- **MMT**：集成电路×2 + 太空零件(ComponentSpacer)×4 + 铁钛合金(Plasteel)×30 + 电线×10 -> 充能护盾腰带 Mk.II×1 @ 电动装配台 ｜ 工作量=8000 ｜ 研究:充能技术(MMT_RechargeableTech)，技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

### 3.8 混凝土（Concrete）

#### 搅拌混凝土（`MMT_MixConcrete_Hand`）

- **MMT**：沙×45 + 碎石×30 -> 混凝土×15 @ 手动混凝土搅拌器 ｜ 工作量=1200 ｜ 研究:混凝土技术(MMT_ConcreteBasic)，技能:Crafting≥3
- **HSK** `MixConcrete`：沙(SandResource)×45 + 碎石(CrushedStone)×30 -> 混凝土(ConcreteResource)×15 @ 手动混凝土搅拌器(ConcreteMixer) ｜ 工作量=1200 ｜ 研究:Concrete_C1，技能:Crafting≥3
- **对比**：数值一致

#### 制作钢筋混凝土（`MMT_MakeReinforcedConcrete_Hand`）

- **MMT**：[MMT_MetallicBar]×10 + 混凝土×10 -> 钢筋混凝土×8 @ — ｜ 工作量=1600 ｜ 研究:混凝土技术(MMT_ConcreteBasic)，技能:Crafting≥4
- **HSK** `MakeReinforcedConcrete_Electric`：[Metallic]×20 + 混凝土(ConcreteResource)×20 -> 钢筋混凝土(ReinforcedConcrete)×16 @ AdvToolBench ｜ 工作量=1200 ｜ 技能:Crafting≥7
- **对比**：首投入 10 vs HSK 20；产出 8 vs HSK 16；工作量 1600 vs HSK 1200；技能 Crafting≥4 vs HSK Crafting≥7

#### 搅拌混凝土（`MMT_MixConcrete_Electric`）

- **MMT**：沙×45 + 碎石×30 -> 混凝土×15 @ 电动混凝土搅拌机 ｜ 工作量=600 ｜ 研究:混凝土 II(MMT_ConcreteAdvanced)，技能:Crafting≥6
- **HSK** `MixConcreteElectric`：沙(SandResource)×45 + 碎石(CrushedStone)×30 -> 混凝土(ConcreteResource)×15 @ 电动混凝土搅拌机(EConcreteMixer) ｜ 工作量=600 ｜ 研究:Concrete_C2，技能:Crafting≥6
- **对比**：数值一致

#### 制作钢筋混凝土（`MMT_MakeReinforcedConcrete_Electric`）

- **MMT**：[MMT_MetallicBar]×20 + 混凝土×20 -> 钢筋混凝土×16 @ 电动混凝土搅拌机 ｜ 工作量=1200 ｜ 技能:Crafting≥7
- **HSK** `MakeReinforcedConcrete_Electric`：[Metallic]×20 + 混凝土(ConcreteResource)×20 -> 钢筋混凝土(ReinforcedConcrete)×16 @ AdvToolBench ｜ 工作量=1200 ｜ 技能:Crafting≥7
- **对比**：数值一致

#### 拌制土堆（`MMT_MakeDirt_Electric`）

- **MMT**：沙×20 + 肥料×10 -> 土堆×30 @ 电动混凝土搅拌机 ｜ 工作量=1500 ｜ 研究:混凝土 II(MMT_ConcreteAdvanced)
- **HSK** `make_dirt_Electric`：沙(SandResource)×20 + 肥料(Fertilizer)×10 -> 土堆(Dirt)×30 @ 电动混凝土搅拌机(EConcreteMixer) ｜ 工作量=1500 ｜ 研究:Concrete_C2
- **对比**：数值一致

### 3.9 药品（Drugs）

#### 合成中性胺（天然）（`MMT_MakeNeutroamine`）

- **MMT**：中性花瓣×8 + 金丝桃×2 -> Neutroamine×1 @ — ｜ 工作量=700 ｜ 研究:毒品 V(MMT_Drugs_C2)，技能:Medicine≥6,Crafting≥3
- **HSK** `MakeNaturalNeutroamine`：中性花瓣(NeutroPetals)×8 + 金丝桃(Hypericum)×2 -> Neutroamine×1 @ DrugLab ｜ 工作量=700 ｜ 研究:Drugs_C2，技能:Medicine≥6, Crafting≥3
- **对比**：技能 Medicine≥6,Crafting≥3 vs HSK Medicine≥6, Crafting≥3

#### 精炼中性胺（石化）（`MMT_RefineNeutroamine`）

- **MMT**：Chemfuel×15 -> Neutroamine×1 @ 中性胺精炼厂 ｜ 工作量=1200 ｜ 研究:毒品 V(MMT_Drugs_C2)，技能:Medicine≥6
- **HSK** `MakeNaturalNeutroamine`：中性花瓣(NeutroPetals)×8 + 金丝桃(Hypericum)×2 -> Neutroamine×1 @ DrugLab ｜ 工作量=700 ｜ 研究:Drugs_C2，技能:Medicine≥6, Crafting≥3
- **对比**：首投入 15 vs HSK 8；工作量 1200 vs HSK 700；技能 Medicine≥6 vs HSK Medicine≥6, Crafting≥3

#### 晾晒烟叶（`MMT_DrySmokeleaf`）

- **MMT**：SmokeleafLeaves×5 -> 干烟叶×5 @ 晾晒架, 电动晾晒架 ｜ 工作量=2400 ｜ 研究:毒品 I(MMT_Drugs_A1)
- **HSK**：有资源 DriedLeavesSmokeleaf，但无投入匹配的配方（HSK 侧共有 0 条产出配方）

#### 晾晒烟叶（×5）（`MMT_DrySmokeleafBulk`）

- **MMT**：SmokeleafLeaves×25 -> 干烟叶×25 @ 晾晒架, 电动晾晒架 ｜ 工作量=9600 ｜ 研究:毒品 I(MMT_Drugs_A1)
- **HSK**：有资源 DriedLeavesSmokeleaf，但无投入匹配的配方（HSK 侧共有 0 条产出配方）

#### 泡制草药茶（`MMT_MakeHerbalTea`）

- **MMT**：野玫瑰×2 + 金丝桃×1 + 薄荷叶×2 -> 草药茶×6 @ 手工制药台, 电动制药台 ｜ 工作量=780 ｜ 研究:DrugProduction(DrugProduction)，技能:Medicine≥3,Cooking≥5
- **HSK** `MakeHerbalTea`：野玫瑰(WildRose)×2 + 金丝桃(Hypericum)×1 + 薄荷叶(MintLeaves)×2 -> 草药茶(HerbalTea)×6 @ Brewery, DrugLab, ElectricBrewery, 手工制药台(meditable) ｜ 工作量=780 ｜ 研究:DrugProduction，技能:Medicine≥3, Cooking≥5
- **对比**：技能 Medicine≥3,Cooking≥5 vs HSK Medicine≥3, Cooking≥5

#### 烧制活性炭丸（`MMT_MakeActivatedCarbon`）

- **MMT**：木炭 或 原煤×5 -> 活性炭丸×9 @ 手工制药台, 电动制药台 ｜ 工作量=780 ｜ 研究:DrugProduction(DrugProduction)，技能:Medicine≥3,Crafting≥5
- **HSK** `MakeActivatedCarbon`：木炭(Charcoal) 或 原煤(Coal)×5 -> 活性炭丸(ActivatedCarbon)×9 @ DrugLab, Kiln, 手工制药台(meditable) ｜ 工作量=780 ｜ 研究:DrugProduction，技能:Medicine≥3, Crafting≥5
- **对比**：技能 Medicine≥3,Crafting≥5 vs HSK Medicine≥3, Crafting≥5

#### 配制狂暴草（`MMT_MakeBerserkHerb`）

- **MMT**：MedicineHerbal×3 + PsychoidLeaves×3 -> 狂暴草×1 @ — ｜ 工作量=200 ｜ 研究:PsychoidBrewing(PsychoidBrewing)
- **HSK**：无对应资源（MMT 新增）

#### 合成美沙酮（`MMT_MakeMethadone`）

- **MMT**：Neutroamine×1 -> 美沙酮×1 @ — ｜ 工作量=500 ｜ 研究:PenoxycylineProduction(PenoxycylineProduction)
- **HSK**：无对应资源（MMT 新增）

#### 合成止痛药（`MMT_MakeIbuprofen`）

- **MMT**：Neutroamine×1 -> 止痛药×1 @ — ｜ 工作量=200 ｜ 研究:毒品 V(MMT_Drugs_C2)
- **HSK** `VG_BulkIbuprofen`：Neutroamine×4 -> 止痛药(VG_Ibuprofen)×4 @ DrugLab ｜ 工作量=720 ｜ 研究:PenoxycylineProduction，技能:Medicine≥10
- **对比**：首投入 1 vs HSK 4；产出 1 vs HSK 4；工作量 200 vs HSK 720

#### 合成止痛药（×4）（`MMT_MakeIbuprofenBulk`）

- **MMT**：Neutroamine×4 -> 止痛药×4 @ — ｜ 工作量=720 ｜ 研究:PenoxycylineProduction(PenoxycylineProduction)，技能:Medicine≥10
- **HSK** `VG_BulkIbuprofen`：Neutroamine×4 -> 止痛药(VG_Ibuprofen)×4 @ DrugLab ｜ 工作量=720 ｜ 研究:PenoxycylineProduction，技能:Medicine≥10
- **对比**：数值一致

### 3.10 DrugsExt（DrugsExt）

#### 合成灵能结晶（`MMT_MakeSynchroCrystal`）

- **MMT**：硫酸盐×2 + 表面活性剂×1 + PsychoidLeaves×4 -> 灵能结晶×2 @ 高级药物合成台 ｜ 工作量=1200 ｜ 研究:毒品 VII(MMT_Drugs_D1)，技能:Medicine≥8,Crafting≥4
- **HSK**：有资源 Synchronite，但无投入匹配的配方（HSK 侧共有 0 条产出配方）

#### 精炼灵能粉（`MMT_MakeSynchronisity`）

- **MMT**：灵能结晶×4 + Neutroamine×2 -> 灵能粉×2 @ 高级药物合成台 ｜ 工作量=700 ｜ 研究:毒品 VII(MMT_Drugs_D1)，技能:Medicine≥8
- **HSK**：无对应资源（MMT 新增）

#### 泡制灵能茶（`MMT_BrewPsyfocusTea`）

- **MMT**：灵能结晶×1 + 金丝桃×2 -> 灵能茶×2 @ 高级药物合成台 ｜ 工作量=400 ｜ 研究:毒品 VII(MMT_Drugs_D1)，技能:Medicine≥5
- **HSK**：无对应资源（MMT 新增）

#### 精制高级灵能茶（`MMT_BrewAdvPsyfocusTea`）

- **MMT**：灵能茶×2 + 灵能结晶×1 + 金丝桃×2 -> 高级灵能茶×2 @ 高级药物合成台 ｜ 工作量=800 ｜ 研究:毒品 VIII(MMT_Drugs_D2)，技能:Medicine≥7
- **HSK**：无对应资源（MMT 新增）

#### 精炼超级灵能茶（`MMT_BrewSuperPsyfocusTea`）

- **MMT**：高级灵能茶×2 + 灵能结晶×2 + 金丝桃×4 -> 超级灵能茶×2 @ 高级药物合成台 ｜ 工作量=1600 ｜ 研究:毒品 X(MMT_Drugs_E2)，技能:Medicine≥9
- **HSK**：无对应资源（MMT 新增）

#### 晾晒烟叶（`MMT_DryTobacco`）

- **MMT**：烟叶×5 -> 干烟草叶×5 @ — ｜ 工作量=2400 ｜ 研究:毒品 I(MMT_Drugs_A1)
- **HSK**：有资源 DriedLeavesTobacco，但无投入匹配的配方（HSK 侧共有 0 条产出配方）

#### 晾晒烟叶（×5）（`MMT_DryTobaccoBulk`）

- **MMT**：烟叶×25 -> 干烟草叶×25 @ — ｜ 工作量=9600 ｜ 研究:毒品 I(MMT_Drugs_A1)
- **HSK**：有资源 DriedLeavesTobacco，但无投入匹配的配方（HSK 侧共有 0 条产出配方）

#### 卷制卷烟（`MMT_MakeCigarette`）

- **MMT**：干烟草叶×2 -> 卷烟×2 @ — ｜ 工作量=240 ｜ 研究:毒株种植 III(MMT_DrugPlants_A3)
- **HSK**：无对应资源（MMT 新增）

#### 卷制雪茄（`MMT_MakeCigar`）

- **MMT**：干烟草叶×4 -> 雪茄×1 @ — ｜ 工作量=300 ｜ 研究:毒株种植 III(MMT_DrugPlants_A3)，技能:Crafting≥4
- **HSK**：无对应资源（MMT 新增）

#### 烘焙咖啡豆（`MMT_RoastCoffeeBeans`）

- **MMT**：咖啡豆×5 -> 烘焙咖啡豆×5 @ — ｜ 工作量=600 ｜ 研究:毒株种植 III(MMT_DrugPlants_A3)
- **HSK** `RoastingCoffeeBeans`：咖啡豆(CoffeeBeans)×5 -> 烘焙咖啡豆(RoastedCoffeeBeans)×5 @ Campfire, ElectricOven, TableOven ｜ 工作量=300 ｜ 研究:Pemmican，技能:Cooking≥6
- **对比**：工作量 600 vs HSK 300

#### 冲泡咖啡（`MMT_BrewCoffee`）

- **MMT**：烘焙咖啡豆×2 -> 咖啡×2 @ — ｜ 工作量=300 ｜ 研究:毒株种植 III(MMT_DrugPlants_A3)
- **HSK**：无对应资源（MMT 新增）

#### 调制战斗鸡尾酒（`MMT_MakeBattleCocktail`）

- **MMT**：狂暴草×2 + Neutroamine×1 + Chemfuel×2 -> 战斗鸡尾酒×1 @ 高级药物合成台 ｜ 工作量=800 ｜ 研究:毒品 VII(MMT_Drugs_D1)，技能:Medicine≥7
- **HSK**：无对应资源（MMT 新增）

#### 制备纳米修复针（`MMT_MakeNanoRepairSerum`）

- **MMT**：MedicineUltratech×1 + 微芯片集成电路×1 + Neutroamine×2 + 生物合成材料×1 -> 纳米修复针×1 @ 高级药物合成台 ｜ 工作量=2000 ｜ 研究:毒品 IX(MMT_Drugs_E1)，技能:Medicine≥10
- **HSK**：无对应资源（MMT 新增）

#### 制备基因强化剂（`MMT_MakeGeneBooster`）

- **MMT**：生物合成材料×2 + Neutroamine×2 + 超级零部件×1 -> 基因强化剂×1 @ 高级药物合成台 ｜ 工作量=2400 ｜ 研究:毒品 X(MMT_Drugs_E2)，技能:Medicine≥12
- **HSK**：无对应资源（MMT 新增）

#### 制备纳米净化血清（`MMT_MakeNanoPurgeSerum`）

- **MMT**：MedicineUltratech×1 + 微芯片集成电路×1 + 超级零部件×1 + Neutroamine×3 -> 纳米净化血清×1 @ 高级药物合成台 ｜ 工作量=2400 ｜ 研究:毒品 X(MMT_Drugs_E2)，技能:Medicine≥12
- **HSK**：无对应资源（MMT 新增）

#### 制造灵能增幅器（`MMT_MakePsychicAmplifier`）

- **MMT**：灵能结晶×4 + 微芯片集成电路×1 + 超级零部件×1 + Neutroamine×2 -> PsychicAmplifier×1 @ 高级药物合成台 ｜ 工作量=4000 ｜ 研究:毒品 X(MMT_Drugs_E2)，技能:Medicine≥12
- **HSK**：无对应资源（MMT 新增）

#### 制备机械复活剂（`MMT_MakeMechSerumResurrector`）

- **MMT**：MedicineUltratech×2 + 微芯片集成电路×2 + 超级零部件×2 + Neutroamine×4 -> MechSerumResurrector×1 @ 高级药物合成台 ｜ 工作量=6000 ｜ 研究:毒品 X(MMT_Drugs_E2)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

### 3.11 Dungeon（Dungeon）

#### 装订初级凭证（`MMT_CraftClassToken`）

- **MMT**：初级凭证碎片×3 -> 初级凭证×1 @ 装备强化台 ｜ 工作量=4000 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 装订高级凭证（`MMT_CraftClassTokenAdvanced`）

- **MMT**：高级凭证碎片×3 -> 高级凭证×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 装订传奇凭证（`MMT_CraftClassTokenLegendary`）

- **MMT**：传奇凭证碎片×3 -> 传奇凭证×1 @ 装备强化台 ｜ 工作量=8000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

### 3.12 电动金属（Electric）

#### 提炼铜（20个）（`MMT_SmeltCopperBar_Electric`）

- **MMT**：铜矿×20 -> 铜×20 @ 电弧炉 ｜ 工作量=500 ｜ 研究:电弧冶炼(MMT_ElectricSmelting)，技能:Crafting≥4
- **HSK** `MakeCopperBars_Electric`：铜矿(Copper)×20 -> 铜(CopperBar)×20 @ ElectricSmelter ｜ 工作量=500 ｜ 研究:Metals_C1，技能:Crafting≥4
- **对比**：数值一致

#### 提炼锡（20个）（`MMT_SmeltTinBar_Electric`）

- **MMT**：锡矿×20 -> 锡×20 @ 电弧炉 ｜ 工作量=500 ｜ 研究:电弧冶炼(MMT_ElectricSmelting)，技能:Crafting≥4
- **HSK** `MakeTinBars_Electric`：锡矿(Tin)×20 -> 锡(TinBar)×20 @ ElectricSmelter ｜ 工作量=500 ｜ 研究:Metals_C1，技能:Crafting≥3
- **对比**：技能 Crafting≥4 vs HSK Crafting≥3

#### 提炼青铜（30个）（`MMT_MakeBronze_Electric`）

- **MMT**：铜×20 + 锡×10 -> 青铜×30 @ 电弧炉 ｜ 工作量=700 ｜ 研究:电弧冶炼(MMT_ElectricSmelting)，技能:Crafting≥4
- **HSK** `MakeBronze_Electric`：铜矿(Copper) 或 铜(CopperBar)×20 + 锡(TinBar) 或 铝合金(AluminiumBar)×10 -> 青铜(Bronze)×30 @ ElectricSmelter ｜ 工作量=700 ｜ 研究:Metals_C1，技能:Crafting≥5
- **对比**：技能 Crafting≥4 vs HSK Crafting≥5

#### 提炼钢铁（20个）（`MMT_SmeltSteel_Electric`）

- **MMT**：铁矿石×15 + 木炭 或 原煤×7 -> 钢(Steel)×20 @ 电弧炉 ｜ 工作量=900 ｜ 研究:电弧冶炼(MMT_ElectricSmelting)，技能:Crafting≥6
- **HSK** `MakeSteelBars_Electric`：铁矿石(Iron)×15 + [Coal]×7 -> 钢(Steel)×20 @ ElectricSmelter ｜ 工作量=900 ｜ 研究:Metals_C1，技能:Crafting≥6
- **对比**：数值一致

#### 提炼纯银合金（15个）（`MMT_SmeltSilver_Electric`）

- **MMT**：白银×14 -> 银(Silver)×10 @ 电弧炉 ｜ 工作量=500 ｜ 研究:电弧冶炼(MMT_ElectricSmelting)，技能:Crafting≥5
- **HSK** `ConvertToSilver`：无机物(Matter)×100 -> 白银(Silver)×300 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：首投入 14 vs HSK 100；产出 10 vs HSK 300；工作量 500 vs HSK 12000；技能 Crafting≥5 vs HSK Crafting≥15

#### 提炼纯金合金（15个）（`MMT_SmeltGold_Electric`）

- **MMT**：金矿×12 -> 金(Gold)×15 @ 电弧炉 ｜ 工作量=500 ｜ 研究:电弧冶炼(MMT_ElectricSmelting)，技能:Crafting≥6
- **HSK** `ConvertToGold`：无机物(Matter)×60 -> 金矿(Gold)×20 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：首投入 12 vs HSK 60；产出 15 vs HSK 20；工作量 500 vs HSK 12000；技能 Crafting≥6 vs HSK Crafting≥15

#### 提取硅（x4）（`MMT_ExtractSilicon_Electric`）

- **MMT**：沙×50 -> 硅×5 @ 电弧炉 ｜ 工作量=800 ｜ 研究:电弧冶炼(MMT_ElectricSmelting)，技能:Crafting≥5
- **HSK** `MakeSilicon_Set`：沙(SandResource)×200 -> 硅(Silicon)×20 @ 电弧炉(EAF) ｜ 工作量=1800 ｜ 研究:Metals_C1，技能:Crafting≥5
- **对比**：首投入 50 vs HSK 200；产出 5 vs HSK 20；工作量 800 vs HSK 1800

#### 批量提取硅（x4）（`MMT_MakeSilicon_Bulk`）

- **MMT**：沙×200 -> 硅×20 @ 电弧炉 ｜ 工作量=1800 ｜ 研究:电弧冶炼(MMT_ElectricSmelting)，技能:Crafting≥5
- **HSK** `MakeSilicon_Set`：沙(SandResource)×200 -> 硅(Silicon)×20 @ 电弧炉(EAF) ｜ 工作量=1800 ｜ 研究:Metals_C1，技能:Crafting≥5
- **对比**：数值一致

#### 提炼铅（20个）（`MMT_SmeltLeadBar_Electric`）

- **MMT**：铅矾矿×20 -> 铅合金×20 @ 电弧炉 ｜ 工作量=1000 ｜ 研究:电弧冶炼(MMT_ElectricSmelting)，技能:Crafting≥6
- **HSK** `MakeLeadBars_Electric`：铅矾矿(Anglesite)×20 -> 铅合金(LeadBar)×20 @ ElectricSmelter ｜ 工作量=1000 ｜ 研究:Metals_C1，技能:Crafting≥6
- **对比**：数值一致

#### 提炼铝（20个）（`MMT_SmeltAluminiumBar_Electric`）

- **MMT**：铝土矿×20 -> 铝合金×20 @ 电弧炉 ｜ 工作量=1200 ｜ 研究:电弧冶炼(MMT_ElectricSmelting)，技能:Crafting≥7
- **HSK** `MakeAluminiumBars_Electric`：铝土矿(Aluminium)×20 -> 铝合金(AluminiumBar)×20 @ ElectricSmelter ｜ 工作量=1200 ｜ 研究:Metals_C2，技能:Crafting≥7
- **对比**：数值一致

#### 冶炼斯特合金（30个）（`MMT_MakeFerrosiliconAlloy`）

- **MMT**：钢(Steel)×15 + 硅×10 + 铝合金×5 -> 斯特合金×30 @ 电弧炉 ｜ 工作量=1700 ｜ 研究:电弧冶炼(MMT_ElectricSmelting)，技能:Crafting≥8
- **HSK** `MakeFerrosiliconAlloy`：钢(Steel)×15 + 硅(Silicon)×10 + 铝合金(AluminiumBar)×5 -> 斯特合金(FerrosiliconAlloy)×30 @ ElectricSmelter ｜ 工作量=1700 ｜ 研究:Metals_C2，技能:Crafting≥8
- **对比**：数值一致

#### 制作金属罐（15个）（`MMT_MakeMetalCan`）

- **MMT**：[MMT_MetallicBar]×8 -> 金属罐×15 @ 电弧炉 ｜ 工作量=800 ｜ 研究:电弧冶炼(MMT_ElectricSmelting)，技能:Crafting≥2
- **HSK** `MakeMetalCan`：[Metallic]×8 -> 金属罐(MetalCan)×15 @ ElectricSmelter ｜ 工作量=800 ｜ 研究:Metals_C1，技能:Crafting≥2
- **对比**：数值一致

### 3.13 电动电子（ElectricElectronics）

#### 组装电子元件（`MMT_AssembleElectronicParts_Electric`）

- **MMT**：铜×15 + 玻璃块×10 + 硅×10 -> 电子元件×5 @ 电子器件工作台 ｜ 工作量=1600 ｜ 研究:电动电子工艺(MMT_ElectricElectronics)，技能:Crafting≥10
- **HSK** `MakeElectronicComponents`：[HCMBar]×35 + 玻璃块(Glass)×10 + 工业零件(ComponentIndustrial)×10 + SilverBar×10 -> 电子元件(ElectronicComponents)×5 @ 电子器件工作台(TableElectronics) ｜ 工作量=2500 ｜ 技能:Crafting≥8
- **对比**：首投入 15 vs HSK 35；工作量 1600 vs HSK 2500；技能 Crafting≥10 vs HSK Crafting≥8

#### 组装集成电路（`MMT_AssembleIC_Electric`）

- **MMT**：硅×25 + 塑料×20 + 电子元件×3 + 金(Gold)×2 -> 集成电路×5 @ 电子器件工作台 ｜ 工作量=2400 ｜ 研究:电动电子工艺(MMT_ElectricElectronics)，技能:Crafting≥12
- **HSK** `MakeIntegratedCircuits`：硅(Silicon)×25 + 塑料(Plastic)×20 + 电子元件(ElectronicComponents)×3 + GoldBar×2 -> 集成电路(Electronics)×5 @ 电子器件工作台(TableElectronics) ｜ 工作量=3500 ｜ 研究:Electronics_C2，技能:Crafting≥12
- **对比**：工作量 2400 vs HSK 3500

#### 组装微芯片集成电路（`MMT_AssembleMicrochip_Electric`）

- **MMT**：集成电路×2 + 碳聚物×5 + 金(Gold)×5 -> 微芯片集成电路×1 @ 电子器件工作台 ｜ 工作量=2400 ｜ 研究:电动电子工艺(MMT_ElectricElectronics)，技能:Crafting≥14
- **HSK** `MakeMicrochipIntegratedCircuits`：集成电路(Electronics)×2 + 碳纤维锭(CarbonAlloy)×5 + GoldBar×5 -> 微芯片集成电路(Microchips)×1 @ 电子器件工作台(TableElectronics) ｜ 工作量=3500 ｜ 研究:Electronics_D1，技能:Crafting≥16
- **对比**：工作量 2400 vs HSK 3500；技能 Crafting≥14 vs HSK Crafting≥16

### 3.14 电动石化（ElectricPetrochem）

#### 电蒸馏聚合物（`MMT_DistillPolymers_Electric`）

- **MMT**：原油×20 -> 聚合物×15 @ 石化产品实验室 ｜ 工作量=1000 ｜ 研究:电动石化工艺(MMT_ElectricPetrochemistry)，技能:Crafting≥6
- **HSK** `ConvertToPolymers`：无机物(Matter)×50 -> 聚合物(Polymers)×100 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：首投入 20 vs HSK 50；产出 15 vs HSK 100；工作量 1000 vs HSK 12000；技能 Crafting≥6 vs HSK Crafting≥15

#### 制作塑料（`MMT_MakePlastic_Electric`）

- **MMT**：聚合物×30 -> 塑料×10 @ 石化产品实验室 ｜ 工作量=500 ｜ 研究:电动石化工艺(MMT_ElectricPetrochemistry)，技能:Crafting≥8
- **HSK** `MakePlastic`：聚合物(Polymers)×30 -> 塑料(Plastic)×10 @ 石化产品实验室(TableChemlab) ｜ 工作量=800 ｜ 技能:Crafting≥10
- **对比**：工作量 500 vs HSK 800；技能 Crafting≥8 vs HSK Crafting≥10

#### 制作合成橡胶（`MMT_MakeRubber_Electric`）

- **MMT**：聚合物×30 + 硫磺×3 -> 合成橡胶×10 @ 石化产品实验室 ｜ 工作量=500 ｜ 研究:电动石化工艺(MMT_ElectricPetrochemistry)，技能:Crafting≥8
- **HSK** `MakeRubber`：聚合物(Polymers)×30 + 硫酸盐(Sulphates)×3 -> 合成橡胶(Rubber)×10 @ 石化产品实验室(TableChemlab) ｜ 工作量=800 ｜ 技能:Crafting≥10
- **对比**：工作量 500 vs HSK 800；技能 Crafting≥8 vs HSK Crafting≥10

#### 制作人造纤维（`MMT_MakeSyntheticFibers_Electric`）

- **MMT**：聚合物×25 + 硫磺×3 -> 人造纤维×5 @ 石化产品实验室 ｜ 工作量=800 ｜ 研究:电动石化工艺(MMT_ElectricPetrochemistry)，技能:Crafting≥10
- **HSK** `MakeSyntheticFibers`：聚合物(Polymers)×25 + 硫酸盐(Sulphates)×3 -> 人造纤维(SyntheticFibers)×5 @ 石化产品实验室(TableChemlab) ｜ 工作量=1200 ｜ 研究:Oil_Industry_C6，技能:Crafting≥14
- **对比**：工作量 800 vs HSK 1200；技能 Crafting≥10 vs HSK Crafting≥14

#### 制作碳聚物（`MMT_MakeCarbon_Electric`）

- **MMT**：聚合物×25 + 木炭 或 原煤×25 + 合成橡胶×15 -> 碳聚物×12 @ 石化产品实验室 ｜ 工作量=2800 ｜ 研究:电动石化工艺(MMT_ElectricPetrochemistry)，技能:Crafting≥12
- **HSK** `MakeCarbon`：聚合物(Polymers)×25 + [Coal]×25 + 合成橡胶(Rubber)×15 -> 碳聚物(Carbon)×12 @ 石化产品实验室(TableChemlab) ｜ 工作量=4000 ｜ 研究:Oil_Industry_C6，技能:Crafting≥15
- **对比**：工作量 2800 vs HSK 4000；技能 Crafting≥12 vs HSK Crafting≥15

### 3.15 电动木材（ElectricWood）

#### 加工木板（`MMT_MakeWoodPlanks_Electric`）

- **MMT**：原木(WoodLog)×20 -> 木板×30 @ 电动锯木台 ｜ 工作量=1200 ｜ 研究:电动木材加工(MMT_ElectricWoodworking)，技能:Crafting≥6
- **HSK** `MakeWoodPlanks_Electric`：原木(WoodLog)×20 -> 木板(WoodPlank)×30 @ 电动锯木台(TableSawmillElectric) ｜ 工作量=1200 ｜ 研究:Metals_C1，技能:Crafting≥6
- **对比**：数值一致

#### 加工柴火（`MMT_MakeKindling_Electric`）

- **MMT**：原木(WoodLog)×20 -> 柴火×40 @ 电动锯木台 ｜ 工作量=500 ｜ 研究:电动木材加工(MMT_ElectricWoodworking)，技能:Crafting≥4
- **HSK** `MakeKindling_Electric`：[Wooden]×20 -> 柴火(Kindling)×40 @ 电动锯木台(TableSawmillElectric) ｜ 工作量=500 ｜ 研究:Metals_C1，技能:Crafting≥4
- **对比**：数值一致

#### 制作木炭（`MMT_MakeCharcoal_Electric`）

- **MMT**：原木(WoodLog)×25 -> 木炭×20 @ 电动木炭窑 ｜ 工作量=800 ｜ 研究:电动木材加工(MMT_ElectricWoodworking)，技能:Crafting≥4
- **HSK** `MakeCharcoal_Electric`：[Wooden]×25 -> 木炭(Charcoal)×20 @ ElectricSmelter ｜ 工作量=800 ｜ 研究:Metals_C1，技能:Crafting≥4
- **对比**：数值一致

#### 加工竹板（`MMT_MakeBambooPlanks_Electric`）

- **MMT**：竹节×20 -> 竹板×30 @ 电动锯木台 ｜ 工作量=1200 ｜ 研究:电动木材加工(MMT_ElectricWoodworking)，技能:Crafting≥9
- **HSK** `MakeBambooPlanks_Electric`：竹节(Bamboo)×20 -> 竹板(BambooPlank)×30 @ 电动锯木台(TableSawmillElectric) ｜ 工作量=1200 ｜ 研究:Metals_C1，技能:Crafting≥9
- **对比**：数值一致

#### 加工红木木板（`MMT_MakeRedWoodPlanks_Electric`）

- **MMT**：红木×20 -> 红木木板×30 @ 电动锯木台 ｜ 工作量=1200 ｜ 研究:电动木材加工(MMT_ElectricWoodworking)，技能:Crafting≥6
- **HSK** `MakeRedWoodPlanks_Electric`：红木(RedWoodLog)×20 -> 红木木板(RedWoodPlank)×30 @ 电动锯木台(TableSawmillElectric) ｜ 工作量=1200 ｜ 研究:Metals_C1，技能:Crafting≥6
- **对比**：数值一致

### 3.16 电子（Electronics）

#### 提炼硅（`MMT_ExtractSilicon_Hand`）

- **MMT**：沙×50 -> 硅×5 @ 熔炉 ｜ 工作量=1600 ｜ 研究:基础电子工艺(MMT_BasicElectronics)，技能:Crafting≥5
- **HSK** `MakeSilicon_Electric`：沙(SandResource)×50 -> 硅(Silicon)×5 @ ElectricSmelter ｜ 工作量=800 ｜ 研究:Metals_C1，技能:Crafting≥5
- **对比**：工作量 1600 vs HSK 800

#### 组装电子元件（`MMT_AssembleElectronicParts_Hand`）

- **MMT**：铜×15 + 玻璃块×10 + 硅×10 -> 电子元件×5 @ 电子器件工作台 ｜ 工作量=2500 ｜ 研究:基础电子工艺(MMT_BasicElectronics)，技能:Crafting≥8
- **HSK** `MakeElectronicComponents`：[HCMBar]×35 + 玻璃块(Glass)×10 + 工业零件(ComponentIndustrial)×10 + SilverBar×10 -> 电子元件(ElectronicComponents)×5 @ 电子器件工作台(TableElectronics) ｜ 工作量=2500 ｜ 技能:Crafting≥8
- **对比**：首投入 15 vs HSK 35

#### 组装集成电路（`MMT_AssembleIC_Hand`）

- **MMT**：硅×25 + 塑料×20 + 电子元件×3 + 金(Gold)×2 -> 集成电路×5 @ 电子器件工作台 ｜ 工作量=3500 ｜ 研究:集成电路技术(MMT_IntegratedCircuitTech)，技能:Crafting≥10
- **HSK** `MakeIntegratedCircuits`：硅(Silicon)×25 + 塑料(Plastic)×20 + 电子元件(ElectronicComponents)×3 + GoldBar×2 -> 集成电路(Electronics)×5 @ 电子器件工作台(TableElectronics) ｜ 工作量=3500 ｜ 研究:Electronics_C2，技能:Crafting≥12
- **对比**：技能 Crafting≥10 vs HSK Crafting≥12

#### 组装微芯片集成电路（`MMT_AssembleMicrochip_Hand`）

- **MMT**：集成电路×2 + 碳聚物×5 + 金(Gold)×5 -> 微芯片集成电路×1 @ 电子器件工作台 ｜ 工作量=3500 ｜ 研究:集成电路技术(MMT_IntegratedCircuitTech)，技能:Crafting≥12
- **HSK** `MakeMicrochipIntegratedCircuits`：集成电路(Electronics)×2 + 碳纤维锭(CarbonAlloy)×5 + GoldBar×5 -> 微芯片集成电路(Microchips)×1 @ 电子器件工作台(TableElectronics) ｜ 工作量=3500 ｜ 研究:Electronics_D1，技能:Crafting≥16
- **对比**：技能 Crafting≥12 vs HSK Crafting≥16

### 3.17 EnergyCrystal（EnergyCrystal）

#### 凝聚能量结晶（`MMT_MakeEnergyCrystal`）

- **MMT**：微芯片集成电路×1 + 硅×10 + 金(Gold)×10 -> 能量结晶×2 @ 电子器件工作台 ｜ 工作量=6000 ｜ 研究:能量聚能(MMT_EnergyConvergence)，技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 提纯晶能精粹（`MMT_RefineCrystalEssence`）

- **MMT**：辉晶球茎×24 + Neutroamine×3 + Isekai_BigManaCore×12 -> 晶能精粹×2 @ 石化产品实验室 ｜ 工作量=4000 ｜ 研究:能量结晶培育(MMT_EnergyCrystalCultivation)，技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

### 3.18 玻璃（Glass）

#### 将石砖碾磨成碎石（`MMT_MakeCrushedStone_Hand`）

- **MMT**：[StoneBlocks]×20 -> 碎石×20 @ — ｜ 工作量=1200
- **HSK** `MakeCrushedStone_Electric`：[StoneBlocks]×40 -> 碎石(CrushedStone)×40 @ TableMachining ｜ 工作量=1200
- **对比**：首投入 20 vs HSK 40；产出 20 vs HSK 40

#### 将石砖碾磨成碎石（`MMT_MakeCrushedStone_Electric`）

- **MMT**：[StoneBlocks]×40 -> 碎石×40 @ — ｜ 工作量=1200
- **HSK** `MakeCrushedStone_Electric`：[StoneBlocks]×40 -> 碎石(CrushedStone)×40 @ TableMachining ｜ 工作量=1200
- **对比**：数值一致

#### 将石块碾磨成碎石（`MMT_MakeCrushedStone_Hand_Chunk`）

- **MMT**：[StoneChunks]×1 -> 碎石×32 @ — ｜ 工作量=2400
- **HSK** `MakeCrushedStone_Electric`：[StoneBlocks]×40 -> 碎石(CrushedStone)×40 @ TableMachining ｜ 工作量=1200
- **对比**：首投入 1 vs HSK 40；产出 32 vs HSK 40；工作量 2400 vs HSK 1200

#### 将石块碾磨成碎石（`MMT_MakeCrushedStone_Electric_Chunk`）

- **MMT**：[StoneChunks]×1 -> 碎石×32 @ — ｜ 工作量=1200
- **HSK** `MakeCrushedStone_Electric`：[StoneBlocks]×40 -> 碎石(CrushedStone)×40 @ TableMachining ｜ 工作量=1200
- **对比**：首投入 1 vs HSK 40；产出 32 vs HSK 40

#### 将碎石碾磨成沙子（`MMT_MakeSand_Hand`）

- **MMT**：碎石×10 -> 沙×25 @ — ｜ 工作量=600 ｜ 研究:Stonecutting(Stonecutting)
- **HSK** `MakeSand_Electric`：碎石(CrushedStone)×20 -> 沙(SandResource)×50 @ TableMachining ｜ 工作量=600
- **对比**：首投入 10 vs HSK 20；产出 25 vs HSK 50

#### 将碎石碾磨成沙子（`MMT_MakeSand_Electric`）

- **MMT**：碎石×20 -> 沙×50 @ — ｜ 工作量=600 ｜ 研究:Stonecutting(Stonecutting)
- **HSK** `MakeSand_Electric`：碎石(CrushedStone)×20 -> 沙(SandResource)×50 @ TableMachining ｜ 工作量=600
- **对比**：数值一致

#### 将石块碾磨成沙子（`MMT_MakeSand_Hand_Chunk`）

- **MMT**：[StoneChunks]×1 -> 沙×80 @ — ｜ 工作量=3000 ｜ 研究:Stonecutting(Stonecutting)
- **HSK** `MakeSand_Electric`：碎石(CrushedStone)×20 -> 沙(SandResource)×50 @ TableMachining ｜ 工作量=600
- **对比**：首投入 1 vs HSK 20；产出 80 vs HSK 50；工作量 3000 vs HSK 600

#### 将石块碾磨成沙子（`MMT_MakeSand_Electric_Chunk`）

- **MMT**：[StoneChunks]×1 -> 沙×80 @ — ｜ 工作量=1500 ｜ 研究:Stonecutting(Stonecutting)
- **HSK** `MakeSand_Electric`：碎石(CrushedStone)×20 -> 沙(SandResource)×50 @ TableMachining ｜ 工作量=600
- **对比**：首投入 1 vs HSK 20；产出 80 vs HSK 50；工作量 1500 vs HSK 600

#### 烧制玻璃生料（`MMT_MakeGlassBatch`）

- **MMT**：沙×75 -> 玻璃生料×25 @ 玻璃制作台 ｜ 工作量=900 ｜ 研究:玻璃制造(MMT_Glassworking)
- **HSK** `MakeGlassBatch`：沙(SandResource)×75 -> 玻璃生料(GlassBatch)×25 @ 玻璃制作台(GlassworkTable), 熔炉(TableFurnace) ｜ 工作量=900 ｜ 研究:Glass_B1，技能:Crafting≥3
- **对比**：数值一致

#### 烧制玻璃块（`MMT_MakeGlass`）

- **MMT**：玻璃生料×20 -> 玻璃块×10 @ 玻璃制作台 ｜ 工作量=600 ｜ 研究:玻璃制造(MMT_Glassworking)
- **HSK** `MakeGlass`：玻璃生料(GlassBatch)×20 -> 玻璃块(Glass)×10 @ 玻璃制作台(GlassworkTable), 熔炉(TableFurnace) ｜ 工作量=600 ｜ 研究:Glass_B1，技能:Crafting≥5
- **对比**：数值一致

#### 制作强化玻璃（`MMT_MakeReinforcedGlass`）

- **MMT**：玻璃生料×40 + 碳聚物×5 + 人造纤维×5 -> 强化玻璃块×5 @ 玻璃制作台 ｜ 工作量=1400 ｜ 研究:强化玻璃工艺(MMT_ReinforcedGlassTech)，技能:Crafting≥8
- **HSK** `MakeReinforcedGlass`：玻璃生料(GlassBatch)×40 + 碳聚物(Carbon)×5 + 人造纤维(SyntheticFibers)×5 -> 强化玻璃块(ReinforcedGlass)×5 @ 玻璃制作台(GlassworkTable) ｜ 工作量=1400 ｜ 研究:Glass_C1，技能:Crafting≥8
- **对比**：数值一致

### 3.19 MagicModules（MagicModules）

#### 制作迅咒模块（`MMT_MakeWeaponModMoCastSpeed`）

- **MMT**：淬火油×2 + 能量结晶×3 -> 迅咒模块×1 @ — ｜ 工作量=2400 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作奥能模块（`MMT_MakeWeaponModMoMagicDamage`）

- **MMT**：淬火油×2 + 能量结晶×3 -> 奥能模块×1 @ — ｜ 工作量=2400 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作强效模块（`MMT_MakeWeaponModMoPotency`）

- **MMT**：淬火油×2 + 能量结晶×3 -> 强效模块×1 @ — ｜ 工作量=2400 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作延程模块（`MMT_MakeWeaponModMoRange`）

- **MMT**：淬火油×2 + 能量结晶×3 -> 延程模块×1 @ — ｜ 工作量=2400 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作触法模块（`MMT_MakeWeaponModMoStrike`）

- **MMT**：淬火油×2 + 能量结晶×3 -> 触法模块×1 @ — ｜ 工作量=2400 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作蓄魔模块（`MMT_MakeApparelModMoManaReserve`）

- **MMT**：淬火油×3 + 钛合金×8 -> 蓄魔模块×1 @ — ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作回魔模块（`MMT_MakeApparelModMoManaRegen`）

- **MMT**：淬火油×3 + 钛合金×8 -> 回魔模块×1 @ — ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作节魔模块（`MMT_MakeApparelModMoManaCost`）

- **MMT**：淬火油×3 + 钛合金×8 -> 节魔模块×1 @ — ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作凝神模块（`MMT_MakeApparelModMoCooldown`）

- **MMT**：淬火油×3 + 钛合金×8 -> 凝神模块×1 @ — ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作统御模块（`MMT_MakeApparelModMoSummon`）

- **MMT**：淬火油×3 + 钛合金×8 -> 统御模块×1 @ — ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作替偿模块（`MMT_MakeApparelModMoSpellPrice`）

- **MMT**：淬火油×3 + 钛合金×8 -> 替偿模块×1 @ — ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

### 3.20 物质（Matter）

#### 转化为无机物（`MMT_ConvertResourcesRaw`）

- **MMT**：[ResourcesRaw]×300 -> 无机物×150 @ 无机物转化器 ｜ 工作量=10000 ｜ 研究:物质转换 I(MMT_MatterConversion1)，技能:Crafting≥15
- **HSK** `ConvertResourcesRaw`：[ResourcesRaw]×300 -> 无机物(Matter)×150 @ 无机物转化器(MatterConverter) ｜ 工作量=10000 ｜ 研究:Super_matter_D1，技能:Crafting≥15
- **对比**：数值一致

#### 转化为铁矿石（`MMT_ConvertToIron`）

- **MMT**：无机物×50 -> 铁矿石×100 @ 无机物转化器 ｜ 工作量=12000 ｜ 研究:物质转换 II(MMT_MatterConversion2)，技能:Crafting≥15
- **HSK** `ConvertToSteel`：无机物(Matter)×50 -> 铁矿石(Iron)×100 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：数值一致

#### 转化为铜矿（`MMT_ConvertToCopper`）

- **MMT**：无机物×50 -> 铜矿×100 @ 无机物转化器 ｜ 工作量=12000 ｜ 研究:物质转换 II(MMT_MatterConversion2)，技能:Crafting≥15
- **HSK** `ConvertToCopper`：无机物(Matter)×50 -> 铜矿(Copper)×100 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：数值一致

#### 转化为锡矿（`MMT_ConvertToTin`）

- **MMT**：无机物×50 -> 锡矿×100 @ 无机物转化器 ｜ 工作量=12000 ｜ 研究:物质转换 II(MMT_MatterConversion2)，技能:Crafting≥15
- **HSK** `ConvertToTin`：无机物(Matter)×50 -> 锡矿(Tin)×100 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：数值一致

#### 转化为铅矾矿（`MMT_ConvertToLead`）

- **MMT**：无机物×50 -> 铅矾矿×100 @ 无机物转化器 ｜ 工作量=12000 ｜ 研究:物质转换 II(MMT_MatterConversion2)，技能:Crafting≥15
- **HSK** `ConvertToLead`：无机物(Matter)×50 -> 铅矾矿(Anglesite)×100 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：数值一致

#### 转化为铝土矿（`MMT_ConvertToAluminium`）

- **MMT**：无机物×50 -> 铝土矿×80 @ 无机物转化器 ｜ 工作量=12000 ｜ 研究:物质转换 II(MMT_MatterConversion2)，技能:Crafting≥15
- **HSK** `ConvertToAluminium`：无机物(Matter)×50 -> 铝土矿(Aluminium)×80 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：数值一致

#### 转化为镍矿（`MMT_ConvertToNickel`）

- **MMT**：无机物×150 -> 镍矿×20 @ 无机物转化器 ｜ 工作量=12000 ｜ 研究:物质转换 II(MMT_MatterConversion2)，技能:Crafting≥15
- **HSK** `ConvertToNickel`：无机物(Matter)×150 -> 镍矿(Nickel)×20 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：数值一致

#### 转化为钛铁矿（`MMT_ConvertToTitanium`）

- **MMT**：无机物×200 -> 钛铁矿×20 @ 无机物转化器 ｜ 工作量=15000 ｜ 研究:物质转换 II(MMT_MatterConversion2)，技能:Crafting≥15
- **HSK** `ConvertToTitanium`：无机物(Matter)×200 -> 钛铁矿(Ilmenite)×20 @ 无机物转化器(MatterConverter) ｜ 工作量=15000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：数值一致

#### 转化为金矿（`MMT_ConvertToGold`）

- **MMT**：无机物×60 -> 金矿×20 @ 无机物转化器 ｜ 工作量=12000 ｜ 研究:物质转换 III(MMT_MatterConversion3)，技能:Crafting≥15
- **HSK** `ConvertToGold`：无机物(Matter)×60 -> 金矿(Gold)×20 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：数值一致

#### 转化为银矿（`MMT_ConvertToSilver`）

- **MMT**：无机物×100 -> 白银×300 @ 无机物转化器 ｜ 工作量=12000 ｜ 研究:物质转换 II(MMT_MatterConversion2)，技能:Crafting≥15
- **HSK** `ConvertToSilver`：无机物(Matter)×100 -> 白银(Silver)×300 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：数值一致

#### 转化为铀矿（`MMT_ConvertToUranium`）

- **MMT**：无机物×200 -> Uranium×50 @ 无机物转化器 ｜ 工作量=12000 ｜ 研究:物质转换 III(MMT_MatterConversion3)，技能:Crafting≥15
- **HSK** `ConvertToUranium`：无机物(Matter)×200 -> Uranium×50 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：数值一致

#### 转化为聚合物（`MMT_ConvertToPolymers`）

- **MMT**：无机物×50 -> 聚合物×100 @ 无机物转化器 ｜ 工作量=12000 ｜ 研究:物质转换 II(MMT_MatterConversion2)，技能:Crafting≥15
- **HSK** `ConvertToPolymers`：无机物(Matter)×50 -> 聚合物(Polymers)×100 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：数值一致

#### 转化为石蜡（`MMT_ConvertToParaffins`）

- **MMT**：无机物×50 -> 石蜡×100 @ 无机物转化器 ｜ 工作量=12000 ｜ 研究:物质转换 II(MMT_MatterConversion2)，技能:Crafting≥15
- **HSK** `ConvertToParaffins`：无机物(Matter)×50 -> 石蜡(Paraffins)×100 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：数值一致

#### 转化为硫酸盐（`MMT_ConvertToSulphates`）

- **MMT**：无机物×50 -> 硫酸盐×100 @ 无机物转化器 ｜ 工作量=12000 ｜ 研究:物质转换 II(MMT_MatterConversion2)，技能:Crafting≥15
- **HSK** `ConvertToSulphates`：无机物(Matter)×50 -> 硫酸盐(Sulphates)×100 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：数值一致

### 3.21 医药（Medicine）

#### 制作粗制绷带（`MMT_MakeBandagekitcrude`）

- **MMT**：[MMT_BTextiles]×7 -> 粗制绷带×1 @ 手工制药台 ｜ 工作量=150 ｜ 研究:医疗物资 I(MMT_Medicine_A1)，技能:Medicine≥1,Crafting≥1
- **HSK** `MakeBandagekitcrude`：[BTextiles]×7 -> 粗制绷带(Bandagekitcrude)×1 @ CraftingSpot, ElectricTailoringBench, HandTailoringBench, LeatherworkerTable, 手工制药台(meditable) ｜ 工作量=150 ｜ 研究:Medicine_A1，技能:Medicine≥1, Crafting≥1
- **对比**：技能 Medicine≥1,Crafting≥1 vs HSK Medicine≥1, Crafting≥1

#### 制作粗制绷带（×3）（`MMT_MakeBandagekitcrudeBulk`）

- **MMT**：[MMT_BTextiles]×21 -> 粗制绷带×3 @ 手工制药台 ｜ 工作量=450 ｜ 研究:医疗物资 I(MMT_Medicine_A1)，技能:Medicine≥1,Crafting≥1
- **HSK** `MakeBandagekitcrude`：[BTextiles]×7 -> 粗制绷带(Bandagekitcrude)×1 @ CraftingSpot, ElectricTailoringBench, HandTailoringBench, LeatherworkerTable, 手工制药台(meditable) ｜ 工作量=150 ｜ 研究:Medicine_A1，技能:Medicine≥1, Crafting≥1
- **对比**：首投入 21 vs HSK 7；产出 3 vs HSK 1；工作量 450 vs HSK 150；技能 Medicine≥1,Crafting≥1 vs HSK Medicine≥1, Crafting≥1

#### 制作绷带包（`MMT_MakeBandagekit`）

- **MMT**：[MMT_BTextiles]×10 -> 绷带包×1 @ 手工制药台, 电动制药台 ｜ 工作量=250 ｜ 研究:医疗物资 II(MMT_Medicine_A2)，技能:Medicine≥2,Crafting≥2
- **HSK** `MakeBandageKit`：[BTextiles]×10 -> 绷带包(Bandagekit)×1 @ ElectricTailoringBench, HandTailoringBench, 手工制药台(meditable) ｜ 工作量=250 ｜ 研究:Medicine_A2，技能:Medicine≥2, Crafting≥2
- **对比**：技能 Medicine≥2,Crafting≥2 vs HSK Medicine≥2, Crafting≥2

#### 制作绷带包（×3）（`MMT_MakeBandagekitBulk`）

- **MMT**：[MMT_BTextiles]×30 -> 绷带包×3 @ 手工制药台, 电动制药台 ｜ 工作量=750 ｜ 研究:医疗物资 II(MMT_Medicine_A2)，技能:Medicine≥2,Crafting≥2
- **HSK** `MakeBandageKit`：[BTextiles]×10 -> 绷带包(Bandagekit)×1 @ ElectricTailoringBench, HandTailoringBench, 手工制药台(meditable) ｜ 工作量=250 ｜ 研究:Medicine_A2，技能:Medicine≥2, Crafting≥2
- **对比**：首投入 30 vs HSK 10；产出 3 vs HSK 1；工作量 750 vs HSK 250；技能 Medicine≥2,Crafting≥2 vs HSK Medicine≥2, Crafting≥2

#### 配制草药包（`MMT_MakeHerbMedicine`）

- **MMT**：MedicineHerbal×8 + 灰烬×2 -> 草药包×1 @ 手工制药台, 电动制药台 ｜ 工作量=500 ｜ 研究:医疗物资 III(MMT_Medicine_B1)，技能:Medicine≥5
- **HSK** `MakeHerbMedicine`：MedicineHerbal×8 + 灰烬(Ash)×2 -> 草药包(HerbMedicine)×1 @ ButcherSpot, TableButcher, TableKitchen, 手工制药台(meditable) ｜ 工作量=500 ｜ 研究:Medicine_B1，技能:Medicine≥5
- **对比**：数值一致

#### 制作基础医药包（芦荟）（`MMT_MakeBasicMedicineKit`）

- **MMT**：芦荟叶×5 + 绷带包×1 -> 基础医药包×1 @ 手工制药台, 电动制药台 ｜ 工作量=500 ｜ 研究:医疗物资 IV(MMT_Medicine_B2)，技能:Medicine≥4,Crafting≥2
- **HSK** `MakeHerbmedicine`：芦荟叶(aloe)×5 + 绷带包(Bandagekit)×1 -> 基础医药包(Herbmedicine)×1 @ DrugLab, TablePrimitiveProsthetic ｜ 工作量=500 ｜ 研究:Medicine_B2，技能:Medicine≥4, Crafting≥2
- **对比**：技能 Medicine≥4,Crafting≥2 vs HSK Medicine≥4, Crafting≥2

#### 制作基础医药包（混合草药）（`MMT_MakeBasicMedicineKitMix`）

- **MMT**：野玫瑰×1 + 金丝桃×1 + 薄荷叶 或 芦荟叶×1 + 绷带包×1 -> 基础医药包×1 @ 手工制药台, 电动制药台 ｜ 工作量=500 ｜ 研究:医疗物资 IV(MMT_Medicine_B2)，技能:Medicine≥4,Crafting≥2
- **HSK** `MakeHerbmedicineMix`：野玫瑰(WildRose)×1 + 金丝桃(Hypericum)×1 + 薄荷叶(MintLeaves) 或 芦荟叶(aloe)×1 + 绷带包(Bandagekit)×1 -> 基础医药包(Herbmedicine)×1 @ DrugLab, TablePrimitiveProsthetic ｜ 工作量=500 ｜ 研究:Medicine_B2，技能:Medicine≥4, Crafting≥2
- **对比**：技能 Medicine≥4,Crafting≥2 vs HSK Medicine≥4, Crafting≥2

#### 提炼抗生素（`MMT_BrewMedicalDrink`）

- **MMT**：MedicineHerbal×1 + RawHops×10 -> 抗生素×1 @ 电动制药台 ｜ 工作量=1000 ｜ 研究:PenoxycylineProduction(PenoxycylineProduction)，技能:Medicine≥10
- **HSK** `BrewMedicalDrink`：MedicineHerbal×1 + RawHops 或 Yeast×10 -> 抗生素(MedicalDrink)×1 @ 手工制药台(meditable) ｜ 工作量=1000 ｜ 研究:PenoxycylineProduction，技能:Medicine≥10
- **对比**：数值一致

#### 制作医药（`MMT_MakeMedicineIndustrial`）

- **MMT**：Neutroamine×2 + MedicineHerbal×6 + 石蜡×10 + 人造纤维×2 + 塑料×10 -> MedicineIndustrial×1 @ 电动制药台 ｜ 工作量=800 ｜ 研究:MedicineProduction(MedicineProduction)，技能:Medicine≥10
- **HSK**：无对应资源（MMT 新增）

#### 合成肾上腺素（`MMT_MakeAdrenaline`）

- **MMT**：基础医药包×1 + 中性花瓣×3 -> 肾上腺素×1 @ 手工制药台, 电动制药台 ｜ 工作量=300 ｜ 研究:医疗物资 IV(MMT_Medicine_B2)，技能:Medicine≥4,Crafting≥2
- **HSK**：无对应资源（MMT 新增）

#### 制作闪耀世界医药（`MMT_MakeMedicineUltratech`）

- **MMT**：微芯片集成电路×1 + 抗生素×2 + 生物合成材料×2 + 石蜡×3 + Neutroamine×2 + Synthread×5 + 塑料×20 -> MedicineUltratech×1 @ 电动制药台 ｜ 工作量=1400 ｜ 研究:医疗物资 VI(MMT_Medicine_D1)，技能:Medicine≥15
- **HSK**：无对应资源（MMT 新增）

### 3.22 金属（Metal）

#### 提炼铜（10个）（`MMT_SmeltCopperBar_Hand`）

- **MMT**：铜矿×10 -> 铜×10 @ 熔炉 ｜ 工作量=700 ｜ 研究:基础金属冶炼(MMT_BasicMetalworking)，技能:Crafting≥1
- **HSK** `MakeCopperBars_Hand`：铜矿(Copper)×10 -> 铜(CopperBar)×10 @ 熔炉(TableFurnace) ｜ 工作量=700 ｜ 研究:Craft_B1，技能:Crafting≥1
- **对比**：数值一致

#### 提炼锡（10个）（`MMT_SmeltTinBar_Hand`）

- **MMT**：锡矿×10 -> 锡×10 @ 熔炉 ｜ 工作量=600 ｜ 研究:基础金属冶炼(MMT_BasicMetalworking)，技能:Crafting≥1
- **HSK** `MakeTinBars_Hand`：锡矿(Tin)×10 -> 锡(TinBar)×10 @ 熔炉(TableFurnace) ｜ 工作量=600 ｜ 研究:Craft_B1，技能:Crafting≥1
- **对比**：数值一致

#### 提炼青铜（30个）（`MMT_MakeBronze_Hand`）

- **MMT**：铜×20 + 锡×10 -> 青铜×30 @ 熔炉 ｜ 工作量=1000 ｜ 研究:基础金属冶炼(MMT_BasicMetalworking)，技能:Crafting≥2
- **HSK** `MakeBronze_Hand`：铜矿(Copper) 或 铜(CopperBar)×20 + 锡(TinBar) 或 铝合金(AluminiumBar)×10 -> 青铜(Bronze)×30 @ 熔炉(TableFurnace) ｜ 工作量=1000 ｜ 研究:Craft_B1，技能:Crafting≥2
- **对比**：数值一致

#### 提炼钢铁（20个）（`MMT_SmeltSteel_Hand`）

- **MMT**：铁矿石×15 + 木炭 或 原煤×13 -> 钢(Steel)×20 @ 熔炉 ｜ 工作量=1300 ｜ 研究:基础金属冶炼(MMT_BasicMetalworking)，技能:Crafting≥3
- **HSK** `MakeSteelBars_Hand`：铁矿石(Iron)×15 + [Coal]×13 -> 钢(Steel)×20 @ 熔炉(TableFurnace) ｜ 工作量=1300 ｜ 研究:Craft_B1，技能:Crafting≥3
- **对比**：数值一致

#### 提炼铅（10个）（`MMT_SmeltLeadBar_Hand`）

- **MMT**：铅矾矿×10 -> 铅合金×10 @ 熔炉 ｜ 工作量=1100 ｜ 研究:基础金属冶炼(MMT_BasicMetalworking)，技能:Crafting≥2
- **HSK** `MakeLeadBars_Hand`：铅矾矿(Anglesite)×10 -> 铅合金(LeadBar)×10 @ 熔炉(TableFurnace) ｜ 工作量=1100 ｜ 研究:Craft_B1，技能:Crafting≥2
- **对比**：数值一致

### 3.23 核能（Nuclear）

#### 组装核燃料棒（`MMT_MakeFuelRod`）

- **MMT**：Uranium×100 + [MMT_SLDBar]×20 -> 核燃料棒×1 @ — ｜ 工作量=8000 ｜ 研究:核能发电(MMT_NuclearPower)，技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

### 3.24 矿粉（OrePowder）

#### 破碎粗矿石（`MMT_CrushCoarseOre`）

- **MMT**：[StoneChunks]×1 -> 粗矿石×25 @ — ｜ 工作量=2400 ｜ 研究:Stonecutting(Stonecutting)
- **HSK**：无对应资源（MMT 新增）

#### 研磨矿粉（`MMT_GrindOrePowder_Hand`）

- **MMT**：粗矿石×25 -> 矿粉×25 @ 手动研磨机 ｜ 工作量=2400 ｜ 研究:Stonecutting(Stonecutting)
- **HSK**：无对应资源（MMT 新增）

#### 研磨矿粉（`MMT_GrindOrePowder_Electric`）

- **MMT**：粗矿石×25 -> 矿粉×25 @ 电动研磨机 ｜ 工作量=1200
- **HSK**：无对应资源（MMT 新增）

#### 筛选矿粉（`MMT_SiftOrePowder_Hand`）

- **MMT**：矿粉×15 -> — @ 手动筛子 ｜ 工作量=1800 ｜ 研究:Stonecutting(Stonecutting)
- **HSK**：无对应资源（MMT 新增）

#### 筛选矿粉（`MMT_SiftOrePowder_Electric`）

- **MMT**：矿粉×20 -> — @ 电动筛子 ｜ 工作量=900
- **HSK**：无对应资源（MMT 新增）

### 3.25 零件（Parts）

#### 使用木板组装原始零部件（`MMT_MakeComponentMedieval_Wood`）

- **MMT**：原木(WoodLog)×20 -> 原始零部件×10 @ 手工装配台, 电动装配台 ｜ 工作量=900 ｜ 研究:零件加工(MMT_ComponentCrafting)
- **HSK** `Make_ComponentMedieval`：[Woody]×20 -> 原始零部件(ComponentMedieval)×10 @ AdvToolBench, CraftingSpot, FabricationBench, 电动锯木台(TableSawmillElectric), 手工锯台(TableSawmillHand) ｜ 工作量=900 ｜ 研究:Craft_0
- **对比**：数值一致

#### 使用金属组装原始零部件（`MMT_MakeComponentMedieval_Metal`）

- **MMT**：钢(Steel) 或 青铜 或 铜 或 锡 或 铝合金 或 银(Silver) 或 金(Gold)×10 -> 原始零部件×10 @ 手工装配台, 电动装配台 ｜ 工作量=900 ｜ 研究:零件加工(MMT_ComponentCrafting)
- **HSK** `Make_ComponentMedieval`：[Woody]×20 -> 原始零部件(ComponentMedieval)×10 @ AdvToolBench, CraftingSpot, FabricationBench, 电动锯木台(TableSawmillElectric), 手工锯台(TableSawmillHand) ｜ 工作量=900 ｜ 研究:Craft_0
- **对比**：首投入 10 vs HSK 20

#### 组装普通零部件（`MMT_MakeComponentIndustrial_Hand`）

- **MMT**：钢(Steel) 或 青铜 或 斯坦合金 或 斯特合金×30 -> 工业零件(ComponentIndustrial)×10 @ 手工装配台 ｜ 工作量=2000 ｜ 研究:零件加工(MMT_ComponentCrafting)，技能:Crafting≥3
- **HSK** `Make_ComponentIndustrial`：[SLDBar] 或 [USLDBar]×30 -> 工业零件(ComponentIndustrial)×10 @ AdvToolBench, FabricationBench ｜ 工作量=2000 ｜ 研究:Craft_0，技能:Crafting≥3
- **对比**：数值一致

#### 组装普通零部件（`MMT_MakeComponentIndustrial_Electric`）

- **MMT**：钢(Steel) 或 青铜 或 斯坦合金 或 斯特合金×30 -> 工业零件(ComponentIndustrial)×10 @ 电动装配台 ｜ 工作量=2000 ｜ 研究:零件加工(MMT_ComponentCrafting)，技能:Crafting≥3
- **HSK** `Make_ComponentIndustrial`：[SLDBar] 或 [USLDBar]×30 -> 工业零件(ComponentIndustrial)×10 @ AdvToolBench, FabricationBench ｜ 工作量=2000 ｜ 研究:Craft_0，技能:Crafting≥3
- **对比**：数值一致

#### 制作电线（`MMT_MakeWire_Hand`）

- **MMT**：铜×10 -> 电线×20 @ 手工装配台 ｜ 工作量=800 ｜ 研究:零件加工(MMT_ComponentCrafting)，技能:Crafting≥3
- **HSK** `MakeWires_Electric`：[HCMBar]×20 -> 电线(Wire)×40 @ AdvToolBench ｜ 工作量=800 ｜ 技能:Crafting≥6
- **对比**：首投入 10 vs HSK 20；产出 20 vs HSK 40；技能 Crafting≥3 vs HSK Crafting≥6

#### 制作电线（`MMT_MakeWire_Electric`）

- **MMT**：铜×20 -> 电线×40 @ 电动装配台 ｜ 工作量=800 ｜ 研究:零件加工(MMT_ComponentCrafting)，技能:Crafting≥6
- **HSK** `MakeWires_Electric`：[HCMBar]×20 -> 电线(Wire)×40 @ AdvToolBench ｜ 工作量=800 ｜ 技能:Crafting≥6
- **对比**：数值一致

#### 组装机械组件（`MMT_MakeMechanism_Hand`）

- **MMT**：钢(Steel) 或 青铜 或 斯特合金×30 + 工业零件(ComponentIndustrial)×10 -> 机械组件×5 @ 手工装配台 ｜ 工作量=1800 ｜ 研究:零件加工(MMT_ComponentCrafting)，技能:Crafting≥4
- **HSK** `MakeSimpleMechanism_Electric`：[SLDBar]×60 + 工业零件(ComponentIndustrial)×20 -> 机械组件(Mechanism)×10 @ AdvToolBench ｜ 工作量=1800 ｜ 技能:Crafting≥7
- **对比**：首投入 30 vs HSK 60；产出 5 vs HSK 10；技能 Crafting≥4 vs HSK Crafting≥7

#### 组装机械组件（`MMT_MakeMechanism_Electric`）

- **MMT**：钢(Steel) 或 青铜 或 斯特合金×60 + 工业零件(ComponentIndustrial)×20 -> 机械组件×10 @ 电动装配台 ｜ 工作量=1800 ｜ 研究:零件加工(MMT_ComponentCrafting)，技能:Crafting≥7
- **HSK** `MakeSimpleMechanism_Electric`：[SLDBar]×60 + 工业零件(ComponentIndustrial)×20 -> 机械组件(Mechanism)×10 @ AdvToolBench ｜ 工作量=1800 ｜ 技能:Crafting≥7
- **对比**：数值一致

#### 组装高级零部件（`MMT_MakeComponentSpacer_Hand`）

- **MMT**：铁钛合金(Plasteel) 或 斯坦合金 或 钛合金 或 镍钛合金 或 亚力可合金×30 -> 太空零件(ComponentSpacer)×10 @ 手工装配台 ｜ 工作量=2500 ｜ 研究:高级零件(MMT_AdvancedComponents)，技能:Crafting≥6
- **HSK** `Make_ComponentSpacer`：[USLDBar]×25 + [PRSBar]×5 -> 高级零部件(ComponentSpacer)×10 @ AdvToolBench ｜ 工作量=3500 ｜ 研究:Components_D1，技能:Crafting≥9
- **对比**：首投入 30 vs HSK 25；工作量 2500 vs HSK 3500；技能 Crafting≥6 vs HSK Crafting≥9

#### 组装高级零部件（`MMT_MakeComponentSpacer_Electric`）

- **MMT**：铁钛合金(Plasteel) 或 斯坦合金 或 钛合金 或 镍钛合金 或 亚力可合金×30 -> 太空零件(ComponentSpacer)×10 @ 电动装配台 ｜ 工作量=2500 ｜ 研究:高级零件(MMT_AdvancedComponents)，技能:Crafting≥6
- **HSK** `Make_ComponentSpacer`：[USLDBar]×25 + [PRSBar]×5 -> 高级零部件(ComponentSpacer)×10 @ AdvToolBench ｜ 工作量=3500 ｜ 研究:Components_D1，技能:Crafting≥9
- **对比**：首投入 30 vs HSK 25；工作量 2500 vs HSK 3500；技能 Crafting≥6 vs HSK Crafting≥9

#### 组装先进机械组件（`MMT_MakeAdvMechanism_Hand`）

- **MMT**：铁钛合金(Plasteel) 或 斯坦合金 或 钛合金 或 镍钛合金 或 亚力可合金×30 + 太空零件(ComponentSpacer)×10 + 人造纤维×5 -> 先进机械组件×5 @ 手工装配台 ｜ 工作量=3200 ｜ 研究:高级零件(MMT_AdvancedComponents)，技能:Crafting≥13
- **HSK** `MakeAdvMechanism_Electric`：[USLDBar]×60 + 高级零件(ComponentAdvanced)×20 + 人造纤维(SyntheticFibers)×10 -> 先进机械组件(AdvMechanism)×10 @ AdvToolBench ｜ 工作量=3200 ｜ 研究:Components_D1，技能:Crafting≥16
- **对比**：首投入 30 vs HSK 60；产出 5 vs HSK 10；技能 Crafting≥13 vs HSK Crafting≥16

#### 组装先进机械组件（`MMT_MakeAdvMechanism_Electric`）

- **MMT**：铁钛合金(Plasteel) 或 斯坦合金 或 钛合金 或 镍钛合金 或 亚力可合金×60 + 太空零件(ComponentSpacer)×20 + 人造纤维×10 -> 先进机械组件×10 @ 电动装配台 ｜ 工作量=3200 ｜ 研究:高级零件(MMT_AdvancedComponents)，技能:Crafting≥16
- **HSK** `MakeAdvMechanism_Electric`：[USLDBar]×60 + 高级零件(ComponentAdvanced)×20 + 人造纤维(SyntheticFibers)×10 -> 先进机械组件(AdvMechanism)×10 @ AdvToolBench ｜ 工作量=3200 ｜ 研究:Components_D1，技能:Crafting≥16
- **对比**：数值一致

#### 组装高级零部件（`MMT_MakeSpacerComponent`）

- **MMT**：铁钛合金(Plasteel) 或 斯坦合金 或 钛合金 或 镍钛合金 或 亚力可合金×25 + 银(Silver) 或 金(Gold)×5 -> 高级零部件×10 @ 电动装配台 ｜ 工作量=3500 ｜ 研究:高级零件(MMT_AdvancedComponents)，技能:Crafting≥9
- **HSK** `Make_ComponentSpacer`：[USLDBar]×25 + [PRSBar]×5 -> 高级零部件(ComponentSpacer)×10 @ AdvToolBench ｜ 工作量=3500 ｜ 研究:Components_D1，技能:Crafting≥9
- **对比**：数值一致

#### 组装超级零部件（`MMT_MakeUltraComponent`）

- **MMT**：钨合金 或 钛合金×15 + 司太立合金（钨铬钴合金） 或 钨钴合金×10 + 银(Silver) 或 金(Gold)×5 -> 超级零部件×10 @ 自动化装配器 ｜ 工作量=4500 ｜ 研究:超级零件(MMT_UltraComponents)，技能:Crafting≥13
- **HSK** `Make_ComponentUltra`：[RARBar]×15 + [USLDHBar]×10 + [PRSBar]×5 -> 超级零部件(ComponentUltra)×10 @ 自动化装配器(RobAssem) ｜ 工作量=4500 ｜ 研究:Components_E1，技能:Crafting≥13
- **对比**：数值一致

### 3.26 石化（Petrochem）

#### 压取原油（`MMT_PumpCrudeOil`）

- **MMT**：— -> 原油×10 @ 手压油泵 ｜ 工作量=4000 ｜ 研究:基础石化工艺(MMT_BasicPetrochemistry)，技能:Mining≥3
- **HSK**：无对应资源（MMT 新增）

#### 蒸馏聚合物（`MMT_DistillPolymers_Hand`）

- **MMT**：原油×20 -> 聚合物×15 @ 石化产品实验室 ｜ 工作量=1500 ｜ 研究:基础石化工艺(MMT_BasicPetrochemistry)，技能:Crafting≥4
- **HSK** `ConvertToPolymers`：无机物(Matter)×50 -> 聚合物(Polymers)×100 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：首投入 20 vs HSK 50；产出 15 vs HSK 100；工作量 1500 vs HSK 12000；技能 Crafting≥4 vs HSK Crafting≥15

#### 制作塑料（`MMT_MakePlastic_Hand`）

- **MMT**：聚合物×30 -> 塑料×10 @ 石化产品实验室 ｜ 工作量=800 ｜ 研究:基础石化工艺(MMT_BasicPetrochemistry)，技能:Crafting≥6
- **HSK** `MakePlastic`：聚合物(Polymers)×30 -> 塑料(Plastic)×10 @ 石化产品实验室(TableChemlab) ｜ 工作量=800 ｜ 技能:Crafting≥10
- **对比**：技能 Crafting≥6 vs HSK Crafting≥10

#### 制作合成橡胶（`MMT_MakeRubber_Hand`）

- **MMT**：聚合物×30 + 硫磺×3 -> 合成橡胶×10 @ 石化产品实验室 ｜ 工作量=800 ｜ 研究:基础石化工艺(MMT_BasicPetrochemistry)，技能:Crafting≥6
- **HSK** `MakeRubber`：聚合物(Polymers)×30 + 硫酸盐(Sulphates)×3 -> 合成橡胶(Rubber)×10 @ 石化产品实验室(TableChemlab) ｜ 工作量=800 ｜ 技能:Crafting≥10
- **对比**：技能 Crafting≥6 vs HSK Crafting≥10

#### 制作人造纤维（`MMT_MakeSyntheticFibers_Hand`）

- **MMT**：聚合物×25 + 硫磺×3 -> 人造纤维×5 @ 石化产品实验室 ｜ 工作量=1200 ｜ 研究:基础石化工艺(MMT_BasicPetrochemistry)，技能:Crafting≥8
- **HSK** `MakeSyntheticFibers`：聚合物(Polymers)×25 + 硫酸盐(Sulphates)×3 -> 人造纤维(SyntheticFibers)×5 @ 石化产品实验室(TableChemlab) ｜ 工作量=1200 ｜ 研究:Oil_Industry_C6，技能:Crafting≥14
- **对比**：技能 Crafting≥8 vs HSK Crafting≥14

#### 制作碳聚物（`MMT_MakeCarbon_Hand`）

- **MMT**：聚合物×25 + 木炭 或 原煤×25 + 合成橡胶×15 -> 碳聚物×12 @ 石化产品实验室 ｜ 工作量=4000 ｜ 研究:基础石化工艺(MMT_BasicPetrochemistry)，技能:Crafting≥10
- **HSK** `MakeCarbon`：聚合物(Polymers)×25 + [Coal]×25 + 合成橡胶(Rubber)×15 -> 碳聚物(Carbon)×12 @ 石化产品实验室(TableChemlab) ｜ 工作量=4000 ｜ 研究:Oil_Industry_C6，技能:Crafting≥15
- **对比**：技能 Crafting≥10 vs HSK Crafting≥15

### 3.27 石化扩展（PetrochemExt）

#### 精炼石蜡（10个）（`MMT_MakeParaffins`）

- **MMT**：原油×20 -> 石蜡×10 @ 石化产品实验室, 石化产品实验室 ｜ 工作量=1000 ｜ 研究:高级石化工艺(MMT_AdvancedPetrochemistry)，技能:Crafting≥6
- **HSK** `ConvertToParaffins`：无机物(Matter)×50 -> 石蜡(Paraffins)×100 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：首投入 20 vs HSK 50；产出 10 vs HSK 100；工作量 1000 vs HSK 12000；技能 Crafting≥6 vs HSK Crafting≥15

#### 制备硫酸盐（10个）（`MMT_MakeSulphates`）

- **MMT**：硫磺×10 -> 硫酸盐×10 @ 石化产品实验室, 石化产品实验室 ｜ 工作量=800 ｜ 研究:高级石化工艺(MMT_AdvancedPetrochemistry)，技能:Crafting≥6
- **HSK** `ConvertToSulphates`：无机物(Matter)×50 -> 硫酸盐(Sulphates)×100 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：首投入 10 vs HSK 50；产出 10 vs HSK 100；工作量 800 vs HSK 12000；技能 Crafting≥6 vs HSK Crafting≥15

#### 合成碳纤维锭（10个）（`MMT_MakeCarbonAlloy`）

- **MMT**：人造纤维×10 + 碳聚物×10 -> 碳纤维锭×10 @ 石化产品实验室 ｜ 工作量=2800 ｜ 研究:高级石化工艺(MMT_AdvancedPetrochemistry)，技能:Crafting≥15
- **HSK** `MakeCarbonAlloy`：人造纤维(SyntheticFibers)×10 + 碳聚物(Carbon)×10 -> 碳纤维锭(CarbonAlloy)×10 @ 石化产品实验室(TableChemlab) ｜ 工作量=2800 ｜ 研究:Oil_Industry_C6，技能:Crafting≥15
- **对比**：数值一致

#### 调配复合粘剂（20个）（`MMT_MakeCompaste`）

- **MMT**：Chemfuel×10 + 合成橡胶×5 + 石蜡×2 -> 复合粘剂×20 @ 纺织机 ｜ 工作量=3200 ｜ 研究:高级石化工艺(MMT_AdvancedPetrochemistry)，技能:Crafting≥5
- **HSK** `MakeCompaste`：Chemfuel×10 + 合成橡胶(Rubber)×5 + 石蜡(Paraffins)×2 -> 复合粘剂(Compaste)×20 @ TableLoom ｜ 工作量=3200 ｜ 研究:AdvancedFabrication，技能:Crafting≥5
- **对比**：数值一致

#### 制备表面活性剂（50个）（`MMT_MakeSurfactant`）

- **MMT**：盐×10 + 硫磺×15 + [MMT_Alcohol]×15 -> 表面活性剂×50 @ — ｜ 工作量=4000 ｜ 研究:高级石化工艺(MMT_AdvancedPetrochemistry)，技能:Crafting≥8
- **HSK** `MakeSurfactant`：盐(Salt)×10 + 硫磺(Sulfur)×15 + [Alcohol_Bottles]×15 -> 表面活性剂(Surfactant)×50 @ Brewery, DrugLab, ElectricBrewery ｜ 工作量=4000 ｜ 研究:Firefoam，技能:Crafting≥8
- **对比**：数值一致

#### 合成表面活性剂（50个）（`MMT_MakeSurfactant_Compaste`）

- **MMT**：复合粘剂×15 + 聚合物×25 -> 表面活性剂×50 @ — ｜ 工作量=4000 ｜ 研究:高级石化工艺(MMT_AdvancedPetrochemistry)，技能:Crafting≥12,Intellectual≥4
- **HSK** `MakeSurfactant_Polymers`：复合粘剂(Compaste)×15 + 聚合物(Polymers)×25 -> 表面活性剂(Surfactant)×50 @ DrugLab ｜ 工作量=4000 ｜ 研究:Oil_Industry_C5，技能:Crafting≥12, Intellectual≥4
- **对比**：技能 Crafting≥12,Intellectual≥4 vs HSK Crafting≥12, Intellectual≥4

#### 提炼硫磺（10个）（`MMT_MakeSulfur`）

- **MMT**：铁矿石×35 -> 硫磺×10 @ 弹药工作台 ｜ 工作量=1200
- **HSK** `MakeSulfur`：铁矿石(Iron)×35 -> 硫磺(Sulfur)×10 @ 弹药工作台(AmmoBench), TableHeavyAmmunition ｜ 工作量=1200
- **对比**：数值一致

#### 配制火药（20个）（`MMT_MakePowder`）

- **MMT**：硝石×75 + [MMT_Coal]×20 + 硫磺×20 -> 火药×20 @ 弹药工作台 ｜ 工作量=3000 ｜ 技能:Crafting≥3
- **HSK** `MakePowder`：硝石(Nitre)×75 + [Coal]×20 + 硫磺(Sulfur)×20 -> 火药(Powder)×20 @ 弹药工作台(AmmoBench), TableHeavyAmmunition ｜ 工作量=3000 ｜ 技能:Crafting≥3
- **对比**：数值一致

#### 配制凝固汽油（10个）（`MMT_MakeNapalm`）

- **MMT**：Chemfuel×30 + 聚合物×15 -> 凝固汽油×10 @ 弹药工作台 ｜ 工作量=1200 ｜ 技能:Crafting≥5
- **HSK** `MakeNapalm`：Chemfuel×30 + 聚合物(Polymers)×15 -> 凝固汽油(Napalm)×10 @ 弹药工作台(AmmoBench), TableHeavyAmmunition ｜ 工作量=1200 ｜ 技能:Crafting≥5
- **对比**：数值一致

#### 合成氧化化合燃料（75个）（`MMT_MakeOxidizedChemfuel`）

- **MMT**：Chemfuel×100 + 硝石×15 + 硫酸盐×15 + 聚合物×5 -> 氧化化合燃料×75 @ 石化产品实验室 ｜ 工作量=10000 ｜ 研究:氧化燃料(MMT_OxidizedFuel)，技能:Crafting≥12
- **HSK** `MakeOxidizedChemfuel`：Chemfuel×100 + 硝石(Nitre)×10 + 硫酸盐(Sulphates)×10 + Prometheum 或 FSX×5 -> 氧化化合燃料(OxidizedChemfuel)×75 @ 石化产品实验室(TableChemlab) ｜ 工作量=10000 ｜ 研究:BasicGravtech，技能:Crafting≥12
- **对比**：数值一致

#### 制备表面活性剂（椰子替代，50个）（`MMT_MakeSurfactant_CoconutSubstitute`）

- **MMT**：盐×10 + 硫磺×15 + 椰子×25 -> 表面活性剂×50 @ — ｜ 工作量=4000 ｜ 研究:Firefoam(Firefoam)，技能:Crafting≥12,Intellectual≥4
- **HSK** `MakeSurfactant`：盐(Salt)×10 + 硫磺(Sulfur)×15 + [Alcohol_Bottles]×15 -> 表面活性剂(Surfactant)×50 @ Brewery, DrugLab, ElectricBrewery ｜ 工作量=4000 ｜ 研究:Firefoam，技能:Crafting≥8
- **对比**：技能 Crafting≥12,Intellectual≥4 vs HSK Crafting≥8

### 3.28 贵金属（Precious）

#### 提炼纯银合金（10个）（`MMT_SmeltSilver_Hand`）

- **MMT**：白银×14 -> 银(Silver)×10 @ 熔炉 ｜ 工作量=750 ｜ 研究:基础金属冶炼(MMT_BasicMetalworking)，技能:Crafting≥2
- **HSK** `ConvertToSilver`：无机物(Matter)×100 -> 白银(Silver)×300 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：首投入 14 vs HSK 100；产出 10 vs HSK 300；工作量 750 vs HSK 12000；技能 Crafting≥2 vs HSK Crafting≥15

#### 提炼纯金合金（15个）（`MMT_SmeltGold_Hand`）

- **MMT**：金矿×12 -> 金(Gold)×15 @ 熔炉 ｜ 工作量=750 ｜ 研究:基础金属冶炼(MMT_BasicMetalworking)，技能:Crafting≥3
- **HSK** `ConvertToGold`：无机物(Matter)×60 -> 金矿(Gold)×20 @ 无机物转化器(MatterConverter) ｜ 工作量=12000 ｜ 研究:Super_matter_E1，技能:Crafting≥15
- **对比**：首投入 12 vs HSK 60；产出 15 vs HSK 20；工作量 750 vs HSK 12000；技能 Crafting≥3 vs HSK Crafting≥15

### 3.29 处理机模块（ProcessorModules）

#### 组装超频模块（`MMT_MakeOverclockModule`）

- **MMT**：钢(Steel)×25 + 机械组件×2 + 工业零件(ComponentIndustrial)×2 -> 超频模块×1 @ 电动装配台 ｜ 工作量=1500 ｜ 研究:自动机增效(MMT_AutoBoost)，技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 组装并行模块（`MMT_MakeParallelModule`）

- **MMT**：[MMT_RARBar]×10 + 先进机械组件×2 + 集成电路×2 + 塑料×10 -> 并行模块×1 @ 电动装配台 ｜ 工作量=3600 ｜ 研究:自动机增效(MMT_AutoBoost)，技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 组装增值模块（`MMT_MakeYieldModule`）

- **MMT**：[MMT_RARBar]×8 + 先进机械组件×2 + 集成电路×2 + 合成橡胶×15 + 金(Gold)×5 -> 增值模块×1 @ 电动装配台 ｜ 工作量=4200 ｜ 研究:自动机增效(MMT_AutoBoost)，技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

### 3.30 灵能护盾（PsychicShield）

#### 组装灵能护盾腰带（`MMT_MakePsychicShieldBelt`）

- **MMT**：PsychicAmplifier×1 + 太空零件(ComponentSpacer)×4 + 铁钛合金(Plasteel)×15 + 金(Gold)×10 -> 灵能护盾腰带×1 @ 电动装配台 ｜ 工作量=8000 ｜ 研究:灵能护盾技术(MMT_PsychicShieldTech)，技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

### 3.31 机器人（Robotics）

#### 制造动力电池（`MMT_MakeHexcell`）

- **MMT**：磁性材料×2 + [MMT_HCMBar]×4 + 微芯片集成电路×1 -> 动力电池×10 @ 电子器件工作台 ｜ 工作量=6000 ｜ 研究:机器人工程 I(MMT_Robotics1)，技能:Crafting≥14
- **HSK** `MakeHexcell`：磁性材料(MagneticMaterial)×2 + [HCMBar]×4 + 微芯片集成电路(Microchips)×1 -> 动力电池(Hexcell)×10 @ 电子器件工作台(TableElectronics) ｜ 工作量=6000 ｜ 研究:Droids_D1，技能:Crafting≥14
- **对比**：数值一致

#### 制造机器人部件（`MMT_MakeRobotParts`）

- **MMT**：[MMT_USLDBar]×60 + 先进机械组件×15 -> 机器人部件×25 @ 电子器件工作台 ｜ 工作量=8000 ｜ 研究:机器人工程 I(MMT_Robotics1)，技能:Crafting≥15
- **HSK** `MakeRobotParts`：[USLDBar]×60 + 先进机械组件(AdvMechanism)×15 -> 机器人部件(RobotParts)×25 @ 电子器件工作台(TableElectronics) ｜ 工作量=8000 ｜ 研究:Droids_D1，技能:Crafting≥15
- **对比**：数值一致

#### 组装矿物声纳模块（`MMT_MakeMineralSonarModule`）

- **MMT**：[MMT_MetallicBar]×25 + 太空零件(ComponentSpacer)×5 + 电子元件×10 + 机械组件×1 -> 矿物声纳模块×1 @ 电子器件工作台, 电动装配台 ｜ 工作量=4800 ｜ 研究:高级零件(MMT_AdvancedComponents)，技能:Crafting≥10
- **HSK** `MakeMineralSonarModule`：[Metallic]×25 + 高级零件(ComponentAdvanced)×5 + 电子元件(ElectronicComponents)×10 + 机械组件(Mechanism)×1 -> 矿物声纳模块(MineralSonarModule)×1 @ AdvToolBench, 电子器件工作台(TableElectronics) ｜ 工作量=4800 ｜ 研究:Mining_C1，技能:Crafting≥10
- **对比**：数值一致

#### 拆解护盾腰带（`MMT_DeconstructPersonalShield`）

- **MMT**：Apparel_ShieldBelt×1 -> 太空零件(ComponentSpacer)×8 + 集成电路×1 @ — ｜ 工作量=1000 ｜ 研究:高级零件(MMT_AdvancedComponents)，技能:Crafting≥10
- **HSK** `Make_ComponentSpacer`：[USLDBar]×25 + [PRSBar]×5 -> 高级零部件(ComponentSpacer)×10 @ AdvToolBench ｜ 工作量=3500 ｜ 研究:Components_D1，技能:Crafting≥9
- **对比**：首投入 1 vs HSK 25；产出 8 vs HSK 10；工作量 1000 vs HSK 3500；技能 Crafting≥10 vs HSK Crafting≥9

### 3.32 护盾（Shield）

#### 组装部署式护盾发生器（`MMT_MakeDeployableShield`）

- **MMT**：钢(Steel)×25 + 机械组件×2 + 工业零件(ComponentIndustrial)×2 + 电线×5 -> 部署式护盾发生器×1 @ 电动装配台 ｜ 工作量=4000 ｜ 研究:部署式护盾技术(MMT_DeployableShieldTech)，技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

### 3.33 ShieldTiers（ShieldTiers）

#### 制作玉质护符（`MMT_MakeWardTalisman`）

- **MMT**：银(Silver)×40 + Jade×15 -> 玉质护符×1 @ — ｜ 工作量=3000 ｜ 研究:护符工艺(MMT_WardTalismanCraft)，技能:Crafting≥4
- **HSK**：无对应资源（MMT 新增）

#### 组装充能护盾腰带 Mk.I（`MMT_MakeChargeShieldMk1`）

- **MMT**：工业零件(ComponentIndustrial)×6 + 钢(Steel)×60 + 电线×6 -> 充能护盾腰带 Mk.I×1 @ — ｜ 工作量=6000 ｜ 研究:电池护盾技术(MMT_BatteryShieldTech)，技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 组装远古护盾腰带 Mk.III（`MMT_MakeArchoShieldPack`）

- **MMT**：集成电路×4 + 太空零件(ComponentSpacer)×6 + 铁钛合金(Plasteel)×40 + 增值模块×2 -> 远古护盾腰带 Mk.III×1 @ 电动装配台 ｜ 工作量=12000 ｜ 研究:远古护盾技术(MMT_ArchoShieldTech)，技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

### 3.34 筛网（SieveMeshes）

#### 编织木滤网（`MMT_MakeMeshWood`）

- **MMT**：原木(WoodLog)×40 + Cloth×10 -> 木滤网×1 @ — ｜ 工作量=800
- **HSK**：无对应资源（MMT 新增）

#### 编织铁滤网（`MMT_MakeMeshIron`）

- **MMT**：钢(Steel)×25 -> 铁滤网×1 @ — ｜ 工作量=1500 ｜ 研究:基础金属冶炼(MMT_BasicMetalworking)，技能:Crafting≥3
- **HSK**：无对应资源（MMT 新增）

#### 编织精密滤网（`MMT_MakeMeshFine`）

- **MMT**：强化玻璃块×10 + 金(Gold)×8 + 太空零件(ComponentSpacer)×1 -> 精密滤网×1 @ — ｜ 工作量=4000 ｜ 研究:精密筛分(MMT_PrecisionSifting)，技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

### 3.35 状态备份（StateBackup）

#### 植入生命备份核心（`MMT_InstallStateBackupCore`）

- **MMT**：[Medicine]×2 + 生命备份核心×1 -> — @ — ｜ 工作量=5000 ｜ 研究:义肢安装 VIII(MMT_ProsthesisInstall_D4)，技能:Medicine≥14
- **HSK**：无对应资源（MMT 新增）

### 3.36 TeleportModules（TeleportModules）

#### 组装充能效率模块（`MMT_MakeChargeEfficiencyModule`）

- **MMT**：电线×20 + [MMT_RARBar]×8 + 集成电路×3 + 高级零部件×2 -> 充能效率模块×1 @ 电动装配台 ｜ 工作量=4000 ｜ 研究:充能增效(MMT_ChargeBoost)，技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

### 3.37 纺织（Textiles）

#### 纺织布（`MMT_MakeCloth`）

- **MMT**：原棉×20 -> Cloth×20 @ 纺织机 ｜ 工作量=600 ｜ 研究:ComplexClothing(ComplexClothing)，技能:Crafting≥2
- **HSK** `MakeCloth`：原棉(RawCotton)×20 -> Cloth×20 @ TableLoom ｜ 工作量=600 ｜ 研究:Apparel_B1，技能:Crafting≥2
- **对比**：数值一致

#### 纺织亚麻布（`MMT_MakeFlaxcloth`）

- **MMT**：生亚麻×20 -> 亚麻布×10 @ 纺织机 ｜ 工作量=600 ｜ 技能:Crafting≥4
- **HSK** `MakeLinen`：生亚麻(RawFlax)×20 -> 亚麻布(Flaxcloth)×10 @ LeatherworkerTable, TableLoom ｜ 工作量=600 ｜ 技能:Crafting≥4
- **对比**：数值一致

#### 纺织大麻布（`MMT_MakeHempCloth`）

- **MMT**：SmokeleafLeaves×30 -> 大麻布×15 @ 纺织机 ｜ 工作量=1200 ｜ 研究:ComplexClothing(ComplexClothing)，技能:Crafting≥6
- **HSK** `MakeHempCloth`：SmokeleafLeaves×30 -> 大麻布(HempCloth)×15 @ TableLoom ｜ 工作量=1200 ｜ 研究:Apparel_B1，技能:Crafting≥6
- **对比**：数值一致

#### 纺织魔菇布（`MMT_MakeDevilstrand`）

- **MMT**：生恶魔菇×15 + 人造纤维×2 -> DevilstrandCloth×15 @ 纺织机 ｜ 工作量=600 ｜ 研究:AdvancedFabrication(AdvancedFabrication)，技能:Crafting≥13
- **HSK** `MakeDevilstrand`：生恶魔菇(RawDevilstrand)×15 + 人造纤维(SyntheticFibers)×2 -> DevilstrandCloth×15 @ TableLoom ｜ 工作量=600 ｜ 研究:AdvancedFabrication，技能:Crafting≥13
- **对比**：数值一致

#### 纺织合成纤维（`MMT_MakeSynthread`）

- **MMT**：原棉×10 + 人造纤维×3 -> Synthread×10 @ 纺织机 ｜ 工作量=600 ｜ 研究:AdvancedFabrication(AdvancedFabrication)，技能:Crafting≥12
- **HSK** `MakeSynthreadCloth`：原棉(RawCotton)×10 + 人造纤维(SyntheticFibers)×3 -> Synthread×10 @ TableLoom ｜ 工作量=600 ｜ 研究:AdvancedFabrication，技能:Crafting≥12
- **对比**：数值一致

#### 纺织丝绒（`MMT_MakeVelour`）

- **MMT**：复合粘剂×5 + [MMT_BTextiles]×40 -> 丝绒×25 @ 纺织机 ｜ 工作量=1800 ｜ 研究:AdvancedFabrication(AdvancedFabrication)，技能:Crafting≥12
- **HSK** `MakeVelour`：复合粘剂(Compaste)×5 + [BTextiles]×40 -> 丝绒(Velour)×25 @ TableLoom ｜ 工作量=1800 ｜ 研究:AdvancedFabrication，技能:Crafting≥12
- **对比**：数值一致

#### 纺织凯夫拉（`MMT_MakeKevlar`）

- **MMT**：塑料×30 + 人造纤维×15 -> 凯夫拉×10 @ 纺织机 ｜ 工作量=1800 ｜ 研究:AdvancedFabrication(AdvancedFabrication)，技能:Crafting≥13
- **HSK** `MakeKevlar`：塑料(Plastic)×30 + 人造纤维(SyntheticFibers)×15 -> 凯夫拉(Kevlar)×10 @ TableLoom ｜ 工作量=1800 ｜ 研究:AdvancedFabrication，技能:Crafting≥13
- **对比**：数值一致

#### 纺织超织物（`MMT_MakeHyperweave`）

- **MMT**：Synthread×10 + DevilstrandCloth×10 -> Hyperweave×10 @ 纺织机 ｜ 工作量=600 ｜ 研究:超织物工艺(MMT_SuperFabric)，技能:Crafting≥17
- **HSK** `MakeHyperweaveCloth`：Synthread×10 + DevilstrandCloth×10 -> Hyperweave×10 @ TableLoom ｜ 工作量=600 ｜ 研究:Apparel_D1，技能:Crafting≥17
- **对比**：数值一致

#### 压制甲壳板（`MMT_MakeChitinPlating`）

- **MMT**：甲壳×50 + 人造纤维×4 + 复合粘剂×1 -> 甲壳板×15 @ 纺织机 ｜ 工作量=1080 ｜ 研究:AdvancedFabrication(AdvancedFabrication)，技能:Crafting≥12
- **HSK** `MakeChitinPlating`：甲壳(Chitin)×50 + 人造纤维(SyntheticFibers)×4 + 复合粘剂(Compaste)×1 -> 甲壳板(ChitinPlating)×15 @ TableLoom ｜ 工作量=1080 ｜ 研究:AdvancedFabrication，技能:Crafting≥12
- **对比**：数值一致

#### 提炼兽脂（`MMT_MakeTallow`）

- **MMT**：[MeatRaw]×30 -> 兽脂×15 @ — ｜ 工作量=1200 ｜ 研究:Pemmican(Pemmican)，技能:Cooking≥3
- **HSK** `MakeTallow`：[MeatRaw]×30 -> 兽脂(Tallow)×15 @ Campfire, FueledStove ｜ 工作量=1200 ｜ 研究:Food_00，技能:Cooking≥3
- **对比**：数值一致

#### 调制绘画用品（花卉）（`MMT_CookPaint`）

- **MMT**：野玫瑰 或 金丝桃 或 薄荷叶×10 + 原木(WoodLog) 或 木板 或 竹节 或 竹板 或 红木 或 红木木板×2 -> 绘画用品×1 @ — ｜ 工作量=550 ｜ 研究:艺术用品(MMT_ArtSupplies)，技能:Crafting≥5
- **HSK** `CookPaint`：野玫瑰(WildRose) 或 金丝桃(Hypericum) 或 薄荷叶(MintLeaves)×10 + [Woody]×2 -> 绘画用品(PaintingSupplies)×1 @ ElectricStove, FueledStove ｜ 工作量=550 ｜ 研究:Art_A1，技能:Crafting≥5
- **对比**：数值一致

#### 调制绘画用品（染料）（`MMT_CookPaintDye`）

- **MMT**：染料×10 + 原木(WoodLog) 或 木板 或 竹节 或 竹板 或 红木 或 红木木板×2 -> 绘画用品×1 @ — ｜ 工作量=550 ｜ 研究:艺术用品(MMT_ArtSupplies)，技能:Crafting≥5
- **HSK** `CookPaint`：野玫瑰(WildRose) 或 金丝桃(Hypericum) 或 薄荷叶(MintLeaves)×10 + [Woody]×2 -> 绘画用品(PaintingSupplies)×1 @ ElectricStove, FueledStove ｜ 工作量=550 ｜ 研究:Art_A1，技能:Crafting≥5
- **对比**：数值一致

#### 提炼染料（`MMT_MakeDye`）

- **MMT**：野玫瑰 或 金丝桃 或 薄荷叶×4 -> 染料×8 @ — ｜ 工作量=400 ｜ 研究:艺术用品(MMT_ArtSupplies)，技能:Crafting≥3
- **HSK**：无对应资源（MMT 新增）

### 3.38 顶级材料（TopMaterials）

#### 合成磁性材料（`MMT_BuildMagneticMaterial`）

- **MMT**：无机物×30 + 硫酸盐×15 + [MMT_USLDBar]×10 + [MMT_SLDBar]×5 -> 磁性材料×5 @ — ｜ 工作量=2400 ｜ 研究:超级零件(MMT_UltraComponents)，技能:Crafting≥18
- **HSK** `BuildMagneticMaterial`：无机物(Matter)×30 + 硫酸盐(Sulphates)×15 + [USLDBar]×10 + [SLDBar]×5 -> 磁性材料(MagneticMaterial)×5 @ 自动化装配器(RobAssem) ｜ 工作量=2400 ｜ 研究:Components_D3，技能:Crafting≥18
- **对比**：数值一致

#### 合成生物合成材料（`MMT_BuildBiosyntheticMaterial`）

- **MMT**：生物质×15 + 人造纤维×9 + 塑料×30 -> 生物合成材料×5 @ — ｜ 工作量=2400 ｜ 研究:超级零件(MMT_UltraComponents)，技能:Crafting≥18
- **HSK** `BuildBiosyntheticMaterial`：生物质(Biomatter)×15 + 人造纤维(SyntheticFibers)×9 + 塑料(Plastic)×30 -> 生物合成材料(BiosyntheticMaterial)×5 @ 自动化装配器(RobAssem) ｜ 工作量=2400 ｜ 技能:Crafting≥18
- **对比**：数值一致

#### 组装生物电子元件（`MMT_MakeBioelectronicDevices`）

- **MMT**：生物质×60 + Hyperweave×15 + 微芯片集成电路×2 -> 生物电子元件×1 @ — ｜ 工作量=7000 ｜ 研究:超级零件(MMT_UltraComponents)，技能:Crafting≥18
- **HSK** `MakeBioelectronicDevices`：生物质(Biomatter)×60 + Hyperweave×15 + 微芯片集成电路(Microchips)×2 -> 生物电子元件(BioMicrochips)×1 @ 自动化装配器(RobAssem) ｜ 工作量=7000 ｜ 研究:Components_D3，技能:Crafting≥18
- **对比**：数值一致

#### 拆解伪人格核心（`MMT_DisassembleAIPersonaCore`）

- **MMT**：AIPersonaCore×1 -> 生物电子元件×1 + α阿尔法聚合物×30 + 碳纤维锭×40 @ — ｜ 工作量=4000 ｜ 研究:高级零件(MMT_AdvancedComponents)，技能:Crafting≥16
- **HSK** `DisassembleAIPersonaCore`：AIPersonaCore×1 -> 生物电子元件(BioMicrochips)×1 + α阿尔法聚合物(AlphaPoly)×30 + 碳纤维锭(CarbonAlloy)×40 @ 自动化装配器(RobAssem) ｜ 工作量=4000 ｜ 研究:Components_D2，技能:Crafting≥16
- **对比**：数值一致

#### 合成伪人格核心（`MMT_MakeAIPersonaCore`）

- **MMT**：微芯片集成电路×10 + 聚合物×60 + 碳纤维锭×80 -> AIPersonaCore×1 @ — ｜ 工作量=8000 ｜ 研究:人格核心合成(MMT_PersonaCoreCrafting)，技能:Crafting≥16
- **HSK**：有资源 AIPersonaCore，但无投入匹配的配方（HSK 侧共有 0 条产出配方）

#### 制造α阿尔法聚合物（`MMT_ProduceAPoly`）

- **MMT**：贫铀合金×5 + 碳纤维锭×5 + 反物质×3 -> α阿尔法聚合物×15 @ 量子加工台 ｜ 工作量=8000 ｜ 技能:Crafting≥19
- **HSK** `ProduceAPoly`：贫铀合金(DepletedUranium)×5 + 碳纤维锭(CarbonAlloy)×5 + 反物质(Antimatter)×3 -> α阿尔法聚合物(AlphaPoly)×15 @ 量子加工台(Matterfab) ｜ 工作量=8000 ｜ 技能:Crafting≥19
- **对比**：数值一致

#### 制造β贝塔聚合物（`MMT_ProduceBPoly`）

- **MMT**：α阿尔法聚合物×3 + 生物合成材料×5 -> β贝塔聚合物×5 @ 量子加工台 ｜ 工作量=12000 ｜ 技能:Crafting≥20
- **HSK** `ProduceBPoly`：α阿尔法聚合物(AlphaPoly)×3 + 生物合成材料(BiosyntheticMaterial)×5 -> β贝塔聚合物(BetaPoly)×5 @ 量子加工台(Matterfab) ｜ 工作量=12000 ｜ 技能:Crafting≥20
- **对比**：数值一致

#### 制备反物质（`MMT_MakeAntimatter`）

- **MMT**：无机物×50 + Uranium×20 -> 反物质×2 @ 粒子对撞台 ｜ 工作量=10000 ｜ 技能:Crafting≥15
- **HSK**：有资源 Antimatter，但无投入匹配的配方（HSK 侧共有 0 条产出配方）

#### 从尸体提取生物质（`MMT_ExtractBiomatterCorpse`）

- **MMT**：[Corpses]×1 -> 生物质×20 @ 石化产品实验室 ｜ 工作量=6000 ｜ 研究:物质转换 I(MMT_MatterConversion1)，技能:Crafting≥8
- **HSK**：有资源 Biomatter，但无投入匹配的配方（HSK 侧共有 0 条产出配方）

#### 从生肉提取生物质（`MMT_ExtractBiomatterMeat`）

- **MMT**：[MeatRaw]×40 -> 生物质×20 @ 石化产品实验室 ｜ 工作量=4000 ｜ 研究:物质转换 I(MMT_MatterConversion1)，技能:Crafting≥8
- **HSK**：有资源 Biomatter，但无投入匹配的配方（HSK 侧共有 0 条产出配方）

#### 熔炼生物铁合金（`MMT_MakeBioferriteAlloy`）

- **MMT**：Bioferrite×10 + 铁矿石×10 + [MMT_Coal]×5 -> 生物铁合金×10 @ — ｜ 工作量=2100 ｜ 研究:BioferriteShaping(BioferriteShaping)，技能:Crafting≥9
- **HSK** `MakeBioferriteAlloy`：Bioferrite×10 + 铁矿石(Iron)×10 + [Coal]×5 -> 生物铁合金(BioferriteAlloy)×10 @ BioferriteShaper ｜ 工作量=2100 ｜ 研究:BioferriteShaping，技能:Crafting≥9
- **对比**：数值一致

### 3.39 炮塔弹药（TurretAmmo）

#### 制作20x102mm  弹药（全金属被甲弹）x40（`MMT_MakeAmmo_20x102mm_FMJ`）

- **MMT**：[MMT_SLDBar] 或 [MMT_USLDBar]×50 + [MMT_HCMBar]×15 + 火药×9 -> 20x102mm 弹药（全金属被甲弹）×40 @ — ｜ 工作量=3000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作.50  机枪弹（全金属被甲弹）x60（`MMT_MakeAmmo_50BMG_FMJ`）

- **MMT**：钢(Steel)×50 + 火药×25 -> .50 机枪弹（全金属被甲弹）×200 @ — ｜ 工作量=5000
- **HSK**：无对应资源（MMT 新增）

#### 制作7.62x51mm 北约标准弹（全金属被甲弹）x60（`MMT_MakeAmmo_762x51mmNATO_FMJ`）

- **MMT**：钢(Steel)×26 + 火药×13 -> 7.62x51mm 北约标准弹（全金属被甲弹）×500 @ — ｜ 工作量=2600
- **HSK**：无对应资源（MMT 新增）

#### 制作14.5x114mm 机枪弹（全金属被甲弹）x100（`MMT_MakeAmmo_145x114mm_FMJ`）

- **MMT**：钢(Steel)×40 + 火药×6 -> 14.5x114mm 机枪弹（全金属被甲弹）×100 @ — ｜ 工作量=4000 ｜ 技能:Crafting≥5
- **HSK**：无对应资源（MMT 新增）

### 3.40 炮塔箱（TurretCrates）

#### 制作M2 .50勃朗宁机枪组件箱（`MMT_BuildMGTurret_Crate`）

- **MMT**：武器部件×14 + 重型武器部件×1 + [MMT_MetallicBar]×40 -> M2 .50勃朗宁机枪组件箱×1 @ — ｜ 工作量=11500 ｜ 研究:SniperTurret(SniperTurret)，技能:Crafting≥7
- **HSK** `BuildMGTurret_Crate`：武器部件(Weapon_Parts)×14 + 重型武器部件(Heavy_Component)×1 + [Metallic]×40 -> M2 .50勃朗宁机枪组件箱(MGTurret_Crate)×1 @ HeavyArmsBench ｜ 工作量=11500 ｜ 研究:SniperTurret，技能:Crafting≥7
- **对比**：数值一致

#### 制作14.5mm KPV重机枪组件箱（`MMT_BuildKPVTurret_Crate`）

- **MMT**：武器部件×17 + 工业零件(ComponentIndustrial)×10 + [MMT_MetallicBar]×50 -> 14.5mm KPV重机枪组件箱×1 @ — ｜ 工作量=11500 ｜ 研究:重机枪塔(MMT_HeavyMachineGunTurret)，技能:Crafting≥7
- **HSK** `BuildKPV_Crate`：武器部件(Weapon_Parts)×17 + 重型武器部件(Heavy_Component)×1 + [Metallic]×50 -> 14.5mm KPV重机枪组件箱(KPV_Crate)×1 @ HeavyArmsBench ｜ 工作量=11500 ｜ 研究:Heavy_turrets_C2，技能:Crafting≥7
- **对比**：数值一致

#### 制作7.62x51mm M134速射机枪组件箱（`MMT_BuildMinigunTurret_Crate`）

- **MMT**：武器部件×15 + 重型武器部件×1 + [MMT_MetallicBar]×45 -> M134速射机枪组件箱×1 @ — ｜ 工作量=10500 ｜ 研究:重型炮塔 II(MMT_HeavyTurrets2)，技能:Crafting≥8
- **HSK** `BuildMinigunTurret_Crate`：武器部件(Weapon_Parts)×15 + 重型武器部件(Heavy_Component)×1 + [Metallic]×45 -> M134速射机枪组件箱(MinigunTurret_Crate)×1 @ HeavyArmsBench ｜ 工作量=10500 ｜ 研究:Heavy_turrets_C2，技能:Crafting≥8
- **对比**：数值一致

#### 制作20mm厄利孔机炮组件箱（`MMT_BuildOerlikonautocannon_Crate`）

- **MMT**：武器部件×15 + 火炮武器部件×1 + [MMT_MetallicBar]×45 + 合成橡胶×15 -> 20x102mm厄利孔机炮组件箱×1 @ — ｜ 工作量=13500 ｜ 研究:重型炮塔 III(MMT_HeavyTurrets3)，技能:Crafting≥12
- **HSK** `BuildOerlikonautocannon_Crate`：武器部件(Weapon_Parts)×15 + 火炮武器部件(Cannon_Component)×1 + [Metallic]×45 + 合成橡胶(Rubber)×15 -> 20x102mm厄利孔机炮组件箱(Oerlikonautocannon_Crate)×1 @ HeavyArmsBench ｜ 工作量=13500 ｜ 研究:Heavy_turrets_C3，技能:Crafting≥12
- **对比**：数值一致

### 3.41 WeaponEnhance（WeaponEnhance）

#### 调配淬火油（3份）（`MMT_MakeQuenchOil`）

- **MMT**：兽脂×5 + 氧化化合燃料×2 -> 淬火油×3 @ 石化产品实验室 ｜ 工作量=2400 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作锋利模块（`MMT_MakeWeaponModSharp`）

- **MMT**：淬火油×2 + 能量结晶×3 -> 锋利模块×1 @ 装备强化台 ｜ 工作量=2400 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作精准模块（`MMT_MakeWeaponModAccurate`）

- **MMT**：淬火油×2 + 能量结晶×3 -> 精准模块×1 @ 装备强化台 ｜ 工作量=2400 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作轻巧模块（`MMT_MakeWeaponModSwift`）

- **MMT**：淬火油×2 + 能量结晶×3 -> 轻巧模块×1 @ 装备强化台 ｜ 工作量=2400 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作穿透模块（`MMT_MakeWeaponModPierce`）

- **MMT**：淬火油×2 + 能量结晶×3 -> 穿透模块×1 @ 装备强化台 ｜ 工作量=2400 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作致命模块（`MMT_MakeWeaponModDeadly`）

- **MMT**：淬火油×3 + 钛合金×8 -> 致命模块×1 @ 装备强化台 ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作疾风模块（`MMT_MakeWeaponModGale`）

- **MMT**：淬火油×3 + 钛合金×8 -> 疾风模块×1 @ 装备强化台 ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作重击模块（`MMT_MakeWeaponModHeavy`）

- **MMT**：淬火油×3 + 钛合金×8 -> 重击模块×1 @ 装备强化台 ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作速射模块（`MMT_MakeWeaponModRapid`）

- **MMT**：淬火油×3 + 钛合金×8 -> 速射模块×1 @ 装备强化台 ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作EMP弹模块（`MMT_MakeWeaponModEmp`）

- **MMT**：淬火油×4 + 远古合金×10 -> EMP弹模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作燃烧弹模块（`MMT_MakeWeaponModIncendiary`）

- **MMT**：淬火油×4 + 远古合金×10 -> 燃烧弹模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作吸血模块（`MMT_MakeWeaponModLifeLeech`）

- **MMT**：淬火油×4 + 远古合金×10 -> 吸血模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作破盾模块（`MMT_MakeWeaponModShieldBreaker`）

- **MMT**：淬火油×4 + 远古合金×10 -> 破盾模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作冰霜模块（`MMT_MakeWeaponModFrost`）

- **MMT**：淬火油×4 + 远古合金×10 -> 冰霜模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作处决模块（`MMT_MakeWeaponModExecute`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 处决模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作连锁闪电模块（`MMT_MakeWeaponModChainLightning`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 连锁闪电模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作时空折叠模块（`MMT_MakeWeaponModTimeFold`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 时空折叠模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作过载模块（`MMT_MakeWeaponModOverload`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 过载模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作极速模块（`MMT_MakeWeaponModBlitz`）

- **MMT**：淬火油×3 + 钛合金×8 -> 极速模块×1 @ 装备强化台 ｜ 工作量=4000 ｜ 技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作赌徒诅咒模块（`MMT_MakeWeaponModGambler`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 赌徒诅咒模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作镇暴模块（`MMT_MakeWeaponModRiot`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 镇暴模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作爆裂模块（`MMT_MakeWeaponModExplode`）

- **MMT**：淬火油×4 + 远古合金×10 -> 爆裂模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作引雷模块（`MMT_MakeWeaponModStormCall`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 引雷模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作毒气模块（`MMT_MakeWeaponModGas`）

- **MMT**：淬火油×4 + 远古合金×10 -> 毒气模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作压制模块（`MMT_MakeWeaponModSuppress`）

- **MMT**：淬火油×4 + 远古合金×10 -> 压制模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作缴械模块（`MMT_MakeWeaponModDisarm`）

- **MMT**：淬火油×4 + 远古合金×10 -> 缴械模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作剧毒模块（`MMT_MakeWeaponModToxic`）

- **MMT**：淬火油×4 + 远古合金×10 -> 剧毒模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作虫敌模块（`MMT_MakeWeaponModInsectBane`）

- **MMT**：淬火油×4 + 远古合金×10 -> 虫敌模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作急救模块（`MMT_MakeWeaponModMending`）

- **MMT**：淬火油×4 + 远古合金×10 -> 急救模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作守护模块（`MMT_MakeWeaponModGuardian`）

- **MMT**：淬火油×4 + 远古合金×10 -> 守护模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作悟战模块（`MMT_MakeWeaponModInsight`）

- **MMT**：淬火油×4 + 远古合金×10 -> 悟战模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作必中模块（`MMT_MakeWeaponModSureHit`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 必中模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作长程模块（`MMT_MakeWeaponModLongRange`）

- **MMT**：淬火油×4 + 远古合金×10 -> 长程模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作神射模块（`MMT_MakeWeaponModDeadeye`）

- **MMT**：淬火油×4 + 远古合金×10 -> 神射模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作扩容模块（`MMT_MakeWeaponModMagazine`）

- **MMT**：淬火油×4 + 远古合金×10 -> 扩容模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作致盲模块（`MMT_MakeWeaponModBlinding`）

- **MMT**：淬火油×4 + 远古合金×10 -> 致盲模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作蚀甲模块（`MMT_MakeWeaponModCorrode`）

- **MMT**：淬火油×4 + 远古合金×10 -> 蚀甲模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作放血模块（`MMT_MakeWeaponModBleed`）

- **MMT**：淬火油×4 + 远古合金×10 -> 放血模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作烟幕模块（`MMT_MakeWeaponModSmoke`）

- **MMT**：淬火油×4 + 远古合金×10 -> 烟幕模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作屠夫模块（`MMT_MakeWeaponModSlaughter`）

- **MMT**：淬火油×4 + 远古合金×10 -> 屠夫模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作破城模块（`MMT_MakeWeaponModDemolition`）

- **MMT**：淬火油×4 + 远古合金×10 -> 破城模块×1 @ 装备强化台 ｜ 工作量=6000 ｜ 技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制作嗜血模块（`MMT_MakeWeaponModVampire`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 嗜血模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作磁暴模块（`MMT_MakeWeaponModDisruptor`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 磁暴模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作暴虐模块（`MMT_MakeWeaponModBrutal`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 暴虐模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作威慑模块（`MMT_MakeWeaponModTerror`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 威慑模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作汲取模块（`MMT_MakeWeaponModRangedLeech`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 汲取模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作尸爆模块（`MMT_MakeWeaponModCorpseBurst`）

- **MMT**：淬火油×5 + 远古碎晶×5 + 远古数据核心×1 -> 尸爆模块×1 @ 装备强化台 ｜ 工作量=9000 ｜ 技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

### 3.42 武器部件（WeaponParts）

#### 制造武器部件（`MMT_MakeWeaponParts`）

- **MMT**：[MMT_MetallicBar]×25 + 工业零件(ComponentIndustrial)×10 + 机械组件×5 -> 武器部件×5 @ 武器加工台, 先进武器加工台, 未来武器工作台 ｜ 工作量=1500 ｜ 研究:Machining(Machining)，技能:Crafting≥6
- **HSK** `MakeWeapon_Parts`：[Metallic]×25 + 工业零件(ComponentIndustrial)×10 + 机械组件(Mechanism)×5 -> 武器部件(Weapon_Parts)×5 @ 先进武器加工台(AdvWeaponCraftingWorkTable), 未来武器工作台(MechWeaponCraftingWorkTable), 武器加工台(WeaponCraftingWorkTable) ｜ 工作量=1500 ｜ 研究:Machining，技能:Crafting≥6
- **对比**：数值一致

#### 制造手枪部件（`MMT_MakePistolComponent`）

- **MMT**：[MMT_SLDBar] 或 [MMT_USLDBar]×6 + [MMT_HCMBar]×3 + 工业零件(ComponentIndustrial)×2 + 电线×1 + 机械组件×1 -> 手枪部件×1 @ 武器加工台, 先进武器加工台 ｜ 工作量=1200 ｜ 研究:Gunsmithing(Gunsmithing)，技能:Crafting≥6
- **HSK** `MakePistol_Component`：[SLDBar] 或 [USLDBar]×6 + [HCMBar]×3 + 工业零件(ComponentIndustrial)×2 + 电线(Wire)×1 + 机械组件(Mechanism)×1 -> 手枪部件(Pistol_Component)×1 @ 先进武器加工台(AdvWeaponCraftingWorkTable), 武器加工台(WeaponCraftingWorkTable) ｜ 工作量=1200 ｜ 研究:Gunsmithing，技能:Crafting≥6
- **对比**：数值一致

#### 制造冲锋枪部件（`MMT_MakeSMGComponent`）

- **MMT**：[MMT_SLDBar] 或 [MMT_USLDBar]×10 + [MMT_HCMBar]×5 + 工业零件(ComponentIndustrial)×4 + 电线×6 + 机械组件×2 -> 冲锋枪部件×1 @ 武器加工台, 先进武器加工台 ｜ 工作量=1800 ｜ 研究:BlowbackOperation(BlowbackOperation)，技能:Crafting≥9
- **HSK** `MakeSMG_Component`：[SLDBar] 或 [USLDBar]×10 + [HCMBar]×5 + 工业零件(ComponentIndustrial)×4 + 电线(Wire)×6 + 机械组件(Mechanism)×2 -> 冲锋枪部件(SMG_Component)×1 @ 先进武器加工台(AdvWeaponCraftingWorkTable), 武器加工台(WeaponCraftingWorkTable) ｜ 工作量=1800 ｜ 研究:BlowbackOperation，技能:Crafting≥9
- **对比**：数值一致

#### 制造霰弹枪部件（`MMT_MakeShotgunComponent`）

- **MMT**：[MMT_SLDBar] 或 [MMT_USLDBar]×15 + [MMT_HCMBar]×8 + 工业零件(ComponentIndustrial)×4 + 电线×5 + 机械组件×2 -> 霰弹枪部件×1 @ 武器加工台, 先进武器加工台 ｜ 工作量=1800 ｜ 研究:GasOperation(GasOperation)，技能:Crafting≥7
- **HSK** `MakeShotgun_Component`：[SLDBar] 或 [USLDBar]×15 + [HCMBar]×8 + 工业零件(ComponentIndustrial)×4 + 电线(Wire)×5 + 机械组件(Mechanism)×2 -> 霰弹枪部件(Shotgun_Component)×1 @ 先进武器加工台(AdvWeaponCraftingWorkTable), 武器加工台(WeaponCraftingWorkTable) ｜ 工作量=1800 ｜ 研究:GasOperation，技能:Crafting≥7
- **对比**：数值一致

#### 制造步枪部件（`MMT_MakeRifleComponent`）

- **MMT**：[MMT_SLDBar] 或 [MMT_USLDBar]×20 + [MMT_HCMBar]×10 + 工业零件(ComponentIndustrial)×6 + 电线×8 + 机械组件×3 -> 步枪部件×1 @ 武器加工台, 先进武器加工台 ｜ 工作量=2100 ｜ 研究:GasOperation(GasOperation)，技能:Crafting≥8
- **HSK** `MakeRifle_Component`：[SLDBar] 或 [USLDBar]×20 + [HCMBar]×10 + 工业零件(ComponentIndustrial)×6 + 电线(Wire)×8 + 机械组件(Mechanism)×3 -> 步枪部件(Rifle_Component)×1 @ 先进武器加工台(AdvWeaponCraftingWorkTable), 武器加工台(WeaponCraftingWorkTable) ｜ 工作量=2100 ｜ 研究:Rifles_C1，技能:Crafting≥8
- **对比**：数值一致

#### 制造狙击枪部件（`MMT_MakeSniperComponent`）

- **MMT**：步枪部件×1 + 工业零件(ComponentIndustrial)×6 + 玻璃块×12 -> 狙击枪部件×1 @ 武器加工台, 先进武器加工台 ｜ 工作量=2100 ｜ 研究:PrecisionRifling(PrecisionRifling)，技能:Crafting≥10
- **HSK** `MakeSniper_Component`：步枪部件(Rifle_Component)×1 + 工业零件(ComponentIndustrial)×6 + 玻璃块(Glass)×12 -> 狙击枪部件(Sniper_Component)×1 @ 先进武器加工台(AdvWeaponCraftingWorkTable), 武器加工台(WeaponCraftingWorkTable) ｜ 工作量=2100 ｜ 研究:Sniper_rifles_C1，技能:Crafting≥10
- **对比**：数值一致

#### 制造先进步枪部件（`MMT_MakeAdvRifleComponent`）

- **MMT**：人造纤维×5 + 塑料×15 + 合成橡胶×15 + 步枪部件×1 + 先进机械组件×2 -> 先进步枪部件×1 @ 先进武器加工台 ｜ 工作量=2100 ｜ 研究:Fabrication(Fabrication)，技能:Crafting≥13
- **HSK** `MakeAdvRifle_Component`：人造纤维(SyntheticFibers)×5 + 塑料(Plastic)×15 + 合成橡胶(Rubber)×15 + 步枪部件(Rifle_Component)×1 + 先进机械组件(AdvMechanism)×2 -> 先进步枪部件(AdvRifle_Component)×1 @ 先进武器加工台(AdvWeaponCraftingWorkTable) ｜ 工作量=2100 ｜ 研究:Rifles_C2，技能:Crafting≥13
- **对比**：数值一致

#### 制造先进狙击枪部件（`MMT_MakeAdvSniperComponent`）

- **MMT**：人造纤维×10 + 塑料×20 + 合成橡胶×15 + 集成电路×4 + 狙击枪部件×2 + 先进机械组件×3 -> 先进狙击枪部件×1 @ 先进武器加工台 ｜ 工作量=2100 ｜ 研究:Fabrication(Fabrication)，技能:Crafting≥15
- **HSK** `MakeAdvSniper_Component`：人造纤维(SyntheticFibers)×10 + 塑料(Plastic)×20 + 合成橡胶(Rubber)×15 + 集成电路(Electronics)×4 + 狙击枪部件(Sniper_Component)×2 + 先进机械组件(AdvMechanism)×3 -> 先进狙击枪部件(AdvSniper_Component)×1 @ 先进武器加工台(AdvWeaponCraftingWorkTable) ｜ 工作量=2100 ｜ 研究:Sniper_rifles_D1，技能:Crafting≥15
- **对比**：数值一致

#### 制造重型武器部件（`MMT_MakeHeavyComponent`）

- **MMT**：[MMT_SLDBar] 或 [MMT_USLDBar]×25 + [MMT_HCMBar]×15 + 工业零件(ComponentIndustrial)×12 + 电线×15 + 机械组件×6 -> 重型武器部件×1 @ 先进武器加工台 ｜ 工作量=2800 ｜ 研究:HeavyTurrets(HeavyTurrets)，技能:Crafting≥12
- **HSK** `MakeHeavy_Component`：[SLDBar] 或 [USLDBar]×25 + [HCMBar]×15 + 工业零件(ComponentIndustrial)×12 + 电线(Wire)×15 + 机械组件(Mechanism)×6 -> 重型武器部件(Heavy_Component)×1 @ 先进武器加工台(AdvWeaponCraftingWorkTable), HeavyArmsBench ｜ 工作量=2800 ｜ 研究:HeavyTurrets，技能:Crafting≥12
- **对比**：数值一致

#### 制造火炮武器部件（`MMT_MakeCannonComponent`）

- **MMT**：[MMT_SLDBar] 或 [MMT_USLDBar]×20 + 重型武器部件×1 + 机械组件×10 -> 火炮武器部件×1 @ 先进武器加工台 ｜ 工作量=3100 ｜ 研究:Mortars(Mortars)，技能:Crafting≥14
- **HSK** `MakeCannon_Component`：[SLDBar] 或 [USLDBar]×20 + 重型武器部件(Heavy_Component)×1 + 先进机械组件(AdvMechanism)×5 -> 火炮武器部件(Cannon_Component)×1 @ 先进武器加工台(AdvWeaponCraftingWorkTable), HeavyArmsBench ｜ 工作量=3100 ｜ 研究:Turrets_31，技能:Crafting≥14
- **对比**：数值一致

#### 制造发射器部件（`MMT_MakeLauncherComponent`）

- **MMT**：集成电路×2 + 重型武器部件×1 + 机械组件×6 + 玻璃块×12 -> 发射器部件×1 @ 先进武器加工台 ｜ 工作量=3100 ｜ 研究:火箭弹 I(MMT_Rocketry1)，技能:Crafting≥14
- **HSK** `MakeLauncher_Component`：集成电路(Electronics)×2 + 重型武器部件(Heavy_Component)×1 + 先进机械组件(AdvMechanism)×3 + 玻璃块(Glass)×12 -> 发射器部件(Launcher_Component)×1 @ 先进武器加工台(AdvWeaponCraftingWorkTable), HeavyArmsBench ｜ 工作量=3100 ｜ 研究:Rockets_C1，技能:Crafting≥14
- **对比**：数值一致

#### 制造电荷武器部件（`MMT_MakeChargedComponent`）

- **MMT**：[MMT_USLDBar]×10 + [MMT_HCMBar]×20 + 磁性材料×2 + 先进机械组件×2 -> 电荷武器部件×1 @ 未来武器工作台 ｜ 工作量=2100 ｜ 研究:ChargedShot(ChargedShot)，技能:Crafting≥14
- **HSK** `MakeCharged_Component`：[USLDBar]×10 + [HCMBar]×20 + 磁性材料(MagneticMaterial)×2 + 先进机械组件(AdvMechanism)×2 -> 电荷武器部件(Charged_Component)×1 @ 未来武器工作台(MechWeaponCraftingWorkTable) ｜ 工作量=2100 ｜ 研究:ChargedShot，技能:Crafting≥14
- **对比**：数值一致

#### 制造光束武器部件（`MMT_MakeLaserComponent`）

- **MMT**：[MMT_USLDBar]×20 + [MMT_HCMBar]×10 + 磁性材料×4 + 微芯片集成电路×1 -> 光束武器部件×1 @ 未来武器工作台 ｜ 工作量=2100 ｜ 研究:ChargedShot(ChargedShot)，技能:Crafting≥15
- **HSK** `MakeLaser_Component`：[USLDBar]×20 + [HCMBar]×10 + 磁性材料(MagneticMaterial)×4 + 微芯片集成电路(Microchips)×1 -> 光束武器部件(Laser_Component)×1 @ 未来武器工作台(MechWeaponCraftingWorkTable) ｜ 工作量=2100 ｜ 研究:ChargedShot，技能:Crafting≥15
- **对比**：数值一致

#### 制造离子武器部件（`MMT_MakePlasmaComponent`）

- **MMT**：[MMT_USLDBar]×20 + [MMT_HCMBar]×10 + 生物合成材料×4 + 微芯片集成电路×1 -> 离子武器部件×1 @ 未来武器工作台 ｜ 工作量=2100 ｜ 研究:ChargedShot(ChargedShot)，技能:Crafting≥15
- **HSK** `MakePlasma_Component`：[USLDBar]×20 + [HCMBar]×10 + 生物合成材料(BiosyntheticMaterial)×4 + 微芯片集成电路(Microchips)×1 -> 离子武器部件(Plasma_Component)×1 @ 未来武器工作台(MechWeaponCraftingWorkTable) ｜ 工作量=2100 ｜ 研究:ChargedShot，技能:Crafting≥15
- **对比**：数值一致

### 3.43 古代武器（Weapons_Archaic）

#### 制作EMP手榴弹（`MMT_MakeEMPGrenades`）

- **MMT**：[MMT_MetallicBar]×36 + 工业零件(ComponentIndustrial)×7 + 电子元件×4 -> Weapon_GrenadeEMP×5 @ — ｜ 工作量=6000 ｜ 研究:手榴弹 II(MMT_GrenadesAdvanced)，技能:Crafting≥11
- **HSK**：无对应资源（MMT 新增）

#### 制作泡沫手榴弹（`MMT_MakeFirefoamGrenade`）

- **MMT**：[MMT_MetallicBar]×30 + 表面活性剂×15 + 火药 或 Chemfuel×3 + 工业零件(ComponentIndustrial)×4 -> firefoam grenade×5 @ — ｜ 工作量=4000 ｜ 研究:手榴弹 I(MMT_GrenadesBasic)，技能:Crafting≥7
- **HSK**：无对应资源（MMT 新增）

#### 制作震撼手榴弹（`MMT_MakeFlashbangGrenades`）

- **MMT**：[MMT_MetallicBar]×25 + 火药×6 + 工业零件(ComponentIndustrial)×4 -> flashbang grenade×5 @ — ｜ 工作量=6000 ｜ 研究:手榴弹 I(MMT_GrenadesBasic)，技能:Crafting≥9
- **HSK**：无对应资源（MMT 新增）

#### 制作破片手榴弹（`MMT_MakeFragGrenades`）

- **MMT**：[MMT_MetallicBar]×30 + 火药 或 Chemfuel×7 + 工业零件(ComponentIndustrial)×4 -> Weapon_GrenadeFrag×5 @ — ｜ 工作量=4000 ｜ 研究:手榴弹 II(MMT_GrenadesAdvanced)，技能:Crafting≥7
- **HSK**：无对应资源（MMT 新增）

#### 制作高爆手榴弹（`MMT_MakeHighExplosiveGrenades`）

- **MMT**：[MMT_MetallicBar]×24 + 火药 或 Chemfuel×5 + 工业零件(ComponentIndustrial)×3 -> 高爆手榴弹×5 @ — ｜ 工作量=3600 ｜ 研究:手榴弹 I(MMT_GrenadesBasic)，技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作燃烧手榴弹（`MMT_MakeIncendiaryGrenade`）

- **MMT**：工业零件(ComponentIndustrial)×4 + 凝固汽油×5 + [MMT_MetallicBar]×30 -> 燃烧手榴弹×5 @ — ｜ 工作量=3500 ｜ 研究:手榴弹 II(MMT_GrenadesAdvanced)，技能:Crafting≥9
- **HSK**：无对应资源（MMT 新增）

#### 制作莫洛托夫燃烧瓶（`MMT_MakeMolotov`）

- **MMT**：玻璃块×30 + Chemfuel×30 + [MMT_BTextiles]×30 -> Weapon_GrenadeMolotov×5 @ — ｜ 工作量=3500 ｜ 研究:Greatbow(Greatbow)，技能:Crafting≥5
- **HSK**：无对应资源（MMT 新增）

#### 制作烟雾手榴弹（`MMT_MakeSmokeGrenade`）

- **MMT**：[MMT_MetallicBar]×36 + 塑料×10 + 工业零件(ComponentIndustrial)×5 -> smoke grenade×5 @ — ｜ 工作量=6000 ｜ 研究:手榴弹 II(MMT_GrenadesAdvanced)，技能:Crafting≥9
- **HSK**：无对应资源（MMT 新增）

#### 制作木柄炸弹（`MMT_MakeStickBomb`）

- **MMT**：原始零部件×15 + Chemfuel×3 + [MMT_BTextiles]×30 -> stick bomb×5 @ — ｜ 工作量=3000 ｜ 研究:手榴弹 I(MMT_GrenadesBasic)，技能:Crafting≥3
- **HSK**：无对应资源（MMT 新增）

#### 制作毒气手榴弹 x10（`MMT_MakeToxGrenade`）

- **MMT**：[MMT_SLDBar] 或 [MMT_USLDBar]×12 + [MMT_HCMBar]×4 + Chemfuel×15 + 火药 或 Chemfuel×3 + 工业零件(ComponentIndustrial)×2 -> 毒气手雷×5 @ — ｜ 工作量=3200 ｜ 研究:ToxGas(ToxGas)
- **HSK**：无对应资源（MMT 新增）

### 3.44 常规武器（Weapons_Conventional）

#### 制作伯莱塔93R冲锋手枪（`MMT_Build93RBurstPistol`）

- **MMT**：手枪部件×1 + 武器部件×4 + 工业零件(ComponentIndustrial)×4 + [MMT_MetallicBar]×12 + 塑料×12 + [Leathers]×5 -> 伯莱塔93R冲锋手枪×1 @ — ｜ 工作量=9300 ｜ 研究:Gunsmithing(Gunsmithing)，技能:Crafting≥7
- **HSK**：无对应资源（MMT 新增）

#### 制造 AA-12自动霰弹枪（`MMT_BuildAA12AutoShotgun`）

- **MMT**：霰弹枪部件×1 + 武器部件×8 + 工业零件(ComponentIndustrial)×6 + [MMT_MetallicBar]×22 + 塑料×20 + [Leathers]×9 -> AA-12自动霰弹枪×1 @ — ｜ 工作量=19000 ｜ 研究:枪械 II(MMT_GunsAdvanced)，技能:Crafting≥14
- **HSK**：无对应资源（MMT 新增）

#### 制作AK-47突击步枪（`MMT_BuildAK47Gun`）

- **MMT**：步枪部件×1 + 武器部件×6 + 工业零件(ComponentIndustrial)×8 + [MMT_MetallicBar]×26 + 塑料×15 + [Leathers]×11 -> AK-47突击步枪×1 @ — ｜ 工作量=19000 ｜ 研究:步枪 II(MMT_RiflesAdvanced)，技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制造 AR-50狙击步枪（`MMT_BuildARFifty`）

- **MMT**：先进狙击枪部件×1 + 武器部件×8 + 工业零件(ComponentIndustrial)×12 + [MMT_MetallicBar]×36 + 塑料×35 + [Leathers]×12 -> AR-50狙击步枪×1 @ — ｜ 工作量=25000 ｜ 研究:狙击步枪 III(MMT_SnipersAdvanced)，技能:Crafting≥18
- **HSK**：无对应资源（MMT 新增）

#### 制造 PTRD反坦克步枪（`MMT_BuildATR`）

- **MMT**：狙击枪部件×1 + 武器部件×9 + 工业零件(ComponentIndustrial)×7 + [MMT_MetallicBar]×25 + 塑料×20 -> PTRD反坦克步枪×1 @ — ｜ 工作量=21000 ｜ 研究:狙击步枪 III(MMT_SnipersAdvanced)，技能:Crafting≥15
- **HSK**：无对应资源（MMT 新增）

#### 制作斯太尔AUG突击步枪（`MMT_BuildAUG`）

- **MMT**：步枪部件×1 + 武器部件×4 + 工业零件(ComponentIndustrial)×5 + [MMT_MetallicBar]×16 + 塑料×20 + [Leathers]×10 -> 斯太尔AUG突击步枪×1 @ — ｜ 工作量=19500 ｜ 研究:步枪 III(MMT_RiflesMaster)，技能:Crafting≥15
- **HSK**：无对应资源（MMT 新增）

#### 制作M16突击步枪（`MMT_BuildAssaultRifle`）

- **MMT**：步枪部件×1 + 武器部件×4 + 工业零件(ComponentIndustrial)×5 + [MMT_MetallicBar]×16 + 塑料×15 + [Leathers]×10 -> Gun_AssaultRifle×1 @ — ｜ 工作量=18000 ｜ 研究:步枪 II(MMT_RiflesAdvanced)，技能:Crafting≥13
- **HSK**：无对应资源（MMT 新增）

#### 制作伯莱塔Cx4卡宾枪（`MMT_BuildCXfour`）

- **MMT**：步枪部件×1 + 武器部件×4 + 工业零件(ComponentIndustrial)×4 + [MMT_MetallicBar]×15 + 塑料×10 + [Leathers]×6 -> 伯莱塔Cx4卡宾枪×1 @ — ｜ 工作量=14000 ｜ 研究:枪械 II(MMT_GunsAdvanced)，技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作M1917史密斯威森左轮（`MMT_BuildDeringerPistol`）

- **MMT**：手枪部件×1 + 武器部件×2 + 工业零件(ComponentIndustrial)×4 + [MMT_MetallicBar]×15 + [Leathers]×5 -> M1917史密斯威森左轮×1 @ — ｜ 工作量=8500 ｜ 研究:Gunsmithing(Gunsmithing)，技能:Crafting≥3
- **HSK**：无对应资源（MMT 新增）

#### 制作法玛斯G2突击步枪（`MMT_BuildFAMAS`）

- **MMT**：步枪部件×1 + 武器部件×4 + 工业零件(ComponentIndustrial)×5 + [MMT_MetallicBar]×16 + 塑料×15 + [Leathers]×10 -> 法玛斯G2突击步枪×1 @ — ｜ 工作量=17500 ｜ 研究:步枪 II(MMT_RiflesAdvanced)，技能:Crafting≥13
- **HSK**：无对应资源（MMT 新增）

#### 制作灭火器（`MMT_BuildFireExtinguisher`）

- **MMT**：武器部件×3 + 工业零件(ComponentIndustrial)×4 + 表面活性剂×30 + [MMT_MetallicBar]×20 -> 灭火器×1 @ — ｜ 工作量=8800 ｜ 技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作RM2喷火器（`MMT_BuildFlamethrowerRM`）

- **MMT**：重型武器部件×1 + 武器部件×6 + 工业零件(ComponentIndustrial)×7 + [MMT_MetallicBar]×20 + 塑料×16 -> RM2喷火器×1 @ — ｜ 工作量=17000 ｜ 研究:HeavyTurrets(HeavyTurrets)，技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作信号枪（`MMT_BuildFlareGun`）

- **MMT**：武器部件×3 + 工业零件(ComponentIndustrial)×4 + [MMT_MetallicBar]×20 -> 信号枪×1 @ — ｜ 工作量=8800 ｜ 研究:Gunsmithing(Gunsmithing)，技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作加利尔ACE轻机枪（`MMT_BuildGalilBurstRifle`）

- **MMT**：重型武器部件×1 + 武器部件×4 + 工业零件(ComponentIndustrial)×7 + [MMT_MetallicBar]×22 + 塑料×20 + [Leathers]×8 -> 加利尔ACE轻机枪×1 @ — ｜ 工作量=20500 ｜ 研究:MultibarrelWeapons(MultibarrelWeapons)，技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制作李-恩菲尔德步枪（`MMT_BuildGun_BoltActionRifle`）

- **MMT**：步枪部件×1 + 武器部件×1 + 工业零件(ComponentIndustrial)×6 + [MMT_MetallicBar]×20 + [Leathers]×10 -> Gun_BoltActionRifle×1 @ — ｜ 工作量=12200 ｜ 研究:GasOperation(GasOperation)，技能:Crafting≥3
- **HSK**：无对应资源（MMT 新增）

#### 制作柯尔特M1911自动手枪（`MMT_BuildHandGun`）

- **MMT**：手枪部件×1 + 武器部件×1 + 工业零件(ComponentIndustrial)×4 + [MMT_MetallicBar]×10 + [Leathers]×5 -> Gun_Revolver×1 @ — ｜ 工作量=8500 ｜ 研究:Gunsmithing(Gunsmithing)，技能:Crafting≥3
- **HSK**：无对应资源（MMT 新增）

#### 制作MA39X突击步枪（`MMT_BuildHeavyCombatRifle`）

- **MMT**：重型武器部件×1 + 武器部件×6 + 工业零件(ComponentIndustrial)×8 + [MMT_MetallicBar]×26 + 塑料×20 + [Leathers]×12 -> MA39X突击步枪×1 @ — ｜ 工作量=20500 ｜ 研究:MultibarrelWeapons(MultibarrelWeapons)，技能:Crafting≥14
- **HSK**：无对应资源（MMT 新增）

#### 制造 M4幽灵冲锋枪（`MMT_BuildHeavySMG`）

- **MMT**：冲锋枪部件×1 + 武器部件×2 + 工业零件(ComponentIndustrial)×4 + [MMT_MetallicBar]×15 + 塑料×15 + [Leathers]×12 -> Gun_HeavySMG×1 @ — ｜ 工作量=15000 ｜ 研究:BlowbackOperation(BlowbackOperation)，技能:Crafting≥7
- **HSK**：无对应资源（MMT 新增）

#### 制造 黑卡蒂II反器材狙击步枪（`MMT_BuildHecateII`）

- **MMT**：先进狙击枪部件×1 + 武器部件×12 + 工业零件(ComponentIndustrial)×16 + [MMT_MetallicBar]×55 + 塑料×35 + [Leathers]×12 -> 黑卡蒂II反器材狙击步枪×1 @ — ｜ 工作量=25000 ｜ 研究:狙击步枪 III(MMT_SnipersAdvanced)，技能:Crafting≥17
- **HSK**：无对应资源（MMT 新增）

#### 制作T9“炎阳”燃烧弹发射器（`MMT_BuildIncendiaryLauncher`）

- **MMT**：重型武器部件×1 + 武器部件×6 + 工业零件(ComponentIndustrial)×7 + [MMT_MetallicBar]×20 + 塑料×16 + [Leathers]×12 -> Gun_IncendiaryLauncher×1 @ — ｜ 工作量=19000 ｜ 研究:发射器 I(MMT_GrenadeLaunchers)，技能:Crafting≥14
- **HSK**：无对应资源（MMT 新增）

#### 制作M72反坦克火箭筒（`MMT_BuildLAW`）

- **MMT**：发射器部件×2 + 武器部件×5 + 工业零件(ComponentIndustrial)×8 + [MMT_MetallicBar]×30 + 塑料×30 -> M72R反坦克火箭筒×1 @ — ｜ 工作量=22000 ｜ 研究:火箭弹 I(MMT_Rocketry1)，技能:Crafting≥16
- **HSK**：无对应资源（MMT 新增）

#### 制作L-15轻机枪（`MMT_BuildLMG`）

- **MMT**：重型武器部件×1 + 武器部件×5 + 工业零件(ComponentIndustrial)×6 + [MMT_MetallicBar]×20 + [Leathers]×15 -> Gun_LMG×1 @ — ｜ 工作量=19500 ｜ 研究:HeavyTurrets(HeavyTurrets)，技能:Crafting≥14
- **HSK**：无对应资源（MMT 新增）

#### 制作M249班用机枪（`MMT_BuildM249`）

- **MMT**：重型武器部件×1 + 武器部件×8 + 工业零件(ComponentIndustrial)×9 + [MMT_MetallicBar]×30 + 塑料×25 -> M249班用机枪×1 @ — ｜ 工作量=23000 ｜ 研究:HeavyTurrets(HeavyTurrets)，技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制造 M37A2泵动霰弹枪（`MMT_BuildM37A2_USCM`）

- **MMT**：霰弹枪部件×1 + 武器部件×2 + 工业零件(ComponentIndustrial)×6 + [MMT_MetallicBar]×20 + [Leathers]×7 -> M37A2泵动霰弹枪×1 @ — ｜ 工作量=11800 ｜ 研究:GasOperation(GasOperation)，技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制造 M3“注油枪”冲锋枪（`MMT_BuildM3SMG`）

- **MMT**：冲锋枪部件×1 + 武器部件×4 + 工业零件(ComponentIndustrial)×4 + [MMT_MetallicBar]×16 + [Leathers]×6 -> M3“注油枪”冲锋枪×1 @ — ｜ 工作量=13600 ｜ 研究:BlowbackOperation(BlowbackOperation)，技能:Crafting≥5
- **HSK**：无对应资源（MMT 新增）

#### 制造 M42A狙击步枪（`MMT_BuildM42A_USCM`）

- **MMT**：狙击枪部件×1 + 武器部件×9 + 工业零件(ComponentIndustrial)×11 + [MMT_MetallicBar]×20 + 塑料×26 + [Leathers]×7 -> M42A狙击步枪×1 @ — ｜ 工作量=16900 ｜ 研究:PrecisionRifling(PrecisionRifling)，技能:Crafting≥13
- **HSK**：无对应资源（MMT 新增）

#### 制作M4A1卡宾枪（`MMT_BuildM4A1Gun`）

- **MMT**：步枪部件×1 + 武器部件×4 + 工业零件(ComponentIndustrial)×5 + [MMT_MetallicBar]×15 + 塑料×10 + [Leathers]×11 -> M4A1卡宾枪×1 @ — ｜ 工作量=15000 ｜ 研究:枪械 II(MMT_GunsAdvanced)，技能:Crafting≥7
- **HSK**：无对应资源（MMT 新增）

#### 制作M56智能机枪（`MMT_BuildM56_USCM`）

- **MMT**：重型武器部件×1 + 武器部件×7 + 工业零件(ComponentIndustrial)×10 + [MMT_MetallicBar]×20 + 塑料×20 + [Leathers]×12 -> M56智能机枪×1 @ — ｜ 工作量=19900 ｜ 研究:MultibarrelWeapons(MultibarrelWeapons)，技能:Crafting≥16
- **HSK**：无对应资源（MMT 新增）

#### 制作M5火箭筒（`MMT_BuildM5_USCM`）

- **MMT**：发射器部件×2 + 武器部件×6 + 工业零件(ComponentIndustrial)×7 + [MMT_MetallicBar]×26 + 塑料×25 -> M5火箭筒×1 @ — ｜ 工作量=23000 ｜ 研究:火箭弹 I(MMT_Rocketry1)，技能:Crafting≥15
- **HSK**：无对应资源（MMT 新增）

#### 制作M79榴弹发射器（`MMT_BuildM79GL`）

- **MMT**：步枪部件×2 + 武器部件×3 + 工业零件(ComponentIndustrial)×3 + [MMT_MetallicBar]×20 + [MMT_Woody]×20 + [Leathers]×10 -> M79榴弹发射器×1 @ — ｜ 工作量=15000 ｜ 研究:枪械 II(MMT_GunsAdvanced)，技能:Crafting≥9
- **HSK**：无对应资源（MMT 新增）

#### 制造 M82A1反器材步枪（`MMT_BuildM82Gun`）

- **MMT**：先进狙击枪部件×1 + 武器部件×6 + 工业零件(ComponentIndustrial)×15 + [MMT_MetallicBar]×26 + 塑料×25 + [Leathers]×12 -> M82A1反器材步枪×1 @ — ｜ 工作量=22500 ｜ 研究:狙击步枪 III(MMT_SnipersAdvanced)，技能:Crafting≥17
- **HSK**：无对应资源（MMT 新增）

#### 制造 MP5A3冲锋枪（`MMT_BuildMP5Gun`）

- **MMT**：冲锋枪部件×1 + 武器部件×4 + 工业零件(ComponentIndustrial)×4 + [MMT_MetallicBar]×15 + 塑料×15 + [Leathers]×6 -> MP5A3冲锋枪×1 @ — ｜ 工作量=14600 ｜ 研究:BlowbackOperation(BlowbackOperation)，技能:Crafting≥7
- **HSK**：无对应资源（MMT 新增）

#### 制作TAR-21突击步枪（`MMT_BuildMarineSturmRifle`）

- **MMT**：步枪部件×1 + 武器部件×5 + 工业零件(ComponentIndustrial)×6 + [MMT_MetallicBar]×22 + 塑料×20 -> TAR-21突击步枪×1 @ — ｜ 工作量=21000 ｜ 研究:步枪 III(MMT_RiflesMaster)，技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作米尔科姆榴弹发射器（`MMT_BuildMilkorGrenadeLauncher`）

- **MMT**：重型武器部件×1 + 武器部件×7 + 工业零件(ComponentIndustrial)×7 + [MMT_MetallicBar]×26 + 塑料×25 + [Leathers]×10 -> 米尔科姆榴弹发射器×1 @ — ｜ 工作量=21000 ｜ 研究:发射器 I(MMT_GrenadeLaunchers)，技能:Crafting≥13
- **HSK**：无对应资源（MMT 新增）

#### 制作XM214速射机枪（`MMT_BuildMinigun`）

- **MMT**：重型武器部件×1 + 武器部件×13 + 工业零件(ComponentIndustrial)×20 + [MMT_MetallicBar]×36 + 塑料×25 + [Leathers]×20 -> Gun_Minigun×1 @ — ｜ 工作量=28000 ｜ 研究:MultibarrelWeapons(MultibarrelWeapons)，技能:Crafting≥18
- **HSK**：无对应资源（MMT 新增）

#### 制造 乌兹冲锋枪（`MMT_BuildPDW`）

- **MMT**：冲锋枪部件×1 + 武器部件×1 + 工业零件(ComponentIndustrial)×6 + [MMT_MetallicBar]×20 + [Leathers]×10 -> Gun_MachinePistol×1 @ — ｜ 工作量=13600 ｜ 研究:BlowbackOperation(BlowbackOperation)，技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作“帕拉军工”P14 手枪（`MMT_BuildParaOrdnancePFourteenFortyfive`）

- **MMT**：手枪部件×1 + 武器部件×4 + 工业零件(ComponentIndustrial)×3 + [MMT_MetallicBar]×12 + 塑料×12 + [Leathers]×10 -> Gun_Autopistol×1 @ — ｜ 工作量=8800 ｜ 研究:Gunsmithing(Gunsmithing)，技能:Crafting≥7
- **HSK**：无对应资源（MMT 新增）

#### 制造 雷明顿870霰弹枪（`MMT_BuildPumpShotgun`）

- **MMT**：霰弹枪部件×1 + 武器部件×1 + 工业零件(ComponentIndustrial)×6 + [MMT_MetallicBar]×20 + [Leathers]×7 -> Gun_PumpShotgun×1 @ — ｜ 工作量=12000 ｜ 研究:GasOperation(GasOperation)，技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作RPG-7火箭筒（`MMT_BuildRPG`）

- **MMT**：发射器部件×1 + 武器部件×7 + 工业零件(ComponentIndustrial)×7 + [MMT_MetallicBar]×26 + 塑料×25 -> RPG-7火箭筒×1 @ — ｜ 工作量=23000 ｜ 研究:火箭弹 I(MMT_Rocketry1)，技能:Crafting≥13
- **HSK**：无对应资源（MMT 新增）

#### 制作FN SCAR-H突击步枪（`MMT_BuildSCAR_H`）

- **MMT**：步枪部件×1 + 武器部件×4 + 工业零件(ComponentIndustrial)×5 + [MMT_MetallicBar]×16 + 塑料×20 + [Leathers]×10 -> FN SCAR-H突击步枪×1 @ — ｜ 工作量=19200 ｜ 研究:步枪 III(MMT_RiflesMaster)，技能:Crafting≥15
- **HSK**：无对应资源（MMT 新增）

#### 制作西格SG553突击步枪（`MMT_BuildSG553Gun`）

- **MMT**：步枪部件×1 + 武器部件×4 + 工业零件(ComponentIndustrial)×5 + [MMT_MetallicBar]×16 + 塑料×20 + [Leathers]×10 -> 西格SG553突击步枪×1 @ — ｜ 工作量=19500 ｜ 研究:步枪 III(MMT_RiflesMaster)，技能:Crafting≥15
- **HSK**：无对应资源（MMT 新增）

#### 制造 MP5K冲锋枪（`MMT_BuildSkorpionSMG`）

- **MMT**：冲锋枪部件×1 + 武器部件×3 + 工业零件(ComponentIndustrial)×6 + [MMT_MetallicBar]×20 + [Leathers]×6 -> MP5K冲锋枪×1 @ — ｜ 工作量=15600 ｜ 研究:BlowbackOperation(BlowbackOperation)，技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作M24狙击步枪（`MMT_BuildSniperRifle`）

- **MMT**：狙击枪部件×1 + 武器部件×9 + 工业零件(ComponentIndustrial)×9 + [MMT_MetallicBar]×15 + 塑料×22 + [Leathers]×7 -> Gun_SniperRifle×1 @ — ｜ 工作量=16600 ｜ 研究:PrecisionRifling(PrecisionRifling)，技能:Crafting≥13
- **HSK**：无对应资源（MMT 新增）

#### 制作司芬克斯AT2000手枪（`MMT_BuildSphinxPistol`）

- **MMT**：手枪部件×1 + 武器部件×4 + 工业零件(ComponentIndustrial)×3 + [MMT_MetallicBar]×12 + 塑料×10 + [Leathers]×5 -> 司芬克斯2000手枪×1 @ — ｜ 工作量=8800 ｜ 研究:Gunsmithing(Gunsmithing)，技能:Crafting≥9
- **HSK**：无对应资源（MMT 新增）

#### 制造 “打击者”霰弹枪（`MMT_BuildStrikerShotgun`）

- **MMT**：霰弹枪部件×1 + 武器部件×4 + 工业零件(ComponentIndustrial)×4 + [MMT_MetallicBar]×15 + 塑料×15 + [Leathers]×8 -> Gun_ChainShotgun×1 @ — ｜ 工作量=16200 ｜ 研究:枪械 II(MMT_GunsAdvanced)，技能:Crafting≥10
- **HSK**：无对应资源（MMT 新增）

#### 制造 SRS99反器材狙击步枪（`MMT_BuildTAMSR`）

- **MMT**：先进狙击枪部件×1 + 武器部件×6 + 工业零件(ComponentIndustrial)×15 + [MMT_MetallicBar]×26 + 塑料×25 + [Leathers]×12 -> SRS99反器材狙击步枪×1 @ — ｜ 工作量=23000 ｜ 研究:狙击步枪 III(MMT_SnipersAdvanced)，技能:Crafting≥18
- **HSK**：无对应资源（MMT 新增）

#### 制造 TMP消声冲锋枪（`MMT_BuildTMPMachinePistol`）

- **MMT**：冲锋枪部件×1 + 武器部件×2 + 工业零件(ComponentIndustrial)×6 + [MMT_MetallicBar]×20 + [Leathers]×7 -> TMP消声冲锋枪×1 @ — ｜ 工作量=15000 ｜ 研究:BlowbackOperation(BlowbackOperation)，技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制造 M90近程突击霰弹枪（`MMT_BuildTacticalAutoshotgun`）

- **MMT**：霰弹枪部件×1 + 武器部件×9 + 工业零件(ComponentIndustrial)×8 + [MMT_MetallicBar]×28 + 塑料×20 + [Leathers]×9 -> M90近程突击霰弹枪×1 @ — ｜ 工作量=19000 ｜ 研究:枪械 II(MMT_GunsAdvanced)，技能:Crafting≥14
- **HSK**：无对应资源（MMT 新增）

#### 制作MA5 ICWS突击步枪（`MMT_BuildTacticalCombatrifle`）

- **MMT**：步枪部件×1 + 武器部件×7 + 工业零件(ComponentIndustrial)×9 + [MMT_MetallicBar]×26 + 塑料×20 + [Leathers]×10 -> MA5 ICWS突击步枪×1 @ — ｜ 工作量=20000 ｜ 研究:步枪 III(MMT_RiflesMaster)，技能:Crafting≥13
- **HSK**：无对应资源（MMT 新增）

#### 制造 M45战术霰弹枪（`MMT_BuildTacticalShotgun`）

- **MMT**：霰弹枪部件×1 + 武器部件×6 + 工业零件(ComponentIndustrial)×5 + [MMT_MetallicBar]×20 + 塑料×15 + [Leathers]×8 -> M45战术霰弹枪×1 @ — ｜ 工作量=17500 ｜ 研究:枪械 II(MMT_GunsAdvanced)，技能:Crafting≥12
- **HSK**：无对应资源（MMT 新增）

#### 制作TEC-9冲锋手枪（`MMT_BuildTecnine`）

- **MMT**：手枪部件×1 + 武器部件×5 + 工业零件(ComponentIndustrial)×3 + [MMT_MetallicBar]×12 + 塑料×12 + [Leathers]×12 -> TEC-9冲锋手枪×1 @ — ｜ 工作量=9200 ｜ 研究:BlowbackOperation(BlowbackOperation)，技能:Crafting≥7
- **HSK**：无对应资源（MMT 新增）

#### 制造 UMP45冲锋枪（`MMT_BuildUMP45Gun`）

- **MMT**：冲锋枪部件×1 + 武器部件×4 + 工业零件(ComponentIndustrial)×4 + [MMT_MetallicBar]×16 + 塑料×15 + [Leathers]×6 -> UMP45冲锋枪×1 @ — ｜ 工作量=14900 ｜ 研究:BlowbackOperation(BlowbackOperation)，技能:Crafting≥6
- **HSK**：无对应资源（MMT 新增）

#### 制作USC半自动卡宾枪（`MMT_BuildUSC`）

- **MMT**：步枪部件×1 + 武器部件×6 + 工业零件(ComponentIndustrial)×5 + [MMT_MetallicBar]×15 + 塑料×15 + [Leathers]×7 -> HK USC半自动卡宾枪×1 @ — ｜ 工作量=14000 ｜ 研究:枪械 II(MMT_GunsAdvanced)，技能:Crafting≥7
- **HSK**：无对应资源（MMT 新增）

#### 制造 K10“短剑”冲锋枪（`MMT_BuildVector`）

- **MMT**：冲锋枪部件×1 + 武器部件×4 + 工业零件(ComponentIndustrial)×4 + [MMT_MetallicBar]×15 + 塑料×15 + [Leathers]×6 -> K10“短剑”冲锋枪×1 @ — ｜ 工作量=15600 ｜ 研究:BlowbackOperation(BlowbackOperation)，技能:Crafting≥7
- **HSK**：无对应资源（MMT 新增）

#### 制作维克多CP1手枪（`MMT_BuildVektorCP`）

- **MMT**：手枪部件×1 + 武器部件×2 + 工业零件(ComponentIndustrial)×4 + [MMT_SLDBar] 或 [MMT_USLDBar]×15 + [Leathers]×6 -> 维克多CP1手枪×1 @ — ｜ 工作量=8800 ｜ 研究:Gunsmithing(Gunsmithing)，技能:Crafting≥8
- **HSK**：无对应资源（MMT 新增）

#### 制造 瓦尔特WA2000狙击步枪（`MMT_BuildWA2000SpecialistRifle`）

- **MMT**：狙击枪部件×1 + 武器部件×12 + 工业零件(ComponentIndustrial)×12 + [MMT_MetallicBar]×25 + 塑料×20 + [Leathers]×11 -> 瓦尔特WA2000狙击步枪×1 @ — ｜ 工作量=21000 ｜ 研究:PrecisionRifling(PrecisionRifling)，技能:Crafting≥16
- **HSK**：无对应资源（MMT 新增）

#### 制作XM8军用步枪（`MMT_BuildXM8MilitaryRifle`）

- **MMT**：步枪部件×1 + 武器部件×6 + 工业零件(ComponentIndustrial)×8 + [MMT_MetallicBar]×22 + 塑料×20 + [Leathers]×11 -> XM8军用步枪×1 @ — ｜ 工作量=20000 ｜ 研究:步枪 III(MMT_RiflesMaster)，技能:Crafting≥14
- **HSK**：无对应资源（MMT 新增）

#### 制作M60E4通用机枪（`MMT_Build_M60GPMG`）

- **MMT**：重型武器部件×1 + 武器部件×8 + 工业零件(ComponentIndustrial)×10 + [MMT_MetallicBar]×35 + 塑料×30 -> M60E4通用机枪×1 @ — ｜ 工作量=24000 ｜ 研究:MultibarrelWeapons(MultibarrelWeapons)，技能:Crafting≥13
- **HSK**：无对应资源（MMT 新增）

### 3.45 未来武器（Weapons_Futuristic）

#### 制造A-1BW黑寡妇（`MMT_BuildBlackWidow`）

- **MMT**：光束武器部件×1 + 动力电池×1 + 武器部件×7 + 超级零部件×8 + [MMT_USLDBar]×20 + 塑料×35 -> A-1BW“黑寡妇”×1 @ — ｜ 工作量=27000 ｜ 研究:激光武器 II(MMT_DirectedEnergyWeapons2)，技能:Crafting≥17
- **HSK**：无对应资源（MMT 新增）

#### 制作M12“仲裁者”光束枪（`MMT_BuildBurstLaserRifle`）

- **MMT**：光束武器部件×1 + 武器部件×9 + 超级零部件×9 + [MMT_USLDBar]×25 + 塑料×40 -> M12“仲裁者”光束枪×1 @ — ｜ 工作量=25000 ｜ 研究:激光武器 II(MMT_DirectedEnergyWeapons2)，技能:Crafting≥17
- **HSK**：无对应资源（MMT 新增）

#### 制作R3“溶媒”电荷步枪（`MMT_BuildChargeRifle`）

- **MMT**：电荷武器部件×1 + 武器部件×5 + 高级零部件×10 + [MMT_USLDBar]×20 + 塑料×27 -> Gun_ChargeRifle×1 @ — ｜ 工作量=27000 ｜ 研究:激光武器 I(MMT_DirectedEnergyWeapons1)，技能:Crafting≥14
- **HSK**：无对应资源（MMT 新增）

#### 制作M10“铆钉”光束枪（`MMT_BuildHeavyLaserRifle`）

- **MMT**：光束武器部件×1 + 武器部件×8 + 超级零部件×9 + [MMT_USLDBar]×22 + 塑料×35 -> M10“铆钉”光束枪×1 @ — ｜ 工作量=24000 ｜ 研究:激光武器 II(MMT_DirectedEnergyWeapons2)，技能:Crafting≥16
- **HSK**：无对应资源（MMT 新增）

#### 制作M8“亡魂”光束枪（`MMT_BuildLaserRifle`）

- **MMT**：光束武器部件×1 + 武器部件×6 + 高级零部件×9 + [MMT_USLDBar]×20 + 塑料×35 -> M8“亡魂”光束枪×1 @ — ｜ 工作量=23000 ｜ 研究:激光武器 I(MMT_DirectedEnergyWeapons1)，技能:Crafting≥15
- **HSK**：无对应资源（MMT 新增）

#### 制作M6“螳螂”光束枪（`MMT_BuildMantis`）

- **MMT**：光束武器部件×1 + 武器部件×7 + 高级零部件×9 + [MMT_USLDBar]×20 + 塑料×35 -> Gun_ChargeLance×1 @ — ｜ 工作量=24000 ｜ 研究:激光武器 I(MMT_DirectedEnergyWeapons1)，技能:Crafting≥14
- **HSK**：无对应资源（MMT 新增）

#### 制作C3“巫师”（`MMT_BuildPlasmaCarbine`）

- **MMT**：离子武器部件×1 + 武器部件×6 + 高级零部件×10 + [MMT_USLDBar]×25 + 塑料×35 -> C3“巫师”×1 @ — ｜ 工作量=26000 ｜ 研究:激光武器 I(MMT_DirectedEnergyWeapons1)，技能:Crafting≥15
- **HSK**：无对应资源（MMT 新增）

#### 制作C1“晋升”（`MMT_BuildPlasmaPistol`）

- **MMT**：离子武器部件×1 + 武器部件×4 + 高级零部件×8 + [MMT_USLDBar]×12 + 塑料×20 -> C1“晋升”×1 @ — ｜ 工作量=18000 ｜ 研究:激光武器 I(MMT_DirectedEnergyWeapons1)，技能:Crafting≥14
- **HSK**：无对应资源（MMT 新增）

#### 制作C2“月咒”（`MMT_BuildPlasmaPrecision`）

- **MMT**：离子武器部件×1 + 武器部件×6 + 超级零部件×10 + [MMT_USLDBar]×22 + 塑料×35 -> C2“月咒”×1 @ — ｜ 工作量=25000 ｜ 研究:激光武器 II(MMT_DirectedEnergyWeapons2)，技能:Crafting≥16
- **HSK**：无对应资源（MMT 新增）

#### 制作C7“灾引”（`MMT_BuildPlasmaRifle`）

- **MMT**：离子武器部件×1 + 武器部件×6 + 超级零部件×10 + [MMT_USLDBar]×22 + 塑料×35 -> C7“灾引”×1 @ — ｜ 工作量=27000 ｜ 研究:激光武器 II(MMT_DirectedEnergyWeapons2)，技能:Crafting≥17
- **HSK**：无对应资源（MMT 新增）

#### 制作C5“魔咒”（`MMT_BuildPlasmaShotgun`）

- **MMT**：离子武器部件×1 + 武器部件×7 + 超级零部件×11 + [MMT_USLDBar]×22 + 塑料×35 -> C5“魔咒”×1 @ — ｜ 工作量=26000 ｜ 研究:激光武器 II(MMT_DirectedEnergyWeapons2)，技能:Crafting≥17
- **HSK**：无对应资源（MMT 新增）

#### 制作R6“撕裂者”电荷步枪（`MMT_BuildSplitter`）

- **MMT**：电荷武器部件×1 + 武器部件×6 + 超级零部件×12 + 斯特合金×7 + [MMT_USLDBar]×22 + 塑料×35 -> R6“撕裂者”电荷步枪×1 @ — ｜ 工作量=30000 ｜ 研究:激光武器 II(MMT_DirectedEnergyWeapons2)，技能:Crafting≥15
- **HSK**：无对应资源（MMT 新增）

#### 制作温压手榴弹（`MMT_MakeFusionGrenades`）

- **MMT**：[MMT_MetallicBar]×15 + 武器部件×3 + 高级零部件×3 + 光束武器部件×1 -> 温压手榴弹×5 @ — ｜ 工作量=7000 ｜ 研究:ChargedShot(ChargedShot)，技能:Crafting≥14
- **HSK**：无对应资源（MMT 新增）

#### 制作电荷手榴弹（`MMT_MakeGrenadeChargedFrag`）

- **MMT**：[MMT_MetallicBar]×15 + 武器部件×3 + 高级零部件×3 + 电荷武器部件×1 -> 电荷手榴弹×5 @ — ｜ 工作量=7000 ｜ 研究:ChargedShot(ChargedShot)，技能:Crafting≥14
- **HSK**：无对应资源（MMT 新增）

#### 制作等离子手榴弹（`MMT_MakePlasmaGrenades`）

- **MMT**：[MMT_MetallicBar]×15 + 武器部件×3 + 高级零部件×3 + 离子武器部件×1 -> 等离子手榴弹×5 @ — ｜ 工作量=7000 ｜ 研究:ChargedShot(ChargedShot)，技能:Crafting≥14
- **HSK**：无对应资源（MMT 新增）

### 3.46 木材（Wood）

#### 加工木板（`MMT_MakeWoodPlanks_Hand`）

- **MMT**：原木(WoodLog)×10 -> 木板×15 @ 手工锯台 ｜ 工作量=1200 ｜ 研究:木工加工(MMT_Woodworking)，技能:Crafting≥3
- **HSK** `MakeWoodPlanks_Hand`：原木(WoodLog)×10 -> 木板(WoodPlank)×15 @ 手工锯台(TableSawmillHand) ｜ 工作量=1200 ｜ 研究:Craft_0，技能:Crafting≥3
- **对比**：数值一致

#### 加工柴火（`MMT_MakeKindling_Hand`）

- **MMT**：原木(WoodLog)×10 -> 柴火×20 @ 手工锯台 ｜ 工作量=500 ｜ 研究:木工加工(MMT_Woodworking)
- **HSK** `MakeKindling_Hand`：[Wooden]×10 -> 柴火(Kindling)×20 @ 手工锯台(TableSawmillHand) ｜ 工作量=500 ｜ 研究:Craft_0
- **对比**：数值一致

#### 制作木炭（`MMT_MakeCharcoal_Hand`）

- **MMT**：原木(WoodLog)×25 -> 木炭×20 @ 窑炉 ｜ 工作量=1600 ｜ 研究:木炭烧制(MMT_CharcoalBurning)
- **HSK** `MakeCharcoal_Electric`：[Wooden]×25 -> 木炭(Charcoal)×20 @ ElectricSmelter ｜ 工作量=800 ｜ 研究:Metals_C1，技能:Crafting≥4
- **对比**：工作量 1600 vs HSK 800

#### 加工竹板（`MMT_MakeBambooPlanks_Hand`）

- **MMT**：竹节×10 -> 竹板×15 @ 手工锯台 ｜ 工作量=1200 ｜ 研究:木工加工(MMT_Woodworking)，技能:Crafting≥6
- **HSK** `MakeBambooPlanks_Hand`：竹节(Bamboo)×10 -> 竹板(BambooPlank)×15 @ 手工锯台(TableSawmillHand) ｜ 工作量=1200 ｜ 研究:Craft_0，技能:Crafting≥6
- **对比**：数值一致

#### 加工红木木板（`MMT_MakeRedWoodPlanks_Hand`）

- **MMT**：红木×10 -> 红木木板×15 @ 手工锯台 ｜ 工作量=1200 ｜ 研究:木工加工(MMT_Woodworking)，技能:Crafting≥3
- **HSK** `MakeRedWoodPlanks_Hand`：红木(RedWoodLog)×10 -> 红木木板(RedWoodPlank)×15 @ 手工锯台(TableSawmillHand) ｜ 工作量=1200 ｜ 研究:Craft_0，技能:Crafting≥3
- **对比**：数值一致

### 3.47 MMT_Items_NaturalOrgans（MMT_Items_NaturalOrgans）

#### 安装眼球（`MMT_InstallNaturalEye`）

- **MMT**：眼球×1 -> — @ — ｜ 工作量=0
- **HSK**：无对应资源（MMT 新增）

#### 安装耳朵（`MMT_InstallNaturalEar`）

- **MMT**：耳朵×1 -> — @ — ｜ 工作量=0
- **HSK**：无对应资源（MMT 新增）

#### 安装鼻子（`MMT_InstallNaturalNose`）

- **MMT**：鼻子×1 -> — @ — ｜ 工作量=0
- **HSK**：无对应资源（MMT 新增）

#### 安装胃（`MMT_InstallNaturalStomach`）

- **MMT**：胃×1 -> — @ — ｜ 工作量=0 ｜ 技能:Medicine≥8
- **HSK**：无对应资源（MMT 新增）

## 4. HSK 有而 MMT 未实现的配方（限于 MMT 涉及的资源）

以下 HSK 配方产出 MMT 已涉及的资源，但 MMT 尚未实现对应配方，可作为后续补全清单。

### 4.1 灰烬(Ash)

- `BurnThings`：[Wooden] 或 [Woody] 或 [Textiles] 或 [Leathers]×20 -> 灰烬(Ash)×3 @ Campfire, ElectricCrematorium, Kiln ｜ 工作量=400 ｜ 研究:Craft_0 ｜ **MMT 未实现**
- `CremateCorpse`：— -> 灰烬(Ash)×4 @ Campfire, ElectricCrematorium, Kiln ｜ 工作量=600 ｜ 研究:Craft_0 ｜ **MMT 未实现**
- `CremateCorpseCampfire`：[Corpses]×1 -> 灰烬(Ash)×4 ｜ 工作量=800 ｜ 研究:Craft_0 ｜ **MMT 未实现**

### 4.2 木炭(Charcoal)

- `MakeCharcoal_Hand`：[Wooden]×25 -> 木炭(Charcoal)×20 @ Campfire, Kiln, 熔炉(TableFurnace) ｜ 工作量=1600 ｜ 研究:Craft_B1 ｜ **MMT 未实现**

### 4.3 塑料(Plastic)

- `MakePlasticSulphate`：聚合物(Polymers)×20 + 硫酸盐(Sulphates)×5 -> 塑料(Plastic)×20 @ 石化产品实验室(TableChemlab) ｜ 工作量=2400 ｜ 技能:Crafting≥10 ｜ **MMT 未实现**
- `MakePlasticSulphateBulk`：聚合物(Polymers)×60 + 硫酸盐(Sulphates)×15 -> 塑料(Plastic)×60 @ 石化产品实验室(TableChemlab) ｜ 工作量=2400 ｜ 技能:Crafting≥10 ｜ **MMT 未实现**

### 4.4 合成橡胶(Rubber)

- `VulcanizeRubber`：天然橡胶(RawCaoutchouc)×30 + 灰烬(Ash) 或 硫磺(Sulfur) 或 硫酸盐(Sulphates)×3 -> 合成橡胶(Rubber)×10 @ Kiln, 石化产品实验室(TableChemlab) ｜ 工作量=800 ｜ 研究:BiofuelRefining，技能:Crafting≥10 ｜ **MMT 未实现**

### 4.5 碎石(CrushedStone)

- `MakeCrushedStone_Electric_Chunk`：[StoneChunks]×1 -> 碎石(CrushedStone)×32 @ TableMachining ｜ 工作量=1200 ｜ **MMT 未实现**
- `MakeCrushedStone_Hand`：[StoneBlocks]×20 -> 碎石(CrushedStone)×20 @ TableStonecutter ｜ 工作量=1200 ｜ **MMT 未实现**
- `MakeCrushedStone_Hand_Chunk`：[StoneChunks]×1 -> 碎石(CrushedStone)×32 @ TableStonecutter ｜ 工作量=2400 ｜ **MMT 未实现**

### 4.6 沙(SandResource)

- `MakeSand_Electric_Chunk`：[StoneChunks]×1 -> 沙(SandResource)×80 @ TableMachining ｜ 工作量=1500 ｜ **MMT 未实现**
- `MakeSand_Hand`：碎石(CrushedStone)×10 -> 沙(SandResource)×25 @ TableStonecutter ｜ 工作量=600 ｜ 研究:Stonecutting ｜ **MMT 未实现**
- `MakeSand_Hand_Chunk`：[StoneChunks]×1 -> 沙(SandResource)×80 @ TableStonecutter ｜ 工作量=3000 ｜ 研究:Stonecutting ｜ **MMT 未实现**

### 4.7 表面活性剂(Surfactant)

- `MakeSurfactant_CoconutSubstitute`：盐(Salt)×10 + 硫磺(Sulfur)×15 + 椰子(RawCoconut)×25 -> 表面活性剂(Surfactant)×50 @ Brewery, DrugLab, ElectricBrewery ｜ 工作量=4000 ｜ 研究:Firefoam，技能:Crafting≥12, Intellectual≥4 ｜ **MMT 未实现**

### 4.8 先进机械组件(AdvMechanism)

- `MakeAdvMechanism_Hand`：[USLDBar]×30 + 高级零件(ComponentAdvanced)×10 + 人造纤维(SyntheticFibers)×5 -> 先进机械组件(AdvMechanism)×5 @ FabricationBench ｜ 工作量=3200 ｜ 研究:Components_D1，技能:Crafting≥13 ｜ **MMT 未实现**

### 4.9 集成电路(Electronics)

- `DeconstructPersonalShield`：Apparel_ShieldBelt 或 Apparel_ShieldGuardian×1 -> 高级零件(ComponentAdvanced)×8 + 集成电路(Electronics)×1 @ TableRecycling ｜ 工作量=1000 ｜ 技能:Crafting≥10 ｜ **MMT 未实现**

### 4.10 机械组件(Mechanism)

- `MakeSimpleMechanism_Hand`：[SLDBar]×30 + 工业零件(ComponentIndustrial)×10 -> 机械组件(Mechanism)×5 @ FabricationBench ｜ 工作量=1800 ｜ 技能:Crafting≥4 ｜ **MMT 未实现**

### 4.11 绘画用品(PaintingSupplies)

- `CookPaintDye`：Dye×10 + [Woody]×2 -> 绘画用品(PaintingSupplies)×1 @ ElectricStove, FueledStove ｜ 工作量=550 ｜ 研究:Art_A1，技能:Crafting≥5 ｜ **MMT 未实现**

### 4.12 原始零部件(ComponentMedieval)

- `Make_ComponentMedievalBronze`：[SLDBar] 或 [HCMBar] 或 [PRSBar]×10 -> 原始零部件(ComponentMedieval)×10 @ AdvToolBench, CraftingSpot, FabricationBench ｜ 工作量=900 ｜ 研究:Craft_0 ｜ **MMT 未实现**

### 4.13 钢筋混凝土(ReinforcedConcrete)

- `MakeReinforcedConcrete_Hand`：[Metallic]×10 + 混凝土(ConcreteResource)×10 -> 钢筋混凝土(ReinforcedConcrete)×8 @ TableStonecutter ｜ 工作量=1600 ｜ 研究:Concrete_C1，技能:Crafting≥4 ｜ **MMT 未实现**

### 4.14 电线(Wire)

- `MakeWires_Hand`：[HCMBar]×10 -> 电线(Wire)×20 @ FabricationBench ｜ 工作量=800 ｜ 研究:Craft_0，技能:Crafting≥3 ｜ **MMT 未实现**

### 4.15 绷带包(Bandagekit)

- `MakeBandageKitBulk`：[BTextiles]×30 -> 绷带包(Bandagekit)×3 @ ElectricTailoringBench, HandTailoringBench, 手工制药台(meditable) ｜ 工作量=750 ｜ 研究:Medicine_A2，技能:Medicine≥2, Crafting≥2 ｜ **MMT 未实现**

### 4.16 粗制绷带(Bandagekitcrude)

- `MakeBandagekitcrudeBulk`：[BTextiles]×21 -> 粗制绷带(Bandagekitcrude)×3 @ CraftingSpot, ElectricTailoringBench, HandTailoringBench, LeatherworkerTable, 手工制药台(meditable) ｜ 工作量=450 ｜ 研究:Medicine_A1，技能:Medicine≥1, Crafting≥1 ｜ **MMT 未实现**


## 5. 建筑造价对比

- 跳过矿脉（见第 2 节）与炮塔（属武器范畴，见 [mmt-weapons.md](mmt-weapons.md)）；`[类别]×n` 为 stuff 材料（costStuffCount）；功耗/工作量列格式 `功率W / WorkToBuild`。
- MMT 建筑普遍继承原版 `BuildingBase`（造价/尺寸都在子类上，无需父类回填）；HSK 侧已沿 ParentName 链合并。

| MMT 建筑 | 尺寸 | MMT 造价 | MMT 功耗/工作量 | HSK 对应 | HSK 造价 | HSK 功耗/工作量 | 对比 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 挖盐点(`MMT_SaltMine`) | (1,1) | — | 2500 | — | — | — | MMT 新增 |
| 自动种植机(`MMT_AutoFarm`) | (5,5) | 钢(Steel)×200 + 工业零件(ComponentIndustrial)×8 + 机械组件×4 + 电子元件×4 | 1500W / 8000 | — | — | — | MMT 新增 |
| 自动研磨机(`MMT_AutoGrinder`) | (2,2) | 钢(Steel)×80 + 机械组件×6 + 工业零件(ComponentIndustrial)×4 | 500W / 4000 | — | — | — | MMT 新增 |
| 自动筛子(`MMT_AutoSieve`) | (2,2) | 机械组件×4 + 工业零件(ComponentIndustrial)×4 + [金属]×80 | 400W / 3500 | — | — | — | MMT 新增 |
| 矿料进料口(`MMT_Hopper`) | — | 钢(Steel)×15 + 机械组件×2 | 300 | — | — | — | MMT 新增 |
| 假肢工作台(`MMT_BasicProstheticsTable`) | (2,1) | 工业零件(ComponentIndustrial)×12 + 机械组件×8 + [金属/木质]×120 | 350W / 3700 | — | — | — | MMT 新增 |
| 仿生体工作台(`MMT_BionicsTable`) | (3,1) | 人造纤维×25 + 玻璃块×25 + 集成电路×15 + 高级零部件×5 + [金属/木质]×160 | 950W / 8500 | — | — | — | MMT 新增 |
| 器官培养舱(`MMT_OrganVat`) | (2,2) | 合成橡胶×35 + 人造纤维×25 + 玻璃块×25 + 电子元件×5 | 700W / 6000 | — | — | — | MMT 新增 |
| 原始假肢工作台(`MMT_PrimitiveProstheticsTable`) | (3,1) | [石质/木质]×80 | 3700 | — | — | — | MMT 新增 |
| 人造器官组装台(`MMT_SyntheticsTable`) | (3,1) | 塑料×65 + 人造纤维×20 + 集成电路×6 + 高级零部件×5 + [金属/木质]×135 | 850W / 5500 | — | — | — | MMT 新增 |
| 神经机械体工作台(`MMT_UpgradingStation`) | (3,1) | 人造纤维×45 + 微芯片集成电路×5 + 高级零部件×7 + 先进机械组件×10 + [金属/木质]×250 | 1350W / 9000 | cybernetics workbench(`UpgradingStation`) | 人造纤维(SyntheticFibers)×45 + 微芯片集成电路(Microchips)×5 + 高级零部件(ComponentSpacer)×7 + 先进机械组件(AdvMechanism)×10 + [RuggedMetallic]×250 | 1350W / 9000 | 一致 |
| 充能台(`MMT_ChargingStation`) | (1,1) | 钢(Steel)×60 + 工业零件(ComponentIndustrial)×4 + 电线×10 | 1500W / 3000 | — | — | — | MMT 新增 |
| 自动采石机(`MMT_AutoChunkDrill`) | (2,2) | 钢(Steel)×150 + 机械组件×4 + 工业零件(ComponentIndustrial)×4 + 电子元件×2 | 800W / 6000 | — | — | — | MMT 新增 |
| 手动采石机(`MMT_ChunkDrill`) | (2,2) | 原木(WoodLog)×40 + 钢(Steel)×60 | 2500 | — | — | — | MMT 新增 |
| 电动采石机(`MMT_ElectricChunkDrill`) | (2,2) | 钢(Steel)×100 + 机械组件×2 + 工业零件(ComponentIndustrial)×2 | 400W / 4000 | — | — | — | MMT 新增 |
| 手动混凝土搅拌器(`MMT_ConcreteMixer`) | (2,1) | 工业零件(ComponentIndustrial)×5 + [金属]×135 | 1600 | hand concrete mixer(`ConcreteMixer`) | 工业零件(ComponentIndustrial)×5 + 机械组件(Mechanism)×5 + [StrongMetallic]×135 | 1600 | HSK 多 机械组件(Mechanism)×5 |
| 电动混凝土搅拌机(`MMT_EConcreteMixer`) | (2,1) | 合成橡胶×45 + 工业零件(ComponentIndustrial)×10 + 电子元件×5 + 机械组件×5 + [金属]×115 | 500W / 5000 | electric concrete mixer(`EConcreteMixer`) | 合成橡胶(Rubber)×45 + 工业零件(ComponentIndustrial)×10 + 电子元件(ElectronicComponents)×5 + 机械组件(Mechanism)×5 + [StrongMetallic]×115 | 500W / 5000 | 一致 |
| 高级药物合成台(`MMT_AdvDrugLab`) | (3,2) | 塑料×40 + 玻璃块×30 + 微芯片集成电路×2 + 高级零部件×6 + 太空零件(ComponentSpacer)×5 + [金属]×100 | 1500W / 6000 | synthetic organ assembler(`TableSynthetics`) | 塑料(Plastic)×65 + 人造纤维(SyntheticFibers)×20 + 集成电路(Electronics)×6 + 高级零部件(ComponentSpacer)×5 + [RuggedMetallic/木质]×135 | 850W / 5500 | 材料量 100 vs 135；塑料 40 vs 65；MMT 多 玻璃块×30；MMT 多 微芯片集成电路×2；高级零部件 6 vs 5；HSK 多 人造纤维(SyntheticFibers)×20；HSK 多 集成电路(Electronics)×6；功耗 1500 vs 850；工作量 6000 vs 5500 |
| Boss 召唤器（DEV）(`MMT_BossSummoner`) | (1,1) | 钢(Steel)×5 | 100 | — | — | — | MMT 新增 |
| 副本 Boss 锚点(`MMT_DungeonBossAnchor`) | (1,1) | 钢(Steel)×2 | 50 | — | — | — | MMT 新增 |
| 副本守卫锚点(`MMT_DungeonGuardAnchor`) | (1,1) | 钢(Steel)×2 | 50 | — | — | — | MMT 新增 |
| 电弧炉(`MMT_ElectricArcFurnace`) | (3,3) | 钢筋混凝土×50 + 工业零件(ComponentIndustrial)×15 + 电子元件×6 + [金属]×180 | 2500W / 4500 | electric arc furnace(`EAF`) | 钢筋混凝土(ReinforcedConcrete)×50 + 工业零件(ComponentIndustrial)×15 + 机械组件(Mechanism)×10 + 电子元件(ElectronicComponents)×6 + [RuggedMetallic]×180 | 2500W / 4500 | HSK 多 机械组件(Mechanism)×10 |
| 电子器件工作台(`MMT_ElectricElectronicsTable`) | (3,1) | 铜×40 + 工业零件(ComponentIndustrial)×10 + [金属]×140 | 600W / 2750 | electronics table(`TableElectronics`) | 铜(CopperBar)×40 + 工业零件(ComponentIndustrial)×10 + 机械组件(Mechanism)×10 + [RuggedMetallic]×140 | 600W / 2750 | HSK 多 机械组件(Mechanism)×10 |
| 石化产品实验室(`MMT_ElectricChemLab`) | (4,5) | 钢筋混凝土×40 + 玻璃块×50 + 工业零件(ComponentIndustrial)×20 + 电子元件×5 + [金属]×130 | 450W / 5500 | — | — | — | MMT 新增 |
| 电动木炭窑(`MMT_ElectricCharcoalKiln`) | (3,3) | 工业零件(ComponentIndustrial)×5 + 电子元件×3 + [石质]×180 | 1500W / 3000 | — | — | — | MMT 新增 |
| 电动锯木台(`MMT_ElectricSawmill`) | (3,1) | 工业零件(ComponentIndustrial)×10 + 电子元件×5 + [金属]×150 | 600W / 5000 | electric sawmill(`TableSawmillElectric`) | 工业零件(ComponentIndustrial)×10 + 电子元件(ElectronicComponents)×5 + 机械组件(Mechanism)×5 + [StrongMetallic]×150 | 600W / 5000 | HSK 多 机械组件(Mechanism)×5 |
| 电子器件工作台(`MMT_HandElectronicsTable`) | (3,3) | 工业零件(ComponentIndustrial)×5 + [金属]×140 | 2200 | electronics table(`TableElectronics`) | 铜(CopperBar)×40 + 工业零件(ComponentIndustrial)×10 + 机械组件(Mechanism)×10 + [RuggedMetallic]×140 | 600W / 2750 | 工业零件(ComponentIndustrial) 5 vs 10；HSK 多 铜(CopperBar)×40；HSK 多 机械组件(Mechanism)×10；功耗 — vs 600；工作量 2200 vs 2750 |
| 精英能量墙(`MMT_EliteShieldWall`) | (1,1) | — | — | — | — | — | MMT 新增 |
| 敌意感应开关(`MMT_EnemyDetectorSwitch`) | — | 钢(Steel)×25 + 工业零件(ComponentIndustrial)×1 | 300 | — | — | — | MMT 新增 |
| 晶体培养舱(`MMT_CrystalIncubator`) | (2,2) | 钢(Steel)×80 + 玻璃块×20 + 金(Gold)×20 + 先进机械组件×2 | 600W / 4000 | — | — | — | MMT 新增 |
| 能量聚能发电站(`MMT_EnergyConvergencePlant`) | (3,3) | 钢(Steel)×200 + 碳纤维锭×40 + 金(Gold)×30 + 先进机械组件×4 | -100000W / 10000 | — | — | — | MMT 新增 |
| 点火充能装置(`MMT_IgnitionCharger`) | (1,1) | 钢(Steel)×50 + 金(Gold)×10 + 工业零件(ComponentIndustrial)×2 | 50W / 2000 | — | — | — | MMT 新增 |
| 深空扫描仪(`MMT_DeepSpaceScanner`) | (3,3) | 钢(Steel)×150 + 矿物声纳模块×10 + 高级零部件×6 + 金(Gold)×20 | 3000W / 8000 | — | — | — | MMT 新增 |
| 医疗软子弹(`MMT_HealBolt`) | — | — | — | — | — | — | MMT 新增 |
| 小型治疗炮塔(`MMT_HealTurret`) | — | 钢(Steel)×20 + 太空零件(ComponentSpacer)×1 + 工业零件(ComponentIndustrial)×2 + [金属]×30 | 100W / 1800 | — | — | — | MMT 新增 |
| 医疗炮塔投射器(`MMT_HealTurret_Gun`) | — | — | — | — | — | — | MMT 新增 |
| 玻璃制作台(`MMT_GlassworksTable`) | (3,1) | 工业零件(ComponentIndustrial)×10 + [金属]×130 | 400W / 1600 | glassworks table(`GlassworkTable`) | 工业零件(ComponentIndustrial)×10 + 机械组件(Mechanism)×8 + [RuggedMetallic]×130 | 400W / 1600 | HSK 多 机械组件(Mechanism)×8 |
| 玻璃天窗框架(`MMT_SkylightFrame`) | (1,1) | 玻璃块×5 | 150 | — | — | — | MMT 新增 |
| 电动研磨机(`MMT_ElectricGrinder`) | (1,1) | 机械组件×4 + 工业零件(ComponentIndustrial)×2 + [金属]×50 | 300W / 1500 | — | — | — | MMT 新增 |
| 手动研磨机(`MMT_HandGrinder`) | (1,1) | [石质]×50 | 800 | — | — | — | MMT 新增 |
| 畜牧机器(`MMT_LivestockMachine`) | (2,2) | 钢(Steel)×120 + 工业零件(ComponentIndustrial)×8 + 电线×20 + 玻璃块×15 | 800W / 8000 | — | — | — | MMT 新增 |
| 魔法阵(`MMT_ManaCircle`) | (3,3) | 钢(Steel)×40 + 银(Silver)×120 + 工业零件(ComponentIndustrial)×4 | 3000 | — | — | — | MMT 新增 |
| 仪式烛台(`MMT_RitualCandle`) | (1,1) | 原木(WoodLog)×15 + 银(Silver)×10 | 600 | — | — | — | MMT 新增 |
| 魔晶立柱(`MMT_RitualCrystalPillar`) | (1,1) | 钢(Steel)×20 + 银(Silver)×40 + 工业零件(ComponentIndustrial)×1 | 1200 | — | — | — | MMT 新增 |
| 圣辉水晶塔(`MMT_RitualHolySpire`) | (1,1) | 银(Silver)×80 + 金(Gold)×20 + 太空零件(ComponentSpacer)×2 | 2400 | — | — | — | MMT 新增 |
| 无机物转化器(`MMT_MatterConverter`) | (3,3) | 人造纤维×50 + 高级零部件×12 + 先进机械组件×6 + 微芯片集成电路×4 + [金属]×280 | 2500W / 9000 | inorganic matter converter(`MatterConverter`) | 人造纤维(SyntheticFibers)×50 + 高级零部件(ComponentSpacer)×12 + 先进机械组件(AdvMechanism)×6 + 微芯片集成电路(Microchips)×4 + [RuggedMetallic]×280 | 2500W / 9000 | 一致 |
| 量子加工台(`MMT_Matterfab`) | (3,2) | 磁性材料×25 + 高级零部件×10 + 先进机械组件×10 + 微芯片集成电路×2 + [金属]×240 | 8000W / 10000 | quantum fabricator(`Matterfab`) | 磁性材料(MagneticMaterial)×25 + 高级零部件(ComponentSpacer)×10 + 先进机械组件(AdvMechanism)×10 + 微芯片集成电路(Microchips)×2 + [SolidMetallic]×240 | 20000W / 10000 | 功耗 8000 vs 20000 |
| 粒子对撞台(`MMT_ParticleCollider`) | (7,2) | 钢筋混凝土×150 + 磁性材料×20 + 生物合成材料×15 + 先进机械组件×12 + 微芯片集成电路×3 + [金属]×120 | 15000W / 12000 | hadron collider(`HadronCollider`) | 钢筋混凝土(ReinforcedConcrete)×150 + 磁性材料(MagneticMaterial)×20 + 生物合成材料(BiosyntheticMaterial)×15 + 先进机械组件(AdvMechanism)×12 + 微芯片集成电路(Microchips)×3 + [SolidMetallic]×120 | 1W / 12000 | 功耗 15000 vs 1 |
| 医疗注射炮台(`MMT_MedicalTurret`) | (2,2) | 钢(Steel)×80 + 工业零件(ComponentIndustrial)×5 + 电线×8 | 150W / 2500 | — | — | — | MMT 新增 |
| 晾晒架(`MMT_DryingRack`) | (2,1) | [木质/金属]×60 | 800 | drying rack(`DryingRack`) | 原始零部件(ComponentMedieval)×2 + [木质]×60 | 800 | HSK 多 原始零部件(ComponentMedieval)×2 |
| 电动晾晒架(`MMT_ElectricDryingRack`) | (2,2) | 工业零件(ComponentIndustrial)×4 + 电子元件×2 + [金属]×80 | 400W / 2500 | electric drying rack(`ElectricDryingRack`) | 工业零件(ComponentIndustrial)×7 + 电子元件(ElectronicComponents)×4 + 机械组件(Mechanism)×5 + 玻璃块(Glass)×25 + [StrongMetallic]×60 | 800W / 800 | 材料量 80 vs 60；工业零件(ComponentIndustrial) 4 vs 7；电子元件 2 vs 4；HSK 多 机械组件(Mechanism)×5；HSK 多 玻璃块(Glass)×25；功耗 400 vs 800；工作量 2500 vs 800 |
| 电动制药台(`MMT_ElectricMedicalTable`) | (3,1) | 玻璃块×60 + 合成橡胶×45 + 工业零件(ComponentIndustrial)×10 + 电子元件×5 + [金属/木质]×125 | 500W / 4000 | medical table(`meditable`) | 玻璃块(Glass)×60 + 合成橡胶(Rubber)×45 + 工业零件(ComponentIndustrial)×10 + 集成电路(Electronics)×5 + [StrongMetallic/木质/Plastic]×125 | 500W / 4000 | MMT 多 电子元件×5；HSK 多 集成电路(Electronics)×5 |
| 手工制药台(`MMT_MedicalTable`) | (3,1) | 玻璃块×20 + [金属/木质]×75 | 2000 | medical table(`meditable`) | 玻璃块(Glass)×60 + 合成橡胶(Rubber)×45 + 工业零件(ComponentIndustrial)×10 + 集成电路(Electronics)×5 + [StrongMetallic/木质/Plastic]×125 | 500W / 4000 | 材料量 75 vs 125；玻璃块 20 vs 60；HSK 多 合成橡胶(Rubber)×45；HSK 多 工业零件(ComponentIndustrial)×10；HSK 多 集成电路(Electronics)×5；功耗 — vs 500；工作量 2000 vs 4000 |
| 中性胺精炼厂(`MMT_NeutroamineRefiner`) | (2,2) | 人造纤维×25 + 玻璃块×25 + 电子元件×15 + 太空零件(ComponentSpacer)×5 + [金属]×160 | 2500W / 8000 | — | — | — | MMT 新增 |
| 熔炉(`MMT_HandFurnace`) | (3,3) | [石质]×240 | 3000 | furnace(`TableFurnace`) | [石质/Bricks]×240 | 3000 | 一致 |
| 电动装配台(`MMT_ElectricAssemblyBench`) | (3,1) | 人造纤维×45 + 集成电路×10 + 工业零件(ComponentIndustrial)×15 + 机械组件×10 + [金属]×220 | 750W / 5500 | — | — | — | MMT 新增 |
| 手工装配台(`MMT_HandAssemblyBench`) | (3,1) | 原木(WoodLog)×40 + 钢(Steel)×25 + [金属]×125 | 1200 | — | — | — | MMT 新增 |
| 自动化装配器(`MMT_RoboticAssembler`) | (1,1) | 人造纤维×45 + 高级零部件×10 + 先进机械组件×10 + 微芯片集成电路×5 + [金属]×120 | 5000W / 9000 | robotic assembler(`RobAssem`) | 人造纤维(SyntheticFibers)×45 + 高级零部件(ComponentSpacer)×10 + 先进机械组件(AdvMechanism)×10 + 微芯片集成电路(Microchips)×5 + [RuggedMetallic]×120 | 5000W / 9000 | 一致 |
| 石化产品实验室(`MMT_HandChemTable`) | (3,2) | 工业零件(ComponentIndustrial)×5 + [金属]×130 | 2000 | Petrochemical Laboratory(`TableChemlab`) | 钢筋混凝土(ReinforcedConcrete)×40 + 玻璃块(Glass)×50 + 工业零件(ComponentIndustrial)×20 + 电子元件(ElectronicComponents)×5 + 机械组件(Mechanism)×15 + [RuggedMetallic]×130 | 450W / 5500 | 工业零件(ComponentIndustrial) 5 vs 20；HSK 多 钢筋混凝土(ReinforcedConcrete)×40；HSK 多 玻璃块(Glass)×50；HSK 多 电子元件(ElectronicComponents)×5；HSK 多 机械组件(Mechanism)×15；功耗 — vs 450；工作量 2000 vs 5500 |
| 手压油泵(`MMT_HandOilPump`) | (2,2) | [金属]×60 | 1500 | — | — | — | MMT 新增 |
| 弹药工作台(`MMT_AmmoBench`) | (3,1) | 工业零件(ComponentIndustrial)×10 + 电子元件×5 + 机械组件×10 + [金属]×210 | 500W / 6500 | — | — | — | MMT 新增 |
| 纺织机(`MMT_Loom`) | (2,2) | 原始零部件×10 + 电子元件×3 + 机械组件×6 + [金属/木质]×125 | 300W / 3850 | — | — | — | MMT 新增 |
| 原煤发电机(`MMT_CoalGenerator`) | (2,2) | 钢(Steel)×100 + 工业零件(ComponentIndustrial)×3 | -2500W / 3000 | — | — | — | MMT 新增 |
| 核能反应堆(`MMT_NuclearReactor`) | (3,3) | 钢(Steel)×300 + 碳纤维锭×60 + 工业零件(ComponentIndustrial)×10 + 先进机械组件×4 | -20000W / 12000 | — | — | — | MMT 新增 |
| 聚合物发电机(`MMT_PolymerGenerator`) | (3,2) | 钢(Steel)×150 + 钢筋混凝土×20 + 工业零件(ComponentIndustrial)×8 + 机械组件×4 | -5000W / 6500 | — | — | — | MMT 新增 |
| 实验站(`MMT_LabStation`) | (3,1) | 钢(Steel)×60 + 玻璃块×20 + 工业零件(ComponentIndustrial)×6 | 400W / 12000 | laboratory station(`LabStation`) | 塑料(Plastic)×5 + 玻璃块(Glass)×10 + 工业零件(ComponentIndustrial)×5 + 微芯片集成电路(Microchips)×3 + [StrongMetallic]×50 | 850W / 600 | 材料量 — vs 50；MMT 多 钢(Steel)×60；玻璃块 20 vs 10；工业零件(ComponentIndustrial) 6 vs 5；HSK 多 塑料(Plastic)×5；HSK 多 微芯片集成电路(Microchips)×3；功耗 400 vs 850；工作量 12000 vs 600 |
| 研究终端(`MMT_LabTerminal`) | (1,1) | 钢(Steel)×25 + 工业零件(ComponentIndustrial)×3 | 250W / 3000 | research terminal(`LabTerminal`) | 玻璃块(Glass)×50 + 电子元件(ElectronicComponents)×7 + 工业零件(ComponentIndustrial)×3 + [StrongMetallic]×60 | 250W / 600 | 材料量 — vs 60；MMT 多 钢(Steel)×25；HSK 多 玻璃块(Glass)×50；HSK 多 电子元件(ElectronicComponents)×7；工作量 3000 vs 600 |
| 多元分析仪(`MMT_MultiAnalyzer`) | (2,2) | 钢(Steel)×40 + 铁钛合金(Plasteel)×50 + 金(Gold)×20 + 工业零件(ComponentIndustrial)×8 | 200W / 10000 | — | — | — | MMT 新增 |
| 临时护盾投影器(`MMT_ShieldProjector`) | — | — | — | — | — | — | MMT 新增 |
| 电动筛子(`MMT_ElectricSieve`) | (2,2) | 机械组件×2 + 工业零件(ComponentIndustrial)×2 + [金属]×60 | 250W / 1200 | — | — | — | MMT 新增 |
| 手动筛子(`MMT_HandSieve`) | (2,2) | [木质]×75 | 600 | — | — | — | MMT 新增 |
| 风暴阻尼器(`MMT_StormDampener`) | (2,2) | 强化玻璃块×40 + 金(Gold)×15 | 800W / 4000 | — | — | — | MMT 新增 |
| 召唤炮塔枪管(`MMT_Gun_SummonTurret`) | — | — | — | — | — | — | MMT 新增 |
| 折跃传送台(`MMT_TeleportPad`) | (3,3) | 铁钛合金(Plasteel)×120 + Uranium×40 + 太空零件(ComponentSpacer)×6 | 3000W / 12000 | — | — | — | MMT 新增 |
| 沙袋人偶(`MMT_TrainingDummy`) | — | 土堆×40 + Cloth×20 + 原木(WoodLog)×10 | 800 | — | — | — | MMT 新增 |
| 沙袋人偶（敌方）(`MMT_TrainingDummyHostile`) | — | — | 0 | — | — | — | MMT 新增 |
| 酸蚀陷阱·机关型(`MMT_TrapAcidTA`) | — | 原始零部件×2 + 青铜×15 + 原木(WoodLog)×10 | 1500 | — | — | — | MMT 新增 |
| 酸蚀陷阱·工业型(`MMT_TrapAcidTB`) | — | 斯坦合金×20 + 机械组件×1 + 电线×10 | 2500 | — | — | — | MMT 新增 |
| 酸蚀陷阱·太空型(`MMT_TrapAcidTC`) | — | 先进机械组件×2 + 集成电路×4 + 陶瓷×20 | 4000 | — | — | — | MMT 新增 |
| 酸蚀陷阱·自动型(`MMT_TrapAcidTD`) | — | 超级零部件×1 + 微芯片集成电路×2 + 司太立合金（钨铬钴合金）×20 | 300W / 6000 | — | — | — | MMT 新增 |
| 爆炸陷阱·机关型(`MMT_TrapBombTA`) | — | 原始零部件×2 + 青铜×15 + 原木(WoodLog)×10 | 1500 | — | — | — | MMT 新增 |
| 爆炸陷阱·工业型(`MMT_TrapBombTB`) | — | 斯坦合金×20 + 机械组件×1 + 电线×10 + 硫磺×10 + 原煤×10 | 2500 | — | — | — | MMT 新增 |
| 爆炸陷阱·太空型(`MMT_TrapBombTC`) | — | 先进机械组件×2 + 集成电路×4 + 陶瓷×20 + 硫磺×20 + 原煤×20 | 4000 | — | — | — | MMT 新增 |
| 爆炸陷阱·自动型(`MMT_TrapBombTD`) | — | 超级零部件×1 + 微芯片集成电路×2 + 司太立合金（钨铬钴合金）×20 + 硫磺×30 + 原煤×30 | 300W / 6000 | — | — | — | MMT 新增 |
| 雷链陷阱·机关型(`MMT_TrapChainTA`) | — | 原始零部件×2 + 青铜×15 + 原木(WoodLog)×10 | 1500 | — | — | — | MMT 新增 |
| 雷链陷阱·工业型(`MMT_TrapChainTB`) | — | 斯坦合金×20 + 机械组件×1 + 电线×10 | 2500 | — | — | — | MMT 新增 |
| 雷链陷阱·太空型(`MMT_TrapChainTC`) | — | 先进机械组件×2 + 集成电路×4 + 陶瓷×20 + 能量结晶×5 | 4000 | — | — | — | MMT 新增 |
| 雷链陷阱·自动型(`MMT_TrapChainTD`) | — | 超级零部件×1 + 微芯片集成电路×2 + 司太立合金（钨铬钴合金）×20 + 晶能精粹×3 | 300W / 6000 | — | — | — | MMT 新增 |
| EMP 陷阱·机关型(`MMT_TrapEMPTA`) | — | 原始零部件×2 + 青铜×15 + 原木(WoodLog)×10 | 1500 | — | — | — | MMT 新增 |
| EMP 陷阱·工业型(`MMT_TrapEMPTB`) | — | 斯坦合金×20 + 机械组件×1 + 电线×10 + 硫磺×10 + 原煤×10 | 2500 | — | — | — | MMT 新增 |
| EMP 陷阱·太空型(`MMT_TrapEMPTC`) | — | 先进机械组件×2 + 集成电路×4 + 陶瓷×20 + 硫磺×20 + 原煤×20 | 4000 | — | — | — | MMT 新增 |
| EMP 陷阱·自动型(`MMT_TrapEMPTD`) | — | 超级零部件×1 + 微芯片集成电路×2 + 司太立合金（钨铬钴合金）×20 + 硫磺×30 + 原煤×30 | 300W / 6000 | — | — | — | MMT 新增 |
| 燃烧陷阱·机关型(`MMT_TrapFlameTA`) | — | 原始零部件×2 + 青铜×15 + 原木(WoodLog)×10 | 1500 | — | — | — | MMT 新增 |
| 燃烧陷阱·工业型(`MMT_TrapFlameTB`) | — | 斯坦合金×20 + 机械组件×1 + 电线×10 + 硫磺×10 + 原煤×10 | 2500 | — | — | — | MMT 新增 |
| 燃烧陷阱·太空型(`MMT_TrapFlameTC`) | — | 先进机械组件×2 + 集成电路×4 + 陶瓷×20 + 硫磺×20 + 原煤×20 | 4000 | — | — | — | MMT 新增 |
| 燃烧陷阱·自动型(`MMT_TrapFlameTD`) | — | 超级零部件×1 + 微芯片集成电路×2 + 司太立合金（钨铬钴合金）×20 + 硫磺×30 + 原煤×30 | 300W / 6000 | — | — | — | MMT 新增 |
| 冰冻陷阱·机关型(`MMT_TrapFreezeTA`) | — | 原始零部件×2 + 青铜×15 + 原木(WoodLog)×10 | 1500 | — | — | — | MMT 新增 |
| 冰冻陷阱·工业型(`MMT_TrapFreezeTB`) | — | 斯坦合金×20 + 机械组件×1 + 电线×10 | 2500 | — | — | — | MMT 新增 |
| 冰冻陷阱·太空型(`MMT_TrapFreezeTC`) | — | 先进机械组件×2 + 集成电路×4 + 陶瓷×20 | 4000 | — | — | — | MMT 新增 |
| 冰冻陷阱·自动型(`MMT_TrapFreezeTD`) | — | 超级零部件×1 + 微芯片集成电路×2 + 司太立合金（钨铬钴合金）×20 | 300W / 6000 | — | — | — | MMT 新增 |
| 灵能震荡陷阱·机关型(`MMT_TrapPsychicTA`) | — | 原始零部件×2 + 青铜×15 + 原木(WoodLog)×10 | 1500 | — | — | — | MMT 新增 |
| 灵能震荡陷阱·工业型(`MMT_TrapPsychicTB`) | — | 斯坦合金×20 + 机械组件×1 + 电线×10 | 2500 | — | — | — | MMT 新增 |
| 灵能震荡陷阱·太空型(`MMT_TrapPsychicTC`) | — | 先进机械组件×2 + 集成电路×4 + 陶瓷×20 + 能量结晶×5 | 4000 | — | — | — | MMT 新增 |
| 灵能震荡陷阱·自动型(`MMT_TrapPsychicTD`) | — | 超级零部件×1 + 微芯片集成电路×2 + 司太立合金（钨铬钴合金）×20 + 晶能精粹×3 | 300W / 6000 | — | — | — | MMT 新增 |
| 锯刃陷阱·机关型(`MMT_TrapSawTA`) | — | 原始零部件×2 + 青铜×15 + 原木(WoodLog)×10 | 1500 | — | — | — | MMT 新增 |
| 锯刃陷阱·工业型(`MMT_TrapSawTB`) | — | 斯坦合金×20 + 机械组件×1 + 电线×10 | 2500 | — | — | — | MMT 新增 |
| 锯刃陷阱·太空型(`MMT_TrapSawTC`) | — | 先进机械组件×2 + 集成电路×4 + 陶瓷×20 | 4000 | — | — | — | MMT 新增 |
| 锯刃陷阱·自动型(`MMT_TrapSawTD`) | — | 超级零部件×1 + 微芯片集成电路×2 + 司太立合金（钨铬钴合金）×20 | 300W / 6000 | — | — | — | MMT 新增 |
| 减速陷阱·机关型(`MMT_TrapSlowTA`) | — | 原始零部件×2 + 青铜×15 + 原木(WoodLog)×10 | 1500 | — | — | — | MMT 新增 |
| 减速陷阱·工业型(`MMT_TrapSlowTB`) | — | 斯坦合金×20 + 机械组件×1 + 电线×10 | 2500 | — | — | — | MMT 新增 |
| 减速陷阱·太空型(`MMT_TrapSlowTC`) | — | 先进机械组件×2 + 集成电路×4 + 陶瓷×20 | 4000 | — | — | — | MMT 新增 |
| 减速陷阱·自动型(`MMT_TrapSlowTD`) | — | 超级零部件×1 + 微芯片集成电路×2 + 司太立合金（钨铬钴合金）×20 | 300W / 6000 | — | — | — | MMT 新增 |
| 迷烟陷阱·机关型(`MMT_TrapSmokeTA`) | — | 原始零部件×2 + 青铜×15 + 原木(WoodLog)×10 | 1500 | — | — | — | MMT 新增 |
| 迷烟陷阱·工业型(`MMT_TrapSmokeTB`) | — | 斯坦合金×20 + 机械组件×1 + 电线×10 | 2500 | — | — | — | MMT 新增 |
| 迷烟陷阱·太空型(`MMT_TrapSmokeTC`) | — | 先进机械组件×2 + 集成电路×4 + 陶瓷×20 | 4000 | — | — | — | MMT 新增 |
| 迷烟陷阱·自动型(`MMT_TrapSmokeTD`) | — | 超级零部件×1 + 微芯片集成电路×2 + 司太立合金（钨铬钴合金）×20 | 300W / 6000 | — | — | — | MMT 新增 |
| 地刺陷阱·机关型(`MMT_TrapSpikeTA`) | — | 原始零部件×2 + 青铜×15 + 原木(WoodLog)×10 | 1500 | — | — | — | MMT 新增 |
| 地刺陷阱·工业型(`MMT_TrapSpikeTB`) | — | 斯坦合金×20 + 机械组件×1 + 电线×10 | 2500 | — | — | — | MMT 新增 |
| 地刺陷阱·太空型(`MMT_TrapSpikeTC`) | — | 先进机械组件×2 + 集成电路×4 + 陶瓷×20 | 4000 | — | — | — | MMT 新增 |
| 地刺陷阱·自动型(`MMT_TrapSpikeTD`) | — | 超级零部件×1 + 微芯片集成电路×2 + 司太立合金（钨铬钴合金）×20 | 300W / 6000 | — | — | — | MMT 新增 |
| 毒镖陷阱·机关型(`MMT_TrapToxicTA`) | — | 原始零部件×2 + 青铜×15 + 原木(WoodLog)×10 | 1500 | — | — | — | MMT 新增 |
| 毒镖陷阱·工业型(`MMT_TrapToxicTB`) | — | 斯坦合金×20 + 机械组件×1 + 电线×10 | 2500 | — | — | — | MMT 新增 |
| 毒镖陷阱·太空型(`MMT_TrapToxicTC`) | — | 先进机械组件×2 + 集成电路×4 + 陶瓷×20 | 4000 | — | — | — | MMT 新增 |
| 毒镖陷阱·自动型(`MMT_TrapToxicTD`) | — | 超级零部件×1 + 微芯片集成电路×2 + 司太立合金（钨铬钴合金）×20 | 300W / 6000 | — | — | — | MMT 新增 |
| 装备强化台(`MMT_WeaponEnhanceBench`) | (2,2) | 强化玻璃块×80 + 机器人部件×20 + 碳纤维锭×40 + 微芯片集成电路×4 | 1500W / 6000 | — | — | — | MMT 新增 |
| 先进武器加工台(`MMT_AdvWeaponCraftingTable`) | (3,1) | 合成橡胶×55 + 工业零件(ComponentIndustrial)×15 + 机械组件×8 + 集成电路×5 + [金属]×160 | 500W / 6500 | advanced weapon crafting workbench(`AdvWeaponCraftingWorkTable`) | 合成橡胶(Rubber)×55 + 工业零件(ComponentIndustrial)×15 + 机械组件(Mechanism)×8 + 集成电路(Electronics)×5 + [RuggedMetallic]×160 | 500W / 6500 | 一致 |
| 未来武器工作台(`MMT_MechWeaponTable`) | (3,1) | 磁性材料×20 + 太空零件(ComponentSpacer)×12 + 先进机械组件×5 + 生物电子元件×2 + [金属]×190 | 1800W / 11000 | futuristic weapon workbench(`MechWeaponCraftingWorkTable`) | 磁性材料(MagneticMaterial)×20 + 高级零部件(ComponentSpacer)×12 + 先进机械组件(AdvMechanism)×5 + 生物电子元件(BioMicrochips)×2 + [SolidMetallic]×190 | 1800W / 11000 | 一致 |
| 武器加工台(`MMT_WeaponCraftingTable`) | (3,1) | 工业零件(ComponentIndustrial)×15 + 电子元件×6 + 机械组件×6 + [金属/木质]×140 | 500W / 4000 | weapon crafting workbench(`WeaponCraftingWorkTable`) | 工业零件(ComponentIndustrial)×15 + 电子元件(ElectronicComponents)×6 + 机械组件(Mechanism)×6 + [RuggedMetallic/木质]×140 | 500W / 4000 | 一致 |
| 纪元奇点(`MMT_Singularity`) | (5,5) | 氧化化合燃料×400 + 远古碎晶×30 + 绘画用品×50 + Uranium×100 | 5000W / 20000 | — | — | — | MMT 新增 |
| 奇点核心(`MMT_WonderCore`) | (5,5) | 反物质×10 + α阿尔法聚合物×100 + 机器人部件×60 + 远古合金×80 + 高级零部件×20 | 30000 | — | — | — | MMT 新增 |
| 奇点地基(`MMT_WonderFoundation`) | (5,5) | 土堆×2000 + 混凝土×400 + 钢(Steel)×300 | 15000 | — | — | — | MMT 新增 |
| 奇点框架(`MMT_WonderFrame`) | (5,5) | 强化玻璃块×300 + 金属罐×200 + 碳纤维锭×150 + 金(Gold)×50 | 20000 | — | — | — | MMT 新增 |
| 窑炉(`MMT_CharcoalKiln`) | (3,3) | [石质/MMT_Bricks]×180 | 3000 | — | — | — | MMT 新增 |
| 手工锯台(`MMT_HandSawmill`) | (3,1) | [木质]×120 | 700 | hand sawmill(`TableSawmillHand`) | [WoodLogs]×120 | 700 | 一致 |
| 魔法石墙(`MMT_MagicStoneWall`) | — | — | — | — | — | — | MMT 新增 |

建筑对比小结：一致 9 / 差异 16 / MMT 新增 110（共 135）。

