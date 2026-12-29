# MMT 历练等级驱动的难度体系设计（任务 / 副本 / Boss）

> 手工维护设计文档（非生成物）。2026-12-02 初稿；2026-12-03 修订：§4.5 副本现状机制详解、§5.2 精英词缀详设、§5.4 Boss 血条 HUD、§6.2 历练 XP 收紧为五源制、任务经验与历练书奖励上调（难度越高奖励越好，已同步落 XML/C#）；同日再修订：§5.4 HUD 贴图 AI 终稿出图并接入（缺图回退纯色）。
> 状态：**已实施**（2026-12-03，§8 步 1~8 全部落地：EDL 位阶体系 / 五源经验 100+8×n^1.25 上限 200 / 副本五档段位门控+队伍快照 /
> Boss 分级缩放+精英词缀+血条 HUD / 晋升委托 / 世界 Boss 事件；校验套件 `progression_tiers`+`elite_affixes` 全绿；
> 手动测试步骤见 `docs/mmt-progression-difficulty-manual-test.md`）。
> 目标：任务系统、副本系统、Boss 系统统一改为**历练等级与财富并重（默认 5:5，原 7:3）**的难度模型，
> 随殖民地成长难度同步提升。配套分析当前等级上限/经验获取是否合适（§6）。

## 1. 背景与现状诊断

### 1.1 三个系统各有一把"难度尺"

| 系统 | 现状难度锚 | 代码位置 |
|---|---|---|
| 公会狩猎委托 | 历练等级（max(平均, 最高×0.75)）+ 财富加权（每 25 万 +1 上限，至多 +2）→ F~SSS 九段 | `GuildQuest.cs` `GuildQuestRank.ForColony` |
| 副本（深空扫描/据点） | **纯财富**：威胁点 = clamp(财富/100, 800, 5000) × 据点系数 × 档位系数（固定 3 档 1/1.6/2.5），玩家自选档 | `Dungeon.cs` `BaseThreatPoints` / `Exploration.cs` `ScanTier` |
| Boss 巢位 | **纯财富**：威胁预算 → 按 combatPower 从 Boss 池抽怪 | `BossPool.cs` `PickBosses` |

### 1.2 核心问题

1. **难度锚不统一**：委托看等级+财富，副本/Boss 只看财富。压财富刷等级的玩法会让委托偏难、副本偏简单，体验割裂。
2. **副本与历练等级完全脱钩**：3 档自选，玩家可以低等级进 T3 被碾或高等级刷 T1 割草。
3. **没有个体质量缩放**：所有难度都体现为"更多/更强的怪的数量点数"，Boss 只是"抽一只 combatPower 更高的怪"，没有分级成长、词缀、阶段化。
4. **段位表硬编码**：`GuildQuestRank.PowerBand` 等数值写在 C# 里，不符合"数值走 XML"的仓库约定，调平衡要改代码。

## 2. 核心设计：统一威胁等级（默认等级 5 : 财富 5，可调）

### 2.1 等级锚（沿用现有公式，抽为公共 API）

殖民地等效等级（`ProgressionProfile.ColonyLevel`，新文件 `Source/MyModeTest/Progression/ProgressionProfile.cs`）：

```
Lv_colony = max( 全部自由殖民者平均等级, 最高等级 × 0.75 )    // 与 GuildQuestRank.ForColony 现公式一致
```

- 取 max 是防"一个高玩带一群 1 级新人"把平均拉低导致难度塌陷；
- 副本/世界 Boss 用**进本队伍快照**替代（见 §4.3），委托/袭击类用殖民地口径。

### 2.2 财富锚（财富 → 等效等级映射）

财富是渐近增长的（后期轻松上千万），映射必须收敛，用渐近曲线：

```
Lv_wealth = 150 × W / (W + 200万)       // W = 殖民地总财富
```

| 财富 | 8 万 | 25 万 | 50 万 | 100 万 | 200 万 | 400 万 | 1000 万 | 渐近 |
|---|---|---|---|---|---|---|---|---|
| Lv_wealth | ≈6 | ≈17 | 30 | 50 | 75 | 100 | 125 | 150 |

封顶 150 的用意（2026-12-03 由 60/150万 上调）：配合等级上限 200，使"到顶"要求约 150 级 + 200 万财富
（0.7×150 + 0.3×75 = 127.5 ≥ SSS 门槛 127）；满级 200 零财富 EDL=140 也可纯等级到顶。

### 2.3 合成公式

```
EDL（有效难度等级） = w × Lv_colony + (1 - w) × Lv_wealth    // w = difficultyLevelWeight，默认 0.5（5:5）
```

示例（下表为初稿 w=0.7 时的演算，现默认 w=0.5）：

| 场景 | Lv_colony | 财富 | Lv_wealth | EDL |
|---|---|---|---|---|
| 新殖民地 | 2 | 8 万 | 6 | 3.2 |
| 中期 | 15 | 50 万 | 30 | 19.5 |
| 压财富高等级 | 40 | 20 万 | 14 | 32.2 |
| 咸鱼高财富 | 8 | 500 万 | 107 | 37.7 |
| 后期 | 60 | 400 万 | 100 | 72.0 |
| 到顶 | 150 | 200 万 | 75 | 127.5 |
| 满级零财富 | 200 | 0 | 0 | 140.0 |

可见 7:3 权重下：压财富依然被等级拉回（32.2 而非 40），咸鱼玩家被财富拉高（37.7 而非 8）——两个方向都保留了反制，这正是双锚的意义。

（2026-12-29 更新：历练等级已改无上限，现行等级锚为 `Lv_edl = SSS_minEDL × CL / SssAnchorLevel`（`SSS_minEDL=127`、`SssAnchorLevel=500`、默认 `w=0.5`），合成公式 `RawEDL = (w × Lv_edl + (1-w) × Lv_wealth) × DifficultyFactor`（`LevelEdlAnchor` 内部不再除 `w`）；`TierOf` 已移除 `CL>=500` 硬锁 SSS 短路，统一按 10 天移动平均 EDL 查表。）

### 2.4 位阶表（XML 化，全 mod 唯一权威）

新 Def `MMT_ProgressionTierDef`（`1.7/Defs/Misc/MMT_ProgressionTiers.xml`），EDL 查表得段位，三系统全部读这张表：

```xml
<MyModeTest.MMT_ProgressionTierDef>
  <defName>MMT_Tier_C</defName>
  <label>C 级</label>
  <tierIndex>3</tierIndex>            <!-- 0=F ... 8=SSS -->
  <minEDL>21</minEDL>                 <!-- EDL 区间 [minEDL, 下一档 minEDL) -->
  <combatPowerRange>80~115</combatPowerRange>   <!-- 委托选怪 -->
  <threatFactor>1.06</threatFactor>   <!-- 袭击/副本统一威胁系数 -->
  <bossBudgetFactor>1.0</bossBudgetFactor>      <!-- Boss 预算系数 -->
  <rewardFactor>1.0</rewardFactor>    <!-- 奖励倍率（XP/白银/掉落 tier 基准） -->
  <!-- 以下 lootEnhanceChance / lootMaxLevel / lootEnchantChance 三字段为兼容保留，LootRoll 已改用 MMT_LootRollConfig.xml -->
  <lootEnhanceChance>0.25</lootEnhanceChance>   <!-- 【已退役保留】旧敌人装备强化出现概率 -->
  <lootMaxLevel>3</lootMaxLevel>                <!-- 强化等级上限（1~上限均匀） -->
  <lootEnchantChance>0</lootEnchantChance>      <!-- 附魔出现概率（位阶 ≥ A 才出现） -->
  <unlockHints>解锁：世界站点委托</unlockHints>
</MyModeTest.MMT_ProgressionTierDef>
```

