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
| 每 10 层 BOSS | 多层计划 `KindForFloor` 用 `floorKinds` 列表钳制索引，仅最后一层出 `finalBoss` | ①`KindForFloor` postfix：`IsBossLayer(N)`（`N % bossLayerInterval == 0`，默认间隔 10）返回 BOSS 层 `DungeonKindDef` `MMT_IsekaiMaze_BossLayer`（领主巢穴，精英 Boss，走原 mod Boss+随从生成），普通层返回 `normalKindNames` 候选中 `Available` 的主题轮换，默认列表空 → 返回 `IsekaiDungeons_BreakDungeon`（原 mod 保底通用按 rank 抽怪池，自动含原版与 mod 生物，重访同层确定性不漂移）；②`IsLastFloor` 恒返回 `false`（永不封顶，不下发底层特殊收尾）；③`MultiFloorFloors.Open` 前缀在 `floor > plan.floorCount` 时临时放宽字段上限（Postfix 恢复），支持超过 XML 1023 上限的真正无限层 |
| 经验奖励为历练经验（方案 A：纯 MMT 口径，不带 Isekai 公式） | 击杀给 Isekai 经验（`MobRankRewards`/`XPPatches` 多路钩子 → `IsekaiComponent.GainXP`，基数含角色 Isekai 位阶差修正），清层给在场殖民者发 Isekai XP | ①Harmony prefix `IsekaiComponent.GainXP`（`Patch_Maze_BlockIsekaiGainXp`）：在 MMT 迷宫图上**一律 `return false` 直接拦截**（不发 Isekai 经验、也不换算其金额，彻底不受 Isekai 位阶差/多钩子重复结算影响，角色不在迷宫内双轨升 Isekai 级）；②击杀历练走 MMT 自身两个击杀钩子：`Patch_ProgressKillXp`（基础击杀 XP × 词缀倍率）与 `Patch_TalentKillBonusXp`（天赋击杀加成按怪 `combatPower` 分档），两者在迷宫图上各乘 `MazeXpFactor(map)`（= `MazeTier.XpFactor(当前层)`，非迷宫图倍率恒为 1 不改原行为）；③清层经验：由 `MMTMazeSpineWorker.OnFloorCleared` 在普通层与 BOSS 层统一给图内每名 `FreeColonistsSpawned` **全额**发 `clearXpBase × XpFactor(层)`（默认基础 200，不除人数，支持奶妈/后排同样拿经验） |
| BOSS 掉落基于 MMT；普通层只奖励经验 | 原 mod 每层清层发战利品堆 + 清层宝箱，地图生成放支线宝箱房/兽栏，Isekai 击杀掉魔核 | ①自定义 `MMTMazeSpineWorker`（挂在 `MMT_IsekaiMazePlan.spineWorkerClass`）：`WithholdsFloorLoot` 在迷宫计划恒返回 `true`（原 mod 原生支持扣下清层战利品堆与 `SpawnTreasureChest` 清层宝箱）；②Harmony 拦截 `PlaceTreasure`、`TryPlaceBeastVault` 在迷宫图不生成支线宝箱/兽栏物资，拦截 `MobRankRewards.SpawnManaCoreDrops` 在迷宫图不掉魔核；③`MMTMazeSpineWorker.OnFloorCleared` 仅在 `IsBossLayer(N)` 时调用 `DungeonRewardGen.SpawnTiered` 用 MMT `MMT_SitePart_BossLair` 同款 `StockpileRewardExtension` 掉落（档位 `clamp(3 + (N-10)/20, 3, 5)`，即 III→IV→V，附魔模块吃快照段位加成），落点在 Boss 尸体/巢位附近 |

## 2. 难度参数公式（XML：`MMT_MazeTier_Default`）

- 层级系数（预算乘区）：
  ```
  layerFactor(N) = (baseFactor + growthPerLayer × (N-1)) × stepFactor ^ floor((N-1) / bossLayerInterval)
  初值：baseFactor=1.0，growthPerLayer=0.1，stepFactor=1.5，bossLayerInterval=10
  第 1 层 ×1.0，第 10 层 ×1.9，第 11 层 ×(2.0×1.5)=×3.0（跨 BOSS 层时阶跃），层数越高增长越快。
  ```
