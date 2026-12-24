# MMT 迷宫掉落改造设计（兼容原 Mod 掉落 + 保留 BOSS 层 MMT 掉落 + 无限层预算）

本文是无限层地下迷宫（`MMT_IsekaiMazePlan`）掉落系统的专项设计与数值对照文档，与 `docs/mmt-maze-design.md` 配套。
只作用于 MMT 自己的多层计划（`spineWorkerClass = MMTMazeSpineWorker` 且经 `MMTMazeBridge.IsMazeMap/IsMazePlan` 判定），原 Mod（Isekai Dungeons Add-on）的裂隙门、公会多层调查任务、百层塔、龙巢等其它玩法完全走原代码，不受任何影响。

---

## 1. 三种口径对比：原 Mod 原版 → MMT 当前 → 本次改造

| 维度 | 原 Mod 原版（裂隙门 / 多层地下城） | MMT 迷宫当前实现 | 本次改造后（默认配置） |
|---|---|---|---|
| 清层触发 | `DungeonMapComponent.GrantClearRewards`（本层 Boss 死或全清） | 同左，走原 Mod 清层锁存 | 同左，不新增刷奖入口 |
| 清层散装战利品堆 | 有。按 `kind.lootValueByRank` 预算配装备/符文/钱币/圣物/魔核，外加保底魔核包 | **无**（`WithholdsFloorLoot=true` 扣掉） | **有，且兼容原版画风**：预算版散装堆（基础包调 1 次原版生成器 + 超额预算公开 API 配货），落点在 `comp.RewardCell`（Boss 房中心格） |
| 清层转盘宝箱 | 有。保底 1 个 `ChestTierFor(rank)` 箱 + 按概率追加低一档箱 | **有**。同样保底 1 个 + 原版额外箱概率表，走公开方法 `comp.PlaceBonusChest`，拿回基地右键弹 `Window_TreasureReel` 转盘 | **同左，且箱内中奖物过科技门禁**：只针对 MMT 迷宫宝箱 `Window_TreasureReel` 构造函数 Postfix 重抽 `strip[42]` 中奖槽直到 `MazeLootTechGate` 放行（界面显示与实际奖品一致），其余槽位与原 Mod 其它宝箱完全不动 |
| 掉落科技水平门禁 | `lootFollowsPlayerTech` 默认 **false**（原 Mod 默认箱内上限是 Archotech）；`LootTech.PlayerTechLevel` 对 Industrial 派系硬返回 Industrial 且 Isekai 家族物品豁免 | **无**，基础包与 `TreasurePool` 装备可能含超当前研究科技物品 | **有，`lootRespectTechLevel=true` 默认开**：所有迷宫自产散装、基础包保留项、符文、圣物、跨 Mod 装备/材料、转盘箱中奖项、BOSS 巢穴包条目统一过 `MazeLootTechGate`（科技等级 ≤ 当前科技上限且研究前置/解锁配方已完成）；被滤物品价值折算回补到剩余预算，**不丢预算也不掉超科技物品** |
| 跨 Mod / MMT 材料与装备入池 | 受 `lootFromOtherMods` 与 `LootSources` 家族白名单限制 | 仅 `TreasurePool` 装备，无 MMT 资源/跨 Mod 材料 | `lootAllowCrossModItems=true` 默认开：装备池 = `PawnWeaponGenerator.AllWeaponPairs` + 全库防具 + `TreasurePool`；材料池 = `ResourcesRaw`/`Manufactured` 子树下全部合规资源（含 MMT 自有资源与所有已装 Mod 材料），统一过科技门禁与 `lootItemBlacklist` |
| 藏宝房地面堆 | 有。`PlaceTreasure` 调 `GenerateTreasureLoot`（清层预算的 `TreasureLootFraction`≈0.22） | **无**（补丁拦 `PlaceTreasure`） | 默认关，XML `allowTreasureRoomLoot` 可开；开后**也走同一无上限预算公式**的小堆，而非原版封顶曲线 |
| 击杀掉魔核 | 有。`MobRankRewards.SpawnManaCoreDrops` 按怪位阶概率掉魔核 | **无**（补丁拦 `SpawnManaCoreDrops`） | 默认关，XML `allowKillManaCoreDrops` 可开（开则放行原 Mod 按怪位阶掉落逻辑） |
| 兽栏物资 / 精英词缀额外装备 | 有（兽栏房 / 词缀怪） | 无（拦截） | 默认仍关，分别留 `allowBeastVault` / `allowAffixLoot` 独立开关，防穿透主预算 |
| 人形怪自身穿戴装备 | 死亡尸体正常掉落 | 正常掉落（但迷宫内屏蔽了 MMT LootRoll 强化，故为原 mod 普通锻造装备） | 不变 |
| 清层经验 | Isekai XP（`kind.LootWorker.ClearXpPerColonist`） | MMT 历练 XP（`EDL基础经验 × (1 + N×0.1)`，Isekai `GainXP` 全拦） | 不变（继续发同一 MMT 线性历练 XP、拦 Isekai XP；详见 `mmt-maze-design.md` §3） |
| BOSS 层（每 10 层）MMT 巢穴包 | 无此概念（多层计划最后一层才有额外收尾） | `DungeonRewardGen.SpawnTiered` 投 `MMT_SitePart_BossLair` 池，档位 III→IV→V | **保留并按层加份 + 过科技门禁 + 计入清层预算**：默认 `bossLairExtraCopyStepLayers=25`、`bossLairMaxExtraCopies=10`（总份数 = 1 + min(10, floor(N/25))：第 10 层 1 份、第 30 层 2 份、第 50 层 3 份、第 100 层 5 份、第 250 层起 11 份封顶）；`bossLairCountsInLootBudget=true`（默认）时先投巢穴包并按 `SpawnTiered` 返回值统计实际落地市价 `L`，从本层清层总预算 `V(N)` 扣除，只把 `max(0, V-L)` 配给散装战利品（原版宝箱照发；若 `L ≥ V` 则本层只发巢穴包+原版宝箱，总收益约 `max(V, L)` 而非 `V+L`）；巢穴包被科技门禁滤掉的条目价值不另做预算外回补，自动留在剩余预算内重配合规实物（设 `bossLairCountsInLootBudget=false` 恢复旧预算外叠加+单独回补） |
| 层数与预算上限 | 多层计划固定 `floorCount`；曲线在 Nation(9) 封顶 138,240 银 | 层数无上限；BOSS 层 MMT 档位 50 层封顶 V 后固定 | **层数无上限，清层物品总预算 V(N) 无上限且足额落地**；默认 `lootLayerCurveMode=SameAsThreat` 与怪物 `LayerFactor(N)` 完全同曲线（含每 10 层 ×1.5 阶跃），预算主要压缩为「贴合预算的高强化/高附魔/高品质装备 + 高值材料 + 有软上限的魔核 + 零头金银」，不再用上千堆白银和数万颗魔核铺地 |

### 1.1 原 Mod 掉落范围三方案对比（代码全部支持，XML 一键切换）

> 注：下表 `XML 切法` 行描述的是三种范围方案的差异参数；本次新增的科技门禁、跨 Mod 池、`SameAsThreat` 曲线与兜底默认参数在方案 A/B/C 下统一生效（除非单独在 XML 改）。