推荐档位参数（初值，实机微调；等级锚区间假设按 §6.4 方案 B 重定曲线后的节奏）：

| 段 | tierIndex | EDL 区间 | combatPower | threatFactor | bossBudget | 说明 |
|---|---|---|---|---|---|---|
| F | 0 | 0~4 | 0~40 | 0.5 | 0（不出 Boss） | 开局保护 |
| E | 1 | 4~11 | 35~60 | 0.69 | 0.3 | |
| D | 2 | 11~21 | 55~85 | 0.88 | 0.6 | |
| C | 3 | 21~34 | 80~115 | 1.06 | 0.9 | |
| B | 4 | 34~51 | 110~155 | 1.25 | 1.2 | 世界站点委托解锁 |
| A | 5 | 51~72 | 150~230 | 1.44 | 1.5 | 精英怪开始出现 |
| S | 6 | 72~98 | 220~320 | 1.63 | 1.8 | Boss 委托解锁 |
| SS | 7 | 98~127 | 300~620 | 1.81 | 2.2 | |
| SSS | 8 | 127+ | 600+ | 2.0 | 2.6 | 世界 Boss 事件解锁 |

敌人装备掷点参数（**已迁移至 `MMT_LootRollConfig.xml`**，见 `mmt-rpg-design.md` §1.2；下表位阶表三字段 `lootEnhanceChance`/`lootMaxLevel`/`lootEnchantChance` 仅作兼容保留，`LootRoll` 已不再读取）：

| 段 | 普通敌人武器强化区间 | 普通敌人防具强化区间 | 普通敌人附魔率（×`lootRollChanceFactor`） | 普通敌人词条稀有度 |
|---|---|---|---|---|
| F | 0~1 | 0~1 | 0 | — |
| E | 0~2 | 0~1 | 0 | — |
| D | 0~3 | 0~2 | 0.03 | F~C |
| C | 1~4 | 0~3 | 0.05 | D~C |
| B | 1~5 | 1~4 | 0.08 | D~B |
| A | 2~6 | 1~5 | 0.12 | C~B |
| S | 3~8 | 2~6 | 0.15 | C~A |
| SS | 4~9 | 2~7 | 0.18 | C~A |
| SSS | 5~11 | 3~8 | 0.20 | B~A（杂兵不出 S~SSS 词条） |

精英与 Boss 装备走独立精英表 `eliteBands`（只升等级不覆盖词条，Boss 最高保底 2 条+25% 第 3 条），玩家战利品箱走独立 `rewardBands`（Band 1~5，`playerLootRollEnabled` 控制），均不再共用普通杂兵概率。

（2026-12-03 门槛由 0/2/5/10/16/24/34/46/60 整体 ×2.125 放大取整：原 SSS=60 对应等级上限 200 的体系过低，现锚定"150 级 + 200 万财富到顶"。）

- 委托选怪区间沿用现有 `PowerBand`（数值巧合地对齐，迁移成本低）；
- `threatFactor` 同时用于副本威胁与**原版袭击统一缩放**（`Progression/RaidThreatScaling.cs` postfix `StorytellerUtility.DefaultThreatPointsNow`——威胁点唯一汇聚口，一切可缩放事件/世界据点全经此；副本基底即该入口，位阶缩放随 postfix 自动继承，开关 `raidEdlScalingEnabled`）；
- 奖励曲线（XP 2^rank、白银 1.8^rank、结晶/凭证门槛）也搬进表内，C# 只留查表逻辑。

## 3. 任务系统改造（公会委托）

改动最小，现有框架已经是等级驱动：

1. `GuildQuestRank.ForColony` 改为：算 EDL → 查位阶表得 maxRank → 保留现有"偏向中段"的加权随机。财富不再单独 +2（已含在 EDL 的 30% 里）。
2. **任务类型随段位分层解锁**：
   - F~C：本地/近距猎杀（现状）；
   - B~A：世界站点猎杀（现状 `IsWorld`）+ 副本联动委托（`GenerateRandomSite` 档位按段位映射，已有此通道）；
   - S+：Boss 讨伐委托（接 §5 Boss 池按 bossBudgetFactor 抽）；
   - SSS：世界 Boss 事件（§5.3）出现在委托池中（低权重）。
3. **晋升委托（新增，推荐）**：EDL 首次跨入新段位时，刷一个特殊委托（难度 = 新段位上限，奖励翻倍 + 纪念物品），完成后解锁新段位的常规委托池。制造"考级"节奏感；未通过前仍刷旧段位委托，不卡进度。
4. 委托 XP 奖励：现状 60×2^rank 已上调为 **200×(rank+1)²**（F=200 / C=3200 / A=7200 / SSS=16200，总量均分，难度越高奖励越大，各段均不低于旧曲线），后续随位阶表落地再并入 `rewardFactor`。

## 4. 副本系统改造

### 4.1 威胁公式（7:3 落点）

```
threatPoints = Clamp(BaseThreatPoints(homeMap) × siteThreatFactor, 0, MaxSiteThreatPoints=20000)
BaseThreatPoints = DefaultThreatPointsNow(homeMap)：原版主体（财富/人口曲线 + 殖民者战力 + 随机区间 × 游戏难度 threatScale
            × 适应度因子 × 定居天数曲线）clamp 到 [下限, 10000]，RaidThreatScaling postfix 再 × 位阶 threatFactor（0.5→2.0）
```

2026-12-11 起副本不再自建 `clamp(财富/100, 800~5000)` 基底：与殖民地袭击共用同一原版威胁点入口，难度威胁系数由原版内建（不再重复乘算），位阶缩放走 postfix（受 `raidEdlScalingEnabled` 开关控制，关掉副本位阶系数回 1）。2026-12-28 起明确 `BaseThreatPoints` 最高为原版 10000 × SSS 2.0 = 20000，再乘据点类型 `siteThreatFactor` 后统一钳到 `MaxSiteThreatPoints=20000`（类型系数不再能把名义总预算推过 20000；守卫/工事/Boss 在 T 内拆分，见 §4.4/§4.5）。财富同时出现在原版财富曲线和 EDL 权重里；F 段（×0.5）新手保护（Boss/精英另有个体缩放，见 §5）。

### 4.2 档位从"自选 3 档"改为"动态深度 1~5 档"

- 档位不再由玩家花声呐模块直接选难度，改为**扫描深度 = 解锁等级**：T1 默认，T2 需殖民地 EDL≥D 段，T3≥B 段，T4（新增）≥S 段，T5（新增）≥SS 段；声呐模块成本/扫描时长随档增加（沿用 `scanTiers` 机制扩展条目即可）。
- 档内实际威胁仍按 §4.1 的 EDL 公式结算——档位决定"奖励上限与场地类型池"，EDL 决定"具体多强"。
- 奖励 `lootTier`/品质区间挂到位阶表 `rewardFactor` 上。