- 每战斗房间怪物预算（combatPower 点）：
  ```
  targetRoomBudget(N) = roomBaseBudget × layerFactor(N) × EDL位阶threatFactor(快照)
  初值：roomBaseBudget=150（EDL 位阶 threatFactor 表值 F 0.5 → SSS 2.0）
  实际每个战斗房间预算 = targetRoomBudget(N)（精确相等，不叠原 mod 深度爬坡 f、支线/冠军系数、kind 曲线或全局设置倍率）
  ```
- 个体/选怪 rankIndex（连续值）：
  ```
  rankIndex(N) = clamp( max(0, snapshotEdlTier) + (N-1)/rankLayersPerTier, 0, maxRankIndex )
  初值：rankLayersPerTier=25，maxRankIndex=9（9 = Nation；EDL 位阶 0=F … 8=SSS）
  进入当次迷宫首次取样 `ProgressionProfile.TierOf(homeMap).tierIndex`（EDL 历经位阶，含财富/等级混合），重置迷宫时清空重取。
  ```
- 经验倍率：`XpFactor(N) = xpFactorOverride > 0 ? xpFactorOverride : LayerFactor(N)`。
- 清层全员经验：`clearXpBase × XpFactor(N)`（`clearXpBase` 默认 200，XML 可调）；击杀经验 = MMT 基础击杀 XP（`Patch_ProgressKillXp`）+ 天赋击杀加成（`Patch_TalentKillBonusXp`），各自乘 `XpFactor(N)` 后走 `AddXp`（内部正常吃 `MMTSettings.XpMultiplier`）。Isekai 经验在迷宫图 100% 拦截，不参与换算。
- BOSS 层奖励档位：`clamp(rewardTierFloor + max(0, N-bossLayerInterval)/rewardTierStepLayers, rewardTierFloor, 5)`（III 档起步，30 层 IV，50 层起 V）。

### 2.1 迷宫怪物增益统一口径（MMT 预算/位阶完全主导，Isekai 只做属性倍率换算）

为避免 MMT 与 Isekai 双套增益叠加、以及装/不装 Isekai Creatures 难度不一致，迷宫内统一按以下分工结算：

- **MMT 负责「数量/预算」与「位阶锚点」**：
  - 每战斗房间预算由 `Patch_Maze_BudgetFor` 精确写为 `TargetRoomBudget(N)`（在 `Patch_Maze_PopulationScope` 建立的 `InMazeGeneration` ThreadStatic 作用域内生效，`Finalizer` 恢复，嵌套安全，非迷宫图完全不改）。
  - 层 `rank` 由 `rankIndex(N)` 取整（上限 `maxRankIndex`）；单房抽怪与 `NormalizeRank` 用房间 `tier`（原 mod `TierFor` 从层 `rank` 按深度由 `rank-2` 爬升至 `rank`），Boss 用层 `rank`。
- **Isekai 只负责「位阶 → 属性倍率换算」**：
  - 非人形怪：`MobRankStatPatches` 按 `MobRankComponent.Rank` 乘生命/伤害/移速并加护甲（精英再乘精英系数），这部分原样保留。
  - 非人形怪位阶值：`Patch_Maze_ExactMobRank` 在迷宫图上对 `NormalizeRank` 直接精确调用 `SetEliteOverride(elite)` + `SetRankOverride(tier)`（普通怪 `elite=false` 清掉随机精英，BOSS 层 `bossIsElite=true` 保留精英），去掉原 mod 只升不降、authored 原生位阶保留与个体 ±1 浮动。
  - 人形怪：无 `MobRankComponent`，沿用原 mod `NormalizeHumanlikeRank`——把六维/等级双向收束到该位阶等级区间，并 `RegisterBountyPawn` 阻止袭击系统按财富二次重判。
