# MMT 无限层地下迷宫设计方案

> 手工维护的设计文档（非脚本生成物）。
> 状态：**已实现 v2（原 mod 引擎桥接版）**——迷宫本体直接调用 Isekai Dungeons Add-on 的原始代码运行，MMT 只负责可建入口与 5 处接缝补丁。v1 自研迷宫布局/自研图内门已删除。
> 参照/硬依赖原 mod：**Isekai Dungeons Add-on**（`D:\steamcmd\steamapps\workshop\content\294100\3813394602`，`Poupun.IsekaiDungeonsAddon`，已授权）及其前置 **Isekai RPG Leveling**（`...\294100\3657580708`，`JellyCreative.IsekaiLeveling`）。
> 校验：`tools/validate/maze.py`（`python tools/validate_new.py maze`）。

## 0. 硬依赖与运行前提

- `About.xml` 声明 `modDependency` + `loadAfter`：`JellyCreative.IsekaiLeveling`、`Poupun.IsekaiDungeonsAddon`（玩家在 mod 列表中必须同时启用这两个原 mod，与 MMT 现有 MO/IOK/Summons 硬依赖模式一致）。
- csproj 编译期引用（`Private=false` 不复制 dll）：`IsekaiLeveling.dll`、`IsekaiDungeons.dll`；路径变量 `IsekaiLevelingModPath`（环境变量 `ISEKAILEVELING_MOD_PATH`）与 `IsekaiDungeonsModPath`（环境变量 `ISEKAIDUNGEONS_MOD_PATH`），默认指向创意工坊目录。
- **原 mod 代码直接复用的部分**（零修改运行）：
  - 每层一张口袋地图（`MapGenerator.GenerateMap(..., isPocketMap: true)`，父对象为原 mod `MultiFloorMapParent`）；
  - `Carve` 实心挖岩布局：挖房间走廊留天然岩壁、屋顶处理、走廊门口放 `Building_DungeonDoor` 常开雾门（没进门房间保持黑雾，进入才揭开）；
  - 按房间苏醒拉怪（踏入房间或受击唤醒该房，未醒房间各自驻守本房）；层级位阶与属性倍率底层用 Isekai `MobRankComponent` / `MobRankStatPatches`（房间事件与 `ThreatParity` 补偿在迷宫内关闭，见 §2.1）；
  - 清层规则（本层 Boss/守层领主死亡；抽不出 Boss 回退全清）→ `MultiFloorRun` 置 `rec.cleared = true` → 下行阶梯解封；
  - 下行阶梯 `Building_MultiFloorStair`（自带未清层封印、右键走过去再下楼的队伍行为、先建新层再 `Retire` 迁全队含遗体与掉落物、旧层回收）；
  - 楼层记忆：已清层重进由原 mod `suppressPopulation` 保持空层（防刷经验/刷奖励）。

## 1. 五点定制需求与实现对照

| 需求 | 原 mod 默认行为 | MMT 修改方式（只改这一处接缝） |
|---|---|---|
| 我方建造迷宫入口 | 公会问卷在世界地图生成调查地下城、商队前往 | 自建可建建筑 `MMT_MazePortal`（研究 `MMT_Research_MazePortal`）。gizmo「进入迷宫」手动创建 `WorldObject_MultiFloorDungeon`（`planDef = MMT_IsekaiMazePlan`，`quest = null`），调原 mod `MultiFloorFloors.Open(dungeon, 当前层)` 开图，用传送台光柱工具把选中的存活己方殖民者放到原 mod 落点 `TowerFloors.ArrivalCell(map)`，再调 `NotifyFloorEntered` 触发原 mod 钩子 |
| 难度系数基于 MMT（MMT 预算/位阶完全主导，Isekai 只做属性倍率换算） | `MultiFloorDungeonDef.RankIndexForFloor` 按 `minRank~maxRank` 在固定 `floorCount` 内插值；`BudgetFor` = kind 曲线 × 深度爬坡 f × `EncounterMultiplierFor`；`ThreatParity` 在无 Creatures 时二次放大预算并免费升位阶；`NormalizeRank` 只升不降且保留 authored rank | ①`RankIndexForFloor` postfix 返回 `rankIndex = clamp(EDL位阶快照 + (N-1)/rankLayersPerTier, 0, maxRankIndex)`（`RankForFloor` 内部调它，决定层 `rank` 与选怪段位）；②刷怪 GenStep 作用域内把私有静态 `GenStep_DungeonPopulation.BudgetFor` 返回值直接改写为精确 `TargetRoomBudget(N)`，不叠 kind 曲线、深度爬坡 f、支线系数或全局设置倍率；③作用域内 `ThreatParity.AppliesTo` 返回 false（关闭 BudgetFactor、软上限升级、LiftBoss 差异），`AssignEvents`/`PopulateRoomEvent` 关闭（杜绝绕预算额外拉怪）；④迷宫内 `NormalizeRank` 对非人形怪精确 `SetRankOverride(tier)` + `SetEliteOverride(elite)`，人形怪沿用原 mod 双向等级区间收束；⑤迷宫内屏蔽 MMT LootRoll 武器/防具掷点与爆墙炸弹携带。详见 §2.1 |
| 每 10 层 BOSS | 多层计划 `KindForFloor` 用 `floorKinds` 列表钳制索引，仅最后一层出 `finalBoss` | ①`KindForFloor` postfix：`IsBossLayer(N)`（`N % bossLayerInterval == 0`，默认间隔 10）返回 BOSS 层 `DungeonKindDef` `MMT_IsekaiMaze_BossLayer`（领主巢穴，精英 Boss，走原 mod Boss+随从生成），普通层返回 `normalKindNames` 候选中 `Available` 的主题轮换，默认列表空 → 返回 `IsekaiDungeons_BreakDungeon`（原 mod 按 rank 抽怪壳，普通怪/BOSS 种类由 §2.2 混编池接管，重访同层 kind 确定性不漂移）；②`IsLastFloor` 恒返回 `false`（永不封顶，不下发底层特殊收尾）；③`MultiFloorFloors.Open` 前缀在 `floor > plan.floorCount` 时临时放宽字段上限（Postfix 恢复），支持超过 XML 1023 上限的真正无限层 |
| 经验奖励为历练经验（方案 A：纯 MMT 口径，不带 Isekai 公式） | 击杀给 Isekai 经验（`MobRankRewards`/`XPPatches` 多路钩子 → `IsekaiComponent.GainXP`，基数含角色 Isekai 位阶差修正），清层给在场殖民者发 Isekai XP | ①Harmony prefix `IsekaiComponent.GainXP`（`Patch_Maze_BlockIsekaiGainXp`）：在 MMT 迷宫图上**一律 `return false` 直接拦截**（不发 Isekai 经验、也不换算其金额，彻底不受 Isekai 位阶差/多钩子重复结算影响，角色不在迷宫内双轨升 Isekai 级）；②击杀历练走 MMT 自身两个击杀钩子：`Patch_ProgressKillXp`（基础击杀 XP × 词缀倍率）与 `Patch_TalentKillBonusXp`（天赋击杀加成按怪 `combatPower` 分档），两者在迷宫图上各乘 `MazeXpFactor(map)`（= `MazeTier.XpFactor(当前层)`，非迷宫图倍率恒为 1 不改原行为）；③清层经验：由 `MMTMazeSpineWorker.OnFloorCleared` 在普通层与 BOSS 层统一给图内每名 `FreeColonistsSpawned` **全额**发 `EDL基础经验 × (1 + N×0.1)`（EDL 基础经验取快照位阶 `MMT_ProgressionTierDef.xpReward`，`xpGrowthPerLayer` 默认 0.1 纯线性无上限，不除人数，支持奶妈/后排同样拿经验） |
| 掉落兼容原 Mod 方式 + BOSS 保留 MMT 掉落，预算无上限 | 原 mod 每层清层发战利品堆 + 清层宝箱，地图生成放支线宝箱房/兽栏，Isekai 击杀掉魔核 | ①自定义 `MMTMazeSpineWorker`：`WithholdsFloorLoot` 恒 true 扣掉原 mod 默认堆/箱，`OnFloorCleared` 统一发**预算版原版散装堆 + 原版转盘宝箱**（`MazeBudgetLootGen`，预算 `V = C(edlTier) × raidScale × Lval(N) × floorFactor` 基于袭击点+EDL快照位阶+层数曲线，**无上限且足额落地**）；②BOSS 层（每 10 层）仍用 `DungeonRewardGen.SpawnTiered` 投 MMT `MMT_SitePart_BossLair` 巢穴包（档位 III→IV→V，落点 Boss 尸体附近），默认 `bossLairCountsInLootBudget=true` 将巢穴包实际落地市价**计入本层清层总预算 V(N)**，仅把扣除后的剩余预算配给散装堆（原版宝箱照发；`L ≥ V` 时只发巢穴包+原版宝箱）；③藏宝房/兽栏/击杀魔核/词缀掉落默认关但各有独立 XML 开关（`allowTreasureRoomLoot` 开后也走预算公式）。完整数值对照与参数表见 **`docs/mmt-maze-loot-design.md`** |

## 2. 难度参数公式（XML：`MMT_MazeTier_Default`）

- 层级系数（预算乘区）：
  ```
  layerFactor(N) = (baseFactor + growthPerLayer × (N-1)) × stepFactor ^ floor((N-1) / bossLayerInterval)
  初值：baseFactor=1.0，growthPerLayer=0.1，stepFactor=1.5，bossLayerInterval=10
  第 1 层 ×1.0，第 10 层 ×1.9，第 11 层 ×(2.0×1.5)=×3.0（跨 BOSS 层时阶跃），层数越高增长越快。
  ```
