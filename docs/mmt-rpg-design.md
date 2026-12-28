# MMT RPG 内容包设计方案

> 手工维护的设计文档（非脚本生成物）。记录 RPG 内容包全套设计：装备随机强化与随机附魔、角色成长与职业、任务链与 Boss 副本。
> 状态：**设计定稿，未实现**。后续实现以本文为唯一依据（地位同 `mmt-endgame-design.md`）。

## 0. 背景与动机

MMT 现有 RPG 相邻基础已相当完整，但互不成体系：

- **词条框架现成**：`ModuleEffectKeys`（`Source/MyModeTest/Rpg/ModuleSystem.cs`）已有 40+ 武器/防具效果键，全部在伤害补丁中实现结算；`CompWeaponEnhancement`/`CompApparelEnhancement`（IEnchantable）通过 XPath 补丁（`1.7/Patches/MMT_Patch_WeaponEnhancement.xml`、`MMT_Patch_ApparelEnhancement.xml`）挂到**全体武器/防具**（含其它 mod），手工附魔 1–3 槽、100% 成功、材料驱动。
- **装备生成钩子现成**：`PawnWeaponBudgetPatch.cs` 已 patch `PawnWeaponGenerator.TryGenerateWeaponFor`。
- **据点/世界框架现成**：`Exploration.cs`（深空扫描 `MMT_DeepSpaceScanner` → Site + SitePart + `StockpileRewardExtension` 奖励堆，传送台折跃进入，30 天过期）。
- **能力/Hediff 先例现成**：`StateBackup.cs`（Royalty AbilityDef + HediffComp + Harmony 拦截死亡）；`BionicsComps.cs`（狂暴 gizmo 等）。
- **设置/校验/文档惯例现成**：`MMTSettings.cs` 模式、`tools/validate/<链名>.py` 新套件模式。

**缺口**：

- 词条只能手工附魔（确定性），装备获取没有掉落惊喜，袭击者装备与玩家装备是两条不相干的线；
- 小人只有原生技能，无 RPG 式成长维度（等级/perk/职业）；
- 探索据点只有资源堆，缺战斗目标、叙事与终局挑战。

三大支柱互相咬合成环：

```
副本/Boss/任务链 ──掉落──→ 随机强化/附魔装备 + 职业凭证 + 历练经验
角色成长(历练/perk/职业) ──增强──→ 攻略更高档副本的能力
强化台冲级/补附魔(消耗淬火油/能量结晶等自产材料) ──消化──→ 生产链过剩产出
```

**硬性设计规则**（全文适用）：

1. 副本守卫**绝不硬编码 PawnKindDef 名单**，一律走宿主派系 PawnGroupMaker，跨 Mod 敌人自动兼容（详见 §3.1）；
2. 任何事件/据点/任务类机制落地时同步加设置开关（正面/主动触发型默认开，恶意事故类默认关）；
3. 性能优先：无新增 per-tick 全图扫描，钩子只挂在生成/命中瞬间（遵循 `mmt-endgame-design.md` §12）；
4. 存档兼容：新字段带默认值，comp 缺失静默跳过，关开关不删既有数据；
5. 所有 defName 加 `MMT_` 前缀，label/description 中文写死。

---

## 1. 支柱一：装备随机强化 + 随机附魔

> 范围裁减决定（v1）：**不做稀有度档位、不做独立随机词条 comp、不做重铸**。掉落惊喜直接落在两个既有系统上——强化等级（0–15，原赌博线）与附魔词条（模块 Def，原确定线），装备生成瞬间一次掷好。**难度越高，强化等级越高、附魔越多越高级。**

### 1.1 为什么这样最省

- 数值结算零改动：`CompWeaponEnhancement`/`CompApparelEnhancement` 的 `level`/`enchants` 字段与 `GetEffectSum` 聚合原样复用，40+ 词条键的既有消费端（伤害补丁/StatWorker）自动生效；
- 显示零改动：`TransformLabel` 已实现「前缀·装备名 +N」，`CompInspectStringExtra` 已列强化等级与附魔词条；
- 存档零改动：不新增 comp、不新增字段，掷点结果就写在既有存档字段里；
- 挂载零改动：强化 comp 已挂全体武器/防具（跨 Mod），只需在生成钩子处掷点。

### 1.2 三套掷点分离与词条 XML 元数据（现行重制版）

旧版「`RollForTier` 唯一入口 + 位阶表 `lootEnhanceChance/lootMaxLevel/lootEnchantChance` + C# 硬编码低/中/高/极品数组」已退役（位阶表三字段保留解析仅作存档/Def 兼容）。现行三套掷点配置全部在 **`1.7/Defs/Misc/MMT_LootRollConfig.xml`**（`MMT_LootRollConfigDef`），词条池归属由模块自身 `ModuleExtension` 元数据声明，C# 不再写死任何模块 defName 池数组：

| ModuleExtension 字段 | 含义 |
|---|---|
| `category` | 流派分类：`Offense` / `Tempo`（冷却/瞄准/必中）/ `Elemental`（元素/特殊弹头）/ `Control`（眩晕/缴械/恐惧/放电）/ `Sustain`（护甲/承伤/吸血/恢复/痛阈）/ `Utility`（负重/勤勉/免疫/悟战/烟幕毒雾）/ `Tradeoff`（取舍词条）/ `Magic`（11 个 MO 魔法模块专用：`enemyPolicy=Never`、`inPlayerGearLoot=false`，绝不随机附到敌人或宝箱装备上；仍可作为高级模块物品掉落或制造后手工安装、作升阶狗粮） |
| `lootGrade` | 池子档位 0~3（0 基础数值、1 进阶复合、2 机制特效、3 稀有机制），用于 `maxGrade` 过滤与模块物品掉落权重 |
| `weight` | 池内基础权重（默认 10；低权词条如保暖/隔温=3，Tradeoff=3~4） |
| `conflictGroup` | 互斥组（`cooldown` / `leech` / `armorMitigation` / `weaponMitigation` / `moveSpeed` / `stun` / `magazine` / `painThreshold` 等）；同组词条不重复出现于同一件装备的随机补池 |
| `weaponTypeLimit` | `Any` / `MeleeOnly`（吸血/嗜血/重击/横扫）/ `RangedOnly`（汲取/扩容/长程）；含连发加成的扩容只对原生 `burstShotCount > 1` 武器随机入池 |
| `enemyPolicy` | `Normal`（普通敌人可抽）/ `EliteOnly`（仅精英与 Boss）/ `BossOnly`（预留，仅 Boss）/ `Never`（不进敌人随机池） |
| `inPlayerGearLoot` | 是否进入玩家奖励装备的随机附魔池（不影响制造；负重/勤勉/免疫/烟幕/毒雾为 `false`） |
| `hazard` | 危险特效标记（权重减半；`hazard=true` 禁止标 `Normal` 进普通杂兵池，普通池额外强制过滤 `hazard`） |