### 4.3 队伍等级快照（防刷）

进本（传送/远征抵达触发地图生成）时，把**进本队伍**的等效等级（同 §2.1 公式，仅算到场殖民者）快照进 `SitePartParams.randomValue` 通道（副本档位现成用法）或 Site 扩展字段：

- 实现口径（`DungeonSiteGen.GenerateDungeonSite`）：建点时以主基地 `homeMap` 的殖民地 EDL 段位快照打包进 `SitePartParams.randomValue`（`tier + 快照段位×100`）；地图生成时按该 part 自己的 `randomValue` 读取奖励档位与快照段位（新增 `TierOf(SitePart)`/`SnapshotTierIndex(SitePart)` 重载支持同 def 多实例），Boss 预算与精英词缀按快照结算，中途增援/换人不会重算；
- 防止"1 级小号开门、满级大队进场"的刷法；配合地图保留补丁（玩家离场不 `DeinitAndRemoveMap`）与 `GameComponent_DungeonSpawnState`（同 `site.ID` 强制重建地图也不重发内容）杜绝重复进图刷守卫/Boss/奖励；
- 世界 Boss / 委托站点同理（委托接取时快照殖民地 EDL）。

### 4.4 守卫与派系

`PickHostFaction(guardBudget)` 按拆分后的守卫预算过滤宿主派系（普通战斗 `Combat`/`Settlement` maker 在该预算下 `CanGenerateFrom` 可用优先，宽松 options 池兜底）；守卫点数不再单独 `T × 0.7`，而由 `ComputeBudgetSplit` 统一拆 T：`guardBudget + fortBudget + bossBudget ≤ T`（见 §4.5），蓝图/AUR 图 fortBudget 并入守卫。

### 4.5 现状机制详解（2026-12-03 代码对照，改造前的基线）

**威胁点数**（`DungeonSiteGen`，纯财富驱动，与历练等级完全无关——正是本次改造要解决的点）：

```
T = Clamp(BaseThreatPoints(homeMap) × 据点类型系数, 0, 20000) / 同 Site 副本 part 数 multiCount
```

- 据点类型系数（扫描池 XML `ScanSiteEntry.threatFactor`）：稀有资源 0.5 / 轨道遗迹 1.0 / 机械据点 1.6 / 城市废墟 1.3；RPG 副本：试炼场 1.2 / 职业圣殿 1.4 / 远古守卫巢穴 2.0；
- 扫描档位系数不再乘威胁：档位只决定解锁门控、奖励池与装备品质地板（档位经 `SitePartParams.randomValue` 带给 worker）；
- 预算分配（`ComputeBudgetSplit`，守卫+工事+Boss ≤ T）：`bossShare = Clamp(bossBudgetFraction × bossBudgetFactor, 0, 0.6)`，`bossBudget = T × bossShare`，`nonBoss = T - bossBudget`；程序化布局 `guardBudget = nonBoss × 0.7`、`fortBudget = nonBoss × 0.3`，蓝图/AUR 增强蓝图 `guardBudget = nonBoss`、`fortBudget = 0`（并入守卫）。

**敌人怎么刷**（`SitePartWorker_MMT_Dungeon.PostMapGenerate`，全程包在 `EnemyGearBudgetUtil.PushSuppress` 内）：

1. **宿主派系**：`PickHostFaction(guardBudget)` 枚举对玩家敌对、非黑名单的敌人派系，优先选在当前守卫预算下通过普通战斗 `PawnGroupMaker.CanGenerateFrom` 的派系（宽松池兜底）；`guardBudget>0` 且无派系时以 `guardBudget` 回退原版机械集群 SitePart（覆盖 750 下限）；仍无怪且全图无敌对 pawn 时补 1~8 只 `Mech_Scyther` 保底；
2. **守卫**：仅收 `PawnGroupKindWorker_Normal` 的 `Combat`/`Settlement` maker，先 `CanGenerateFrom` 预检再按 commonality 加权抽组，预算严格在 `[points, min(1.15×points, maxTotalPoints)]`（无旧 500 下限）；主守卫扣除守卫锚点预留（`min(guardBudget×0.35, 锚点数×400)`），守卫锚点小队在该预留内按 200~400 申请并按实际小队 CP 扣减。PGM 产空回退 options 按 CP 严格记账（仅首只 1.15 倍 cheapest 兜底一次）。落位在哨位/室内格旁，统一加入 `LordJob_SitePawns` lord；
3. **Boss**：与 Boss 锚点共享 `bossBudget`（先锚点、后随机池，按 `EffectiveBossCost` 扣费），随机池 `BossPool.PickBosses` 从「XML 白名单 ∪ Boss 身份自动扫描（isBoss / MMT Boss 克隆 / 池扩展，≥ `MinCombatPowerForTier(快照段位)`）」抽选，失败槽位按 `remainingBudget = max(0, bossBudgetLeftTotal - spentBossCost)` 重抽补位（`excludeKinds` 排除已试与已成功种类，仅初次首只 1.5 倍兜底例外）。派系经 `ResolveDungeonBossFaction` 保证对玩家敌对且与已入场派系互不敌对；
4. 工事：2~4 哨位（每哨位 2~3 掩体）+ 市价预算 `fortBudget×10` 内自动炮塔（`BaseMarketValue` 计价，techLevel 取 def 或炮管有效值 ≤ 宿主派系、同 mod 包权重 ×3、排除迫击炮/泡沫炮塔/CompMannable/CompInitiatable/CompCanBeDormant/CompInteractable 及其子类）+ `GenStep_Power` 自动供电；蓝图/AUR 图不走 `BuildPosts` 也不额外买炮塔。副本 SitePart 均设 `disallowsAutomaticDetectionTimerStart=true` 关闭原版检测定时袭击。

**敌人装备池**（守卫与类人 Boss，"原版生成 + MMT 掷点"两段式）：

- **武器与防具**：原版按 PawnKindDef 的 `weaponMoney` / `apparelMoney` 抽取；`PawnWeaponBudgetPatch.cs` 的 `enemyGearBudgetScalingEnabled`（默认开）按 `clamp(1 + EDL后袭击点 / 步长点数 × 每档加成, 1, 上限)`（默认步长 1000 点、每档 +0.1 即 +10%、上限 ×5，三项均可在设置面板调整；默认 4 万点达到 5 倍封顶）对官方与 Mod 敌对派系同时放大 `weaponMoney` 与 `apparelMoney`，只增不减、生成后经 Finalizer 恢复。点数统一取基地 `DefaultThreatPointsNow`（经 `Patch_RaidThreatScaling` 已乘实时 EDL `threatFactor`），按 Game+Map+tick 缓存并 Push/Pop 随机状态，不随编队分波、抵达修正、预扣或 ERP 压缩后点数波动；MMT 副本/迷宫/委托等固定 CP 预算生成场景已通过 `EnemyGearBudgetUtil.PushSuppress` 抑制装备预算缩放，该缩放只作用于袭击等非抑制场景，且默认参数下原版 10000 威胁点×SSS 2.0=20000 点对应实际上限 ×3.0；
- **防具**：原版 `PawnApparelGenerator` 按 kindDef 的 `apparelMoney`/`apparelTags` 生成；
- **强化/附魔**：普通守卫由 MMT `LootRoll` 两条生成钩子（`TryGenerateWeaponFor` / `GenerateStartingApparelFor` postfix）按当前殖民地 EDL 位阶调 `RollRaiderGear`（`raiderBands` 区间与概率，近战/远程限定与 `enemyPolicy` 过滤，Tradeoff 与危险词条不进普通池）；掷中 `eliteGuardChance` 的精英守卫在 `ApplyEliteGuard` 内改走 `RollEliteGearForPawn`（只升等级不覆盖词条）——副本守卫属敌对派系自动在列；非类人 Boss（魔物/机械/虫/异常/动物）无装备，纯生物战力；
- 注意：固定 CP 预算生成场景（副本 `PostMapGenerate` 等）已用 `EnemyGearBudgetUtil.PushSuppress` 抑制武器/防具 `weaponMoney`/`apparelMoney` 预算缩放，不再吃叙事者点数对装备预算的放大红利；`LootRoll` 强化/附魔掷点仍按快照位阶独立结算。