- 每战斗房间怪物预算（combatPower 点）：
  ```
  【默认：副本袭击点口径 + 层级系数（budgetUseDungeonThreatPoints=true）】
  整层守卫总点 = BaseThreatPoints(homeMap) × (进入人数 / 殖民总人数) × dungeonSiteThreatFactor × dungeonGuardFraction × layerFactor(N)
  单战斗房预算 = 整层守卫总点 / 本层普通战斗房数（budgetSpreadAcrossCombatRooms=true 均摊）
  - BaseThreatPoints = 与副本相同的 StorytellerUtility.DefaultThreatPointsNow(homeMap)，已含原版财富/人口/threatScale/适应度/定居天数曲线，
    并经 Patch_RaidThreatScaling 乘了当前 EDL 位阶 threatFactor（故这里不再重复乘快照 EDL 系数）；取生成该层时的基地实时威胁点。
  - 人数占比：进入人数 ÷ 殖民总人数（`PawnsFinder.AllMaps_FreeColonists.Count`，下限 1），占比夹在 [0,1]。
    因 Open 生成早于殖民者落图：传送门进入/追加投放由 `PushExplicitEnterCount` 显式传入本次派队人数；
    下楼梯 `Descend` 等未显式传入路径由 `Patch_Maze_OpenEnterCount` 统计已开迷宫层在场自由殖民者；仍识别不到时回退全员 1.0。
    置 budgetScaleByEnteringRatio=false 可关闭该比例（始终按 100%）。
  - dungeonSiteThreatFactor 默认 1.0（对应扫描池据点类型系数，参考：试炼场 1.2 / 圣殿 1.4 / 机械 1.6 / Boss 巢穴 2.0）；
    dungeonGuardFraction 默认 0.7（同副本 GuardBudgetFraction）。
  【切回旧公式：budgetUseDungeonThreatPoints=false】
  targetRoomBudget(N) = roomBaseBudget × layerFactor(N) × EDL位阶threatFactor(快照)
  ```
- 普通房只数沿用原版上限（默认 30）：`roomCreatureCap` 默认 **0**（不覆盖原 mod `maxCreaturesPerRoom`；设 >0 才在迷宫刷怪作用域内自定义覆盖 `MaxCreaturesPerRoom`）。普通房本体生成完全走原 `PopulateCombatRoom` 循环（按原预算逐只扣 CP 抽怪，刷满原 30 只上限或买不起下一只自然停止）。
- 溢出部分压缩（`MazeLeftoverUpgrade`，`spendLeftoverBudgetOnUpgrades=true` 默认开，参考 ERP 压缩思路，详见 §2.4）：
  `PopulateCombatRoom` Postfix 统计本房新生成怪物的 `CombatPowerOf` 总和，`剩余 = budget - 已花`（即 30 只上限/买不起下一只导致的溢出预算）。
  有剩余时按比例 `leftoverUpgradeBudgetFraction` 投入：先买少量装备/词缀/精英化添头（次数上限见下），随后把**全部剩余溢出点数**交给 §2.4 的「等级压缩分配 + MMT 无上限压缩 hediff 兜底」，最终预算 `budgetLeft` 归零不丢弃。
  小额添头循环中每只怪每轮最多升一项（单怪投入上限 `leftoverMaxSpendPerPawnFactor` 默认 `0` = 不限 CP 倍数额度）：
  1. 装备强化/附魔补掷：`LootRoll.RollForTier(gear, tierIndex, upgradeOnly: true)`（武器+防具，单怪限 `leftoverEquipRollsPerPawn` 轮，价 `leftoverEquipRollCost`）；
  2. MMT 精英词缀：`EliteAffixUtil.RollAffixes`（不限人形，位阶下限 `leftoverMinAffixTierIndex=2` 保底词缀池，单怪限条数，价 `leftoverAffixCost`；词缀装备掉落已被迷宫补丁屏蔽）；
  3. Isekai 精英化：`MobRankComponent.SetEliteOverride(true)`（`Patch_Maze_ExactMobRank` 只钩 `NormalizeRank`，生成后直接调不会被还原），价 `max(40, CP × leftoverIsekaiEliteCostFactor)`。
  （小额循环结束后剩余的 `budgetLeft` 全部进入下方 §2.4 的「等级压缩分配 + MMT 无上限压缩兜底」；ERP 强化改由等级求解器按档位统一施加，不再在添头循环里随机挂等级。）
  BOSS 本体不吃普通战斗房的守卫预算（守卫占比 0.7 之外的余下份额由 `MazeBossBudget` 单独结算，见 2.1），Boss 房随从也不参与本普通房转化。每层生成后打一行 `剩余预算转化` 汇总日志。
- 个体/选怪 rankIndex（连续值）：
  ```
  rankIndex(N) = clamp( max(0, snapshotEdlTier) + (N-1)/rankLayersPerTier, 0, maxRankIndex )
  初值：rankLayersPerTier=25，maxRankIndex=9（9 = Nation；EDL 位阶 0=F … 8=SSS）
  进入当次迷宫首次取样 `ProgressionProfile.TierOf(homeMap).tierIndex`（EDL 历经位阶，含财富/等级混合），重置迷宫时清空重取。
  ```
- 经验倍率：`XpFactor(N) = xpFactorOverride > 0 ? xpFactorOverride : (1 + N × xpGrowthPerLayer)`（`xpGrowthPerLayer` 默认 **0.1**，即 `1 + 0.1N`，纯线性无上限，不再用 `LayerFactor` 的 1.5 复利）。
- EDL 基础经验：`EdlBaseXp = MMT_ProgressionTierDef(快照EDL位阶).xpReward`（F 200 / E 800 / D 1800 / C 3200 / B 5000 / A 7200 / S 9800 / SS 12800 / SSS 16200；找不到档位时回退 `clearXpBase`=200）。
- 清层全员经验：`EdlBaseXp × XpFactor(N)`（每名在场殖民者全额拿，不除人数）；击杀经验 = MMT 基础击杀 XP（`Patch_ProgressKillXp`）+ 天赋击杀加成（`Patch_TalentKillBonusXp`），各自乘同一 `XpFactor(N)` 后走 `AddXp`（内部正常吃 `MMTSettings.XpMultiplier`）。Isekai 经验在迷宫图 100% 拦截，不参与换算。
- BOSS 层奖励档位：`clamp(rewardTierFloor + max(0, N-bossLayerInterval)/rewardTierStepLayers, rewardTierFloor, 5)`（III 档起步，30 层 IV，50 层起 V）。

### 2.1 迷宫怪物增益统一口径（MMT 预算/位阶完全主导，Isekai 只做属性倍率换算）

为避免 MMT 与 Isekai 双套增益叠加、以及装/不装 Isekai Creatures 难度不一致，迷宫内统一按以下分工结算：

- **MMT 负责「数量/预算」与「位阶锚点」**：
  - 每战斗房间预算由 `Patch_Maze_BudgetFor` 精确写为 `TargetRoomBudgetForMap(N, 快照EDL, 生成中地图)`（默认副本袭击点口径 × 层级系数 × 人数占比，旧口径可调回；在 `Patch_Maze_PopulationScope` 建立的 `InMazeGeneration` ThreadStatic 作用域内生效，`Finalizer` 恢复，嵌套安全，非迷宫图完全不改）。
  - 固定 CP 预算生成栈内统一抑制主基地实时武器/防具预算缩放：`MMTMazeBridge.PushGenMap`/`PopGenMap` 仅在 `IsMazeMap(map)` 为真时成对调用 `EnemyGearBudgetUtil.PushSuppress()`/`PopSuppress()`（内部 `Stack<bool>` 记录每层是否压入，由 `Patch_Maze_PopulationScope` 与补 Boss 的 `Patch_Maze_ReplacementBossScope` 在 Finalizer 保证严格 LIFO 配对），避免迷宫人形怪装备预算随基地财富二次膨胀，且不影响原 mod 其它裂隙门/公会任务/百层塔。
  - 层 `rank` 由 `rankIndex(N)` 取整（上限 `maxRankIndex`）；单房抽怪与 `NormalizeRank` 用房间 `tier`（原 mod `TierFor` 从层 `rank` 按深度由 `rank-2` 爬升至 `rank`），Boss 用层 `rank`。
- **Isekai 只负责「位阶 → 属性倍率换算」**：
  - 非人形怪：`MobRankStatPatches` 按 `MobRankComponent.Rank` 乘生命/伤害/移速并加护甲（精英再乘精英系数），这部分原样保留。
  - 非人形怪位阶值：`Patch_Maze_ExactMobRank` 在迷宫图上对 `NormalizeRank` 直接精确调用 `SetEliteOverride(elite)` + `SetRankOverride(tier)`（普通怪 `elite=false` 清掉随机精英，BOSS 层 `bossIsElite=true` 保留精英），去掉原 mod 只升不降、authored 原生位阶保留与个体 ±1 浮动。
  - 人形怪：无 `MobRankComponent`，沿用原 mod `NormalizeHumanlikeRank`——把六维/等级双向收束到该位阶等级区间，并 `RegisterBountyPawn` 阻止袭击系统按财富二次重判。
- **迷宫内统一关闭的叠加/保底机制**（均只在 `InMazeGeneration` 或迷宫图内生效，原 mod 其它地下城不受影响）：
  - `ThreatParity.AppliesTo` 恒 false：不再乘 `BudgetFactor`（1.2~2.75）、不做 6 只软上限后的免费精英/超位阶升级、不用 `TryPickStrong`/`PickStrongBoss` 偏好、不挂 `GateSovereign`（同时消除了普通层与 BOSS 层因 kind 包名不同导致的 `ThreatParity` 不对称）。
  - `AssignEvents` / `PopulateRoomEvent` 跳过：不分配也不执行房间事件，杜绝事件刷怪绕开 MMT 预算。
  - MMT 自身敌怪额外增益：迷宫内（含 `GeneratePawn` 生成期 `pawn.Map` 尚未挂上时，经 `MMTMazeBridge.SuppressEnemyBuffs` 判定）跳过 `LootRoll.TryRaiderTier` 武器/防具强化附魔掷点与 `Patch_BreachChargeCarry` 爆墙炸弹配发。
  - 袭击威胁缩放口径说明：生成小怪时不再把 `DefaultThreatPointsNow` 逐次喂给原 mod `BudgetFor` 曲线，而是由 MMT 直接结算 `BaseThreatPoints`（其内部就是 `DefaultThreatPointsNow`，含 `Patch_RaidThreatScaling` 乘的实时 EDL 系数）作为预算基底（见 §2 / §2.3）。BOSS 的额外机制按 §2.2 区分：IC 半边 BOSS 保持 IC 原生特性 + 迷宫位阶/精英缩放；其它半边 BOSS 追加副本同款 `ApplyBossRank`（霸主威压/词缀/技能池/阶段），但不给 MMT 护盾，`MobRankRewards` 魔核与词缀装备掉落默认拦截（对应 `allowKillManaCoreDrops`/`allowAffixLoot` 开关，默认 false；清层奖励统一由预算版掉落发放）。

### 2.2 全 mod 怪物与 BOSS 混编（`MazeSpawnPool`，B 段起 50/50）