**底层核心规则**：
- **同枪同属性**：同一装备实例的数值只取决于它自身的等级与词条，不做「在敌人身上一种数值、缴获后另一种数值」的来源暗改；敌我差距只体现在生成时的强化区间、附魔率、稀有度区间与可用池子。
- **安全写入**：所有随机/补掷词条一律走 `IEnchantable.TryAddEnchantDirect(module, rarity, tier)`——仅在 `enchants.Count < EnchantSlots` 且不重复时追加，**绝不覆盖已有词条**；手工在强化台附魔（`AddEnchant`）仍保留玩家主动选择的槽满覆盖确认。
- 槽位规则不变：基础 1 槽，+7 解锁第 2 槽，+13 解锁第 3 槽；随机附魔若决定写 2/3 条，先把强化等级抬到对应开槽下限（+7/+13）再写词条。

**① 普通敌人 `RollRaiderGear(gear, tierIndex)`**（受 `lootRollEnabled` 管，附魔率乘 `lootRollChanceFactor`；生成钩子经 `TryRaiderTier` 过滤敌对派系与迷宫 `SuppressEnemyBuffs`）：

| 位阶 | 武器等级 | 防具等级 | 附魔率 | 稀有度区间 | 池子（非 Tradeoff、非 hazard、enemyPolicy=Normal） |
|---|---|---|---|---|---|
| F | 0~1 | 0~1 | 0 | — | Offense/Tempo/Sustain，grade 0 |
| E | 0~2 | 0~1 | 0 | — | 同上 |
| D | 0~3 | 0~2 | 3% | F~C（0~3） | Offense/Tempo/Sustain，grade 0 |
| C | 1~4 | 0~3 | 5% | D~C（2~3） | 同上 |
| B | 1~5 | 1~4 | 8% | D~B（2~4） | grade ≤1（Offense/Tempo/Sustain） |
| A | 2~6 | 1~5 | 12% | C~B（3~4） | grade ≤2（Offense/Tempo/Elemental/Sustain） |
| S | 3~8 | 2~6 | 15% | C~A（3~5） | grade ≤2 同上 |
| SS | 4~9 | 2~7 | 18% | C~A（3~5） | grade ≤2 同上 |
| SSS | 5~11 | 3~8 | 20% | B~A（4~5） | grade ≤2 同上（普通杂兵不出 S~SSS 稀有度与 grade 3 稀有机制） |

每件普通敌人装备至多随机附 1 条。

**② 精英与 Boss `RollEliteGear` / `RollEliteGearForPawn`**（受 `lootRollEnabled` 管，不乘普通敌人 `lootRollChanceFactor`；迷宫内跳过）：
- 等级只升不降：取 `max(现有等级, 区间新掷, 词条数对应开槽下限)`（开槽下限 II=+7、III=+13）。
- 主词条：从 `enemyPolicy ∈ {Normal, EliteOnly}`（Boss 另含 `BossOnly`）、非 Tradeoff、`lootGrade ≤ maxGrade`、`category ∈ allowedCategories` 池抽；`conflictGroup` 与已有同 def 去重。
  - D/C：武器 `+2~4 / +2~5`、防具 `+1~3 / +1~4`，必带 1 条，稀有度 C~B / B。
  - B：武器 `+3~6`、防具 `+2~4`，1 条 +20% 第 2 条，稀有度 B；A：武器 `+4~8`、防具 `+2~6`，1+35% 第 2 条，稀有度 C~A。
  - S：武器 `+5~10`、防具 `+3~7`，1+30% 第 2 条，稀有度 B~S；SS：武器 `+7~12`、防具 `+4~9`，1+50% 第 2 条，稀有度 A~S。
  - SSS：武器 `+9~13`、防具 `+5~10`，普通精英 1+60% 第 2 条（稀有度 A~SS）；**Boss 保底 2 条 +25% 第 3 条**（`bossGuaranteedEnchants=2`），第 3 条稀有度 S~SSS（`bossThirdRarityMin/Max=6~8`）。
- 额外 Control 分支：B/A/S/SS/SSS 档在填完主词条后，若仍有空槽，额外按 `controlExtraChance`（B 10%、A 及以上 15%）从 `category=Control` 且 `enemyPolicy` 为 `Normal/EliteOnly` 的池最多补 1 条控制词条。
- 接线位置：`EliteAffixUtil.ApplyBossRank`（所有挂 `MMT_BossRank` 的 Boss，`isBoss=true`）、`ApplyEliteGuard` 掷中精英守卫时（`isBoss=false`）、`EliteBreacher` 与 `EliteSupport` 生成精英单位后（生成钩子中这两类专属精英与普通 BossRank 跳过普通池，避免低级杂词条占槽）。ERP 精英桥 `EliteRaidPlusCompat` 用 `UpgradeGearOnly`（只升等级 + 只填空槽补 1~2 条，绝不覆盖）。

**③ 玩家战利品奖励 `RollPlayerReward(gear, rewardBand)`**（受独立开关 `playerLootRollEnabled` 管，不受敌人开关或迷宫屏蔽影响）：

| 档位 Band | 强化等级 | 附魔条数 | 稀有度区间 | 其它参数 |
|---|---|---|---|---|
| Band 1 | +1~4 | 保底 1 条 | C~B（3~4） | `maxGrade=1`，类别 Offense/Tempo/Sustain/Utility，Tradeoff 0% |
| Band 2 | +4~8 | 1 +35% 第 2 条 | C~A（3~5） | `maxGrade=2`，Tradeoff 4%，grade 0 权重 ×0.8 |
| Band 3 | +7~11 | 1 +60% 第 2 条 | B~S（4~6） | S 稀有度权重 ×0.5，Tradeoff 6%，grade 0 权重 ×0.5 |
| Band 4 | +9~13 | 保底 2 条 +25% 第 3 条 | B~SS（4~7） | grade 0 权重 ×0.35，Tradeoff 8% |
| Band 5 | +11~15 | 保底 2 条 +50% 第 3 条 | A~SSS（5~8） | grade 0 权重 ×0.25，Tradeoff 8% |

- 玩家池词条均要求 `inPlayerGearLoot=true` 且通过近战/远程/原生连发限定与 `conflictGroup` 过滤；主池 `category` 在 `allowedCategories` 内（Band 1~2 不含 Control，Band 3~5 含 Control）。Tradeoff 词条不直接混主池，而是每条附魔按 `tradeoffChance`（4%~8%）独立小分支抽取，制造是获取 Tradeoff 模块的确定途径。
- 接线位置：
  - `DungeonGearGen.Generate`：`lootTier` 直接对应玩家奖励 Band（探索扫描 1/2/3/4/5 档 XML 与默认表分别对应 Band 1/2/3/4/5；世界 Boss 空投奖励传 Band 5，词缀额外掉落传 Band 2~5）。
  - 迷宫宝箱 `MazeLootBudget`：位阶映射 Band（0~1→1，2~3→2，4~5→3，6→4，7~8→5）调 `RollPlayerReward`；预算价值集中 `ApplyGearConcentration` 在升满等级后用 `FillEmptySlotsPlayer` 只填空槽提价值（不覆盖已有词条）。
  - Isekai 奖励装备 `ForgeItemGenerator.TryApplyRandomEnhancement`：`maxRefinement` 0~10 映射 Band 1~5（`ceil(maxRefinement/2)`，1→1、9~10→5），保留 `minRefinement×1.5` 等级下限保底与满耐久。