**副本内奖励装备池**（`DungeonGearGen`，奖励箱，与敌人装备无关）：武器走 `AllWeaponPairs`（科技等级 ≤ 玩家派系，按 commonality 加权）；防具全库 `IsApparel` 扫描（≤ 玩家科技，权重 = generateCommonality 下限 0.05）；品质按档位地板~天花板（T1 精良~极佳 / T2 极佳~大师 / T3 大师~传奇），再经 `LootRoll.RollPlayerReward` 按玩家奖励 Band（扫描 1~5 档对应 Band 1~5）掷强化/多词条附魔。

## 5. Boss 系统改造

### 5.1 Boss 分级缩放（个体质量，Hediff 路线）

现状 Boss 只是"按预算抽一只 combatPower 合适的怪"。新增 `Hediff_MMTBossRank`（生成时由副本/委托 worker 挂上，severity = tierIndex）：

| 段 | 血量 | 伤害 | 护甲(钝/利) | 移速 |
|---|---|---|---|---|
| F / E | ×1.0（属性白板档：纯标记+血条，仍享 Boss 装备掷点） | ×1.0 | — | ×1.0 |
| D | ×1.1 | ×1.0 | +2% | ×1.0 |
| C | ×1.1 | ×1.05 | +2% | ×1.0 |
| B | ×1.2 | ×1.1 | +5% | ×1.0 |
| A | ×1.2 | ×1.1 | +5% | ×1.0 |
| S | ×1.5 | ×1.2 | +10% | ×1.05 |
| SS | ×2.0 | ×1.35 | +15% | ×1.1 |
| SSS | ×2.8 | ×1.5 | +20% | ×1.15 |
| 世界Boss | ×5.0 | ×1.8 | +25% | ×1.2 |

（2026-12-17 更新：按 `mmt-boss-tier-design.md` §5.1 补 F~B 五档 severity 0~4，`ApplyBossRank`
去掉 tierIndex≥5 门槛——全段位 Boss 均挂缩放档；Boss 池门槛 150→40（F 段 cpMax），委托狩猎
首个目标挂 BossRank 成"头领怪"，副本/委托/扫描 F 段起即出 Boss。机制复杂度梯度
（技能数/阶段化/召唤波/渲染放大走位阶表 bossSkillCount/bossPhaseEnabled/bossSummonWave/
bossRenderScale 四字段）与 30 技能池详见 `mmt-boss-tier-design.md` §4/§9。）

- **走 Hediff statFactors，不走 Isekai 的 StatWorker 全局 postfix**：MMT 已有 `RefreshLevelHediff` 先例（历练等级被动同款），侵入小、性能好、不碰全图 pawn、存档安全；
- 缩放只挂 Boss 个体，不改共享 PawnKindDef（Isekai 世界 Boss 的教训：改 def 会污染同种怪）。
- 实现细节（2026-12-24 修订）：`hediffClass` 为 `MyModeTest.Hediff_MMTBossRank`（`ShouldRemove=false`，防 F 档 severity=0 被健康 tick 移除导致 `BossRankOf` 回退 -1 与血条丢失）；`ApplyBossRank` 幂等（仅首次挂接掷词缀/技能池/阶段/装备掷点，重复调用只抬 severity 并补登记 HUD）。
- 敌方伤害/减伤口径：Isekai `Thing_TakeDamage_Patch` 对近战位阶伤害的第二次乘算由 `Patch_IsekaiTakeDamageMeleeCancel` 预除抵消（近战位阶倍率只经 `MeleeDamageFactor` 乘一次，远程弹道仍只在 TakeDamage 乘一次）；`MeleeDamageFactor` 全员统一压 `isekaiMaxMeleeDamageFactor`（默认 10）；`IncomingDamageFactor` 裸乘链（BossRank × 词缀坚韧/不屈 × 减伤技能 × Isekai VIT）加合并下限 `isekaiMinIncomingDamageFactor`（默认 0.2 = 该链最多减伤 80%，护甲与装备词条减伤另算且装备减伤已有 0.35 上限）；F/E「白板」指属性/词缀/技能缩放白板，仍享 Boss 装备掷点（`eliteBands` F/E 档）。
- 跨 Mod 兼容（上限/下限收口）：所有派生属性钳制统一收敛到幂等纯函数 `IsekaiStatCapBridge.ApplyStatCaps`，同时挂在 `StatWorker.FinalizeValue` 与 `StatWorker.GetValue(StatRequest, bool)` 并以 `-1000` 优先级（晚于其它 Mod 常用的 `Priority.Last = 0`）执行。`GetStatValue`/`GetValue` 全部汇入 `GetValue(StatRequest)`，因此其它 Mod 无论是用 hediff stage（如 Isekai、ERP 精英强化的 `statFactors`/`ArmorRating_*` 偏移）、`StatPart` 还是 `GetValue`/`FinalizeValue` Postfix 注入的属性，都会被同一套上限/下限收口且不会重复叠乘；人形 `HealthScale` 与部位生命帽、装备射程帽同样改为 `-1000` 收尾。自然护甲另设合并上限 `isekaiMaxNaturalArmor`（默认 1.0，滑条 0.3~2.0）：只钳人物自身的 `ArmorRating_Sharp`/`Blunt`（汇总种族基础与全部 Mod 偏移的自然护甲这一层），不削减防具单件护甲，保证穿甲仍有收益；护盾/吸收与防具减伤不走 `IncomingDamageFactor` 故不误伤护盾类 Mod。

### 5.2 精英词缀系统（详细设计）