- **起始段位与比例（XML 可调）**：层 `rank` 达到 `mixStartTier`（默认 `B`）起，普通怪、BOSS 随从（均走 `TryPickCreature`）与 BOSS（走 `PickBoss`）按 `icSpawnShareFromMixTier`（默认 `0.5`）先抽 IC 或「其它」池，任一侧失败自动回退另一侧，再失败回退原 mod 提供者链。低于 B 不拦截，走原 mod 链（装 IC 时即 IC 池）。Isekai Creatures 未安装时 IC 池 `Available=false`，自动 100% 走其它池。
- **生成级兜底（`Patch_Maze_SpawnFallbackIC`）**：在 `GenStep_DungeonPopulation.SpawnCreatureInRoom` Postfix 兜底，严格区分「落点不足」与「真生成失败」：
  - **落点不足**：`room.rect` 内找不到可站立格（`Standable`）且该 kind 不在原 mod 私有静态 `unspawnable` 集合（反射读取）中时，判定为房间满员/地形占满而非 kind 坏档——**不记 `FailedSpawnKinds`、不调 `NotifyBossKindFailed`**，改在房间矩形外扩 1~2 格的相邻可站立格直接生成原 `kind`（最多试 3 格；成功则写回 `__result` 交调用方正常 `RegisterCreature`/`RegisterBoss` 与 `NormalizeRank`），仍放不下则安静返回并打一次性日志，不触发换 Boss 或回退。
  - **真生成失败**（房内本有落点、或已被原 mod 判 `unspawnable`，即 `PawnGenerator` 返回 null/抛错/`DungeonSpawn.TrySpawn` 失败）：才 `MarkFailedSpawnKind(kind)`。`FailedSpawnKinds` **按层地图生成周期清理**（`Patch_Maze_PopulationScope.Prefix` 调 `ClearFailedSpawnKindsForMap` 每层清空，不再跨层永久拉黑）。Boss 本体分支判定为 `comp.boss` 未登记（未死）且（`MazeBossBudget.BossScopeActive` 或 `room.role == Boss`）——覆盖布局无 Boss 角色房而借用最后一个 `Combat` 房当 `bossRoom` 的情形（借用房的原住民普通怪在更早的 `PopulateCombatRoom` 阶段生成，不在 `BossScopeActive` 内）；Boss 本体真失败只留 null 交 `SpawnBoss` 重试/有界回退，不拿 IC 普通怪顶替 Boss。普通怪/随从真失败才换同房间 `tier` 的 IC 补位（最多 6 次，最后 Thrumbo 兜底），其中 Boss 作用域内的随从补位预算提示直接用 `EffectiveMinionCap()`（`min(剩余随从池, B_boss×单只份额)`），补位前先 `RefundMinionPool` 退还选怪阶段已扣的失败 kind 额度（上限夹回 `minionPoolTotal`），`TryPickIcFallback` 连最后放开失败名单的兜底抽也必须过 `hardCap = minionCap` 成本过滤，补位成功后按落地怪实际 CP 扣减随从池（净支出只算真正落地的随从）。
- **IC 半边**：直接复用 `IsekaiDungeons.SpawnProvider_IsekaiCreatures` 实例（自带反射软依赖探测与按 tier 分桶/预算贴合），普通怪与 BOSS 均用其原 `TryPickCreature` / `PickBoss` 口径。
- **其它半边（全 mod + MMT + 原版机械/异形）**：
  - 普通怪池 = 全库非人形 `isFighter && combatPower>0` 且通过 IsekaiHunt 安全过滤（载具/幼体短寿命/派系禁用/自爆机械/用户黑白名单/RoM 全排除；非 MMT 额外排除 MO 原版召唤物、VEF `AnimalsDisabledFromQuestsDef` 施法者绑定召唤物与 `neverIncludeInQuests`）。与 Isekai 原任务过滤不同，**不排除 Anomaly 异形**（机械族、虫族、异形常规战斗体、其它 mod 生物、MMT 的 MO/Summons/火元素种类都进普通池），只排除 XML `poolKindBlacklist`（默认 `Nociosphere` 灵能球、`FleshmassNucleus` 血肉核、`Revenant` 夜魇、`Metalhorror` 金属恐怖）与名称含 shambler 的尸体突变体。人形怪默认不进普通池（可用 `normalPoolKindNames` 白名单手动加）。
  - BOSS 池 = `BossPool.AutoScan`（副本 Boss 自动扫描，含全部 `DefModExtension_MMTMonsterFaction` 自建 Boss、机械/虫/异形/类人 Boss kind）∪ 其它非人形高战力怪（CP≥40）∪ `bossPoolKindNames` 白名单，与 IC 种类去重不重叠。抽选按 `MobRankCalculator.RankBandTable` 的确定性自然位阶（不叠难度偏移）分桶、向下降档扩窗，类人 Boss 权重 0.5。
- **派系与技能 AI（和副本一致）**：挂 `DefModExtension_MMTMonsterFaction` 的 MMT 单位在迷宫生成作用域内由 `DungeonHostility.FactionFor` Postfix 直接给 `MMT_Monster` 派系（同 `Dungeon.SpawnOneBoss`），因此 `CompMOSummonBossAI`（要求 `MMT_Monster`）与 `CompSummonBossAI`（要求非空非玩家派系）都能正常施放技能；其余非人形怪保持 faction=null 由迷宫原 `DungeonHostility.Wake` 分配狂暴或机械/实体战斗派系。
- **混编不内讧**：所有迷宫怪在 `NormalizeRank` Postfix 中登记进 `DungeonDwellerRegistry` 内部 `ids`（包含官方 `IsInhabitantFaction` 不收的 `MMT_Monster`），使 `AreAllies` 的 `GenHostility.HostileTo` 后缀对全体迷宫住民生效；战斗中新生的 Boss 阶段召唤波/MO 召唤物也在 `GenSpawn.Spawn` 后缀补登记。
- **迷宫房间节奏保护（对 Isekai Creatures 的软补丁，`MazeCreatureModCompat.TryPatch`）**：
  - `CompCreatureAggro.TryEnterManhunter` Prefix：迷宫内仅当所属房间已 `aggroed` 才允许 IC 自主狂暴——根除 20~40 格无视岩壁视线扫描提前唤醒未开房，同时压掉 Archangel 的 `wholeMapAggro` 出生即狂暴；不拦原 mod `DungeonHostility.Wake` 的房间唤醒。
  - 未苏醒房间内非人形怪不能自行开门串房（`Building_DungeonDoor.PawnCanOpen` Postfix）；MMT MO/Summons Boss 技能 AI 在所属房间苏醒前不 tick（`CompTickInterval` Prefix）。
  - `CompForceMobRank.Notify_Killed` Prefix 拦 1% 血统蛋掉落；`Pawn_Kill_LegendarySpawnPatch` 的 `TryWyvernKillSpawn` / `OnValkyrieKilled` Prefix 拦迷宫内杀翼龙刷边缘真龙、杀女武神累计/消耗全档一次性天使长降临事件。
  - `EliteAffixUtil.DropAffixLoot` 在迷宫图跳过，保证非 IC Boss 挂了副本词缀也不在普通层掉装备；`BossHud` 在迷宫图只认 `dungeonComp.boss`，CP≥150 普通小怪不误挂 Boss 血条。

### 2.3 迷宫小怪与 BOSS 当前完整计算公式总表（默认 XML 参数）

以下数值均按当前代码与 `MMT_MazeTier_Default` / `MMT_ProgressionTiers.xml` 默认值列出。

#### 0. 公共量

- `N`：迷宫层数（1 起）。
- `E0`：迷宫 EDL 位阶快照索引（0=F, 1=E, 2=D, 3=C, 4=B, 5=A, 6=S, 7=SS, 8=SSS）。首次进迷宫或重置迷宫后首次进时从基地 `ProgressionProfile.TierOf(homeMap).tierIndex` 取样冻结。
- Isekai 位阶枚举索引：`F=0, E=1, D=2, C=3, B=4, A=5, S=6, SS=7, SSS=8, Nation=9`。
- 层级系数：`LayerFactor(N) = (1 + 0.1×(N−1)) × 1.5^⌊(N−1)/10⌋`（例：1层=1.0，10层=1.9，11层=3.0，20层=4.35，21层=6.75）。
- EDL 威胁系数表 `T_edl`：F 0.5 / E 0.69 / D 0.88 / C 1.06 / B 1.25 / A 1.44 / S 1.63 / SS 1.81 / SSS 2.0。

#### 1. 小怪（普通战斗房）

**1.1 单房刷怪预算（默认副本袭击点口径 `budgetUseDungeonThreatPoints=true`）**

```
BaseThreat = DungeonSiteGen.BaseThreatPoints(homeMap)
           = StorytellerUtility.DefaultThreatPointsNow(homeMap)
             （原版财富/人口曲线、threatScale、适应度、定居天数、10000 上限，
              且经 MMT Patch_RaidThreatScaling 乘过「基地当前实时」EDL threatFactor）

人数占比 r = clamp(进入人数 / max(1, 殖民总人数), 0, 1)      （budgetScaleByEnteringRatio=false 时 r = 1）

整层守卫总点 P_total(N) = BaseThreat × r × dungeonSiteThreatFactor(1.0) × dungeonGuardFraction(0.7) × LayerFactor(N)

单房预算 B_room = max(20, P_total(N) / max(1, 本层 Combat 普通战斗房数))   （budgetSpreadAcrossCombatRooms=true）
```
- `budgetSpreadAcrossCombatRooms=false`：不除房数，每房直接拿 `max(20, P_total(N))`。
- 切回旧公式（`budgetUseDungeonThreatPoints=false`）：`B_room = max(20, 150) × LayerFactor(N) × T_edl(E0)`（用快照 `E0` 的系数，非实时 EDL）。

**1.2 位阶：层段位 vs 房间段位**

```
连续位阶索引 R_idx(N) = clamp(E0 + (N−1)/25, 0, 9)       （rankLayersPerTier=25，maxRankIndex=9）
层段位 floorRank(N)   = clamp(⌊R_idx(N)⌋, 0, 9)         （原 mod RankForFloor，即 MultiFloorMapParent.rank）

房间选怪段位 tier(room, N) =
    min( floorRank(N),  clamp(floorRank(N) − 2 + round(2×depthFrac) + tierOffset, 0, 9) )
```
- `depthFrac` 为房间深度比例（0 最靠入口，1 最深），爬坡深度 `RoomTierRampDepth=2`（原 mod 默认）。
- 门口普通房约低 2 段、最深普通房回到 `floorRank`，`tier` 永不超过 `floorRank`。
- **混编开关看层段位 `floorRank`**（≥B 才混编，所以 B 层早期 C 段位房间也会混编）；**传给抽怪函数的位阶参数是房间 `tier`**。