| 维度 | 方案 A：全层原版式清层奖励 + BOSS 叠 MMT（**本次默认采用**） | 方案 B：仅 BOSS 层双拼，普通层纯经验 | 方案 C：原 Mod 生态全恢复 + BOSS 叠 MMT |
|---|---|---|---|
| XML 切法 | `lootScopeMode=AllFloors`，`normalFloorLootFactor=0.6`，`allowTreasureRoomLoot=false`，`allowKillManaCoreDrops=false` | `lootScopeMode=BossFloorsOnly`（其余同 A） | `lootScopeMode=AllFloors`，`normalFloorLootFactor=1.0`，`allowTreasureRoomLoot=true`，`allowKillManaCoreDrops=true` |
| 普通层清层 | 预算版散装堆（×0.6）+ 原版宝箱 | 只发 MMT 历练经验 | 预算版散装堆（×1.0）+ 原版宝箱 |
| BOSS 层清层 | MMT 巢穴包（计入预算 V）+ 剩余预算散装堆（`max(0, V-L)`）+ 原版宝箱 | 同左 | 同左 |
| 藏宝房 / 击杀魔核 | 默认关（可单独开） | 默认关（可单独开） | 开（藏宝房走预算公式；击杀魔核走原 Mod 概率） |
| 特点 | 每层开箱有正反馈，同时突出每 10 层 BOSS 的大奖地位 | 节奏最干净，物品最集中于 BOSS 层 | 最接近原 Mod 完整刷本生态，但掉落总频次与通胀最高 |

---

## 2. 原 Mod 掉落源码机制与数值基准（只读核实）

源码位置（只读参考，不改）：
`D:/steamcmd/steamapps/workshop/content/294100/3813394602/Source/IsekaiDungeons/`

### 2.1 清层生成器 `DungeonLootGenerator.GenerateClearLoot(rank, def, rankIndex=-1f)`

目标预算 `T = max(0, def.lootValueByRank.Evaluate(rankIndex >= 0 ? rankIndex : (int)rank)) × ValueScale`。
注意：**`lootValueByRank` 曲线本身已含原 Mod 的 1.5 倍副本溢价，不能再乘 `DungeonTunables.LootValueMultiplier`**；而 `ValueScale` 默认取 `globalLootMultiplier`（默认 1），`WithValueScale(scale, func)` 作用域内会**替换**它（非叠乘），保底魔核包不受 `ValueScale` 缩放。

曲线 `IsekaiDungeonBase`（`Defs/DungeonKindDefs/DungeonKinds.xml`）为 0~9 每档 ×2：

| 位阶 `(int)rank` | 预算 T（银） | 装备件数（硬上限 `GearPieceCap`） | 符文颗数（最高品阶） | 圣物期望抽取次数 | 保底箱品阶（期望箱数含额外箱） | **预算外白送保底魔核包**（市价估算） | 散装堆粗估总市价（不含宝箱内物品） |
|---|---|---|---|---|---|---|---|
| F (0) | 270 | 2（2） | 0~1 颗（I，50% 概率） | 0 | 青铜 T1（1.20） | 小魔核 4~6 → 200~300 银 | ~600~1,200 银 |
| E (1) | 540 | 2（2） | 0~1 颗（I，50%） | 0 | 青铜 T1（1.20） | 小魔核 4~6 → 200~300 银 | ~800~1,500 银 |
| D (2) | 1,080 | 2~3（3） | 1 颗（II） | 0.5 | 青铜 T1（1.20） | 中魔核 4~6 → 600~900 银 | ~2,200~4,000 银 |
| C (3) | 2,160 | 2~4（4） | 1~2 颗（II） | 0.8 | 青铜 T1（1.20） | 中魔核 4~6 → 600~900 银 | ~3,800~6,500 银 |
| B (4) | 4,320 | 2~5（5） | 2 颗（III） | 1.1 | 白银 T2（1.45） | 大魔核 4~6 + 强化核 3~4 → 4,400~6,200 银 | ~10,000~14,000 银 |
| A (5) | 8,640 | 2~6（6） | 2~3 颗（III） | 1.4 | 白银 T2（1.45） | 大魔核 4~6 + 强化核 3~4 → 4,400~6,200 银 | ~16,000~23,000 银 |
| S (6) | 17,280 | 2~8（8） | 3 颗（IV） | 1.8 | 黄金 T3（1.85） | 巨魔核 3~4 + 星碎片 2~3 + 强化核 3~5 → 8,900~13,000 银 | ~32,000~45,000 银 |
| SS (7) | 34,560 | 2~10（10） | 4 颗（IV） | 2.3 | 黄金 T3（1.85） | 同 S 档魔核包 → 8,900~13,000 银 | ~50,000~75,000 银 |
| SSS (8) | 69,120 | 2~12（12） | 5 颗（V） | 2.9 | 翡翠 T4（2.25） | 巨魔核 6~8 + 星碎片 5~7 + 强化核 5~7 → 18,000~24,600 银 | ~100,000~150,000 银 |
| Nation (9) | 138,240 | 2~14（14） | 6 颗（V） | 3.6 | 翡翠 T4（2.25） | 同 SSS 档魔核包 → 18,000~24,600 银 | ~180,000~260,000 银（T 更高时溢出会被 FillerCap 截断丢弃） |

市价基准：小魔核 50、中魔核 150、大魔核 500、巨魔核 1,500（堆叠上限均 75）；强化核心 800；**星碎片（`Isekai_StarFragment`）1,000 银/颗，且实用价值 = 1 星点 + 1 兼职解锁**。

分配与内部天花板（决定我们不能只用一个巨大 `scale` 调一次生成器）：
- 份额：`gearShare=0.55`、`relicShare=0.20`、`coinShare=0.12`（均读 `IsekaiDungeonsSettings.Current`），其余进余量兜底。
- **保底 1 武器 + 1 护甲无条件先造**（奖杯件必带精炼 + 至少 1 颗符文），低层实得装备市价常高于 T；装备最多 `GearPieceCap` 件后停止。
- 符文：`RuneCountFor(rank)` 1~6 颗（F/E 50% 出 1 颗），最高品阶 `RuneMaxRankFor` 从 I（F/E）到 V（SSS/Nation）。
- 圣物：`DungeonRelicTables.TryPick(target, used)` 按目标预算价格可达性抽（同堆 `used` 去重），抽数受 `relicDrawsByRank` 限制；造不出的预算落回余量。
- **兜底宝库 `FillerCap = 8 × stackLimit`**（`MaxFillerStacks=8`）：每种魔核/黄金/白银最多 8 整叠（如白银最多 4000、黄金最多 4000、巨魔核最多 600 个/种，再按 0.5 核心份额 + 0.55 逐级分流），**超出的预算在 `GenerateClearLoot` 内部被静默丢弃**。
- **保底魔核包与裂隙卷轴在目标预算之外额外发放**（`AddGuaranteedCores` + `GateScrolls.TryAdd`）。因此**绝不能为了放大预算循环调 K 次 `GenerateClearLoot`**：那会把星碎片（星点/兼职解锁）和裂隙卷轴批发 K 倍。
- 装备品质窗口 Normal→Legendary（随 `QuestRank` 提升），精炼与符文孔由 `ForgeItemGenerator.TryApplyRandomEnhancement` 施加，内部硬夹**精炼 ≤ +10、符文品阶 ≤ V**。

### 2.2 清层宝箱 `SpawnTreasureChest` / `ChestTierFor`