**适用范围**：两类个体——① 精英守卫：A 段以上据点生成时，守卫落位后按概率掷精英（只挂词缀，不挂 §5.1 的 Boss 缩放）；② 全部 Boss（巢位/委托/世界 Boss，词缀与缩放叠加）。
（2026-12-17 更新：词缀梯度下放 D 段起——词缀 def `minTierIndex` 下放至 2~6 分层，
详表见 `mmt-boss-tier-design.md` §5.5；精英守卫掷点维持 A 段起步不动。
曲线修平后 `affixChance`：F/E 0、D 0.15、C 0.3、B 0.5、A 0.6、S 0.7、SS 0.8、SSS 1.0。）
实现口径（已修）：`Hediff_MMT_Affix.TryMergeWith` 恒 false 保证多条词缀各自独立 hediff 共存（同 def 防重复挂）；
BossRank 重挂只抬 `max(现有, 新)` severity 不累加；人物 stage 近战倍率统一写 `MeleeDamageFactor`（非武器侧 `MeleeWeapon_DamageMultiplier`）；
光环刷新同时调 `HediffComp_TimedExpire.ResetTimer()` 无缝续期；荆棘反弹设重入深度守卫防双荆棘互弹死循环。

**Def 定义**：新 Def `MMT_EliteAffixDef`（`1.7/Defs/Misc/MMT_EliteAffixes.xml`），数值全走 XML、C# 只留机制：

```xml
<MyModeTest.MMT_EliteAffixDef>
  <defName>MMT_Affix_Berserk</defName>
  <label>狂暴的</label>                <!-- 词缀前缀，写入血条/inspect/类人姓名 -->
  <weight>10</weight>                  <!-- 抽取权重 -->
  <minTierIndex>5</minTierIndex>       <!-- A 段起出现 -->
  <conflictGroup>trigger</conflictGroup>   <!-- 互斥组：同组一个体最多 1 条 -->
  <rewardFactor>1.5</rewardFactor>     <!-- 击杀 XP 倍率（多条乘算）兼掉落期望权重 -->
  <hexColor>#FF5533</hexColor>         <!-- 血条词缀标签色 -->
  <!-- 效果块（按词缀类型择一，全部可选字段） -->
  <triggerHpPct>0.3</triggerHpPct>     <!-- 触发型：HP% 阈值 -->
  <statFactors>...</statFactors>       <!-- 属性型：hediff stage 的 statFactors/statOffsets -->
  <auraRadius>8</auraRadius>           <!-- 光环型：半径 + 对友军施加的 hediff -->
  <grantAbilityDefName>...</grantAbilityDefName>  <!-- 技能型：授予 SkillFX AbilityDef -->
</MyModeTest.MMT_EliteAffixDef>
```

**挂词缀流程**（据点 worker / Boss 召唤器 / 委托共用 `EliteAffixUtil.Apply(pawn, tierIndex)`，生成时一次性结算）：

1. 按段位掷条数：`affixChance` D 0.15 / C 0.3 / B 0.5 / A 0.6 / S 0.7 / SS 0.8 / SSS 1.0；掷中条数 D~B/A 1 / S 1~2 / SS 2 / SSS 2~3 / 世界 Boss 固定 3；
2. 从可用池（`minTierIndex ≤ tierIndex`）按 `weight` 抽，同 `conflictGroup` 去重；
3. 每条词缀实例化一个 `Hediff_MMT_Affix`（实例字段 `affixDefName` 记录词缀 defName，`TryMergeWith=false`）挂到 pawn——
   - **属性型**：直接走 hediff stage 的 statFactors/statOffsets，零补丁（§5.1 同款机制）；
   - **技能型**：授予 `grantAbilityDefName` ability；唤雷连锁闪电带 `DefModExtension_MMTEliteSkillAI` 非池标记，Boss 由 `MMT_BossRank` 的 `HediffComp_BossSkillAI`、非 Boss 由 `MMT_EliteAffix` 的 `HediffComp_EliteSkillAI`（每 pawn 首个词缀 hediff 驱动一次）按 `EffectiveRange` + `CanHitTarget` 索敌施放（不走 `JobGiver_AIAbilityFight`，不进 30 技能池）；
   - **光环型**：`CompEliteAura` 每 60 tick 对半径内同派系友军施加/刷新短时 hediff（复用 SkillAura 的参数结构，敌对版）；
   - **触发型**（狂暴/不屈）：`CompEliteTrigger` 每 30 tick 检查 HP% 切换 hediff stage（stage0 休眠 / stage1 激活），轻量无事件订阅；
   - **吸血/荆棘/再生**：少量针对性补丁——吸血与荆棘走 `Pawn.PostApplyDamage` postfix 检查 instigator/受害者身上的词缀 comp（已有伤害 XP 补丁同挂点，成本可控），再生走 Comp 每 120 tick 愈合最重伤势。
4. 精英守卫掷点概率：A 段 10% 起步，每高一段 +10%（SSS 40%），仅据点守卫中的类人个体参与。

**词缀清单（初版 10 条，数值走 XML 可扩展）**：

| 词缀 | 前缀 | 互斥组 | 效果 |
|---|---|---|---|
| 狂暴 | 狂暴的 | trigger | HP<30%：伤害 ×1.3、移速 ×1.2（stage 切换） |
| 不屈 | 不屈的 | trigger | HP<20%：受伤 ×0.6、倒地阈值 +30% |
| 坚韧 | 坚韧的 | stat | 疼痛休克阈值 ×0.5、倒地阈值 +20% |
| 迅捷 | 迅捷的 | stat | 移速 ×1.25、近战闪避 ×1.3 |
| 再生 | 再生的 | sustain | 每 2 秒愈合最重伤势 0.8 HP |
| 吸血 | 吸血的 | sustain | 造成伤害的 15% 转治疗自身 |
| 荆棘 | 荆棘的 | sustain | 反弹所受近战伤害 20% 给攻击者 |
| 战吼光环 | 督战的 | aura | 半径 8 内友军伤害 ×1.1 |
| 硬皮光环 | 庇佑的 | aura | 半径 8 内友军钝/利护甲 +8% |
| 唤雷者 | 唤雷的 | skill | 授予连锁闪电 AbilityDef（射程 25、4 次弹跳，伤害按 BossRank ×(1+0.25×tier)，CD 30s） |

**显示与奖励**：

- 词缀前缀合成称号：写入 Boss 血条（§5.4）与 inspect 面板；类人精英/Boss 直接前缀其姓名（如「狂暴的熔火元素领主」）；
- 击杀奖励：XP ×（各词缀 rewardFactor 乘积），`Patch_ProgressKillXp` 结算（Boss 判定 `BossRankOf ≥ 0` 或 kind 名含 Boss 给 200，人类/普通动物 10、虫 8、机械 15）；词缀额外装备掉落由独立的 `Patch_AffixKillLoot`（`Pawn.Kill` Postfix）结算，不再要求击杀者带 `CompPawnProgress`（炮塔/机械/宠物击杀同样结算）。掉落改为期望预算制：期望件数 `Σ max(0, rewardFactor−1)×0.5` 随机取整、单次击杀最多 2 件，奖励 Band `rank≥7→3 / rank≥4→2 / 其它→1`、品质 `Good~Masterwork`（rank≥5 地板 Excellent），不再每条词缀必掉 1 件高 Band 大师/传奇装备。迷宫内仍由 `Patch_Maze_NoAffixLoot` 按 `allowAffixLoot`（默认 false）拦截；
- 校验：`tools/validate/elite_affixes.py`——词缀 XML 字段完备性、互斥组合法性、技能型引用的 AbilityDef 存在、minTierIndex 与位阶表衔接。

### 5.3 世界 Boss 事件（SSS 解锁）

整体借鉴 Isekai `IncidentWorker_WorldBoss`，但全部走 MMT 现有积木：