**1.3 房内扣点、数量与混编规则**

- 单只扣点成本（按 PawnKindDef 基础战斗力，不随位阶属性倍率加价）：
  `Cost(k) = max(20, k.combatPower × DangerFactor(k))`。
  `DangerFactor` 仅对部分异形加价（吞噬兽/掠视者 2.0、奇美拉 1.5、巨尸/灯妖等 1.25），其余种类为 1.0。
- 循环生成条件：`已生成数 < MaxCreaturesPerRoom`；`roomCreatureCap=0` 默认不覆盖 `MaxCreaturesPerRoom`，直接沿用原 mod 默认 **30**（及用户在原 mod 设置里的预设值）。`roomCreatureCap > 0` 时才由 `Patch_Maze_RoomCreatureCap` 在迷宫刷怪作用域内改写成自定义只数。**第 1 只保底必出**；第 2 只起 `Cost(k) > budgetLeft` 即停（未花预算自动流入溢出压缩）；每出 1 只 `budgetLeft −= Cost(k)`，`budgetLeft ≤ 0` 停。迷宫内 `ThreatParity=false`。本体抽怪走原混编 `Patch_Maze_MixedTryPickCreature` / 原 mod 链，不做额外配额改写。
- 抽池（`Patch_Maze_MixedTryPickCreature`）：`floorRank < B` 走原 mod 抽怪链（装 IC 时 IC 池优先）；`floorRank ≥ B` 每次先以 **50% IC 池 / 50% 其它全 mod 池** 抽，一侧失败换另一侧。其它池按房间 `tier` 的自然位阶窗口 `[tier−1, tier+1]`（空则 `[tier−3, tier+2]`，再空全池）筛并跳过 `FailedSpawnKinds`。
- 生成级兜底：抽到的其它怪在 `SpawnCreatureInRoom` 真生成失败（排除落点不足后）时记入本层失败名单 `FailedSpawnKinds`（每层刷怪开始清空）并补刷同房间 `tier` 的 IC 怪（最多 6 次，最后 Thrumbo 兜底）；房内无站立格属落点不足，改在矩形外扩 1~2 格落位原 kind 且不拉黑。

**1.4 小怪属性倍率（Isekai MobRank 对非人形怪）**

非人形小怪强制 `SetRankOverride(tier)` + `SetEliteOverride(false)`（普通房小怪默认非精英）；人形怪走原 mod `NormalizeHumanlikeRank` 收束六维/等级区间，不吃下表。下表假设 Isekai 设置里位阶生命/护甲/速度滑条均为默认 1：

| 位阶 | 部位血量 × | 伤害/近战命中/闪避 × | 护甲（锋利/钝器/热能）加值 | 移速 × |
|---|---:|---:|---:|---:|
| F | 0.70 | 0.70 | −0.10 | 0.90 |
| E | 0.85 | 0.85 | −0.05 | 0.95 |
| D | 1.00 | 1.00 | 0 | 1.00 |
| C | 1.20 | 1.10 | +0.05 | 1.03 |
| B | 1.40 | 1.25 | +0.12 | 1.08 |
| A | 1.70 | 1.40 | +0.20 | 1.15 |
| S | 2.20 | 1.70 | +0.30 | 1.20 |
| SS | 2.80 | 2.00 | +0.40 | 1.30 |
| SSS | 3.50 | 2.50 | +0.50 | 1.40 |
| Nation | 12.0 | 3.00 | +0.65 | 1.50 |

若 `IsElite=true`（例如剩余预算转化出的 Isekai 精英），在上表基础上再叠加：部位血量再 **×1.20**；伤害/命中/闪避、移速倍率若 ≠1 则再 **×1.15**；护甲再加 **+0.10**。

**1.5 剩余预算转化（`MazeLeftoverUpgrade`，`spendLeftoverBudgetOnUpgrades=true`）**

```
剩余可投入点 B_left = (B_room − Σ已生成怪 Cost(k)) × leftoverUpgradeBudgetFraction(1.0)
```
B_left 按随机顺序给本房已生成怪轮流升级（每只每轮最多买一项），直到 B_left 买不起任何项或全到上限：
- 装备补掷：`LootRoll.RollForTier(装备, clamp(tier索引,0,8), upgradeOnly:true)`（只升不降，武器+防具各掷一次算一轮），价 `leftoverEquipRollCost=35` 点/轮，每只最多 `leftoverEquipRollsPerPawn=2` 轮（仅对带 `CompWeaponEnhancement`/`CompApparelEnhancement` 的装备有效）。
- MMT 精英词缀：`RollAffixes(p, clamp(max(2, tier索引), 0, 8), 1)`，价 `leftoverAffixCost=60` 点/条，每只最多 `leftoverMaxAffixesPerPawn=2` 条（词缀自身 `minTierIndex` 仍过滤池子）。迷宫图已屏蔽 `DropAffixLoot`。
- ERP 压缩精英强化（装 Elite Raid Plus 且 `leftoverUseErpEnhancement=true`）：
  `价格 Cost_erp(L) = max(40, 基础CP × (ratio(L) − 1) × leftoverErpCostScale(0.5))`，在 `[1, leftoverMaxErpLevel=6]` 里买预算与单怪额度都够的最高 `L`（`ratio` 取 ERP `EliteLevelDef.strengthValue`：L1=2, L2=3, L3=4, L4=5, L5=6, L6=8）。每只最多 1 个 ERP 精英 hediff；ERP `Apply` 返回 `Applied` 才扣点，被 ERP 自身黑白名单拒绝则落下一项。
- Isekai 精英化：`SetEliteOverride(true)`，价 `max(40, 基础CP × leftoverIsekaiEliteCostFactor(1.0))`，已是精英跳过。
- 单只怪投入封顶：累计最多吃掉 `max(100, 基础CP × leftoverMaxSpendPerPawnFactor(6.0))` 点（系数 ≤0 不限）。

#### 2. BOSS（每层 1 只守层 BOSS）

**2.1 层类型、预算公式、选种类与兜底回退**

- 每 10 层（`bossLayerInterval=10`）用 `MMT_IsekaiMaze_BossLayer`，其余层用普通 kind（默认 `IsekaiDungeons_BreakDungeon`）。两者 `bossIsElite` 均为 **true**（原 mod `DungeonKindDef` 默认 `true`）→ **每层守层 BOSS 强制精英**。
- **BOSS 剩余份额预算（`bossBudgetEnabled=true` 默认开，`MazeBossBudget`）**：守卫拿夹取后的守卫占比，余下份额划给本层守层 BOSS 作独立预算（固定只出 1 只守层 Boss 本体，不除战斗房数；随从另有共享预算池）：
  ```
  守卫份额 guard = clamp(dungeonGuardFraction, 0, 1)     （默认 0.7；房间侧 TargetRoomBudgetForMap 同样夹 [0,1]，两侧严格互补）
  Boss 份额 share = 1 − guard                            （默认 1 − 0.7 = 0.3）

  budgetUseDungeonThreatPoints=true（默认，副本袭击点口径）：
    B_boss(N) = max(bossBudgetMinPoints(120),
                    BaseThreatPoints(homeMap) × 人数占比 r × dungeonSiteThreatFactor(1.0) × share × LayerFactor(N))
  budgetUseDungeonThreatPoints=false（旧公式口径，不乘袭击点）：
    B_boss(N) = max(bossBudgetMinPoints(120), TargetRoomBudget(N, 快照EDL) × share)
                （TargetRoomBudget = max(20, roomBaseBudget) × LayerFactor(N) × 快照EDL threatFactor 已含 LayerFactor，不重复乘）

  本体预算 kindBudget = max(20, bossKindMaxBudget > 0 ? min(B_boss, bossKindMaxBudget) : B_boss)  （默认 bossKindMaxBudget=0 不封顶）
  本体可接受窗口上限 acceptCap = kindBudget × bossKindBudgetTolerance
                               （默认 1.0 = 严格不超 kindBudget，运行期夹取 [1.0, 1.25]）
  ```
  - **选种类（`MazeSpawnPool.PickBossByBudget`，通过 `Patch_Maze_MixedPickBoss` 接入 `DungeonSpawnResolver.PickBoss`）**：仍按 `icSpawnShareFromMixTier(0.5)` 概率先选 IC 或其它侧，任一侧窗口内无候选换另一侧；IC 与其它池共用同一个 `acceptCap`：
    - 其它池：只从 `Cost(k) ≤ acceptCap` 的未失败（不在 `FailedSpawnKinds` 与本作用域 `failedInScope`）Boss 中按权重 `w = (humanlike ? 0.5 : 1) × 1/(1 + |Cost(k)−kindBudget|/max(kindBudget,100))` 抽 1 只；窗口为空时**仅当全池未失败最便宜候选本身也满足 `Cost ≤ acceptCap`** 才选它，否则返回 null（绝不拿超预算的最便宜怪充数）。
    - IC 侧：用原 `icProvider.PickBoss(rank)` 最多抽样 24 次，只在 `Cost ≤ acceptCap` 的候选中取 `|Cost − kindBudget|` 最小者；超窗候选直接丢弃，**已删除 `allowOvershootFallback` 接受任意贵超窗 `bestOvershoot` 的兜底**。
    - 花名册 Boss 护栏：若 XML 给迷宫 kind 配了 `bosses`/`roster`（原 `SpawnBoss` 会先走 `PickBossFromRoster`/`ThemedStandInBoss`/`StrongestThemedKind` 而不调 `DungeonSpawnResolver.PickBoss`），MMT 对这三处挂 Postfix（`MazeBossRosterGuard`），在 Boss 未登记时把成本超 `acceptCap` 或在 `failedInScope` 的结果置 null，交回 `??` 链到已预算化的 `PickBoss`。
  - **预算内选不出时的处理（`Patch_Maze_MixedPickBoss`）**：`BossScopeActive` 内先 `TryPickInScope`；失败则改选 `PickCheapestBossWithinBudget`（`Cost ≤ max(kindBudget×tolerance, 20)` 且未被 `failedInScope`/`FailedSpawnKinds` 排除的最便宜其它池 Boss），找到即返回并拦截原方法；仍找不到则 `__result = null; return false` **拦截原 `PickBoss`**，绝不落入无预算的 `PickMixedBoss(rank)` 或原 `PickBoss(rank)`。经反编译 `ilspycmd` 核实原 `GenStep_DungeonPopulation.SpawnBoss` 对 `PickBoss` 返回 null **完全安全**：`val == null` 时依次回退 `promotionCandidate` 再回退 `PawnKindDefOf.Thrumbo`，生成循环首行亦判 `if (val == null) break;`，不会解引用崩溃。
  - **生成与登记交给原 mod `SpawnBoss`**：拿到选中的 Boss kind 后由原 `SpawnBoss` 负责落图、`RegisterBoss`/`RegisterCreature`、`NormalizeRank` 位阶与精英缩放、非 IC Boss 的 `ApplyBossRank`（霸主威压/词缀/技能/阶段）及随从循环。在预算 BOSS 作用域内，守层 BOSS **本体**真生成失败时，`Patch_Maze_SpawnFallbackIC` 不拿 IC 普通怪顶替 Boss 位，而是记入失败名单后留 null，交原流程重试或 Postfix 有界回退。
  - **有界预算回退（`RunVanillaFallback`）**：若 `SpawnBoss` 跑完 `comp.boss` 仍为空/死亡（预算选不出或所有候选生成失败），Postfix 调 `RunVanillaFallback` 重新反射调用原 `GenStep_DungeonPopulation.SpawnBoss`。回退**不再是脱离预算的纯原生模式**：它仍在 `BossScopeActive` 预算作用域内运行（外层作用域还在则复用并重置随从池 `minionPoolLeft = minionPoolTotal`，否则自建 `PushScope`/`PopScope`），`vanillaFallbackFlag = true` 仅用于跳过 MMT 的「50:50 混编 Boss 强制挑选」而让 Prefix 先放行原 `PickBoss`，同时：
    - `Patch_Maze_MixedPickBoss` **Postfix** 复核原 `PickBoss` 结果，本体成本超 `acceptCap` 即替换为预算内 Boss（预算内最便宜或 `PickBossByBudget`，全池无预算内候选则为 null 走原安全兜底链）；花名册 Boss 护栏在回退期同样生效。
    - `Patch_Maze_MinionRaidBudget` 与 `Patch_Maze_MixedTryPickCreature` 均不看 `VanillaFallback` 而看 `BossScopeActive`：回退期随从的 `float.MaxValue` 依然被改写为剩余随从池额度，`TryPickCreature` 依然执行严格成本过滤与随从池扣减（买不起即 `false` 停刷随从），花名册随从同样受 `Patch_Maze_MinionRosterBudget` 约束。
    - 回退期仍保留 MMT 行为：`Patch_Maze_ExactMobRank` 的 `SetRankOverride`/`SetEliteOverride`、`NormalizeRank` 后的非 IC Boss `ApplyBossRank`、互盟登记、带预算过滤的混编随从与 `Patch_Maze_SpawnFallbackIC` 落点判断，以及随后的 `SettleBudget` 剩余预算结算（回退生成的 Boss 同样参与剩余预算转化，不再跳过结算）。
  - 设 `bossBudgetEnabled=false` 则完全切回旧口径：Boss 不吃预算（`BossScopeActive` 为 false），层段位 <B 走原链、≥B 走 50:50 混编，也不做 Boss 剩余转化。