- `ChestTierFor(rank)`：F~C → 1 青铜（Plain）；B~A → 2 白银（Fine）；S~SS → 3 黄金（Grand）；SSS~Nation → 4 翡翠（Mythic）。
- 保底放 1 个 `tier` 箱，然后按 `ExtraChestChance(tier)` 数组逐个掷额外箱（命中放 `max(1, tier-(i+1))` 箱）：
  - T1 青铜 `{0.20}`（期望 1.20 个）；T2 白银 `{0.45}`（期望 1.45 个）；
  - T3 黄金 `{0.55, 0.30}`（期望 1.85 个）；T4 翡翠 `{0.65, 0.40, 0.20}`（期望 2.25 个）。
  - 额外箱概率再乘设置 `extraChestChanceMultiplier`（默认 1，`Clamp01`）。
- 宝箱是实物 `TreasureChest`（`IsekaiDungeons_TreasureChestPlain/Fine/Grand/Mythic`），可搬运回基地，右键开启走 `Window_TreasureReel` 转盘。`TreasurePool` 产出真实武器/护甲，品质随稀有度，精炼与符文受 `tier`（夹 1~4）约束。
- 公开落箱 API：`comp.PlaceBonusChest(tier, cell)` 内部调私有 `PlaceChest`（自带落点兜底链：目标格 → 附近可站格 → 出口格 → 强制 Direct 放置），保证箱子绝不因地形丢失。

### 2.3 原 Mod 公式直接放进 MMT 无限层会发生什么

MMT 多层计划当前层 `rank = floor(RankIndexForFloor(N)) = floor(clamp(snapshotEdlTier + (N-1)/25, 0, 9))`（`MultiFloorFloors` 赋给 `parent.rank` → `comp.Rank`）。
若直接关掉 `WithholdsFloorLoot` 用原版掉落：
- **层数提升极钝**：位阶每 25 层才升 1 档。F 快照第 10 层仍是 F（T=270），第 26 层才到 E（540），第 101 层才到 B（4,320）。
- **很快彻底封顶**：`SimpleCurve.Evaluate` 超出 0~9 只返回端点值 138,240，不会外推。S 快照（edlTier=6）第 1 层就是 S（17,280），**第 76 层封顶 Nation（138,240）**；SSS 快照（edlTier=8）**第 26 层就封顶**。之后几百层预算一分不涨，且即使放大 T 也会被 `GearPieceCap` / `FillerCap` 截断。

---

## 3. 新预算公式：袭击点 + EDL + 层数，无上限（与怪物生成同构）

### 3.1 与怪物预算公式的对应关系

MMT 迷宫当前整层守卫怪物总预算（`MazeTier.TargetRoomBudgetForMap`）为：
```
B_monster(N) = BaseThreatPoints(home) × enterRatio × siteFactor × guardFraction × LayerFactor(N)
```
其中 `BaseThreatPoints(home)` 就是 `StorytellerUtility.DefaultThreatPointsNow(home)`：内部已含基地财富、人口、难度 `threatScale`、适应度、定居天数，且 MMT 的 `Patch_RaidThreatScaling` 已在 postfix 乘过**当前 EDL `threatFactor`**（F 0.5 → SSS 2.0）。

掉落预算采用**完全同构的「袭击点基数 × 系数 × 层数曲线」结构**，并补一个显式 EDL 预算锚定项，保证不同 EDL 快照的开局奖励符合该位阶预期：
```
EffectivePts = max(0, BaseThreatPoints(home)) × lootEnterRatio     // 有效袭击点；已含实时 EDL 威胁系数，绝不重复乘 threatFactor
raidScale    = (EffectivePts / max(1, lootRefRaidPoints)) ^ lootRaidScalePower

// EDL 预算基数 C(edlTier)：两种模式 XML 可选（lootBaseMode）
//   VanillaCurve（默认）：C = kind.lootValueByRank.Evaluate(clamp(snapshotEdlTier, 0, 8))
//                          （快照位阶 0~8 正好在曲线定义域 0~9 内；曲线缺失回退 270 × 2^clamp(edlTier,0,8)）
//   PerRaidPoint        ：C = lootRefRaidPoints × lootValuePerRaidPoint × (1 + lootEdlBonusPerTier × snapshotEdlTier)
//                          （纯「袭击点 × 单价」口径，完全不读原版曲线，默认单价 0.108 → 2500 点 × 0.108 = 270 银锚定 F）

// 层数价值曲线 Lval(N)：无任何封顶 clamp（lootLayerCurveMode）
//   Independent（默认） ：Lval(N) = (lootBaseFactor + lootGrowthPerLayer × (N-1)) × lootStepFactor ^ floor((N-1) / bossInterval)
//   PowerOfThreat       ：Lval(N) = LayerFactor(N) ^ lootLayerExponent（默认指数 0.5，怪物曲线的开根号温和版）
//   SameAsThreat        ：Lval(N) = LayerFactor(N)（与怪物预算完全同一条曲线，含每 10 层 ×1.5 阶跃）

floorFactor  = IsBossLayer(N) ? lootBossLayerFactor : (lootScopeMode == "BossFloorsOnly" ? 0 : normalFloorLootFactor)
V(N)         = max(lootMinValue, C(edlTier) × raidScale × Lval(N) × floorFactor)   // 仅当 floorFactor > 0 时发放散装

BOSS 层总预算口径（bossLairCountsInLootBudget=true，默认）：
  先投 MMT 巢穴包并结算实际落地市价 L（SpawnTiered 返回值），
  散装剩余预算 V_loose = max(0, V(N) - L)，再按 V_loose 走 §4.1 配货（原版宝箱照发）；
  巢穴包被科技门禁滤掉的条目不做预算外 SpawnFilteredCompensation，其价值自然包含在 V_loose 内重配。
```

默认参数（全部在 `MMT_MazeTier_Default` XML 可改）：
- `lootRefRaidPoints = 2500`（有效袭击点基准；例：基地 `BaseThreatPoints=10,000`、派 1/4 人数进本 `enterRatio=0.25` → `EffectivePts=2500`，恰为 1.0 倍率）。
- `lootRaidScalePower = 1.0`：**默认 1.0 完全线性正比袭击点**，与怪物预算「袭击点翻倍、预算翻倍」的行为一致；想抑制财富膨胀可改 0.5（平方根）。
- `lootLayerCurveMode` 默认 **`SameAsThreat`**：`Lval(N) = LayerFactor(N)`，与怪物预算完全同一条曲线（N=1 为 1、N=10 为 1.9、N=50 为 29.87、N=100 为 419、N=200 为 46,335），掉落预算与怪物强度同步无上限增长。备选：`Independent`（用 `lootBaseFactor=1.0`、`lootGrowthPerLayer=0.1`、`lootStepFactor=1.15`）或 `PowerOfThreat`（`lootLayerExponent=0.5`）。
- `lootMinValue = 100`（仅兜极低值防 0，不封上限）。
- 快照 EDL 位阶 `snapshotEdlTier`：取 `GameComponent_MazeProgress.Current.snapshotEdlTier`（首次进本取样并随档序列化；未取样 `<0` 时经 `MMTMazeBridge.SnapshotEdlTier()` 回退当前位阶）。清层时用快照位阶锚定基数，袭击点本身用清层时实时 `BaseThreatPoints`（若进本后拆家/暴兵导致袭击点变化，奖励会相应缩放；`raidScale` 无上限）。

`lootEnterRatio` 口径（独立开关 `lootScaleByEnteringRatio`，默认 true，不复用怪物的 `budgetScaleByEnteringRatio` 开关）：
- true：优先生成期记录的 `MMTMazeBridge.GeneratingEnterCount`（藏宝房生成期用），否则取 `map.mapPawns.FreeColonists.Count`，除以 `TotalColonistCount()` 并夹取 `[0,1]`；识别不到人数回退 1.0。
- false：固定 1.0。