- **迷宫敌人剩余预算** `MazeLeftoverUpgrade.TryGearRoll`：改用 `LootRoll.UpgradeGearLevelOnly` 只按位阶上限（`clamp(2+2×tierIndex, 2, 15)`）升强化等级，**不再随机附魔**，完全服从迷宫预算主导口径。

### 1.3 词条收益/代价缩放与全局数值硬顶

**收益吃倍率、代价固定**：`ModuleEffect` 新增 `public bool scaleWithRarity = true;`，`EnchantConfig.BuildEffectSumCache` 逐条效果判断 `mult = (ef.scaleWithRarity && !NonScalingFlagKeys.Contains(key)) ? EffectFactor(rarity, tier) : 1f`。因此同一 `key` 在不同词条可分别缩放或固定（如过载伤害吃倍率、冷却代价固定）。`CompEnchantModule` 与装备 inspect 标注「固定效果 / 部分缩放 / 全缩放」；`WeaponEnhance` 安装菜单同步显示真实缩放规则。

**全局机制硬顶（C# 护栏，防旧档或极端倍率崩坏）**：
- **伤害**：词条伤害加值合计钳 `[-0.4, +0.6]`，总 `DamageFactor ≥ 0.5`（彻底消灭 Blitz 高稀有度负伤害机关枪）。
- **冷却/瞄准/命中**：词条 `CooldownFactor` 钳 `[0.65, 1.25]`，与等级合并为 `TotalRangedCooldownFactor`/`TotalMeleeCooldownFactor = Clamp((1-cdLv×L)×CooldownFactor, 0.55, 1.35)`，替代旧双因子连乘；近战秒数额外 `Max(0.5f, …)`、远程 tick `Max(1, …)`。`WarmupFactor` 钳 `[0.65, 1.5]`、`HitChanceFactor` 钳 `[0.5, 1.3]`。
- **穿甲/暴击/耐久**：`ArmorPenAdd` 钳 `[0, 0.35]`；暴击率上限 `60%`；暴击额外伤害倍率固定（暴虐固定 +1 追加=×3，代码钳 `0~2`）；耐久倍率（含坚韧模块）上限 `×2.5`。
- **控制与概率**：必中概率上限 **50%**（且 SureHit 为固定 35% 玩家专属）；雷暴眩晕与压制概率各上限 **15%**，共用同一目标 **180 tick 震荡抗性 hediff `MMT_EnchantStunCooldown`**（触发任一控制后目标获得 3 秒免疫，防高频锁晕）；爆裂爆炸概率上限 **30%**；威慑固定 **15%** 不缩放；缴械固定 **3% 不缩放**、对带 `MMT_BossRank` 的目标免疫且不进敌人随机池；近战吸血上限 **20%**、远程汲取上限 **10%**；EMP 追加倍率上限 **1.5**；防具受击放电概率上限 **40%**。
- **防具承伤/痛阈/移速**：防具承伤减免从逐件 `TryAbsorbDamage` 移出，改由 `MMT_WornDamageAbsorbPatch`（`PreApplyDamage`）全身汇总一次、上限 **25%**；与武器守护（单件上限 15%）合并后**总承伤减免封顶 35%**（护盾/法拉第 EMP 免疫仍走后续接口全额吸收）。痛阈词条全身加和上限 **+8%**（原生痛阈另有 maxValue 0.99）。等级移速改为**取单件最大**而非多件累加，移速总倍率钳 `[0.5, 1.3]`。扩容只对原生连发武器入池；击退 `MeleeOnly`；近战吸血/横扫只给近战武器。

### 1.4 掉落钩子（掷点从哪触发）

| 来源 | 钩子 / 调用点 | 入口 |
|---|---|---|
| 普通袭击者武器/防具 | `PawnWeaponGenerator.TryGenerateWeaponFor` / `PawnApparelGenerator.GenerateStartingApparelFor` postfix（`TryRaiderTier` 过滤敌对派系与迷宫，专属精英/BossRank 跳过） | `RollRaiderGear` |
| Boss / 精英守卫 / 专属精英小队 | `ApplyBossRank`、`ApplyEliteGuard` 掷中、`EliteBreacher`/`EliteSupport` 注入生成后 | `RollEliteGearForPawn` |
| ERP 压缩精英 | `EliteRaidPlusCompat` postfix `EliteEnhancementService.Apply` | `UpgradeGearOnly`（只升等级+只填空槽） |
| 迷宫怪物剩余预算 | `MazeLeftoverUpgrade.TryGearRoll` | `UpgradeGearLevelOnly`（只升强化等级） |
| 玩家奖励装备箱 | `DungeonGearGen.Generate`（副本/探索扫描/词缀掉落/世界 Boss/任务链） | `RollPlayerReward(Band 1~5)` |
| 迷宫宝箱装备 | `MazeLootBudget.RollGearCandidate` / `ApplyGearConcentration` | `RollPlayerReward` / `FillEmptySlotsPlayer` |
| Isekai 奖励装备 | `IsekaiForgeMerge` 的 `ForgeItemGenerator.TryApplyRandomEnhancement` Prefix | `RollPlayerReward` |

### 1.5 市场价值与经济平衡

- `StatPart_MMTEnhanceValue`（`Rpg/LootValueStat.cs`）经 `MMT_Patch_MarketValue.xml` 挂 `MarketValue` parts 末尾：增值 = `基础价值 × lootValuePerLevel×L`（默认 **0.04**）+ 附魔价值合计（每条 = 模块基础价值 × 价值倍率 × `lootValueEnchantFactor`）。
- **全固定数值词条不虚抬价**：模块 `HasOnlyFixedEffects()` 为 true 时价值倍率用 `1 + 0.08×rarity`，不再拿未生效的 `EffectFactor` 放大固定机制词条的售价。
- **敌人装备缴获折扣**：`IEnchantable.ValueDiscounted`（武器/防具 comp 各自以 `valueDiscounted` Scribe 持久化）在敌人掷点写入时置 `true`；`ValueDiscounted=true` 的装备其**强化/附魔增值部分**乘 `enemyGearValueFactor`（默认 **0.4**，装备白板基础价值不打折）；在强化台**手工强化成功、手工附魔或词条升阶任意一次后清零恢复全值**。防止玩家靠扒敌方神装不花材料直接刷爆殖民地财富。

### 1.6 设置与校验