**2.2 BOSS 属性缩放公式**

1. 基础位阶与精英加成（非人形 BOSS）：
   `RankOverride = floorRank(N)`（层段位，不随房间 `depthFrac` 降段）、`EliteOverride = true`。接上表叠加精英系数后：
   - 部位血量倍率 = 表内血量 × 1.20：F 0.84 / E 1.02 / D 1.20 / C 1.44 / B 1.68 / A 2.04 / S 2.64 / SS 3.36 / SSS 4.20 / Nation 14.4。
   - 伤害/命中倍率 = 表内伤害 × 1.15（表内 ≠1 时）：如 B = 1.4375、S = 1.955、SSS = 2.875。
   - 移速倍率 = 表内速度 × 1.15（表内 ≠1 时）；护甲 = 表内加值 + 0.10。
   - 人形 BOSS 走 `NormalizeHumanlikeRank` 收束到层段位区间（无 `MobRankComp` 时不适用上表）。

2. MMT 霸主威压与词缀/技能/阶段（仅对**非 IC 种类** Boss，且 `applyMmtBossRankToOtherBosses=true`，身上尚无 `MMT_BossRank`）：
   令 `t = clamp((int)floorRank(N), 0, 9)`（查词缀/技能配置表时取 `min(t, 8)`，即 Nation 用 SSS 配置；hediff severity 仍用 `t`）：
   - 挂 `MMT_BossRank`（以下系数在 Isekai 位阶属性之上再独立乘算/叠加）：

     | 段位（severity `t`） | 承伤系数 IncomingDamageFactor（越低越减伤） | 近战伤害 × | 远程冷却 × | 移速 × | 护甲（利/钝）加值 |
     |---|---:|---:|---:|---:|---:|
     | F(0) / E(1) | 1（无） | 1 | 1 | 1 | 0 |
     | D(2) | 0.91 | 1 | 1 | 1 | +0.02 |
     | C(3) | 0.91 | 1.05 | 1 | 1 | +0.02 |
     | B(4) / A(5) | 0.83 | 1.10 | 0.95 | 1 | +0.05 |
     | S(6) | 0.67 | 1.20 | 0.90 | 1.05 | +0.10 |
     | SS(7) | 0.50 | 1.35 | 0.85 | 1.10 | +0.15 |
     | SSS(8) | 0.36 | 1.50 | 0.80 | 1.15 | +0.20 |
     | Nation(9) | 0.20 | 1.80 | 0.75 | 1.20 | +0.25 |

   - 词缀概率与条数（按 `min(t,8)` 读 `MMT_ProgressionTiers.xml`）：F/E 0%；D 15% 挂 1 条；C 30% 挂 1 条；B 50% 挂 1 条；A 30% 挂 1 条；S 50% 挂 1~2 条；SS 75% 挂 2 条；SSS 100% 挂 2~3 条（抽池按 `minTierIndex ≤ t` 过滤、互斥组去重；迷宫不掉词缀装备）。
   - Boss 技能池授予数 `bossSkillCount`：C/B/A = 1 个，S/SS = 2 个，SSS = 3 个（F/E/D = 0）。
   - 阶段化：S / SS / SSS（含 Nation 映射 SSS）挂 `MMT_BossPhase`（多阶段技能、P2 召唤波；P2 召唤物派系随 Boss 并自动进迷宫互盟表）。
   - IC 种类 Boss 不走这条 `ApplyBossRank`，保留 IC 自身 Boss 机制，只吃层段位 + 精英缩放。

**2.3 BOSS 房随从（原目标 2~4 只，实际只数受共享随从预算池约束）**

```
目标随从循环次数 = Rand.RangeInclusive(MinBossMinions, MaxBossMinions)（默认 2~4；预算池买不起时提前 break）
选怪位阶 = floorRank(N)                （层段位，不降 2 段）
随从总预算池 minionPoolTotal = B_boss × minionTotalShare      （默认 0.5，运行期夹 [0, 0.8]）
单只申请额度 requestCap      = B_boss × bossMinionBudgetShare  （默认 0.25）
当前有效随从额度 cap         = min(minionPoolLeft, requestCap)  （minionPoolLeft 随每只实际扣费递减；不再写死 20 下限）
精英标记 = false                       （NormalizeRank(minion, floorRank)，非精英）
```
- **池递减与只扣一次**：原 `SpawnBoss` 每只随从传 `float.MaxValue` 给 `TryPickCreature`。`Patch_Maze_MinionRaidBudget`（Priority.First）在 `BossScopeActive`（含回退有界作用域）内把 `budgetLeft` 改写为 `max(1, cap)`（池耗尽给 1 只是喂给下游过滤器，不代表放行）；真正选中并返回 kind 的位置才扣减 `minionPoolLeft`：常规混编在 `Patch_Maze_MixedTryPickCreature` 按选中 kind 的 `CombatPowerOf` 扣一次；花名册直接出怪（`DungeonRoster.TryPickFromRoster` 被 `Patch_Maze_MinionRosterBudget` 放行且 `Cost ≤ cap` 时）在花名册 Postfix 扣一次（若花名册结果超 cap 则置 `false` 交回 `DungeonSpawnResolver.TryPickCreature` 预算链，不重复扣）。
- **买不起不塞贵怪（严格硬过滤）**：`BossScopeActive` 内的 `TryPickCreature` 全部是随从调用（本体走 `PickBoss`），统一走 `TryPickMinionWithinBudget`（先于 `mixStartTier` 判断生效，低段位层同样受约束）：IC provider（`SpawnProvider_IsekaiCreatures`）契约是「档位内买不起就返回档位最便宜 `list[0]`」，MMT 不直接信其返回值，而是复核 `IsMinionWithinCap`（`Cost ≤ cap + 0.01` 浮点尾差且不在 `FailedSpawnKinds`）；超 cap 则改选其它池 `TryPickOtherCreature(strictCap: true)` 中 `Cost ≤ cap` 的候选（其全池兜底与最便宜兜底同样只挑 `minCost ≤ cap`）。两侧最便宜的候选都 > cap（或 `cap ≤ 0`）时 Prefix 返回 `false` 且 `__result = false`——经反编译核实原 `SpawnBoss` 随从循环 `if (!...TryPickCreature(...)) break;` 收到 `false` 会**安全跳出剩余随从循环**，不会刷出超预算随从也不空 Boss。因此默认 0.5 总池 + 0.25 单只份额下，随从总本体 CP 上界为 `0.5 × B_boss`（实际通常 2 只满额或 2~4 只低额搭配，池尽即停）。
- 非精英 → 用非精英倍率表；不挂 `MMT_BossRank`（代码仅 `dc.boss == pawn` 调 `ApplyOtherBossScalingIfNeeded`）。**随从随层压缩（`bossMinionCompressionEnabled=true` 默认开，`MazeLeftoverUpgrade.SpendForBossMinions`）**：汇总 Boss 房内**本次新生成的存活随从**（排除 `preexistingPawnThingIds`）的未花选怪配额 `Σ max(0, minionCap − CombatPowerOf(m.kindDef))`（此处单只参考上限 `minionCap = max(1, B_boss × bossMinionBudgetShare)`），乘 `bossMinionCompressionBudgetFactor`（默认 1.0）并**以房间剩余预算 `roomLeftover` 封顶**后按随从人头均摊压进各新生随从的 `MMT_MazeCompression` hediff（个别随从加满残差二次均摊，2~3 轮收尾），实际投入 `minionApplied` 记入 B_boss 支出。随从本体 CP 与随从压缩均从 B_boss 扣除，不在 B_boss 之外叠加账外压缩池。