### 3.2 与原版同层数值演算对照

以下演算表保留 `Independent` 曲线作为历史对照参考；**当前默认 `lootLayerCurveMode=SameAsThreat`** 时 `Lval(N)` 直接取上节怪物 `LayerFactor(N)`（如 F 快照第 100 层 `Lval=419`、裸 V = 270×1.0×419 ≈ 113,139，普通层 ×0.6 ≈ 67,883；SSS 快照第 100 层裸 V = 69,120×raidScale×419）。示例固定 `VanillaCurve` 基数、`lootRefRaidPoints=2500`、`EffectivePts=2500`（`raidScale=1.0`）。原版同层 `T_orig` 按 MMT 层位阶 `floor(clamp(edlTier+(N-1)/25,0,9))` 查表（原版在此之外也另送保底魔核包与宝箱）。

**F 快照（`snapshotEdlTier=0`，`C=270`）**

| 层数 N | Lval(N) | MMT 预算 V（裸值） | 普通层实得预算（×0.6） | BOSS 层实得（×1.0） | 原版同层 T_orig（位阶） | V / T_orig | 若切 SameAsThreat 的裸 V |
|---|---|---|---|---|---|---|---|
| 第 1 层 | 1.000 | 270 | 162 | — | 270（F） | 1.00 | 270 |
| 第 10 层 BOSS | 1.900 | 513 | — | 513（+MMT 巢穴包） | 270（F） | 1.90 | 513 |
| 第 30 层 BOSS | 5.158 | 1,393 | — | 1,393（+MMT 巢穴包，档位 IV） | 540（E） | 2.58 | 2,369 |
| 第 50 层 BOSS | 10.319 | 2,786 | — | 2,786（+MMT 巢穴包，档位 V） | 540（E） | 5.16 | 8,065 |
| 第 100 层 BOSS | 38.345 | 10,353 | — | 10,353（+MMT 巢穴包） | 2,160（C） | 4.79 | 113,139 |
| 第 200 层 BOSS | 297.444 | 80,310 | — | 80,310（+MMT 巢穴包） | 34,560（SS） | 2.32 | 12,509,616（失控级） |

**S 快照（`snapshotEdlTier=6`，`C=17,280`）**

| 层数 N | MMT 预算 V（裸值 / BOSS 层实得） | 普通层实得（×0.6） | 原版同层 T_orig（位阶） | V / T_orig |
|---|---|---|---|---|
| 第 1 层 | 17,280 | 10,368 | 17,280（S） | 1.00 |
| 第 10 层 BOSS | 32,832 | — | 17,280（S） | 1.90 |
| 第 30 层 BOSS | 89,126 | — | 34,560（SS） | 2.58 |
| 第 50 层 BOSS | 178,315 | — | 34,560（SS） | 5.16 |
| 第 100 层 BOSS | 662,599 | — | 138,240（Nation 已封顶） | 4.79 |
| 第 200 层 BOSS | 5,139,833 | — | 138,240（第 76 层起锁死） | 37.2（原版早已不涨） |

**SSS 快照（`snapshotEdlTier=8`，`C=69,120`）**

| 层数 N | MMT 预算 V（裸值 / BOSS 层实得） | 普通层实得（×0.6） | 原版同层 T_orig | V / T_orig |
|---|---|---|---|---|
| 第 1 层 | 69,120 | 41,472 | 69,120（SSS） | 1.00 |
| 第 10 层 BOSS | 131,328 | — | 69,120（SSS） | 1.90 |
| 第 50 层 BOSS | 713,259 | — | 138,240（Nation） | 5.16 |
| 第 100 层 BOSS | 2,650,396 | — | 138,240（第 26 层起锁死） | 19.17 |
| 第 200 层 BOSS | 20,559,331 | — | 138,240 | 148.7 |

**袭击点变化对预算的影响（F 快照第 10 层 BOSS，裸基数 `270 × 1.9 = 513`）**

| 有效袭击点 `EffectivePts` | `lootRaidScalePower=1.0`（默认线性）raidScale → V | `lootRaidScalePower=0.5`（平方根）raidScale → V |
|---|---|---|
| 1,250（低财富/少人进本） | 0.500 → 257 银 | 0.707 → 363 银 |
| 2,500（基准点） | 1.000 → 513 银 | 1.000 → 513 银 |
| 5,000（财富翻倍/多派人） | 2.000 → 1,026 银 | 1.414 → 726 银 |
| 10,000（高财富大后期） | 4.000 → 2,052 银 | 2.000 → 1,026 银 |

对比早期被否决的「纯固定 `K=4` 折算」（`V = EffectivePts × 4`，F 快照在 `EffectivePts=1250` 时给 5,000 银 = 原版 F 预算的 18.5 倍，而在 S 快照只给原版第 1 层预算的 29%）：本方案**第 1 层在基准袭击点下严格 1:1 对齐快照位阶的原版预算**，层数与袭击点增长连续无上限，不会低层虚高或高层开局缩水。

---

## 4. 预算 V → 实物：足额落地、科技合规、少而精不铺地

核心类：
- `Source/MyModeTest/Quests/Maze/MazeLootBudget.cs`（`MazeBudgetLootGen` 静态类，配货与兜底落地，只用公开 API）。
- `Source/MyModeTest/Quests/Maze/MazeLootTechGate.cs`（`MazeLootTechGate` 科技门禁与 `TechContext` 批量快照 + `MazeLootItemPool` 跨 Mod/MMT 装备与材料候选池 + 宝箱转盘科技门禁补丁）。

### 4.0 科技水平门禁（`MazeLootTechGate`，默认 `lootRespectTechLevel=true`）

**当前科技上限 `cap`**（每次清层/配货批次算一次快照 `TechContext`）：
1. 若 XML `lootTechCapOverride` 非空且不是 `Undefined`：直接解析为该 `TechLevel` 固定上限。
2. 自动模式：`baseTech = Faction.OfPlayer?.def?.techLevel ?? Industrial`（`Undefined`/`Animal` 按 `Industrial` 处理；保留 Neolithic/Medieval 部落起点）。
3. `researchTech`：所有已完成的普通研究（`ResearchProjectDef.IsFinished == true` 且 `knowledgeCategory == null`，排除异常知识研究）中最大的非 `Undefined` `techLevel`。
4. `cap = max(baseTech, researchTech)`。与只用 `Faction.def.techLevel` 的区别：研究推进后 `cap` 会真实上升，不会因派系初始标签卡在 Industrial 就永远解不了 Spacer 物品。

**单物品放行 `IsAllowed(ThingDef d)`**（`lootRespectTechLevel=true` 时）：
- 基础安全：`d != null`、`d.category == ThingCategory.Item`、`d.BaseMarketValue > 0`、`!d.destroyOnDrop`、`!d.IsCorpse`，且 `d.defName` 不在 `lootItemBlacklist`（XML 自定义列表，默认空）。
- `techLevel` 检查：`d.techLevel != TechLevel.Undefined && d.techLevel <= cap`（`Undefined` 视为基础科技可产，沿用 MMT `TradeOrder` 约定）。
- 直接研究前置：`d.researchPrerequisites` 非空时必须全部 `IsFinished`。
- **配方解锁反查（解决 MMT/Mod 材料只锁配方研究、物品本身 `researchPrerequisites` 为空的问题）**：启动后一次性扫描 `RecipeDef` 建立 `产物 ThingDef → List<该配方的 researchPrerequisites 数组>` 反查表。若 `d` 出现在反查表中，要求**至少有一条**产出配方满足「该配方 `researchPrerequisites` 全部 `IsFinished`」（同一配方内 AND、不同配方间 OR，符合「已有一种可造配方即解锁」语义）；无配方的原生/掉落物品不要求配方研究。
- `lootRespectTechLevel=false` 时跳过上述三项科技/研究检查，仍执行基础安全与黑名单过滤。