- **迷宫内统一关闭的叠加/保底机制**（均只在 `InMazeGeneration` 或迷宫图内生效，原 mod 其它地下城不受影响）：
  - `ThreatParity.AppliesTo` 恒 false：不再乘 `BudgetFactor`（1.2~2.75）、不做 6 只软上限后的免费精英/超位阶升级、不用 `TryPickStrong`/`PickStrongBoss` 偏好、不挂 `GateSovereign`（同时消除了普通层与 BOSS 层因 kind 包名不同导致的 `ThreatParity` 不对称）。
  - `AssignEvents` / `PopulateRoomEvent` 跳过：不分配也不执行房间事件，杜绝事件刷怪绕开 MMT 预算。
  - MMT 自身敌怪额外增益：迷宫内（含 `GeneratePawn` 生成期 `pawn.Map` 尚未挂上时，经 `MMTMazeBridge.SuppressEnemyBuffs` 判定）跳过 `LootRoll.TryRaiderTier` 武器/防具强化附魔掷点与 `Patch_BreachChargeCarry` 爆墙炸弹配发。
  - MMT 袭击威胁缩放 `DefaultThreatPointsNow`、MMT Boss 词缀/护盾/`BossKernel` 本来就不作用于原 mod 地下城刷怪，迷宫 Boss 不自带 MMT Boss 护盾/词缀（只拿 MMT 巢穴掉落）。`MobRankRewards` 魔核掉落照旧拦截（见 §1 掉落行）。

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
  - `MazeTierDef.cs` — `MMT_MazeTierDef` + `MazeTier`（曲线/经验/档位/kind 确定性映射）。
  - `MazeProgress.cs` — `GameComponent_MazeProgress`（层数/快照/实例创建/重置）。
  - `CompMazePortal.cs` — `MMT_MazeDefOf` + `CompMazePortal`（进入/重置/Dev 跳层）。
  - `MMTMazeSpineWorker.cs` — 拦截原清层战利品与宝箱、BOSS 层发 MMT 巢穴奖励。
  - `MazeBridgePatches.cs` — `MMTMazeBridge` 识别 + 全部 Harmony 补丁类。
- 触点改动：`Progression/PawnProgress.cs`、`Progression/TalentXPPatches.cs`（迷宫击杀历练经验乘 `MazeXpFactor`）、`Rpg/LootRoll.cs`（`TryRaiderTier` 迷宫内跳过装备掷点）、`Raid/BreachCharge.cs`（`Patch_BreachChargeCarry` 迷宫内跳过炸弹配发）。
- 依赖声明：`About/About.xml`、`Source/MyModeTest/MyModeTest.csproj`。
- 贴图：仅 `1.7/Textures/Things/Building/Misc/MMT_MazePortal.png`（AI 终稿）；楼梯/返回门贴图用原 mod 自带 `structureArt` 缺省回退贴图。

## 6. 实机验收清单（Dev 模式）

1. 确认 mod 列表按序加载 Isekai RPG Leveling → Isekai Dungeons Add-on → MMT（或各自 loadAfter），启动无 XML 红字（重点看 `MMT_IsekaiMazePlan` ConfigErrors 通过、`KindForFloor` 补丁生效）。
2. 研究并建造 `MMT_MazePortal`（研究未完成也可 Dev 解锁建造）。
3. 选中小人 → 传送门 gizmo「进入迷宫」→ 落在 Carve 挖岩迷宫入口，返回阶梯在门口；未开房间黑雾、门口有门。
4. 杀怪 → 小人头顶出历练经验（MMT `PawnProgress`），Isekai 等级不增长；不掉魔核。
5. 击杀本层守层领主/Boss → 收到中文「迷宫第 1 层已清理」信件（无战利品箱/战利品堆）→ 深层阶梯解封。
6. 右键深层阶梯 → 小人走过去 → 全队（含遗体）到第 2 层；Dev 跳层直接跳第 10 层（或连下 10 层）→ 出精英领主 → 击杀后投放 MMT BossLair 巢穴掉落（III 档）+ 中文信件。
7. 在迷宫图点返回阶梯（gizmo 或右键）→ 全员与遗体直接回到基地传送门旁（不弹商队窗）。
8. 存档读档：层数进度、EDL 快照、迷宫实例记录完整恢复。点传送门「重置迷宫」→ 层数归 1、下次进入为全新第 1 层。
9. 怪物增益口径抽查（可分别在装/不装 Isekai Creatures 下对比）：普通层非人形怪非精英且 `MobRankComponent.Rank` 等于所在房间 `tier`，Boss 为精英；人形敌怪武器/防具无 MMT 强化附魔词条、不携带爆墙炸弹；装/不装 Creatures 时同一层房间怪物数量级与层 `rank` 一致（无 `ThreatParity` 二次放大）。