**2.3 BOSS 剩余预算压缩精英转化（`bossLeftoverUpgradeEnabled=true` 默认开，`MazeLeftoverUpgrade.SpendForBoss`）**

BOSS 成功生成后（含 `RunVanillaFallback` 有界回退产出的新 Boss）由 `MazeBossBudget.SettleBudget` 统一结算没花完的预算（放在 `ApplyBossRank` 之后执行）：
```
房间剩余 roomLeftover = max(0, rawLeftover)
rawLeftover = B_boss − CombatPowerOf(最终Boss.kindDef) − 本次新生随从本体CP合计
Boss 剩余转化 B_left = max(0, roomLeftover − 随从压缩实际投入 minionApplied)
```
- **借用 Combat 房/补 Boss 原住民排除（F）**：`PushScope` 记录 `bossRoom.creatures` 内已有全部 pawn 的 `thingIDNumber`（及 `prevBoss`）进 `HashSet<int> preexistingPawnThingIds`。布局无 Boss 房借用最后一个 `Combat` 房时，该房原住民普通怪已在 `PopulateCombatRoom` 扣过普通房预算并做过剩余转化，故 `MinionBodyCost` 与 `SpendForBossMinions` 均通过 `excludeThingIds` 排除它们，不重复扣预算、不二次压缩；`TrySpawnReplacementBoss` 修复补 Boss 时房内旧随从/散怪同样被排除。`SpendForBoss` 只对 `comp.boss` 这一只 Boss 本体操作。
- **超支护栏与幂等结算**：正常 A/B 选池约束下 `rawLeftover` 应 ≥0；若异常出现 `rawLeftover < 0`，打一条中文 `Log.Warning`（含层数、`budget`、`bossCost`、新生 `minionCost` 与超支额）并把 `roomLeftover` 夹为 0（不追加转化）。结算由 `RunContext.settled` 标志保证只跑一次：`Postfix`（回退后也照常调用）与 `Finalizer`（处理 `SpawnBoss` 中途抛异常导致 Postfix 未执行但 `comp != null && comp.boss != null` 的情况，补结算包 `try/catch`）共用同一 `SettleBudget`，`PopScope` 始终在 `Finalizer` 的 `finally` 中执行。
按优先级循环购买直到买不起任何项（`bossKindMaxBudget` 软顶省下的钱天然全进这里，不会用来堆第 2 只 Boss）：
1. **ERP 压缩精英强化（优先，`bossLeftoverUseErp`）**：未挂过 ERP 强化时，在 `[1, bossLeftoverMaxErpLevel(默认7=Boss级第一档 ratio 10；可 XML 调 8~10)]` 内买 `B_left` 够负担的最高等级，价 `max(40, 基础CP×(ratio−1)×0.5)`，ERP 返回 `Applied` 才扣点，单 Boss 一生一次。
2. **额外 MMT 精英词缀**：在 Boss `ApplyBossRank` 自带词缀数之外最多再叠 `bossLeftoverMaxExtraAffixes(2)` 条，`RollAffixes` 自动避开同互斥组，词缀位阶 `clamp(max(2, floorRank索引),0,8)`，价 `leftoverAffixCost(60)`。
3. **装备强化/附魔补掷**：有可强化武器/防具时做 `LootRoll` 只升不降补掷，最多 `bossLeftoverEquipRolls(3)` 轮，价 `leftoverEquipRollCost(35)`。
4. **Isekai 位阶小升阶（Boss 已是精英，用升阶替代普通怪的 SetEliteOverride）**：`SetRankOverride(Rank+1)`，允许最高升到 `min(层段位 + bossLeftoverRankHeadroom(1), maxRankIndex)`（headroom=0 关闭），每次价 `max(60, 基础CP × bossLeftoverRankUpCostFactor(1.5))`。
5. **MMT 无上限压缩兜底**：上述小额项买完后剩下的所有 `left`（不再出现「余 XX 万点未用」丢弃预算），全部投入 Boss 的 `MMT_MazeCompression` hediff（按 `levelBaseCp` 折算 `L` 等级累加），继续放大生命/伤害/攻速/护甲。
日志每层输出一行 `BOSS 预算 X，抽中 种类（本体计 Y），剩余 Z → 各强化明细与结余`。

**2.4 普通房与 Boss 的「预算压缩」模型（参考 Elite Raid Plus，少而精不堆数量）**

对照 ERP（只读参考 `3598139446`）的三件套：`PawnGroupPointsCompressionPatch`（先按压缩率缩人数）→ `LevelBudgetSolver`（按 `strengthValue` 解出高低搭配的等级组合，总强度逼近目标预算）→ `EliteEnhancementService.Apply` / `Hediff_ElitePowerup`（单只怪挂对应等级压缩精英：部位生命倍率 `EliteRaidPlus_BodyPartMaxHealthFactor`、承伤、攻速、护甲、体型及护盾/再生/随机技能/装备精炼等）。MMT 迷宫按同一思想落地，且对**无上限无限层**和**未装 ERP / ERP 拒收怪**做了闭环：

1. **本体按原版刷、只压溢出部分**：普通房只数沿用原 `MaxCreaturesPerRoom`（默认 **30**），本体按原循环与剩余预算逐只扣 CP 刷出（30 只封顶或预算买不起下一只即停）。进入 `MazeLeftoverUpgrade.SpendForRoom` 的溢出剩余预算 `rem = (B_room − Σ本体CP) × leftoverUpgradeBudgetFraction` 全部用于压缩到这批已生成怪身上，不再额外加怪。
2. **小额特色添头（从 `rem` 中实扣）**：保留装备补掷（≤2 轮）、MMT 词缀（≤2 条）、Isekai 精英化（1 次）小额循环（不再在这里随机挂 ERP 等级，ERP 等级改由下一步精确求解）。循环后剩余预算记为 `levelPool`。
3. **强度增量求解器分配等级（`MazeCompression.SolveLevels`，复刻 ERP `LevelBudgetSolver` 两两随机微调算法）**：
   - 强度档表：`level=0`（普通非压缩怪，增量 `inc = 0`）与 `level=1..maxLevel`（`maxLevel = leftoverMaxErpLevel` 默认 **6**，避开 L7+ 的拒死类特性；各档 `inc = strengthValue(level) − 1`：L1=1、L2=2、L3=3、L4=4、L5=5、L6=7；`strengthValue` 优先读 ERP `EliteLevelDef`，未装 ERP 用内置默认表 2/3/4/5/6/8）。
   - 目标平均增量 `targetAvgInc = levelPool / (count × levelBaseCp)`（`levelBaseCp` 默认 `150` 点预算 = 1 个强度单位增量），夹到 `[0, 最大档 inc]`；先按相邻档比例铺满 `count` 个位置，再随机两两配对微调（最多 `min(count×4, 2048)` 轮）使总增量 `Σ inc_i × levelBaseCp` 逼近 `levelPool`，最后打乱顺序分配给房内 `count` 只新怪。求解出的每怪「等级预算成本」`cost_i = inc_i × levelBaseCp`（L0 成本 0）。
4. **逐怪施加压缩（同额成本、不重复计费）**：
   - `level_i ≥ 1` 且 `leftoverUseErpEnhancement`：调 ERP `EliteEnhancementService.Apply(p, level_i)`（复用 ERP 官方随机该档特化 hediff 与 `EnhancementManager`）。返回 `Applied` 即视为消耗 `cost_i` 预算。
   - 若 ERP 未安装、`Apply` 返回非 `Applied`（含 ERP `TargetEligibility` 派系/种族门禁拒绝），**不丢失预算**：把同一笔 `cost_i` 点数全额投入该怪的 `MMT_MazeCompression` hediff（默认 `compressionPointsPerUnit = levelBaseCp = 150`，所以 `L = cost_i / 150 = inc_i`，由 StatPart 给出 `1 + L = 1 + inc_i = strengthValue` 的等效生命倍率，强度与 ERP 档位严格对齐）。
5. **残差与封顶溢出全部落地（无上限）**：求解器四舍五入残差、以及平均目标倍率超过小怪等级上限 L6 后多出来的所有点数 `remLeft = levelPool − Σcost_i`，按人头均摊全部加进房内每只新怪的 `MMT_MazeCompression` hediff。最终 `leftover` 预算 **100% 转化为怪物强度，零丢弃**。

**MMT 无上限压缩载体（`MMT_MazeCompression` hediff + `StatPart_MMTMazeCompression` + 生命/近战/远程补丁）**