**门禁覆盖范围（仅 MMT 迷宫作用域）**：
1. 清层散装全部自产物（符文、圣物、跨 Mod 装备、材料、魔核、金银——后两者本身为基础科技也自然合规）与**基础包保留项**：基础包返回列表逐件过门禁，不通过的不落地，其市价计入未花剩余 `remaining` 重新配货，总价值不丢。
2. **原版转盘宝箱中奖物**：`TreasureChest` 是原 Mod 类无自定义字段，为同时支持「在迷宫内开」与「带回基地后再开」，用 `GameComponent_MazeProgress` 持久化 `List<int> mazeChestIds`（`Scribe_Collections.Look` 存 int 列表 + 运行时 `HashSet<int>` 加速查询）：`PlaceClearChests` 每次调 `comp.PlaceBonusChest` 后，在落点 `cell` 半径 6 格内用 `map.thingGrid.ThingListAt` 找出尚未登记的 `TreasureChest` 实体并记录其 `thingIDNumber`（每次放箱只扫百余格格子，开销极小）。Harmony Postfix 挂 `Window_TreasureReel` 构造函数（`TreasureChest chest` 参数）：命中 `mazeChestIds`（或当前 `chest.MapHeld` 是迷宫图）时，把 `strip[42]` 重抽为 `tech.IsAllowed(entry.def)` 的 `TreasurePool.RollEntry(tier)`（最多 64 次随机尝试）并从 `mazeChestIds` 移除该 id（箱子开完销毁后 id 不再命中；列表设 2,000 上限滚动防无限膨胀）。`Prize` 是惰性属性，构造结束后首次读取才生成，因此重抽后**转盘 UI 停格显示与实际开奖物品严格一致**；原 Mod 其它来源宝箱不命中集合、完全不受影响。
3. **BOSS 层 MMT 巢穴包**：`DungeonRewardGen.SpawnTiered` 增加两个可选参数 `System.Func<ThingDef, bool> itemFilter = null`、`System.Action<float> onFilteredValue = null`（默认 null，**副本/扫描仪等所有既有调用零行为变化**）：`tieredRewards` 条目 `ThingDef` 被 `itemFilter` 拒绝时跳过生成并调 `onFilteredValue(市价 × 数量)`；`gearRewards` 生成出的装备若 `itemFilter` 拒绝则不 `GenSpawn.Spawn` 并回调 `piece.MarketValue`。`MMTMazeSpineWorker` 传入 `MazeLootTechGate.IsAllowed` 与回调，把回补价值用 `MazeBudgetLootGen` 的等价实物配货方法发到同一落点。
4. 藏宝房小堆（`allowTreasureRoomLoot=true` 时）：基础包 `GenerateTreasureLoot` 结果同样过门禁回补价值。

### 4.1 清层散装堆生成（`BuildClearLoot`）

输入 `rank (comp.Rank)`、`kind`、`V`、`layer`。先建科技快照 `TechContext tech = MazeLootTechGate.BeginContext()`。返回 `List<Thing>`：

1. **基础包：每次清层最多调 1 次原版生成器 + 科技过滤回补**
   - `baseTarget = min(V, max(1, lootSingleRollTarget))`（`lootSingleRollTarget` 默认 40,000）；`scale = baseTarget / denom`；可选 `lootRespectOriginalLootMultiplier`（默认 false）。
   - 调一次 `DungeonLootGenerator.WithValueScale(scale, () => DungeonLootGenerator.GenerateClearLoot(rank, kind))`（保证只产 1 份保底魔核包与至多 1 次裂隙卷轴判定，绝不批发星碎片/卷轴）。
   - 过滤保留列表 `kept`（过 `tech.IsAllowed`），`baseSpentKept = SumValue(kept)`，被移除物不落地；`remaining = max(0, V - baseSpentKept)`，**被滤掉物品的价值自动回到 `remaining` 参与后续配货，预算一分不丢**。
2. **额外符文添头**（按市价扣 `remaining`）：超额 `V - baseTarget` 每满 `lootBonusRunePerExtraValue`（默认 50,000）补抽 1 颗符文，最多 `lootMaxRunesPerClear`（默认 **24**，0=不限但受安全迭代夹取）。符文桶缓存全部 `Isekai_Rune_` 前缀 def，抽取时只从 `tech.IsAllowed` 的桶/档抽，目标档无合规符文自动扩档或跳过。
3. **圣物份额**（`settings.relicShare`，默认 0.20）：`relicBudget = remaining × relicShare`，最多抽 `lootMaxExtraRelicDraws`（默认 **24**；0=最多 512 次保护），每次 `DungeonRelicTables.TryPick(relicBudget, used)` + `DungeonRelicTables.Make(entry, rank)`：先 `used.Add(entry.defName)` 去重，再检查 `tech.IsAllowed(thing.def)`——不合规不落地也**不扣** `remaining`，合规才按真实市价扣 `remaining`。池子抽干或到次数软阀即停，剩余流入下一步。
4. **装备份额：跨 Mod/MMT/转盘装备混池 + 预算浓度压缩（少而精）**
   - 装备预算 `gearBudget = remaining × gearShare`（`gearShare` 取 `Mathf.Clamp01(settings.gearShare)`，默认 0.55）。
   - 期望件数与单件目标预算：`maxPieces = lootMaxExtraGearPieces > 0 ? lootMaxExtraGearPieces : 500`（`lootMaxExtraGearPieces` 默认 **60**；设 0 时上限放宽为 500 保护）；`desiredPieces = clamp(ceil(gearBudget / lootRefGearUnitBudget), min(2, maxPieces), maxPieces)`，`lootRefGearUnitBudget` 默认 **50,000** 银/件。第 i 件动态目标预算 `target = gearRemaining / (desiredPieces - i)`。
   - 每件候选抽取（最多抽 8 个候选挑「市价最接近 `target`」者；候选来源在 `lootAllowCrossModItems=true` 时由「跨 Mod 武器/防具池」与「`TreasurePool.MakePrize`」各占一半抽取；`lootAllowCrossModItems=false` 时全走 `TreasurePool`）：
     - 防具 `MadeFromStuff` 时从**科技合规的 stuff 材料**中按 commonality 抽料；设品质（基础按 `rank`：F~C `Normal`/`Good`、B~A `Good`/`Excellent`、S+ `Excellent`/`Masterwork`；若当前价已远低于 `target` 预算富余则提 `Legendary`）。
     - 跑 `LootRoll.RollForTier(gear, rollTier)`，`rollTier = clamp(floor(RankIndexForLayer(layer, snapshotEdlTier)), 0, 8)`（随层位阶升到 SSS=8）。
     - **预算浓度压缩（把多余预算压进单件强化与附魔而非多买垃圾）**：若 `gear.MarketValue < target`，循环（最多 24 轮）提升强化等级（`SetLevelForLoot(min(Props.maxLevel, 当前级 + 步长))`，`Props.maxLevel` 全局 XML 为 15，**不修改全局 maxLevel**，只升 `SetLevelForLoot` 到上限）并调 `LootRoll.RollForTier(gear, rollTier, upgradeOnly: true)` 只升不降补新附魔词条直到市价接近 `target` 或强化/附魔槽满。
     - 成本 `cost = ValueOf(item)`：仅当 `cost <= max(gearRemaining * 1.05f, 100f)`（首件允许放宽至 3 倍预算价内）才接受加入并扣 `gearRemaining` 与 `remaining`；候选全部过贵时重抽（最多 40 次硬保护），仍无合适则本环节收尾。未花完的 `gearRemaining` 留在 `remaining` 里流向材料与兜底。