- **触发**：EDL≥SSS 后进入委托池（低权重）+ 每年至多 1 次的世界事件兜底；
- **站点**：15~60 格建 Site，7 天接受期 + 21 天完成期（Isekai 参数，实测节奏合理）；
- **Boss**：MMT 自产魔物派系 Boss（火元素四件套模板：`mmt-boss-framework.md`）挂 §5.1 世界Boss 行缩放 + 渲染放大（postfix `PawnRenderNode.GraphicFor` 缩放 drawSize，不改 def）；
- **阶段化**（新 Comp `CompBossPhase`）：按 HP% 切阶段——P1 常规技能；P2（<60%）解锁大招（SkillFX 新星/天降打击）+ 召唤小怪波；P3（<30%）狂暴词缀激活。技能切换通过增删 hediff 授予的 abilities 实现，ThinkTree 不变；
- **第三方混战**（可选）：到场时 50% 概率刷一支与 Boss 敌对的第三方派系小队（魔物派系与其它 NPC 天然中立的现状下，需给该队挂对魔物派系敌对的 lord）——先不做，列入 backlog；
- **奖励**：按段位表 rewardFactor 顶格 + 必掉职业凭证/能量结晶/传奇装备箱（复用 `DungeonGearGen`）。

### 5.4 Boss 血条 HUD（屏幕顶部）

**需求**：在场 Boss 的血条显示在屏幕正上方；多只并列竖排，最多 5 条。

**数据源与追踪**（`MMT_MapComponent_BossHud : MapComponent`）：

- `MapComponentTick` 每 60 tick 扫描一次 `map.mapPawns.AllPawnsSpawned`，收集带 Boss 缩放 hediff（`Hediff_MMTBossRank`，§5.1）的存活 pawn；死亡/倒地/消失自动剔除；
- 据点 worker / Boss 召唤器 / 委托在 spawn 时即时注册，避免等扫描窗口；
- 排序：段位高 → HP% 低优先，取前 5；超出 5 条时末条尾部显示「+N」。

**绘制**（`MapComponentOnGUI`，纯 Unity GUI 绘制，无 Window 对象、不进窗口栈）：

- 位置：屏幕顶部居中，单条 420×30（随 UI scale 缩放），多条竖排间距 4；
- 每条内容（2026-12-07 改版，视觉移植自 GCF GiantBossHealthBarHUD 纯代码绘制方案，MIT 许可）：标题牌匾（词缀前缀 + 物种名，如「狂暴的·熔火元素领主」，右侧接词缀图标）→ 中轴分隔线 → 装甲框体（双侧端盖+多层描边+四角括号）→ 滞后血条（受击残留缓追）→ 分层 HP 填充（健康绿/受伤黄/濒死红三段）→ 25%/50%/75% 刻度凹槽 → HP 数值居中（按部位求和 当前/上限 + 汇总百分比，读 `pawn.health.summaryHealth`；GCF 巨兽该值即 GCF 同步血量）→ 段位徽章叠左端盖（缺图不画）→ 世界 Boss 阶段徽记叠右端盖（P1/P2/P3 贴图+数字，缺图回退文本）→ 右侧 [+] 展开按钮（部位树抽屉：原版解剖树层级缩进、每部位一条子血条带滞后层、断肢置灰、超 12 行滚动）→ 进/退场 EaseOutCubic 展开收起动画；
- 段位色沿用位阶表（A 金 / S 橙 / SS 红 / SSS 紫 / 世界 Boss 彩虹描边）；
- 交互（已实施）：点击血条选中该 Boss 并镜头跳转，[+] 按钮展开/收起部位抽屉（Tick 音效）。

**兼容与边界**：

- 迷雾中不可见的 Boss 不显示（`cell.Fogged` 检查）；离开地图后 MapComponent 随 map 销毁，无残留；
- 对已有内容零侵入：追踪键就是 §5.1 的 hediff；§5.1 未实施前可用「敌对且 combatPower ≥ `BossPool.AutoScanMinCombatPower`(150)」作为回退识别——HUD 可以先独立上线，后接缩放与词缀；
- 性能：每 60 tick 一次全图扫描（据点图 pawn 量级 < 200）+ 每帧至多 5 条 GUI 矩形，开销可忽略。

**贴图方案（2026-12-07 改版后）**：血条框体已改为纯代码绘制的装甲框体（移植自 GCF GiantBossHealthBarHUD，MIT 许可，其本体无任何血条贴图资产），`MMT_BossBar_Frame` 不再被引用；仍在用的贴图：段位徽章 5 枚 + 词缀图标 10 枚 + 阶段徽记 `MMT_PhasePip`，落盘 `1.7/Textures/UI/BossHud/`（命名映射 `MMT_Affix_X`→`MMT_AffixIcon_X`），`BossHud.cs` 逐项懒加载（`ContentFinder`），缺图回退纯色/不画。AI 出图提示词与验收清单见 [`docs/mmt-boss-hud-texture-prompts.md`](mmt-boss-hud-texture-prompts.md)（其中框体与世界 Boss 专用框体两节已随改版作废）。

### 5.5 与普通袭击的关系（建议，可选）

不建议第一阶段就做 Isekai 式全袭击分级（`LordMaker.MakeNewLord` postfix 侵入强、和叙事者尺度打架）。第一阶段只把**魔物派系相关的事件袭击**（火元素爆燃等既有内容）走 EDL 系数；全袭击分级列入 backlog，待 7:3 模型在副本/委托上验证后再推广。

## 6. 等级上限与经验获取分析

### 6.1 需求侧：点满需要多少点？

通用天赋树（`MMT_Talents_General.xml`，生成物，2026-12-02 快照）：

| 成本 | 0 | 1 | 2 | 3 | 4 | 合计 |
|---|---|---|---|---|---|---|
| 节点数 | 1（起点） | 48 | 5 | 7 | 6 | **67** |
| 小计 | 0 | 48 | 10 | 21 | 24 | **103 点** |

- 每级 +1 天赋点（1 级起步 0 点）→ **点满全树需要 104 级**；
- 亲和觉醒节点（灵能觉醒 + 亲和动物 + 17 系亲和）已含在这 103 点内；但注意**单个 pawn 受 MO 亲和槽限制**（基础槽 + 职业凭证调谐至多 +3，`ManaOdysseyBridge.MaxExtraSlots=3`），单人无法真觉醒全部 17 系——"点满"按点数口径理解即可，全亲和收集天然是多 pawn 分工的事；
- **MO 法术点与天赋点是同一池**（ManaPointsBridge：MO 获取清零，法术学习扣历练池）——法师还要额外点数学 MO 法术，所以等级上限必须 >104 才够"树满 + 法术自由"。

### 6.2 供给侧：XP 来源收紧（五源制）与日收益估算

**2026-12-03 设计变更：历练 XP 只保留 5 个来源——冥想、击杀、任务、施法、历练书。** 设计意图：历练 = 战斗与修行导向，杜绝"种田练级"的被动挂机收益，等级成长与战斗内容（委托/副本/Boss/施法）强绑定。

保留来源（加粗数值为本次调整）：