- HediffDef `MMT_MazeCompression`（`1.7/Defs/HediffDefs/MMT_Hediffs_MazeCompression.xml`，class `Hediff_MMTMazeCompression`），**`maxSeverity = 1e30`**（替代旧 1e12 硬顶，1e30 远低于 float 上限），`severity` 直接存累计压缩等级 `L`（`AddBudgetPoints(p, pts)` 累加 `pts / compressionPointsPerUnit`）。`AddBudgetPoints` 带 **float ULP 步进保护**（当 `old + deltaLevel` 因精度舍入不增时按 float 位级 +1 ULP），保证任何正投入都涨等级、只有到 1e30 天文顶才停止。
- **有效生命改为真实部位生命上限（修复旧版 100 倍假无限 bug）**：旧实现用 `IncomingDamageFactor` 夹最小 0.01 模拟生命，导致 L>99 后有效生命永远停在 100 倍、近战伤害却继续涨。现移除 `IncomingDamageFactor` StatPart 分支与 XML 注入，改由 `[HarmonyPatch(typeof(BodyPartDef), "GetMaxHealth")]` Postfix `Patch_MazeCompression_BodyPartMaxHealth` 直接执行 `__result *= (1 + L × compressionHpPerLevel)`（`pawn` 为该怪才生效；与 Isekai 位阶生命 Postfix 同为乘法、顺序无关；无承伤夹底，生命面板可见真实部位 HP）。
- **远程单发伤害补齐（消除远程沙包/近战倒挂）**：新增 `[HarmonyPatch(typeof(Projectile), "get_DamageAmount")]` Postfix `Patch_MazeCompression_ProjectileDamage`，按 `__instance.Launcher as Pawn` 的压缩 L 计算 `rangedDmgMult = 1 + L × compressionRangedDamagePerLevel`（`compressionRangedDamagePerLevel` 默认 **0.12**，与近战同斜率），`__result = max(1, RoundToInt(__result × rangedDmgMult))`（覆盖所有弹道武器远程单发伤害；与 MMT 武器强化 `DamageFactor` Postfix 乘算叠加；Postfix 优先级 `-1000`，在其它 Mod 的 `DamageAmount` 修改之后再乘，纯乘算可交换不重复叠乘）。纯法术/非弹道直接伤害不走弹道 getter，仍受 Isekai 位阶与词缀加成。
- StatPart 经 `1.7/Patches/MMT_Patch_MazeCompressionStats.xml` 注入其余 **4 个**人物 StatDef（严格区分目标 StatDef 原本有无 `<parts>` 节点写 XPath）。近战压缩伤害不再走 `MeleeDamageFactor` StatPart（改由 `Patch_MazeCompression_MeleeDamage` 在 `Thing.TakeDamage` `-1000` 优先级直乘 `dmgMult`），使近战与远程一样同时满足「位阶伤害倍率只乘一次（`MeleeDamageFactor` 全员统一受 10 倍上限约束，Isekai `TakeDamage` 近战二次乘算由 `Patch_IsekaiTakeDamageMeleeCancel` 预除抵消）+ 压缩伤害倍率按 `1 + L×0.12` 线性增长一次」，不顶破属性帽也不与生命曲线脱钩。另 `IncomingDamageFactor` 有全员合并下限（`isekaiMinIncomingDamageFactor` 默认 0.2），压缩生命仍走真实部位 `GetMaxHealth` 放大不受该下限影响：

| 目标 | 公式（L = hediff severity） | 说明 |
|---|---|---|
| `BodyPartDef.GetMaxHealth`（Harmony Postfix） | `val ×= (1 + L × compressionHpPerLevel)` | 部位最大生命，`compressionHpPerLevel` 默认 1.0（L 级 → `1+L` 倍生命） |
| `Projectile.get_DamageAmount`（Harmony Postfix，弹道发射者为带压缩 hediff 的怪） | `val ×= (1 + L × compressionRangedDamagePerLevel)` | 远程单发伤害，默认 `compressionRangedDamagePerLevel = 0.12` 与近战同斜率 |
| `Thing.TakeDamage`（Harmony Prefix `-1000`（晚于 `Priority.Last`），近战伤害判定见 `IsekaiStatCapBridge.IsMeleeDamageInfo`） | `val ×= (1 + L × compressionDamagePerLevel)` | 近战伤害末端直乘，默认每级 +12%，不占 `MeleeDamageFactor` 属性 |
| `RangedCooldownFactor`（StatPart） | `val ×= max(compressionCooldownFloor, 1 / (1 + L × compressionCooldownPerLevel))` | 远程冷却，`compressionCooldownFloor` 默认 **0.2**（最高 5 倍攻速，防高压缩攻速失控） |
| `MeleeCooldownFactor`（StatPart） | 同 `RangedCooldownFactor` | 近战冷却同口径 |
| `ArmorRating_Sharp`（StatPart） | `val += min(compressionMaxArmor, L × compressionArmorPerLevel)` | 利护甲偏移，`compressionArmorPerLevel` 默认 **0.01**、`compressionMaxArmor` 默认 **0.4**（防叠 MobRank/BossRank 护甲偏移后自然护甲逼近免伤） |
| `ArmorRating_Blunt`（StatPart） | 同 `ArmorRating_Sharp` | 钝护甲偏移同口径 |

- 参数全部在 `MMT_MazeTier_Default` XML：`roomCreatureCap(0=原版 30 上限)`、`levelBaseCp(150)`、`compressionPointsPerUnit(150)`、`compressionHpPerLevel(1.0)`、`compressionDamagePerLevel(0.12)`、`compressionRangedDamagePerLevel(0.12)`、`compressionCooldownPerLevel(0.04)`、`compressionCooldownFloor(0.2)`、`compressionArmorPerLevel(0.01)`、`compressionMaxArmor(0.4)`；`leftoverMaxErpLevel(6)` 兼作普通房求解器最高分配档。物理边界提示：float 的 `LayerFactor` 自身在 N≈2061 溢出 Infinity（单房预算 N≈1911 溢出），属游戏数值类型极限而非人为层数上限。
- 数值演算示例：某房 `B=30,000`、原循环刷满 30 只本体花掉 `4,500` → 溢出剩余 25,500 扣完小额添头后约 `levelPool = 20,000` → 30 只平均每怪增量 `20000/(30×150) ≈ 4.44`（在 L4 增量 4 与 L5 增量 5 之间混合分配，基本全员分到 L4~L5 正版 ERP 压缩精英）；若溢出 `levelPool` 高达 100,000 → 平均每怪目标增量 22.2 超 L6 上限 7 → 30 只先全员分到 L6（各耗 `7×150=1050` 点，共耗 31,500），剩余约 68,500 点按人头均摊进 MMT hediff（每只再 +约 15.2 级 `L`）→ 每只 L6 精英再叠约 16 倍有效生命与伤害加成。层数无限，预算无限，溢出强度无限跟涨，人数始终不超原版上限。

#### 3. 经验与 BOSS 层奖励公式

- 历练经验倍率：`XpFactor(N) = xpFactorOverride > 0 ? xpFactorOverride : (1 + N × xpGrowthPerLayer)`（默认 `xpFactorOverride=0`、`xpGrowthPerLayer=0.1` → `1 + 0.1N`：N=1 为 1.1、N=10 为 2.0、N=50 为 6.0、N=100 为 11.0、N=200 为 21.0，线性无上限）。
- EDL 基础经验 `EdlBaseXp`：快照 EDL 位阶对应 `MMT_ProgressionTiers.xml` 的 `xpReward`（F 200、E 800、D 1800、C 3200、B 5000、A 7200、S 9800、SS 12800、SSS 16200）；`ProgressionProfile.TierByIndex` 查不到时回退 `clearXpBase(200)`。
- 击杀历练经验：`MMT 基础击杀经验 × MazeXpFactor(N)`（天赋击杀加成同乘；迷宫内 Isekai `GainXP` 100% 拦截）。若受害者带 MMT 词缀，MMT 击杀基础经验再乘词缀 `rewardFactor` 乘积；最终走 `AddXp` 正常乘 `MMTSettings.XpMultiplier`。
- 清层历练经验：每名在场己方殖民者各得 `EdlBaseXp × XpFactor(N)`（不除人数）。演算：F 快照第 1/10/50/100/200 层分别约 **220 / 400 / 1200 / 2200 / 4200** 点每人；S 快照（基数 9800）分别为 **10,780 / 19,600 / 58,800 / 107,800 / 205,800** 点每人。对比旧公式 `200 × LayerFactor` 在 100 层发 8.38 万、200 层发 926 万的复利膨胀已消除。
- BOSS 层 MMT 巢穴奖励档位（每 10 层 BOSS 层必掉，默认市价计入本层清层总预算 V(N) 并从中扣除后再配散装；普通层默认发 ×0.6 预算版原版奖励，可用 `lootScopeMode`/`normalFloorLootFactor`/`bossLairCountsInLootBudget` 调整，详见 `docs/mmt-maze-loot-design.md`）：
  `RewardTier(N) = clamp(rewardTierFloor(3) + max(0, N − bossLayerInterval) / rewardTierStepLayers(20), 3, 5)`（整除）——即 10、20 层 III 档，30、40 层 IV 档，50 层起封顶 V 档。

### 2.4 BOSS 房尺寸（`bossRoomSize` 默认 12）

- 原 mod 的 Boss 角色房与入口/普通战斗房共用 `def.roomSizeRange`（默认随机 8~12），且 ConfigErrors 限制有顶挖岩房 `roomSizeRange.max <= 12`（薄岩顶支撑半径 6.9 格）。
- MMT 不改 kind 的 `roomSizeRange`，而是在 `DungeonLayoutPlan.Generate` 出图后、挖岩与放门前扩大 Boss 角色房 `rect`（`MazeBossRoomSize.cs`）：对每层守层 BOSS 房与每 10 层领主巢穴房都生效，默认目标 **12×12**。
- 外扩只向原 BOSS 房周边空闲岩体扩展：新矩形完全包含原矩形（原有走廊口全部保留），保持地图边缘 4 格留白、与其它房间 ≥3 格岩壁间距（拥挤兜底 2 格，与原生一致）、不贴非通往 BOSS 房的走廊；空间不足时自动退能放下的最大矩形，绝不压其它房间。原 mod 后续挖岩、`PlaceDoors` 门与黑雾密封全部直接基于新 `rect` 运行。
- 12×12 在原生薄岩顶支撑范围内无需额外柱子；若 XML 手动调大到 `bossRoomSize > 12`，`GenStep_DungeonLayout.Generate` Postfix 会在房内按最大间距 9 格网格放置对称天然岩石柱（1×1，`holdsRoof`）防塌顶，早于装饰(425)与刷怪(430)，两者自动避开柱格。`bossRoomSize <= 8` 关闭放大恢复原随机尺寸。补丁经 `GenStep_DungeonLayout` 作用域与 `IsMazeMap` 双重判定，只影响 MMT 迷宫，原 mod 其它地下城不受影响。

## 3. 进度、返回与重置

### 3.1 进度存储

`GameComponent_MazeProgress`（全殖民地唯一）：`currentLayer`、`snapshotEdlTier`、`mazeDungeonId`（int，`Scribe_Values` 存档）。世界对象通过原 mod `MultiFloorFloors.DungeonById(mazeDungeonId)` 按 ID 解析（与多层图 `ownerId` 找所属实例同模式）。层地图与楼层记录完全由原 mod `MultiFloorMapParent` / `WorldObject_MultiFloorDungeon.records` 维护并自带存档。

### 3.2 进出与返回