5. **跨 Mod/MMT 材料配货（控制地面堆数软阀）**
   - 装备配货后 `remaining` 为材料预算基数（再乘 `lootMaterialBudgetShare`，默认 **1.0**）。
   - 材料候选池（`MazeLootItemPool`）：`ThingCategory.Item` 且非武器/防具，属于 `ResourcesRaw` 或 `Manufactured` ThingCategory 子树（含 MMT 玻璃/合金/零件等全部自有资源与各 Mod 材料），过科技门禁，权重 `max(0.05, generateCommonality)`。
   - 目标堆数软阀：`lootMaxExtraMaterialStacks` 默认 **120** 堆（设 0 = 不限，但受总兜底硬保护约束）；参考每堆目标价值 `lootRefMaterialStackValue` 默认 **50,000** 银。按「剩余材料预算 ÷ 剩余目标堆数」得出每轮目标价值 `targetStackValue`，从材料池随机抽 8 个候选挑**单堆市价最接近 `targetStackValue`** 者买 1~N 整堆（`AddStacks` 按 `stackLimit` 拆标准堆），扣真实花费与累计堆数；单堆太便宜导致很快触及 `lootMaxExtraMaterialStacks` 软阀时即停止材料环节，**未花完的 `remaining` 自动流入兜底高值材料池**，绝不靠低价材料铺几千堆。
6. **最终兜底（`AddFillerValue` 重构：魔核配额 + 高值材料主吸收 + 金银只找零 + 装备弹性收尾）**
   - **魔核软配额**：`coreBudget = remaining × lootFillerCoreFraction`（默认从 0.5 降为 **0.15**，控制魔核附带的历练经验总量与地面堆数；魔核吸收自 2026-12-23 起改为发 MMT 历练经验小 200 / 中 600 / 大 1800 / 巨 5400，不再发 Isekai 经验，见 `docs/mmt-progression-difficulty-design.md` §6.2）。优先巨魔核（1,500）→ 大（500）→ 中（150）→ 小（50）按面额买，**巨魔核（及魔核总体）地面堆数不超过 `lootMaxCoreStacks`（默认 40 堆）**：买满 40 堆后停止魔核购买，未花完的魔核份额并入高值材料预算。40 堆巨魔核（满堆 75 颗/堆）最多 3,000 颗巨魔核，对应直接吸收历练经验上限约 1,620 万。
   - **高值材料主吸收池**：剩余预算优先从高值材料子池（当前科技合规材料中按 `BaseMarketValue` 降序前 `lootHighValueMaterialTopN` 默认 **64** 名）按「8 次抽样最贴近单堆目标价」整堆购买。软目标堆数 `lootMaxFillerMaterialStacks`（默认 **150** 堆），达到软目标后若预算仍远高于这些堆数价值，继续用高值材料买直到硬堆数保护 `lootFillerHardMaxStacks`（默认 **400** 堆，设 0 放宽为 2,000 绝对安全上限）。每轮按 `perStackBudget` 折算堆数批量 `AddStacks`，保证巨额预算优先压缩成「少数高单价材料堆」。
   - **金银仅零头找零**：`lootMaxLooseStackValue` 默认从 50 万降为 **20,000** 银，且**黄金与白银共享这同一个总额度**：黄金最多用一半额度（`min(rem, cap×0.5)`），白银补另一半（合计金银价值 ≤ `lootMaxLooseStackValue`，黄金 ≤4 堆、白银 ≤40 堆且共享额度实际通常合计几堆~二十几堆）。设 0 = 不限制金银（仅用户手动开启时使用）。
   - **弹性装备收尾（极端天文预算兜底）**：若走完上述步骤 `remaining` 仍 `> FillerCutoff(60)`（例如 400 堆高值材料配额已满仍剩数千万），继续调用「跨 Mod 高 Roll 装备生成」追加装备（每件按当前剩余均摊目标价做满级强化与附魔浓度压缩），直到 `remaining` 耗尽或触发 `MaxSafetyIterations=20,000` 硬安全迭代保护；最后连安全迭代都耗尽的极端残余才压巨魔核（不丢价值）。正常预算区间（数千万银级）在「高值材料 ≤150~400 堆」内即可足额花完。

### 4.2 原版转盘宝箱发放与科技门禁

- 保底箱与额外箱概率表与 §2.2 完全一致（`lootExtraChestRollsPerValue` 默认 0 保持原版箱数期望）。`lootExtraChestRollsPerValue` 仍可调 >0 让箱数随预算增加（箱内中奖项由 §4.0 的 `mazeChestIds` 登记 + `Window_TreasureReel` 重抽机制保证不超科技）。

### 4.3 藏宝房小堆（`allowTreasureRoomLoot=true` 时）

- 预算 `V_treasure = ClearLootBaseValue × TreasureLootFraction × max(0.1, room.lootScale)`（无上限）。
- 单次 `GenerateTreasureLoot` 结果过 `MazeLootTechGate` 过滤（被滤价值计入剩余），未花完剩余走新 `AddFillerValue`（魔核配额 + 高值材料 + 少量金银），落在藏宝房 `room.rect` 内合规格，同样不铺超科技物与过量散银。

### 4.4 BOSS 层 MMT 巢穴包（随层加份 + 科技门禁 + 被滤价值回补）

- 档位 `MazeTier.RewardTier` 仍为 III（10/20 层）→ IV（30/40 层）→ V（50 层起封顶；`CompDeepSpaceScanner.GetTierConfig` 只定义 I~V 五档，因此保持 V 封顶不越界）。
- **随层加份**：`bossLairExtraCopyStepLayers` 默认 **25**，`bossLairMaxExtraCopies` 默认 **10**。额外加投份数 `copies = extraStep > 0 ? clamp(floor(N / extraStep), 0, bossLairMaxExtraCopies > 0 ? bossLairMaxExtraCopies : 20) : 0`，总投放份数 `1 + copies`（循环 `c = 0 .. copies`）：第 10 层 1 份（floor(10/25)=0），第 30 层 2 份，第 50 层 3 份，第 75 层 4 份，第 100 层 5 份，第 250 层起封顶 11 份。设 `bossLairExtraCopyStepLayers = 0` 恢复严格每 BOSS 层只投 1 份。
- **科技门禁与预算占用**：每次调 `DungeonRewardGen.SpawnTiered(map, ext, tier, cellPicker, center, snapshotTier, itemFilter, onFilteredValue)`（返回 `float` = 本批次实际落地物品总市价，其它既有调用忽略返回值零行为变化）：
  - `itemFilter` = `MazeLootTechGate` 当前科技门禁判定；
  - 被过滤跳过的固定条目按 `BaseMarketValue × count`、被过滤装备按生成实例 `MarketValue` 计入 `filteredValue` 累计；
  - 默认 `bossLairCountsInLootBudget=true`：累计各份 `SpawnTiered` 返回的 `lairValue`（被滤条目未落地故不计入），散装剩余预算取 `max(0, ClearLootBudget - lairValue)` 传给 `SpawnClearLootAndChests(..., budgetOverride)` 配货并照常放原版宝箱；被滤价值不单独回补，自动留在该剩余预算里配成科技合规物品。若 `lairValue ≥ ClearLootBudget`，散装配货跳过、只放原版宝箱。
  - 仅当显式设 `bossLairCountsInLootBudget=false` 时恢复旧行为：预算外额外叠加巢穴包，且 `filteredValue > 0.5` 调 `SpawnFilteredCompensation` 回补。