- 设置：`lootRollEnabled`（敌人装备随机强化/附魔总开关）、`playerLootRollEnabled`（玩家奖励装备独立开关，默认 true）、`lootRollChanceFactor`（只乘普通敌人附魔率）、`enemyGearValueFactor`（默认 0.4）、`lootValueBonusEnabled`/`lootValuePerLevel`/`lootValueEnchantFactor`（市场价值）。全部字段含 Scribe 持久化、重置默认值与设置面板条目。
- 校验套件 `tools/validate/loot_roll.py`：74 个模块元数据完备性与显式 `scaleWithRarity`、Tradeoff/危险词条隔离、代价固定与缴械/吸血等护栏基准、`MMT_LootRollConfig.xml` 区间与权重合法性、三入口与调用方分离（不再出现 `RollForTier`）、无防具 `levelArmorSum` 双加、双开关持久化与 StatPart 折扣接线。合并与双属性附魔校验套件 `tools/validate/forge_merge.py`。

### 1.7 Isekai 精炼/符文 与 MMT 强化/附魔合并（现行规则）

以 MMT 强化 comp（`CompWeaponEnhancement`/`CompApparelEnhancement`/`CompShieldEnhancement`）为唯一数据与结算真源，Isekai 原生锻造精炼（0~10 级）与符文镶嵌（17 种 RuneDef）在合并开关 `mergeIsekaiForgeEnabled`（默认开）开启时整体关闭并迁移进 MMT。

**强化等级属性（0~15 级，成功率表不变，失败只亏材料不掉级；等级变化经 `EnhanceCondition.Preserve` 保持装备耐久百分比）**：

| 对象 | 属性公式（L = 强化等级，均线性非复利） |
|---|---|
| 近战武器伤害 | `1 + 5%×L`（+15 ×1.75）× `(1 + 词条WeaponDamageFactor钳[-0.4,+0.6])`，总因子 ≥0.5 |
| 远程武器伤害 | `1 + 3.5%×L`（+15 ×1.525）× `(1 + 词条伤害钳制)`，总因子 ≥0.5 |
| 近战攻速（冷却） | `TotalMeleeCooldownFactor = Clamp((1-1.2%×L)×词条冷却因子, 0.55, 1.35)`（`Tool.AdjustedCooldown`，秒数下限 0.5） |
| 远程冷却 | `TotalRangedCooldownFactor = Clamp((1-1.5%×L)×词条冷却因子, 0.55, 1.35)`（`AdjustedCooldownTicks`，最低 1 tick） |
| 远程精度 | `+1.5%×L` 加值（`StatPart_MMTWeaponLevelRangedAccuracy` 挂 `ShootingAccuracyPawn`，**仅 pawn 持枪路径结算一次**） |
| 武器/防具质量 | `max(0.7, 1 - 2%×L)`（`StatPart_MMTEnhanceMass` 挂 `Mass`） |
| 防具护甲 | 仅装备维度：`基础三防 × (1 + 4%×L) × Armor*Factor`；**删除原 pawn 三防 `levelArmorSum` 叠加**（原生 `ArmorUtility.GetPostArmorDamage` 最后会把 pawn 三防再当一层身体甲结算，旧写法等于双加甲） |
| 防具移速（穿戴者） | 等级贡献取**单件最大** `0.8%×L`（L15 单件 +12%）+ 词条 `ApparelMoveSpeed` 合计，总倍率钳 `[0.5, 1.3]` |
| 装备最大耐久 | 纯线性 `min(2.5, 1 + 6%×L)`（+15 ×1.9；`maxHitPointsQuadPerLevel` 置 0，`StatPart_MMTEnhanceMaxHitPoints`；防具坚韧词条合乘后同样封顶 ×2.5） |

满级穿甲（+10%）与满级防具保暖/隔温奖励保留；护盾强化自身电量/换电比公式不动，仅材料表同步。强化材料阶梯（武器、防具、非 MMT 护盾补丁与 MMT 护盾共 5 处 XML 同表）：

| 目标等级 | 材料（全部必须消耗，括号外为每次固定数量，`countPerLevel=1` 表示 ×目标等级） |
|---|---|
| +1~+3 | 小型魔核 `Isekai_SmallManaCore` ×3 |
| +4~+6 | 魔核 `Isekai_ManaCore` ×3 + 钨 `MMT_Tungsten`/钛 `MMT_Titanium`（任选其一）×2 |
| +7~+9 | 大型魔核 `Isekai_BigManaCore` ×5 + 远古合金 `MMT_AncientAlloy` ×3 |
| +10~+12 | 能量结晶 `MMT_EnergyCrystal` ×8 + 远古碎晶 `MMT_ArchotechShard` ×2 + 巨型魔核 `Isekai_HugeManaCore` ×目标等级（`countPerLevel=1`） |
| +13~+15 | 能量结晶 ×10 + 远古碎晶 ×3 + 远古数据核心 `MMT_AncientDatacore` ×1 + 强化核心 `Isekai_ReinforcementCore` ×目标等级（`countPerLevel=1`） |

**附魔双属性：稀有度（F~SSS，0~8）+ 阶级（I~V，1~5）**：

- 配置唯一来源 `MMT_EnchantConfig`（`MMT_EnchantConfigDef`，读取类 `EnchantConfig`）：稀有度倍率 `1.0 / 1.1 / 1.2 / 1.3 / 1.4 / 1.5 / 1.7 / 1.9 / 2.2` 不变，**阶级倍率改为 `1.0 / 1.12 / 1.25 / 1.4 / 1.6`**（V 阶 1.6，使逐级升阶的收益对得起投入）。词条最终值 = `valuePerItem × (scaleWithRarity ? 稀有度倍率×阶级倍率 : 1)`；`NonScalingFlagKeys` 仍作纯开关兼容兜底。
- 装备存储：comp 并行列表 `enchantRarities`/`enchantTiers` 与 `valueDiscounted` 随档 Scribe；旧档已装词条稀有度/阶级不动（旧词条自动享受新阶级倍率提升、受新全局硬顶保护）。槽位（1/+7→2/+13→3）、品质 ≥ 一般才可手工附魔门槛保留。
- 模块物品：全部带 `WeaponEnchant`/`ApparelEnchant` 的模块（含 MO 魔法模块）经 `MMT_Patch_EnchantModules.xml` 挂 `CompEnchantModule` 并强制 `stackLimit=1`（模块 XML 本身的 `stackLimit` 也已统一改为 1），`TransformLabel` 显示 `名称 [稀有度]`。**制造与 `ThingMaker.MakeThing` 普通生成固定 F 稀有度（`rarityIndex=0`）**，不再随机 F~A；需要随机稀有度的战利品（副本/探索模块物品掉落）在掉落代码显式调用 `EnchantConfig.RollCraftRarity()` 写入（`craftRarityWeights` 只在此场景生效）。**S~SSS 不能制造也不能升稀**。安装菜单按 `(模块 def, 稀有度)` 分组防刷屏，新装词条初始 I 阶。
- **模块物品升稀（F→A 确定性，100% 成功，A 封顶）**：右键强化台选「模块升稀」（空台也可发起，模块无需装入台内）→ 子弹窗按 `(模块 def, 稀有度)` 列出 F~B 模块及材料 → 派 `MMT_UpgradeModuleRarity`（`JobDriver_UpgradeModuleRarity`，targetA=强化台、targetB=代表模块、`job.count`=目标稀有度 1~5）。作业收集材料走到强化台后**原地改写该模块物品的 `CompEnchantModule.rarityIndex`**，不新建 Thing、不经普通配方账单生产（不污染账单页、不会触发 `MakeThing` 覆写稀有度）、读档中断安全。材料表 `rarityUpCosts`：
  - F→E：魔力精华 ×8；E→D：魔力精华 ×15；D→C：魔力精华 ×25 + 能量结晶 ×1；
  - C→B：魔力精华 ×40 + 能量结晶 ×2；B→A：魔力精华 ×70 + 能量结晶 ×4 + 远古碎晶 `MMT_ArchotechShard` ×1。