- **进入迷宫**：已有当前层的活地图时直接进原图（继续推进）；否则 `MultiFloorFloors.Open` 开新层。落点在入口返回阶梯旁。
- **深入下一层**：迷宫深处由 `MultiFloorFloors.PlaceStair` 自动放置原 mod 阶梯 `IsekaiDungeons_MultiFloorStair`（普通层贴图取原 mod 阶梯默认贴图）。未清层时阶梯封印；清层后右键「深入第 N+1 层」或点 gizmo，小人先走到阶梯再触发原 mod `Descend`（先建下一层 → `TowerFloors.Retire` 把全队/己方遗体/掉落物/倒地武器全带过去 → 销毁旧层，仅玩家正看着旧图时才切镜头）。
- **返回基地**：每层入口由 `GenStep_DungeonEntrance` 自动放置原 mod 返回阶梯 `IsekaiDungeons_MultiFloorExit`。补丁 `Building_TowerExit.Leave`（其基类私有方法，gizmo 与右键都走它）：识别为 MMT 迷宫层时不弹商队窗、不在世界格组商队，直接 `TowerFloors.Retire(here, homeMap)` 把图内全部存活己方人员、己方遗体、掉落装备物品送到基地迷宫传送门旁（配合 `ArrivalCell` 落点覆盖），并销毁该层地图。迷宫内还有其它己方人员时整队一起返回（原 mod 语义）。

### 3.3 重置迷宫

传送门 gizmo「重置迷宫」→ 确认框 → `GameComponent_MazeProgress.TryReset`：若任何已打开的迷宫层内还有存活己方人员，拒绝并提示；否则对所有已开迷宫层直接 `PocketMapUtility.DestroyPocketMap`（不产商队、不撒物品），移除迷宫 `WorldObject_MultiFloorDungeon`（触发原 mod `PostRemove` 已无活层可做、`quest=null` 无任务可关），层数归 1、快照清空、`mazeDungeonId=-1`。下次进入重新创建新实例（新种子、空层记录）。

## 4. 与原 mod 其它内容的隔离

只影响 `defName == MMT_IsekaiMazePlan`（`MMTMazeBridge.IsMazePlan`）的实例/地图，原 mod 的裂隙门、公会任务多层地下城、万神殿之塔完全照旧：

- `selectionWeight = 0`：不进入 `MultiFloorReports` 公会调查随机池（池子跳过 `selectionWeight <= 0`）；`finalBosses` 留空不依赖底层 Boss。
- `MMT_IsekaiMazePlan` 不会出现在公会任务列表：Harmony 拦截 `MultiFloorQuest.Post`（对 MMT 计划跳过自动建任务）与 `MultiFloorRun.PollSurvey`（返回 false 永不超期，配合 `Post` 补丁使 `PollSpent` 既建不了任务也触发不了移除）。
- `MultiFloorFloors.PollAbandoned`（原 mod `TowerFloors.PollAbandoned` 对 `MultiFloorMapParent` 1 小时无人留守自动收图）：保留原行为——队伍若全部用别的方式离图，图留空 1 小时后原 mod 自动 `Retire` 收掉残余并把物资/遗体带走；玩家下次进入会重新开该层（若记录未清则怪重刷）。
- 文案中文化（只针对 MMT 迷宫）：地图 `Label`（`地下迷宫 第 N 层`）、阶梯 `LabelNoCount` 与 gizmo 文案、返回阶梯 `GetInspectString`、清层信件（显示预计历练经验与 BOSS 掉落说明，不再出现 `/1023` 英文总数）。

## 5. 文件清单

- XML：`1.7/Defs/Misc/MMT_MazeDungeon.xml`（`MMT_MazeTierDef`、`MMT_IsekaiMazePlan`、`MMT_IsekaiMaze_BossLayer`、研究、唯一自建建筑 `MMT_MazePortal`）。
- C#（`Source/MyModeTest/Quests/Maze/`）：
  - `MazeTierDef.cs` — `MMT_MazeTierDef` + `MazeTier`（曲线/预算 `TargetRoomBudgetForMap`/剩余转化参数/经验/档位/kind 确定性映射）。
  - `MazeProgress.cs` — `GameComponent_MazeProgress`（层数/快照/实例创建/重置）。
  - `CompMazePortal.cs` — `MMT_MazeDefOf` + `CompMazePortal`（进入/追加投放/重置/Dev 跳层，开层前 `PushExplicitEnterCount` 传派队人数）。
  - `MMTMazeSpineWorker.cs` — 拦截原默认清层战利品与宝箱，统一发预算版原版清层奖励；BOSS 层投 MMT 巢穴奖励并扣除其实际市价后配剩余散装预算。
  - `MazeLootBudget.cs` — 预算版原版散装战利品配货（基础包 1 次原版生成器过科技门禁回补 + 跨 Mod/MMT 装备强化浓度压缩 + 材料配货 + 高值材料/魔核配额/零头金银兜底）、原版宝箱发放与藏宝房预算小堆（详见 `docs/mmt-maze-loot-design.md`）。
  - `MazeLootTechGate.cs` — 掉落科技水平门禁 `MazeLootTechGate`（`techLevel ≤ 当前科技上限` + 物品/配方研究前置完成 + 黑名单 + `TechContext` 快照）与跨 Mod/MMT 装备/材料候选池 `MazeLootItemPool`、迷宫宝箱转盘 `Window_TreasureReel` 中奖项科技门禁补丁。
  - `MazeCompression.cs` — 压缩 hediff 与 `StatPart_MMTMazeCompression`（冷却/护甲）+ 部位最大生命 `BodyPartDef.GetMaxHealth` Postfix + 弹道远程单发伤害 `Projectile.DamageAmount` Postfix + 近战伤害 `Thing.TakeDamage` Prefix（`Patch_MazeCompression_MeleeDamage`）。
  - `MazeBridgePatches.cs` — `MMTMazeBridge` 识别 + 开层进入人数记录（`Patch_Maze_OpenEnterCount`）+ 难度/位阶/掉落/经验/出口等 Harmony 补丁类。
  - `MazeSpawnPool.cs` — 全 mod 混编池（普通怪/Boss 双池、50/50 混编补丁、MMT 派系路由、住民互殴保护、生成级 IC 兜底、词缀掉落拦截）+ `MazeCreatureModCompat`（IC 软补丁挂载）。
  - `MazeLeftoverUpgrade.cs` — 普通战斗房剩余预算转化 + Boss 剩余预算压缩精英转化 `SpendForBoss`。
  - `MazeBossBudget.cs` — 守层 BOSS 剩余份额（1−guardFraction）预算计算、预算作用域包装 `SpawnBoss`、生成失败回退纯原 mod `SpawnBoss` 原生逻辑。
  - `MazeBossRoomSize.cs` — BOSS 房目标边长放大（默认 12×12）与 >12 格超大房岩顶支撑柱放置。
  - `Dialog_MazePartySelect.cs` / `Dialog_MazeSupplySend.cs` — 进迷宫派队勾选窗 / 追加投放人员与物资窗。
- 触点改动：`Progression/PawnProgress.cs`、`Progression/TalentXPPatches.cs`（迷宫击杀历练经验乘 `MazeXpFactor`）、`Rpg/LootRoll.cs`（`TryRaiderTier` 迷宫内跳过装备掷点）、`Raid/BreachCharge.cs`（`Patch_BreachChargeCarry` 迷宫内跳过炸弹配发）。
- 依赖声明：`About/About.xml`、`Source/MyModeTest/MyModeTest.csproj`。
- 贴图：仅 `1.7/Textures/Things/Building/Misc/MMT_MazePortal.png`（AI 终稿）；楼梯/返回门贴图用原 mod 自带 `structureArt` 缺省回退贴图。

## 6. 实机验收清单（Dev 模式）

1. 确认 mod 列表按序加载 Isekai RPG Leveling → Isekai Dungeons Add-on → MMT（或各自 loadAfter），启动无 XML 红字（重点看 `MMT_IsekaiMazePlan` ConfigErrors 通过、`KindForFloor` 补丁生效）。
2. 研究并建造 `MMT_MazePortal`（研究未完成也可 Dev 解锁建造）。
3. 传送门 gizmo「进入迷宫」弹出派队窗口勾选队员（或选中小人右键传送门）→ 落在 Carve 挖岩迷宫入口，返回阶梯在门口；未开房间黑雾、门口有门。
4. 杀怪 → 小人头顶出历练经验（MMT `PawnProgress`），Isekai 等级不增长；默认不掉魔核（可由 `allowKillManaCoreDrops` 开启）。
5. 击杀本层守层领主/Boss → 收到中文「迷宫第 1 层已清理」信件（附本层预算说明），Boss 房中心落预算版原版散装堆与转盘宝箱 → 深层阶梯解封。
6. 右键深层阶梯 → 小人走过去 → 全队（含遗体）到第 2 层；Dev 跳层直接跳第 10 层（或连下 10 层）→ 出精英领主 → 击杀后投放 MMT BossLair 巢穴掉落（III 档，计入本层总预算）+ 剩余预算战利品与原版宝箱 + 中文信件。
7. 在迷宫图点返回阶梯（gizmo 或右键）→ 全员与遗体直接回到基地传送门旁（不弹商队窗）。
8. 存档读档：层数进度、EDL 快照、迷宫实例记录完整恢复。点传送门「重置迷宫」→ 层数归 1、下次进入为全新第 1 层。
9. 怪物增益口径抽查（可分别在装/不装 Isekai Creatures 下对比）：普通层非人形怪非精英且 `MobRankComponent.Rank` 等于所在房间 `tier`，Boss 为精英；人形敌怪武器/防具无 MMT 强化附魔词条、不携带爆墙炸弹；装/不装 Creatures 时同一层房间怪物数量级与层 `rank` 一致（无 `ThreatParity` 二次放大）。
10. 混编抽查：EDL 快照 ≥ B 或 Dev 跳至层 `rank` ≥ B 的层（层 `rank` 由 `rankIndex` 决定），普通房间同时出现 IC 生物与其它 mod/原版机械/虫/异形/MMT 生物，普通层守层 BOSS 与第 10 层 BOSS 既有 IC 生物也有 MMT_MOBoss / Summons Boss / GCF / 原版或其它 mod Boss；游戏日志出现 `[MMT] 迷宫第 N 层混编完成：...（IC 占比 xx%）`；MMT MO/Summons Boss 唤醒后能正常放 MO/Summons 技能且不跟同房间怪互殴。
11. 节奏抽查：队伍未进房间前，20~40 格隔壁房间内的 IC 生物不提前狂暴、天使长 BOSS 不在地图生成时全图冲锋、未开房怪不自行开门；普通层小怪死亡不掉装备/魔核/血统蛋，杀翼龙/女武神不在边缘刷传奇怪也不烧全档天使长名额。