| 来源 | 数值 | 频率/冷却 | 代码位置 |
|---|---|---|---|
| 冥想 | **8 XP/次**（原 4） | 同 pawn 2500 tick 冷却 | `Patch_TalentMeditationXp` |
| 击杀 | 人类 10 / 虫 8 / 机械 15 / Boss 200，叠加 combatPower 档加成 2~160 | 无冷却 | `Patch_ProgressKillXp` + `Patch_TalentKillBonusXp` |
| 任务 | 公会委托 200×(rank+1)² 总量均分（F=200 … SSS=16200，已替换 60×2^rank）；后续任务链结算走同一通道 | 每期 1 单 | `GuildQuest.cs` |
| 施法 | 灵能：基础 5 + 熵耗，钳 3~50（同 pawn 2500 tick 冷却）；MO 法术：15+10×tier（按次无冷却） | — | `Patch_TalentAbilityXp` / `ManaPointsBridge` |
| 历练书 | **800 XP/本**（原 500） | 副本产出：**I 1~2 / II 2~3 / III 3~4 本**（原 I×1 / II 1~2 / III×2；远古守卫巢穴 3~4 本），难度越高数量越多 | `IngestionOutcomeDoer_GiveProgressXp` |
| 魔力核心（魔核）吸收 | 小 **200** / 中 **600** / 大 **1800** / 巨 **5400** XP/颗（原 Isekai XP 700/2100/7000/21000 不再发放） | 无冷却；右键「吸收魔力核心」单颗或「全部吸收」，按颗计；正常吃 `MMTSettings.XpMultiplier`、升级产历练点并 1:1 同步 Isekai 属性点 | `ManaCoreAbsorbPatch`（`CompUseEffect_ManaCore.DoEffect` Transpiler）+ `MMT_Patch_ManaCoreXp.xml` |

**魔核改发 MMT 历练经验（2026-12-23 需求）**：原 Mod 四档魔核（`Isekai_SmallManaCore` / `Isekai_ManaCore` / `Isekai_BigManaCore` / `Isekai_HugeManaCore`）右键吸收走 `IsekaiComponent.GainXP`，而统一成长桥 `Patch_Unified_IsekaiGainXp` 对所有玩家派系 `GainXP` 一律拦截（`return false`），导致此前吃魔核只扣物品不给任何经验。现通过：
1. XML Patch `1.7/Patches/MMT_Patch_ManaCoreXp.xml` 把四档 `CompProperties_UseEffectManaCore.xpAmount` 改为 **200 / 600 / 1800 / 5400**——原 Mod 的「全部吸收 (总经验)」浮动菜单标签与批量吸收提示直接读 `Props.xpAmount * count`，改后界面数字自动正确。
2. **转换配方同步守恒（防无限刷经验）**：经验取 200 的 3 倍等比（1:3:9:27），但原 Mod 小↔大、小↔巨配方按旧比例写的是 **10 颗**、**30 颗**小魔核——若只改经验不改数量，「1 大拆 10 小（2000 XP）→ 合回 1 大」每轮净赚 200 XP（巨魔核同理每轮净赚 600 XP），构成零材料无限经验循环。因此同一 XML Patch 把 4 条配方的小魔核数量改为严格等价数：
   - `Isekai_FuseBigManaCore`（10 小 → 1 大）改 **9 小**入料（`ingredients` count 9）；
   - `Isekai_SplitBigManaCore`（1 大 → 10 小）改产 **9 小**（`products` 9）；
   - `Isekai_FuseHugeManaCore`（30 小 → 1 巨）改 **27 小**入料；
   - `Isekai_SplitHugeManaCore`（1 巨 → 30 小）改产 **27 小**。
   其余 4 条配方（3 小↔1 中、3 大↔1 巨）原比例即精确守恒不动。最终全部 8 条配方满足经验严格守恒（200/600/1800/5400 = 200×3ⁿ）；跨小核链融合时市价略降（9 小=450 银 vs 1 大=500 银），不存在白银或经验方向的套利。配方均不设 `workSkill` 的原设定保持不变。
3. `ManaCoreAbsorbPatch` 对 `CompUseEffect_ManaCore.DoEffect` 打 **Transpiler**：仅把其中唯一一处 `IsekaiComponent.GainXP(int, string)` 调用替换为 `ManaCoreAbsorbPatch.GrantAbsorbXp`——玩家派系且带 `CompPawnProgress` 时改调 `mmt.AddXp(xp, showMote: true)`（飘字「+X 历练」），其余情况（非玩家/宠物扩展路径）回落原 `ic.GainXP(xp, source)`。消耗颗数、`pendingBulkAbsorb` 批量结算、蓝色法术特效、浮动菜单与外部 Mod postfix 全部沿用原方法不改动。
4. 物品与配方描述同步：`[StaticConstructorOnStartup]` 在语言包 DefInjected 注入之后，把四档魔核中英文描述末尾的「Absorbing this core grants … XP.」/「吸收此核心可获得…经验。」替换为新历练经验数值，并把上述 4 条转换配方中英文描述里的 `10`/`30` 颗小魔核改为 `9`/`27`（避免中文翻译包旧描述覆盖 XML Patch）。

**移除来源清单（实现时删除对应 Harmony 补丁类，补丁越少越稳）**：伤害 XP（`Patch_ProgressDamageXp`，0.1/点）、技能学习 ×0.2（`Patch_ProgressSkillXp`）、工作完成表（`Patch_TalentJobXp`，手术 25 / DoBill·研究 8 / 采矿 6 / 搬运 2 / 清扫 1 等）、品质产出 2~75（`Patch_TalentQualityXp`）、社交 2（`Patch_TalentSocialXp`）、贸易 15（`Patch_TalentTradeXp`）、招募 38（`Patch_TalentRecruitXp`）、捕获 6（`Patch_TalentCaptureXp`）、熵累积（`Patch_TalentEntropyXp`）、集中消耗（`Patch_TalentPsyfocusSpendXp`）。`TalentXpUtil` 冷却工具与击杀加成表保留复用。

日收益估算（收紧后）：

| pawn 类型 | 日收益估算 | 说明 |
|---|---|---|
| 战斗主力 | **500~1500/天** | 袭击日击杀爆发（单只 12~175）+ 施法 + 委托均分 |
| 灵能法师 | 300~900/天 | 冥想上限 ≈8×(60000/2500)≈192/天 + 灵能施法 3~50/2500tick + MO 按次 15~105 |
| 纯后勤 | **≈0 主动来源**，仅委托均分 + 历练书（约 100~400/天 波动） | 设计意图：后勤不练级，战斗内容驱动成长 |

图均按 **500/天（保守）/ 1500/天（活跃）** 两档估，约为收紧前（1500~3000/天）的 1/3~1/2，等级曲线需同步放缓（见 §6.4）。

### 6.3 现状曲线分析（50×n^1.5）

| 等级 | 升级所需 | 累计 XP | @500/天 | @1500/天 |
|---|---|---|---|---|
| 10 | 1,581 | 5,552 | 11 天 | 4 天 |
| 20 | 4,472 | 33,568 | 67 天 | 22 天 |
| 30 | 8,216 | 94,515 | 189 天（3.2 年） | 63 天（1 年） |
| 50 | 17,678 | 344,757 | 689 天（11.5 年） | 230 天（3.8 年） |
| 80 | 35,777 | 1,127,033 | 2254 天（37.6 年） | 751 天（12.5 年） |
| **104（树满）** | 53,030 | **2,179,587** | **4359 天（72.7 年）** | **1453 天（24.2 年）** |
| 200 | 141,421 | 11,243,085 | 375 年 | 125 年 |
| 1000 | 1,581,139 | 631,665,159 | 不可达 | 不可达 |