- Boss 模块成品掉落（S~SSS 唯一来源）：`Pawn.Kill` Postfix 对带 `MMT_BossRank` 的 Boss 按 `BossRankOf` 取位阶（世界 Boss severity 9 钳到 8=SSS），按 `bossModuleDropChances` 概率掉落 1 件对应位阶稀有度模块；模块 def 由 `LootRoll.RollModuleDropForBoss(rank)` 按 `MMT_LootRollConfig.xml` 的 **`bossModuleGradeWeights`**（9 位阶 × 4 grade 权重）抽 `lootGrade`，在排除 `Tradeoff` 的池里按 `weight` 抽取（Boss 位阶越低越偏基础词条，SSS 以 grade 2/3 为主）。普通副本/探索模块物品掉落 `RollModuleDrop(scanTier)` 同理由 `moduleDropGradeWeights`（5 档 × 4 grade）驱动，排除 `Tradeoff`（Tradeoff 模块靠强化台制造）。进程内按 `thingIDNumber` 防重，`WorldBoss.GiveReward` 做兜底调用；迷宫地图内跳过尸体掉落（遵循迷宫预算规则）。
- 词条升阶（I→V，100% 成功）：强化台右键「词条升阶」选词条槽位，派 `MMT_UpgradeEnchantTier`（`JobDriver_UpgradeEnchantTier`）。**狗粮放宽为任意 `CompEnchantModule` 模块物品**（不再要求同 def，不限稀有度/阶级；由 `CountModuleDogfood`/`ConsumeModuleDogfood` 直接从背包+地图未禁止模块中原子扣除，无需预先搬运），升满 I→V 共需 6 个狗粮模块（原 12 个同 def 狗粮）。普通材料 `tierUpCosts`：
  - 强化 2（I→II）：魔力精华 `Isekai_ManaEssence` ×5 + 任意附魔模块 ×1
  - 强化 3（II→III）：魔力精华 ×10 + 任意附魔模块 ×1
  - 强化 4（III→IV）：魔力精华 ×20 + 任意附魔模块 ×2 + 能量结晶 ×3
  - 强化 5（IV→V）：魔力精华 ×35 + 任意附魔模块 ×3 + 能量结晶 ×6（不再消耗远古数据核心；全档合计精华 70 + 狗粮 6 + 结晶 9）

**符文去重合并（17 个 RuneDef）**：以附魔为主，13 个映射现有模块（Fury→轻巧、Precision→精准、Vampirism→近战吸血/远程汲取、Frost→冰霜、Sharpness→穿透、Devastation→锋利；防具 Evasion→灵巧、Resistance 与 Bulwark→吸收（去重到同一承伤减免）、Regeneration→再生、Warding→硬撑、Vitality→免疫、Swiftness→疾行），4 个独有机制新建模块：
- `MMT_WeaponModThunder` 雷暴模块（`WeaponStunChance` 0.06 基础，命中概率眩晕 60 tick，概率上限 0.15 且与压制共享 180 tick 同目标控制抗性；Control 池，`enemyPolicy=EliteOnly`）
- `MMT_WeaponModFlame` 烈焰模块（`WeaponFireDamage` 0.15，追加火焰伤害带 ThreadStatic 递归保护；Elemental 池）
- `MMT_WeaponModSplash` 横扫模块（`WeaponSplash` 0.08，近战溅射相邻格敌对目标不误伤友军，`MeleeOnly`；Elemental 池）
- `MMT_ApparelModDurability` 坚韧模块（`ApparelMaxHitPoints` 0.25，装备自身最大耐久加成，与等级合乘上限 ×2.5；Sustain 池）

**Isekai 接管与旧档迁移（`Rpg/IsekaiForgeMerge.cs`）**：
- `IsekaiLevelingSettings.EnableForgeSystem` getter Prefix 恒 false（合并开启时）→ Isekai 所有精炼/符文 StatPart、命中 proc、穿甲、市场价值与 `Patch_EnhancePawnEquipmentOnGeneration` 敌方生成钩子自动失效；`CompForgeEnhancement` 标签/inspect/额外属性显示屏蔽；隐藏锻炉与符文台「打开窗口」gizmo 和右键项但保留 `Isekai_Forge` 建筑（魔核蒸馏持续产魔力精华供升阶消耗）；XPath `MMT_Patch_IsekaiForgeMerge.xml` 移除 `Isekai_CraftRune_*` 配方的 `Isekai_RunicStation` 引用（保留 RecipeDef/ThingDef 防红字）。关闭合并开关可恢复 Isekai 原生窗口，但已迁移数据不回滚。
- Isekai `ForgeItemGenerator.TryApplyRandomEnhancement`（精英/世界 Boss/任务奖励共 7 处调用点）Prefix 改道玩家奖励掷点 `LootRoll.RollPlayerReward`（`maxRefinement` 0~10 经 `ceil(maxRefinement/2)` 映射 Band 1~5），并按 `minRefinement×1.5` 折算 MMT 等级下限保底、补满装备耐久。
- 旧档迁移在 `Game.FinalizeInit` Postfix 执行（幂等：迁移后清零 Isekai `refinementLevel`/`appliedRuneDefNames`/`appliedRuneRanks`）：遍历各图装备与所有容器/尸体，Isekai 精炼等级按 `×1.5`（0~10 → 0~15）取 max 写入 MMT 强化等级（保持耐久百分比），符文按映射表转 MMT 词条（阶级 = 原符文 rank 1~5，稀有度默认 A=`migratedRuneRarityIndex`，`AddMigratedEnchant` 直接追加不受当前槽位上限吞词条、同模块去重取高值）。敌人装备统一只由 MMT `LootRoll` 驱动。


---

## 2. 支柱二：角色成长 / 职业系统

### 2.1 历练等级

`CompPawnProgress`（经 XPath 补丁挂到 `Human` ThingDef 的 comps，沿用武器 comp 补丁模式）：

- 字段：`xp`、`level`(1–20)、`perkPoints`、已选 perk（List\<HediffDef\>）、职业记录（见 §2.2）。
- **XP 来源**：

| 行为 | XP | 钩子 |
|---|---|---|
| 造成伤害 | 每 1 点伤害 0.1 XP | 复用武器机制伤害补丁的命中上下文（不新增命中补丁） |
| 击杀 | 人类 10 / 虫 8 / 机械 15 / Boss 200 | `Pawn.Kill` postfix 检查 instigator（先例：`StateBackup.cs` 的 Kill 拦截） |
| 工作学习 | 技能经验 × 0.2 | `SkillRecord.Learn` postfix |