- 装备强化档位仍走 `SpawnTiered` 内部 `snapshotTier`（MMT 既有逻辑不改），高层额外份数随层增长。

### 4.5 落点汇总

| 奖励 | 落点 | 说明 |
|---|---|---|
| 预算版原版散装堆 | `comp.RewardCell`（原版 `LootCenter()`：Boss 房中心格） | 与原版清层堆位置一致；不是 Boss 尸体格 |
| 原版转盘宝箱（保底+额外） | `comp.RewardCell`（`PlaceBonusChest` 内部自带兜底链） | 与散装堆放一起，拿回基地开转盘 |
| BOSS 层 MMT 巢穴奖励包 | 维持现状 `DropCenter`（Boss 尸体/巢位优先，半径 6 格随机） | 与上面两堆叠放不冲突 |

---

## 5. 为什么继续 `WithholdsFloorLoot = true` 而不让原 Mod 自动发

原流程 `DungeonMapComponent.GrantClearRewards` 顺序：
1. 发 Isekai XP（已被 `Patch_Maze_BlockIsekaiGainXp` 拦截）。
2. `MultiFloorRun.Begin(map)`：内部先调 `spine.OnFloorCleared(ctx)`，并读取 `spine.WithholdsFloorLoot(ctx)` 写进 `deep.withholdLoot`。
3. 若 `!withhold`，原方法会立即按原版 `lootValueByRank` 曲线再发一堆散装 + 调私有 `SpawnTreasureChest` 再发一套箱。

因此：
- `MMTMazeSpineWorker.WithholdsFloorLoot` **继续对 MMT 计划返回 `true`**，把原方法里的第 3 步清层散装堆和默认宝箱干净扣掉；
- 由 `OnFloorCleared` 统一发「预算版原版散装堆 + 预算版原版宝箱」和「BOSS 层 MMT 巢穴包」，避免双重发放；
- `MultiFloorRun.Finish` 在 `withhold=true` 时照样执行，`IsLastFloor` 补丁恒 false 使 `c.last` 恒 false，不会误触发整本通关 `Complete`；
- `HandleCleared` 的 `cleared` 单次锁存与原 Mod `rec.cleared` 重访空层机制不变，已清层重进不会重刷怪也不会重刷任何奖励。

非 `MMT_IsekaiMazePlan` 的地图/计划：
- `WithholdsFloorLoot` 返回 false 走 spine 基类默认；
- `Patch_Maze_NoTreasureRoomLoot`、`Patch_Maze_NoBeastVaultLoot`、`Patch_Maze_NoIsekaiManaCoreDrops`、`Patch_Maze_NoAffixLoot` 前缀在非迷宫图一律 `return true` 原样放行。

---

## 6. XML 参数清单（`MMT_MazeTierDef` / `MMT_MazeTier_Default`）

| XML 字段 | 类型 | 默认值 | 说明 |
|---|---|---|---|
| `lootScopeMode` | string | `AllFloors` | `AllFloors` 普通层+BOSS层发清层原版奖励；`BossFloorsOnly` 仅 BOSS 层发，普通层纯历练经验 |
| `normalFloorLootFactor` | float | 0.6 | 普通层清层预算系数（乘在 V 上） |
| `lootBossLayerFactor` | float | 1.0 | BOSS 层清层总预算系数（默认含 MMT 巢穴包，从中扣除后配散装） |
| `allowTreasureRoomLoot` | bool | false | 开启藏宝房地面小堆（走预算公式 × TreasureLootFraction） |
| `allowBeastVault` | bool | false | 开启兽栏物资（放行原 Mod） |
| `allowKillManaCoreDrops` | bool | false | 开启击杀魔核掉落（放行原 Mod `SpawnManaCoreDrops`） |
| `allowAffixLoot` | bool | false | 开启精英词缀额外装备掉落（放行 `DropAffixLoot`） |
| `lootBaseMode` | string | `VanillaCurve` | `VanillaCurve` 用原版曲线按快照 EDL 位阶锚定基数；`PerRaidPoint` 用纯袭击点单价基数 |
| `lootValuePerRaidPoint` | float | 0.108 | `PerRaidPoint` 模式每点有效袭击点折银价（2500 点 × 0.108 = 270 银） |
| `lootEdlBonusPerTier` | float | 0.35 | `PerRaidPoint` 模式每高 1 档快照 EDL 位阶基数 +35%（VanillaCurve 模式不用，曲线已 ×2/档） |
| `lootRefRaidPoints` | float | 2500 | 参考有效袭击点（BaseThreatPoints × 人数占比），此处 `raidScale=1` |
| `lootRaidScalePower` | float | 1.0 | 袭击点倍率幂次：1.0 线性（同怪物预算），0.5 平方根阻尼 |
| `lootScaleByEnteringRatio` | bool | true | 掉落有效袭击点是否乘进入人数占比 |
| `lootLayerCurveMode` | string | `SameAsThreat` | `SameAsThreat` 与怪物 `LayerFactor` 完全同曲线（默认）；`Independent` 独立曲线 / `PowerOfThreat` 怪物曲线幂次 |
| `lootLayerExponent` | float | 0.5 | `PowerOfThreat` 模式的指数 |
| `lootBaseFactor` | float | 1.0 | `Independent` 线性基底 |
| `lootGrowthPerLayer` | float | 0.1 | `Independent` 每层线性增量 |
| `lootStepFactor` | float | 1.15 | `Independent` 每跨一个 BOSS 间隔的阶跃乘数（>0 建议 ≥1） |
| `lootMinValue` | float | 100 | 单次发放预算下限（只防 0 不封顶） |
| `lootRespectOriginalLootMultiplier` | bool | false | true 时基础包额外乘原 Mod `DungeonTunables.LootMultiplierFor(map)` |
| `lootSingleRollTarget` | float | 40000 | 单次原版生成器基础包预算上限（超出走公开 API 配货，不丢价值） |
| `lootRespectTechLevel` | bool | true | 开启科技水平门禁：物品 techLevel ≤ 当前科技上限且直接/配方研究前置已完成 |
| `lootTechCapOverride` | string | 空（Undefined） | 非空且非 `Undefined` 时强制以该 `TechLevel` 名称（如 `Industrial`/`Spacer`）作为掉落科技上限 |
| `lootItemBlacklist` | List\<string\> | 空 | 额外禁止入迷宫掉落的 ThingDef defName 列表（即便科技合规也不掉） |
| `lootAllowCrossModItems` | bool | true | 允许跨 Mod 装备/材料与 MMT 自有资源进迷宫配货池（不受原 Mod `lootFromOtherMods` 限制） |
| `lootMaxExtraGearPieces` | int | 60 | 装备份额期望件数上限软阀（0 = 放宽到 500 保护件数；装备买不完的预算自动流入材料/兜底） |
| `lootRefGearUnitBudget` | float | 50000 | 装备份额计算期望件数的参考单件预算（期望件数 = clamp(ceil(gearBudget/本值), 2, maxPieces)） |
| `lootMaxExtraRelicDraws` | int | 24 | 超额预算圣物抽取次数软阀（0 = 上限 512 次保护，抽干池/预算尽自停；未花完转后续配货） |
| `lootBonusRunePerExtraValue` | float | 50000 | 每超额多少预算补 1 颗符文（0 = 不补） |
| `lootMaxRunesPerClear` | int | 24 | 补符文总颗数软阀（0 = 不限；补符文按市价从预算扣除，只抽科技合规符文） |
| `lootMaterialBudgetShare` | float | 1.0 | 装备配货后剩余预算中用于材料配货的比例（未花完部分流入最终兜底） |
| `lootMaxExtraMaterialStacks` | int | 120 | 材料配货阶段地面材料堆数软阀（触顶后余量自动流入高值材料兜底；0 = 不设本软阀） |
| `lootRefMaterialStackValue` | float | 50000 | 材料配货期望目标堆数参考单堆价值（目标堆数 = clamp(ceil(matBudget/本值), 8, lootMaxExtraMaterialStacks)） |
| `lootFillerCoreFraction` | float | 0.15 | 最终兜底预算中分给魔核的份额比例（默认 0.15 控制魔核历练经验通胀；买不完部分转高值材料） |
| `lootMaxCoreStacks` | int | 40 | 兜底魔核总堆数软上限（防数万颗魔核铺地与经验爆炸；0 = 不限堆数仅受份额预算限制） |
| `lootHighValueMaterialTopN` | int | 64 | 兜底高值材料子池规模：从当前科技合规材料中按市价降序取前 N 名做整堆配货 |
| `lootMaxFillerMaterialStacks` | int | 150 | 兜底高值材料软目标堆数（预算仍多时在硬上限内继续用高值材料吸收） |
| `lootFillerHardMaxStacks` | int | 400 | 兜底高值材料硬堆数保护上限（设 0 放宽为 2000 绝对保护上限；超出后余量转弹性装备收尾） |
| `lootMaxLooseStackValue` | float | 20000 | 兜底黄金+白银**共享**的最大价值额度（银币，默认 2 万，金银只做零头找零；0 = 不限金银额度） |
| `lootExtraChestRollsPerValue` | float | 0 | 每多少预算额外多跑一轮原版额外宝箱概率表（0 = 严格原版箱数期望） |
| `bossLairExtraCopyStepLayers` | int | 25 | >0 时每满该层数额外加投 1 整份 MMT 巢穴包（copies = floor(N/K)；设 0 = 严格 1 份） |
| `bossLairMaxExtraCopies` | int | 10 | BOSS 巢穴包额外加投份数上限（默认最多额外 10 份即合计 11 份；设 ≤0 时按 20 保护上限） |
| `bossLairCountsInLootBudget` | bool | true | true = BOSS 层巢穴包市价计入本层清层总预算（只把剩余余额配散装）；false = 预算外额外叠加 |