（1 游戏年 = 60 天）

**结论：现状不合适。**

1. **点满树（104 级）需要 24~73 游戏年**（XP 五源制收紧后供给降半，更加不可及）——远超"长线养成"的合理区间（RimWorld 一个典型存档 3~8 年），事实上点不满；
2. **1000 级上限是名义装饰**：6.3 亿累计 XP 实际不可达，与"点满树+法术池"的真实需求（~150 级）完全脱节；
3. 曲线指数 1.5 太陡：20→30 级就要开始按"年"计，中段（30~80）挫败感最强，恰好是天赋树展开的关键期。

### 6.4 调整方案

| 方案 | 上限 | 曲线 | 树满(104级)累计 | 满级累计 | 树满 @500/天 | 树满 @1500/天 |
|---|---|---|---|---|---|---|
| **B（推荐）** | **200** | **100+8×n^1.25** | **13.5 万** | **55.8 万** | **≈269 天（4.5 年）** | **≈90 天（1.5 年）** |
| A | 1000（不变） | 100+8×n^1.25 | 13.5 万 | ~2012 万（不可达） | — | — |
| C | 150 | 6×n^1.2 | 7.5 万 | 16.7 万 | ≈149 天（2.5 年） | ≈50 天（0.8 年） |

**推荐方案 B**，理由：

- 200 级 = 199 点：103 点满树 + **96 点富余给 MO 法术池**（主修 2~3 系法术够用，全系制霸本就不该单 pawn 完成）；
- 100+8×n^1.25 与五源制后的供给（500~1500/天）对齐：20 级 ≈ 5.2 千（3.5~10 天）、50 级 ≈ 2.9 万（19 天~2 个月）、104 级 ≈ 13.5 万（1.5~4.5 年）——天赋树展开期都在"有盼头"的区间；
- **常数项 100 专治"开头升级过快"**：每级保底 100 XP（1 级 108、5 级 160、10 级 242、104 级 2757），开局击杀几只不再连跳 5 级，前 10 级累计 ≈1.7 千（活跃档也要 1 天多）；常数项全程匀速生效，越往后占比越小（200 级单级 6117 中占 1.6%），不会拖累后期节奏；
- 满级 55.8 万：活跃档 ≈ 6.2 年、保守档 ≈ 18.6 年——满级是长存档极限目标，且满级后 MO 法术点停涨（等级封顶）形成自然终局；
- 曲线改动只需改 `XpForLevel` 一处 + `XpTable` 预计算，**存档兼容**（xp/level 字段不变，旧档按新曲线续升，可能一次性连跳几级，可接受；或迁移时按新旧累计差补点——列入实施细节）；
- `MMTSettings.XpMultiplier`（0.1~5）保留为玩家自调口，不动。

**调参备选项（供实机微调参考）**：若实机感觉整体偏快，可抬为 **100+10×n^1.25**（树满 16.6 万、满级 69.2 万）；若嫌后期太快可把指数抬到 1.3。只动一个系数/指数即可，`XpForLevel` 单点修改。

配套微调（随方案 B 一起做）：

- 委托 XP 奖励已上调为 200×(rank+1)²（§3.4，难度越高奖励越大，全段位不低于旧 60×2^rank）；
- 历练书调至 **800/本** 且掉落数量上调为 **I 1~2 / II 2~3 / III 3~4 本**（§6.2）：五源制下书是后勤 pawn 的主要升级通道，难度越高掉落越多，作为副本吸引力；
- 冥想调至 **8 XP/次**（§6.2）：法师日常保底来源；
- `MMT_PawnProgress` Hediff 的 20 档 severity stage（20 级后成长走天赋树）不受等级上限调整影响，无需改。

## 7. 其它建议

1. **设置项**：`MMTSettings` 加"难度权重"滑条（等级:财富 默认 5:5，可调 10:0 ~ 3:7）与"难度系数"总倍率——不同玩家对 RPG 化接受度差异大，给口子比定死好。
2. **难度回落保护**：殖民者死亡/征兵导致等级骤降时，EDL 用**移动平均**（如最近 10 天均值）而非瞬时值，避免团灭后被高难度委托/副本补刀，也防"故意送死降难度"。
3. **多 pawn 差异**：等级锚用殖民地/队伍口径是"对外难度"；个人奖励（XP）不受影响。注意 BOSS 缩放按快照段位，不按单个玩家等级。
4. **与叙事者的边界**：本体系只管 MMT 自产内容（委托/副本/Boss/魔物事件），**不改原版叙事者的财富袭击**——两套尺度并存是 RimWorld 生态常态，强行统一反而失控。
5. **校验**：新增 `tools/validate/progression_tiers.py`（位阶表字段完备性、EDL 区间连续无空洞、combatPower 区间与 `BossPool.AutoScanMinCombatPower` 衔接、曲线参数与 `PawnProgress` 常量一致性）与 `tools/validate/elite_affixes.py`（词缀 XML 字段/互斥组/技能引用，见 §5.2）；Boss 血条为纯 C#，无需 XML 校验。
6. **文档联动**：实施后需更新 `mmt-dungeon-design.md`（威胁公式章节）、`mmt-boss-framework.md`（分级缩放）、`mmt-talent-tree.md`（等级/点数口径）与根 `AGENTS.md` 的 Progression 条目。
7. **暂不做（backlog）**：全生物 MobRank 分级（Isekai 式全图 pawn 分级，侵入最强）、全袭击分级、第三方混战、词缀 UI 图标化。等 7:3 模型验证后再逐项评估。

## 8. 实施顺序

| 步 | 内容 | 依赖 |
|---|---|---|
| 1 | `ProgressionProfile`（EDL 计算）+ `MMT_ProgressionTierDef` 位阶表 + 校验套件 | 无 |
| 2 | 公会委托迁移（ForColony → EDL 查表，奖励入表） | 1 |
| 3 | 经验曲线方案 B（100+8×n^1.25 重定 + 上限 200 + **XP 五源制**：删除多余 XP 钩子、冥想 8、历练书 800 + 旧档迁移） | 无，可与 1-2 并行 |
| 4 | 副本改造（§4.1 威胁公式 + §4.2 动态档位 + §4.3 队伍快照） | 1 |
| 5 | Boss 分级缩放 Hediff + 精英词缀系统（`MMT_EliteAffixDef` + `EliteAffixUtil` + 光环/触发 Comp） | 1（词缀依赖 SkillFX 现成积木） |
| 5b | Boss 血条 HUD（`MMT_MapComponent_BossHud`，可先以 combatPower≥150 回退识别独立上线） | 无（缩放/词缀接入后自动增强） |
| 6 | 晋升委托 | 2 |
| 7 | 世界 Boss 事件（CompBossPhase + Site 事件） | 5 |
| 8 | 设置项 + 文档联动更新 | 全部 |