- **升级曲线**：N → N+1 级需 `100 × N^1.5` XP（1→2 约 100，10→11 约 3160，19→20 约 8490）。
- **每级被动**：经 HediffDef `MMT_PawnProgress`（不可见，20 个 stage）下发：每级 `WorkSpeedGlobal` +1%（满级 +20%）、`MoveSpeed` +0.5%（满级 +10%）。
- **Perk 点**：每 3 级 +1（3/6/9/12/15/18 级共 6 点）。

### 2.2 Perk 系统（纯 XML 为主）

Perk = HediffDef（单 stage + statOffsets/statFactors），选择 UI：有可用 perk 点时小人出现 gizmo → FloatMenu 三页分支 → 确认加 Hediff（同 perk 不可重复）。共 18 个，分三支：

**战斗支**：

| Perk | defName | 效果 |
|---|---|---|
| 老兵 | MMT_Perk_Veteran | ShootingAccuracyPawn ×1.05 |
| 近战大师 | MMT_Perk_Brawler | MeleeHitChance +5，MeleeDodgeChance +3 |
| 坚韧 | MMT_Perk_Tough | PainShockThreshold +0.08 |
| 神行 | MMT_Perk_Fleet | MoveSpeed +0.15 |
| 快速恢复 | MMT_Perk_FastHeal | InjuryHealingFactor ×1.2 |
| 战场直觉 | MMT_Perk_BattleSense | MeleeDodgeChance +5 |

**生产支**：

| Perk | defName | 效果 |
|---|---|---|
| 巧手 | MMT_Perk_Deft | WorkSpeedGlobal ×1.08 |
| 矿工 | MMT_Perk_Miner | MiningSpeed ×1.15，MiningYield ×1.1 |
| 农夫 | MMT_Perk_Farmer | PlantWorkSpeed ×1.15 |
| 建筑师 | MMT_Perk_Builder | ConstructionSpeed ×1.15 |
| 学者 | MMT_Perk_Scholar | ResearchSpeed ×1.15 |
| 厨师 | MMT_Perk_Chef | CookingSpeed ×1.15 |

**生存支**：

| Perk | defName | 效果 |
|---|---|---|
| 铁人 | MMT_Perk_IronBody | ImmunityGainSpeed ×1.15 |
| 大胃王 | MMT_Perk_EfficientGut | HungerRate ×0.85 |
| 深眠 | MMT_Perk_DeepSleep | RestRateMultiplier ×1.1 |
| 心灵壁垒 | MMT_Perk_MindWall | PsychicSensitivity ×0.85 |
| 抗压 | MMT_Perk_GritMind | MentalBreakThreshold -0.04 |
| 驮兽 | MMT_Perk_PackMule | CarryingCapacity +20 |

（stat defName 以 1.7 实际为准，实现时逐一核对；核对结果回填本表。**v1 已回填**：`CookingSpeed` 在 1.7 为 `CookSpeed`；1.7 已删除 `HungerRate` 属性，"大胃王"改用 HediffStage `hungerRateFactor`。）

### 2.3 职业系统

> **本节已由专项设计文档取代**：职业体系扩展为复刻 RoM 全职业（37 个可选职业），见 `docs/mmt-class-design.md`。本节原 4 职业（狂战士/神射手/战地医师/工匠大师）草案作废，仅保留两条仍有效的设计决定：
>
> - 职业载体 = HediffDef 三阶（I/II/III）+ 主动技能走原版 Ability 框架；每人限 1 职业，v1 不做转职；
> - 解锁建筑仍为职业导师台 `MMT_ClassMentorBench`（造价/升阶条件以 `mmt-class-design.md` §5.1/§2.5 为准）；原"品质暴击"改为独立高阶 Perk（`mmt-class-design.md` §5.3）。
>
> <details><summary>原草案存档（作废，仅供溯源）</summary>
>
> 4 职业 v1。每职业 = HediffDef 三阶（I/II/III，stage statOffsets 递增）+ 主动技能（Royalty AbilityDef + CompAbilityEffect，先例 `StateBackup.cs`）。职业与 perk 独立叠加，构成 build。

| 职业 | defName | 阶位效果（I/II/III） | 主动技能 |
|---|---|---|---|
| 狂战士 | MMT_Class_Berserker | MeleeHitChance +4/+8/+12，MeleeDodgeChance +3/+6/+9，PainShockThreshold +0.05/+0.10/+0.15 | **狂暴**（20 秒：移速×1.3、近战命中+10，结束后 10 秒疲劳；先例：BionicsComps 狂暴 gizmo 改 Ability） |
| 神射手 | MMT_Class_Marksman | ShootingAccuracyPawn ×1.06/×1.12/×1.18，AimingDelayFactor ×0.97/×0.94/×0.90 | **狙击姿态**（15 秒：命中×1.2、射程+3，移速×0.5；切换式） |
| 战地医师 | MMT_Class_FieldMedic | MedicalTendSpeed ×1.15/×1.3/×1.5，MedicalTendQuality +0.1/+0.2/+0.3 | **战场急救**（18 格内友军瞬时稳定伤势：止血 + 小治疗，冷却 1 天） |
| 工匠大师 | MMT_Class_MasterCrafter | WorkSpeedGlobal ×1.06/×1.12/×1.18，ConstructionSpeed ×1.1/×1.2/×1.3 | **赶工**（4 小时：WorkSpeedGlobal ×1.25，冷却 2 天）；另：III 阶解锁**品质暴击**（制作成品 10% 概率品质 +1 档，需 1 条 Harmony postfix 于品质生成点） |

**解锁**：新建筑 **职业导师台 `MMT_ClassMentorBench`**（2×2，造价：微芯片×6 + 高级合金（钨/钛轮替）×40 + 玻璃钢×60，WorkToBuild 6000，800W）。右键交互 + JobDriver（复用 `ChargingStation.cs` 交互模式），条件：

- 消耗对应 **职业凭证 `MMT_ClassToken<职业>`** ×1（副本/Boss 掉落，见 §3）；
- 历练等级要求：I 阶 ≥5 级、II 阶 ≥10 级、III 阶 ≥15 级（升阶不重复消耗凭证，消耗能量结晶×10/×20）。

每人限 1 个职业（就职后不可改，v1 不做转职洗点）。
>
> </details>

### 2.4 UI 与设置

- 新 InspectTab `ITab_Pawn_Progress`（挂 Human）：历练等级/XP 进度条、perk 列表、职业与阶位；Keyed 文案入 `1.7/Languages/ChineseSimplified/Keyed/MMT_Rpg.xml`（沿用 `MMT_InspectorTabs.xml` 模式）。
- 设置：`pawnProgressEnabled`（总开关，默认开；关闭后不再获得 XP、gizmo/页签隐藏，既有 Hediff 保留）。

### 2.5 校验与贴图