---

## 7. 代码改动与文案同步清单（本次增量）

1. `Source/MyModeTest/Quests/Maze/MazeTierDef.cs`：`lootLayerCurveMode` 字段默认改 `SameAsThreat`；更新 `lootMaxExtraGearPieces(60)`、`lootMaxExtraRelicDraws(24)`、`lootFillerCoreFraction(0.15)`、`lootMaxLooseStackValue(20000)`、`bossLairExtraCopyStepLayers(25)` 等默认值，并补齐 §6 全部新字段（中文注释同步）；`DescribeLootRule` 补充科技合规与巢穴包随层加份说明。
2. 新建 `Source/MyModeTest/Quests/Maze/MazeLootTechGate.cs`：
   - `MazeLootTechGate`：`TechContext` 快照（`cap`/`finished` 研究集合/`recipeUnlocks` 反查表）、`BeginContext()`、`IsAllowed`、`CurrentTechCap`、默认物品过滤。
   - `MazeLootItemPool`：跨 Mod/MMT 装备候选（`PawnWeaponGenerator.AllWeaponPairs` + 全库防具）与材料候选（`ResourcesRaw`/`Manufactured` 子树）、科技合规 stuff 抽取、高值材料子池缓存、符文科技过滤分桶。
   - `Patch_Maze_TreasureReelTechGate`：`[HarmonyPatch(typeof(Window_TreasureReel), ".ctor", new[] { typeof(TreasureChest), typeof(Pawn) })]` Postfix，用 `Traverse` 读写 `strip` 列表第 42 槽。
3. `Source/MyModeTest/Quests/Maze/MazeLootBudget.cs`：按 §4.1 重写配货顺序与 `AddFillerValue`；新增公开 `RegisterPlacedChestIds`（半径 6 格定位新箱写 `GameComponent_MazeProgress.mazeChestIds`）与 `SpawnFilteredCompensation`（巢穴包被滤价值回补）。
4. `Source/MyModeTest/Quests/Maze/MazeProgress.cs`：`GameComponent_MazeProgress` 增加 `public List<int> mazeChestIds` 字段与 `ExposeData` 内 `Scribe_Collections.Look` 序列化、非迷宫 id 查询辅助方法。
5. `Source/MyModeTest/Quests/Dungeon.cs`：`DungeonRewardGen.SpawnTiered` 签名尾部追加可选参数 `System.Func<ThingDef, bool> itemFilter = null, System.Action<float> onFilteredValue = null`（其它调用点零改动）。
6. `Source/MyModeTest/Quests/Maze/MMTMazeSpineWorker.cs`：BOSS 巢穴包循环按 `bossLairExtraCopyStepLayers`/`bossLairMaxExtraCopies` 加投，并传 `itemFilter`/`onFilteredValue` 与 `SpawnFilteredCompensation` 回补被滤价值。
7. `tools/validate/maze.py`：同步新文件/新 token/新默认值断言（含 `maxSeverity` 1e30、远程与生命压缩接缝、科技门禁与转盘/巢穴包门禁接缝、金银共享小额度与魔核堆数软上限等）。

## 8. 验证方案与边界确认

1. 编译：`dotnet build Source/MyModeTest/MyModeTest.csproj`（0 error）。
2. 静态校验：`PYTHONIOENCODING=utf-8 python tools/validate_new.py maze` 通过。
3. 自检点：
   - `DungeonLootGenerator.GenerateClearLoot` 清层每次只调 1 次；星碎片/裂隙卷轴不批发。
   - 所有迷宫自产散装、转盘箱中奖项、BOSS 巢穴包均过科技门禁；被滤价值回补预算，无静默吞预算。
   - 非 MMT 迷宫宝箱/地图不命中 `mazeChestIds` 与 `IsMazeMap`，原 Mod 掉落与 `DungeonRewardGen` 默认参数完全不变。
4. 实机核对（用户侧）：
   - 高层清层信件/日志预算分解显示 `SameAsThreat` 曲线；地上装备带 MMT 强化/附魔且科技不超标，材料含 MMT 与 Mod 资源，无上千堆散银与海量魔核。
   - 在迷宫内或带回基地开启迷宫掉落的转盘箱：中奖物科技合规；非迷宫来源的原 Mod 宝箱行为不变。
   - 第 30/50/100/250 层 BOSS 巢穴包份数分别为 2/3/5/11 份（默认配置），且巢穴包内物品科技合规。