- `tools/validate/pawn_progress.py`：perk/职业 HediffDef 字段完整、stat 引用有效、AbilityDef 引用有效、导师台造价/凭证 defName 有效、20 个历练 stage 数值连续。
- 贴图：职业导师台 1 座（`<名>.png` + `<名>_m.png`）、4 个职业技能图标、4 个职业凭证图标（多状态 `_a/_b/_c` 不需要，单图即可）。AI 生成前按 `.claude/skills/rw-texture-design/SKILL.md` 先写贴图元素描述。

---

## 3. 支柱三：任务链 / Boss / 副本

### 3.1 副本据点（跨 Mod 敌人兼容为核心约束）

新 SitePartDef ×3（`1.7/Defs/WorldObjectDefs/MMT_WorldObjects_RpgDungeons.xml`），worker 复用/扩展 `SitePartWorker_MMT_Stockpile` 奖励堆模式：

| 据点 | defName | 威胁系数 | 守卫 | 奖励 |
|---|---|---|---|---|
| 试炼场 | MMT_SitePart_TrainingGround | ×1.2 | 宿主派系小队 | 随机强化/附魔装备箱（tier 1）×1–2 + 历练书（使用品 +800 XP）×1~2 |
| 职业圣殿 | MMT_SitePart_ClassShrine | ×1.4 | 宿主派系小队 | 职业凭证碎片×1–2（3 碎片合成 1 凭证，配方在工作台）+ 装备箱（tier 2） |
| 远古守卫巢穴 | MMT_SitePart_BossLair | ×2.0 | **Boss 池化选取（§3.2，可多只）+ 宿主派系护卫** | 档位奖励池（dungeon 文档 §3.2）+ 任务链空投（§3.3） |

**跨 Mod 敌人兼容（硬性规则）**：

1. **派系选取**：从 `Find.FactionManager` 枚举对玩家敌对且拥有可用 `PawnGroupMaker`（存在 Commonality > 0 的战斗组）的派系，按出现权重随机——其它 mod 的敌对派系天然在列，代码无需感知其存在；
2. **守卫生成**：`SiteMaker.MakeSite` 传入选定派系 + 威胁点，守卫由该派系自带 PawnGroupMaker 产出（mod 单位随派系自动出现）；Boss 巢穴护卫经 `PawnGroupMakerParms` 按宿主派系抽组；
3. **防御性回退**：派系枚举为空或生成失败时，回退到现有机械守卫路径（`MechCluster` SitePart，已有先例）；机械族/虫族等无标准 PawnGroupMaker 的派系走其原版生成器，不做特例硬编码；
4. **黑名单**：设置项 `dungeonFactionBlacklist`（defName 逗号列表，默认空），玩家可排除个别不平衡的 mod 派系；
5. 绝不自写判敌逻辑：守卫/Boss 均挂据点宿主派系，敌意与 lord 全走原版机制。

**接入扫描仪**：`CompDeepSpaceScanner.SiteTypes` 加权表追加试炼场/职业圣殿（低档副本进随机池，与既有三类据点并列）；Boss 巢穴低概率在池（权重 4/104 ≈ 3.8%，`requiresBossEncounters` 门控），同时由任务链（§3.3）定向生成。据点沿用 30 天过期 TimeoutComp。

**装备箱**：生成时直接调 `LootRoll.RollPlayerReward`（经 `DungeonGearGen.Generate` 的 `lootTier` 对应玩家奖励 Band 1~5，见 §1.2）产出随机强化/附魔武器/防具，武器从玩家科技水平可用的 weaponTags 池抽（沿用 `PawnWeaponGenerator` 的技术等级过滤思路）。

### 3.2 Boss：池化选取（原版 + Mod 全库，按财富预算，可多只）

> **v2 设计变更**：Boss 不再绑定 MMT 独占单位「远古守卫者」，改为池化选取（用户决策，2026-11）。实现细则见 `mmt-dungeon-design.md` §4.7。

- **候选池**：各 Boss 据点 SitePartDef 的 `bossPawnKindDefNames` XML 白名单 ∪ 自动扫描 Boss 池（`BossPool.AutoScan`：只收 `isBoss` / MMT 自建 Boss / 显式挂 `DefModExtension_MMTBossPoolExtension` 的单位，要求 `isFighter`、可敌对化、combatPower ≥ 40，非 MMT 排除 `neverIncludeInQuests`，全路径排除异常黑名单）。抽选时白名单与自动扫描都按段位 `minCombatPower` 过滤；Boss 召唤器菜单显式传 `whitelistUnconditional: true` 原样展示白名单，并共用干净的自动扫描池。
- **按财富选取**：Boss 预算 = 据点威胁点 × `bossBudgetFraction`（威胁点由财富公式推导）× 位阶 `bossBudgetFactor`；`minCombatPower`/`maxCombatPower` 按名义 `combatPower` 过滤（`MinCombatPowerForTier` = `max(40, combatPowerRange.min)`），预算扣费与可负担判断按 `EffectiveBossCost`（`max(combatPower, 核心血量 × 0.5)`）；权重围绕 `min(剩余预算, 可负担最高成本)` 平方衰减偏向强 Boss，已选种类不重复；数量上限 `bossCountRange`（巢穴 1~3 只）。
- **派系**：类人 → 据点宿主派系（入守卫 lord）；机械/虫/异常实体 → 各自原版派系；动物 → 无派系永久狂暴。不自写判敌逻辑。
- **掉落**：类人 Boss 与护卫按袭击者规则经 LootRoll 掷点掉装备（§1.4 钩子自动生效）；巢穴档位奖励池不变（dungeon 文档 §3.2）；任务链第三幕空投奖励（传说装备 ×2 + 职业凭证 ×1 + 远古数据核心 ×2）为任务奖励，照常发放。
- **后继新增 Boss**（含 MMT 自建单位）：定义 PawnKindDef 后把 defName 登记进据点白名单，或挂 `DefModExtension_MMTBossPoolExtension` 扩展进入自动扫描池，代码零改动。白名单位已改用实装的 `MMT_BossFireElementalLord`（火元素领主，CP 500）——原预留名 `MMT_BossAncientGuardian` 从未实装 PawnKindDef，召唤器默认白名单与召唤器 XML 已移除该无效字符串（其余旧 SitePart 白名单残留项会被 `GetNamedSilentFail` 静默忽略）。

<details><summary>原「远古守卫者」单体 Boss 设计（已被池化设计取代，仅供溯源）</summary>

- 原预留 PawnKindDef 名 `MMT_BossAncientGuardian`（机械体，基于大型机械体 race，healthScale 大幅提高）从未实装，现由 `MMT_BossFireElementalLord` 等池内真实 Boss 取代；若未来实装可沿用以下参数：武器为 MMT 未来武器 + 固定满强化 +15、附魔满槽（生成时 `Roll(tier 3)` 后补足：极品池保底 1 条）。
- 阶段机制：HediffComp severity 由 C# 按 HP 推进（血量 <50% 进 P2：MoveSpeed ×1.3，AimingDelayFactor ×0.8，ShootingAccuracyPawn ×1.1）。
- 掉落（必掉）：高档随机强化/附魔装备（tier 3）×1 + 随机职业凭证×1 + 远古数据核心×2。
- 上述定向掉落改由巢穴档位奖励池 + 任务链空投承担；阶段机制等自建 Boss 实装时可按白名单登记复活本设计。

</details>

### 3.3 任务链「远古军械库」（已实现，`Source/MyModeTest/Quests/RpgQuestChain.cs`）

QuestScriptDef `MMT_Quest_AncientArmory`（`1.7/Defs/QuestScriptDefs/MMT_Quests_RpgChain.xml`，autoAccept、rootSelectionWeight=0 不走随机任务池）+ 自定义根节点挂 `QuestPart_MMTAncientArmory` 阶段机（1.7 QuestPart 无 tick 虚方法，由 `GameComponent_RpgQuestChain` 250 tick 节流驱动），三幕：

1. **信号截获**：深空扫描完成 20% / 财富 ≥15 万每日 10% 概率触发（双开关 `rpgQuestsEnabled` + `bossEncountersEnabled` 门控）；发信并标注一处试炼场（II 档系数）；
2. **试炼收集**：收集职业凭证碎片×3（家园地图未禁用堆 + 殖民者背包 + 远行队货物计数；试炼场/职业圣殿均可重复刷）；任务页签实时显示进度（DescriptionPart）；
3. **守卫巢穴**：碎片凑齐 → 生成 BossLair 据点（III 档系数 ×2.0）→ 清剿判定同公会委托联动（`GenHostility.AnyHostileActiveThreatToPlayer` + sawHostiles 区分成败）→ 空投奖励：传说装备（tier 3，大师~传奇）×2 + 职业凭证×1 + 远古数据核心×2 → 结局信。

完成/失败均进入 30 天冷却后可再次触发；全部状态（阶段/据点引用/冷却）Scribe 持久化。

### 3.4 校验

- `tools/validate/rpg_quests.py`：QuestScriptDef 节点引用有效、SitePartDef workerClass 存在、Boss PawnKindDef 装备引用有效、掉落表/凭证碎片配方 defName 有效、黑名单设置读取正确。
- 贴图：3 个据点世界图图标（`World/WorldObjects/Sites/MMT_Site*` 现有目录模式）、Boss 贴图（若无合适复用项再 AI 生成）。

---

## 4. 设置汇总（`MMTSettings.cs` 追加）

| 设置项 | 字段 | 默认 | 说明 |
|---|---|---|---|
| 敌人装备随机强化/附魔开关 | lootRollEnabled | true | 普通袭击者 + 精英/Boss；关闭不掷点，已有数据保留；迷宫内始终由预算主导 |
| 玩家奖励装备随机强化/附魔开关 | playerLootRollEnabled | true | 独立于敌人开关，管副本/探索/迷宫宝箱/Isekai 奖励装备 |
| 普通敌人附魔概率倍率 | lootRollChanceFactor | 1.0 | 0–3，只放大普通敌人附魔率（不影响强化区间、精英/Boss 与玩家奖励） |
| 敌人装备增值折算 | enemyGearValueFactor | 0.4 | 0–1，缴获敌装强化/附魔增值折扣；手工强化/附魔/升阶一次后恢复全值 |
| 袭击强度位阶缩放 | raidEdlScalingEnabled | true | 袭击威胁点 × 位阶系数（F 0.5 → SSS 2.0） |
| 强化/附魔计入市场价值 | lootValueBonusEnabled | true | 控制 MarketValue StatPart 是否生效 |
| 每级强化价值加成 | lootValuePerLevel | 0.04 | 0–0.3，强化增值 = 基础价值 × 值 × 等级 |
| 附魔价值系数 | lootValueEnchantFactor | 1.0 | 0–3，模块基础价值 × 词条价值倍率 × 本系数 |
| 历练/职业总开关 | pawnProgressEnabled | true | 关闭不再获得 XP，Hediff 保留 |
| 任务链开关 | rpgQuestsEnabled | true | 入口 Incident 第一行短路 |
| Boss 巢穴开关 | bossEncountersEnabled | true | 玩家主动触发型，默认开 |
| 副本派系黑名单 | dungeonFactionBlacklist | "" | defName 逗号分隔 |

---

## 5. 性能与存档兼容

- 随机强化/附魔掷点只在装备生成瞬间（或 Boss/精英等级挂载时），结果写入既有 comp 列表字段（新增字段仅 `valueDiscounted` bool 与 hediff 标记，均随档 Scribe）；`MMT_EnchantStunCooldown` 只在雷暴/压制实际触发时挂载，由 `HediffComp_TimedExpire` 180 tick 到期自动移除；无新增 per-tick 全图扫描。
- 历练/职业/perk 数值全走 Hediff stage 原生 statOffsets/statFactors，享受原版 stat 缓存，不写自定义 StatWorker。
- 存档：全部新字段带默认值；旧存档小人无 comp 时静默跳过；关开关不删数据。
- 已知风险：CE 环境下远程伤害补丁可能不生效（与终局包 §2 相同结论，设置面板标注；本包不声明 CE 依赖）。

## 6. 实现阶段建议与验证（供后续开工参考）

| 阶段 | 内容 | 主要产出 |
|---|---|---|
| A | 随机强化+随机附魔 | `LootRoll.cs`、武器/防具生成钩子、`validate/loot_roll.py` |
| B | 历练/perk/职业 | 按 `mmt-class-design.md` §7 的 B1–B5 分步：历练/Perk 框架 → 技能效果库+职业导师台 → RoM 全职业生成器铺量 → 收尾 |
| C | 副本/Boss/任务链 | SitePart×3、`BossEncounter.cs`、Boss PawnKindDef、QuestScriptDef 链、`validate/rpg_quests.py`、据点/Boss 贴图 |
| D | 整合 | `MMTSettings` 面板分区、Keyed 翻译、AGENTS.md Source 清单更新、全量校验回归 |

每阶段验证：`dotnet build Source/MyModeTest/MyModeTest.csproj` + `PYTHONIOENCODING=utf-8 python tools/validate_new.py <套件>` + `python tools/validate_mod.py all` 回归。

游戏内手测路径：

1. Dev mode 生成袭击者 → 检查装备强化等级/附魔的 label 与 inspect；多档威胁点各抽一批验证分布；
2. 击杀/工作攒 XP → 升级选 perk → 导师台就职 → 技能 gizmo 可用；
3. 任务链三幕走完 → Boss 击杀 → 掉落传说装备与凭证；
4. 加装任意含敌对派系的 mod → 副本守卫出现该 mod 单位（跨 Mod 兼容验收）。

## 7. 待定项（实现时回填）

- ~~`PawnApparelGenerator` 在 1.7 的防具生成钩子签名~~（已回填 §1.5：`GenerateStartingApparelFor(Pawn, PawnGenerationRequest)`）；
- perk/职业 stat defName 以 1.7 实际为准逐一核对（§2.2/§2.3 表）；
- 品质暴击的品质生成 patch 点（`QualityUtility.GenerateQualityCreatedByPawn` 候选）；
- Boss race 基底选型（大型机械体 vs 自定义 body，实现时评估贴图成本）。
