# MMT 无限层地下迷宫设计方案

> 手工维护的设计文档（非脚本生成物）。无限层地下迷宫专项设计：层级推进、难度曲线、清层判定、图内门交互、BOSS 奖励、存档兼容。
> 状态：**已实现**（v1：层级推进/难度曲线/清层判定/图内三门/BOSS 巢穴掉落/XP 层级倍率/重置；校验 `tools/validate/maze.py`）。
> 参照：Isekai（3657580708，已授权，只读参照；其狩猎场/世界 Boss 为世界地图 Site 体系，本方案仅借其"段位/XP 奖励"框架思路，层数推进机制为 MMT 新造）。
> 复用体系：副本生成（`mmt-dungeon-design.md`）、统一难度 EDL（`mmt-progression-difficulty-design.md`）、Boss 池（`BossPool`）、历练 XP（`PawnProgress`）、折跃临时地图（`TeleportTempSite`）。

## 0. 总原则（全文最高优先级）

1. **零 mod 感知代码**：敌人派系、Boss 池、奖励物品全部走既有 XML 清单与全库扫描机制（`DungeonSiteGen.PickHostFaction` / `BossPool`），其它 mod 的敌对派系与 Boss 天然进入迷宫。
2. **复用优先**：威胁点、Boss 生成、巢穴掉落、击杀 XP 全部调用既有入口，迷宫只负责"层级"这一新维度；不复制实现，只包一层。
3. **隐藏折跃地图链**（用户定）：迷宫不占世界格、不被商队/袭击路过干扰；世界对象仅作地图载体，进出只经传送门。
4. **存档安全**：新字段带默认值；层数进度存 GameComponent，地图销毁不丢进度；defName 一律 `MMT_` 前缀，label/description 中文写死。
5. **参数全 XML 化**：难度曲线、层级系数、BOSS 间隔、XP 倍率全部在 XML，C# 只留内置默认兜底（XML 缺失时可运行，仿 `ProgressionProfile`）。
6. **性能**：生成只发生在进层瞬间；运行期仅一个 250 tick 轮询的清层判定（单图小循环，无全图扫描）。

## 1. 概念与循环

```
基地「迷宫传送门」(MMT_MazePortal，可建造，研究解锁)
   │ 选中己方殖民者 → gizmo「进入迷宫」
   ▼
迷宫第 N 层（隐藏世界对象 MMT_MazeSite 承载的独立地图）
   ├─ 普通层（N % 10 ≠ 0）：程序化迷宫 + 派系怪物，只产历练 XP（×层级倍率）
   ├─ BOSS 层（N % 10 = 0）：大型巢穴层 + Boss 池怪物，掉落复用 BOSS 副本巢穴奖励
   ▼ 清层判定通过 → 出口区生成「下行传送门」(MMT_MazePortalDown)
选中要带走的人员 → gizmo「深入下一层」→ N+1 层（旧图回收）
   │
   └─ 任意时刻：「返回传送门」(MMT_MazePortalReturn) → 回基地传送门旁
基地传送门 gizmo「重置迷宫」→ 层数归 1（图内有人员时拒绝）
```

- 层数无上限（int，实际受难度曲线自然封顶——深层威胁点超原版上限后由钳制兜底）。
- 层数进度**全殖民地共享唯一**（`GameComponent_MazeProgress`），所有迷宫传送门读写同一进度。

## 2. 层级与难度模型

### 2.1 威胁点公式（层 N）

```
threatPoints = BaseThreatPoints(homeMap)                -- DungeonSiteGen.BaseThreatPoints
             × layerFactor(N)                            -- 层级系数（本节）
             × (IsBossLayer(N) ? bossThreatFactor : 1)   -- BOSS 层额外放大
```

`BaseThreatPoints` = `StorytellerUtility.DefaultThreatPointsNow(homeMap)`，已含原版财富/人口曲线、游戏难度 threatScale、适应度因子、定居天数曲线、原版 10000 上限，并经 `RaidThreatScaling` postfix × EDL 位阶系数（受 `raidEdlScalingEnabled` 设置门控）——**"历经等级难度系数"由此自动生效，迷宫不重写**。

### 2.2 层级系数（线性 + 每 10 层阶跃）

```
layerFactor(N) = (baseFactor + growthPerLayer × (N-1)) × stepFactor ^ floor((N-1) / bossLayerInterval)
```

- 每层线性递增 `growthPerLayer`；**每深入一个 BOSS 间隔（默认 10 层）整体再乘一次 `stepFactor`**——层级越高难度加速上升，杜绝"高层刷低层怪"。
- 初值：`baseFactor 1.0`、`growthPerLayer 0.1`、`stepFactor 1.5`、`bossLayerInterval 10`、`bossThreatFactor 2.0`（全部 XML 可调，实测后只调常量）。

### 2.3 选怪战力随层抬升

- 普通层：`PawnGroupMaker` 预算 = §2.1 威胁点 × 守卫预算占比（沿用副本 `GuardBudgetFraction 0.7`）；宿主派系经 `DungeonSiteGen.PickHostFaction` 选取（敌对 mod 派系自动兼容，黑名单设置沿用 `dungeonFactionBlacklist`）。
- BOSS 层：`BossPool.PickBosses(budget, countRange, whitelist, minCombatPower)`，`minCombatPower` = max(段位档位值 `BossPool.MinCombatPowerForTier(snapshotTier)`, 层级抬升曲线)。层级抬升：每过 `bossLayerInterval` 层下限上浮一档（F~D 40 → B~A 110 → S+ 150 的阶梯序列递进，XML 曲线可覆盖）。
- BOSS 预算 = 威胁点 × `bossBudgetFraction`（默认 0.5）× 段位 `bossBudgetFactor`（F=0 时兜底给最小预算，保证 BOSS 层必有 Boss）。

### 2.4 段位快照

进入迷宫时把当前 EDL 段位打包进 `MMT_MazeSite.snapshotTier`（沿用 `DungeonSiteGen.PackRandomValue` 思路），**当次探险期间所有层按快照段位结算**（Boss 缩放/词缀/掉落模块加成），防"低段开门、高段进场刷奖"。重置迷宫时快照清空，下次进入重新取样。

### 2.5 经验倍率（随层级放大，用户定）

击杀历练 XP 复用全局钩子 `Patch_ProgressKillXp`：受害者所在地图 `Parent is MMT_MazeSite` 时，XP × `xpFactor(N)`。

```
xpFactor(N) = 默认等于 layerFactor(N)（XML 可独立覆盖为独立曲线）
```

BOSS 层 Boss 击杀基础 XP（200）同样吃层级倍率。倍率查表收在 `MazeTier` 工具类，XML 优先、内置默认兜底。

## 3. 世界对象与进度

### 3.1 `MMT_MazeSite : MapParent`（隐藏地图载体）

- WorldObjectDef `MMT_MazeSite`：沿用 `MMT_TeleportTempSite` 写法（通用站点纹理 + `expandingIcon false`）。**世界对象仅在层地图存活期间存在**——`ShouldRemoveMapNow` 只销图不销对象（对象保留供下行流程复用），再由 `GameComponent_MazeProgress` 每 2500 tick 清理无图的空壳站点，实现世界地图隐藏（原版无"完全不可见"世界对象机制，层地图存活期间世界地图上有一个通用站点图标短暂可见）。
- 所在世界格：基地附近 3~8 格内的空闲格（`TileFinder.TryFindNewSiteTile`），不与据点冲突。
- `ShouldRemoveMapNow`：无存活己方人员 → 销图（仿 `MMT_TeleportTempSite`）；层数进度**不**存世界对象，存 GameComponent，销图销对象都不丢进度。

### 3.2 `GameComponent_MazeProgress`（殖民地级进度）

- 字段：`currentLayer`（≥1）、`snapshotTier`、迷宫世界对象引用（惰性 get/create）。
- `Reset()`：层数归 1、快照清空；若有存活迷宫地图且图内有己方人员 → 拒绝并提示；否则销毁地图后重置。
- 旧存档无此组件字段时按层 1 起步（Scribe 默认值）。

## 4. 地图生成（每层一张图）

进入层 N 时（进迷宫/下行）：取/建 `MMT_MazeSite` → `LongEventHandler.QueueLongEvent` 内 `GetOrGenerateMapUtility.GetOrGenerateMap` 生成基底荒野图 → `MazeGen.Populate(map, layer, snapshotTier)` 后处理。因进入动作全部经自有代码路径发起，无需 Harmony 钩子。

### 4.1 程序化迷宫布局

- 基底：按世界格 biome 生成荒野图（尺寸 XML，默认 200×200），再在其上**切出迷宫结构**：
  - 算法：递归分割（房间 + 走廊），保证入口区到出口区连通；
  - 墙体：XML `wallDefName`（默认 `Wall` + 石材，天然岩壁区域直接保留为不可通行）；
  - 入口区（人员落点，含返回门）与出口区（下行门生成位）分置地图两端；
  - BOSS 层：中央大型开阔巢穴厅（仿 Boss 巢穴布局参数），四周放射走廊。
- 布局参数走 `MazeTierDef`/DefModExtension（墙体、尺寸区间、房间数区间），def 引用惰性解析、缺失静默回退。

### 4.2 怪物生成

- 普通层：宿主派系 `PawnGroupMaker` 按预算产出小队（mod 单位自动在列），分组落位到各房间，挂 `LordJob_SitePawns` 守区 lord（进入索敌范围才进击，与副本一致）；派系为空回退机械集群守卫（`MechClusterPart`，沿用副本回退链）；再空则纯空层（直接出现下行门）。
- 守卫按快照段位掷精英词缀（`eliteGuardChance`，沿用副本逻辑）。
- BOSS 层：`BossPool.PickBosses` 选 Boss（可多只）+ 少量护卫小队；Boss 生成复用副本 `SpawnOneBoss` 等价逻辑（守巢 lord、`EliteAffixUtil.ApplyBossRank` 段位缩放与词缀）。

### 4.3 清层判定（`MapComponent_MazeClearWatch`）

每 250 tick 轮询，同时满足：

1. 本层怪物生成完毕（`MazeGen.Populate` 结束时置标志位，防止图刚生成怪未落位误判）；
2. 图上敌对战斗单位（敌对派系 / 魔物派系标记 / 永久狂暴，排除中立动物、排除倒地单位）存活数 = 0；
3. BOSS 层追加：生成时登记的全部 Boss 个体死亡。

判定通过 → 出口区生成「下行传送门」（BOSS 层同时生成巢穴掉落，见 §5.2），并发信件提示。判定只跑一次（已生成下行门后停止轮询）。

## 5. 奖励

### 5.1 普通层：只奖励经验

- 无奖励堆、无装备箱；击杀 XP 走 §2.5 层级倍率。
- 怪物尸体/随身武器按原版规则自然遗留，不额外屏蔽（与副本"第二条奖励线"一致）。

### 5.2 BOSS 层：复用 BOSS 副本巢穴掉落

- 清层（Boss 全灭）时在巢位调用 `DungeonRewardGen.SpawnTiered(map, ext, tier, cellPicker, fallback, snapshotTier)`，`ext` 复用 `MMT_SitePart_BossLair` 同款 `StockpileRewardExtension` 奖励池（档位地板 III）。
- 档位随层抬升：`tier = clamp(3 + (N-10) / 20, 3, 5)`（第 10~29 层 III 档、30~49 层 IV 档、50 层起 V 档；XML 可调整档步长）。
- 含装备箱（`LootRoll` 随机词条）、附魔模块（快照段位加成 `SnapshotModuleBonus` 自动生效）、凭证/材料条目，与副本巢穴完全同池同规则。

## 6. 建筑与交互

### 6.1 `MMT_MazePortal`（可建造，研究解锁）

- 研究 `MMT_Research_MazePortal`（科技阶/前置 XML 定），建造成本走常规建筑 XML。
- Comp `CompMazePortal` gizmo：
  1. **进入迷宫**：把当前选中的存活己方殖民者（连携带物）直接折跃到迷宫图入口落点（复用传送台光柱吐人管线的视觉效果）；未选中人员时禁用并提示"请先选择要派遣的殖民者"。
  2. **重置迷宫**：确认框 → `GameComponent_MazeProgress.Reset()`；图内有己方人员时禁用并提示。
  3. Dev gizmo：跳至指定层 / 直达第 10 层（测试用，仅 Dev 模式）。
- InspectString 显示当前层数、下次进入的快照段位、当前威胁系数预览。

### 6.2 `MMT_MazePortalDown`（图内生成，不可建造）

- gizmo「深入第 N+1 层」：确认 → 层数+1 → 把图内**全部存活己方人员**（含倒地，连携带物）撤出旧图 → 旧图自检回收 → 生成新层地图 → 人员落位新图入口。带全部人员（而非选中子集）是为了避免旧图留人导致同站点双图冲突。
- 未清层时不存在（清层判定通过才生成），天然防跳层。

### 6.3 `MMT_MazePortalReturn`（图内生成，不可建造）

- 入口区常驻。gizmo「返回基地」：把选中的己方人员传送回基地任一座迷宫传送门旁（无存活传送门时禁用并提示）。

## 7. XML / 贴图 / 校验清单

| 项 | 路径 | 说明 |
|---|---|---|
| Def | `1.7/Defs/Misc/MMT_MazeDungeon.xml` | 三个门 ThingDef、`MMT_MazeSite` WorldObjectDef、研究、`MMT_MazeTierDef`（难度表） |
| 贴图 | `1.7/Textures/MMT/Maze/` | 三类门占位图（Pillow 先行）+ `docs/mmt-maze-texture-prompts.md` 提示词 |
| 校验 | `tools/validate/maze.py` | 复用 `validate_mod` 工具，注册 `SUITES`，`validate_new.py maze` 跑 |
| C# | `Source/MyModeTest/Quests/Maze/` | `MazeProgress.cs`（GameComponent + MazeSite）/`MazeGen.cs`（生成 + MapComponent_MazeClearWatch）/`CompMazePortal.cs`/`CompMazePortalDown.cs`/`CompMazePortalReturn.cs`/`MazeTierDef.cs`（难度查表） |
| 复用改动 | `Source/MyModeTest/Rpg/TeleportPad.cs` | 抽出"选中人员直接折跃到指定地图格"共用静态工具，不改传送台行为 |
| 复用改动 | `Source/MyModeTest/Progression/PawnProgress.cs` | `Patch_ProgressKillXp` 增加迷宫图层级倍率识别 |

## 8. 回退链与兼容

- 敌对派系枚举为空 → 机械集群守卫 → 无 Royalty → 空层直接出行门（全程静默，不红字）。
- Boss 池预算抽不出 Boss → 段位 F（`bossBudgetFactor=0`）给最小兜底预算，仍抽不出则 BOSS 层退化为高强度普通层 + 巢穴奖励照发。
- MO/GCF 缺席：Boss 白名单条目惰性解析静默跳过；GCF 血条屏蔽补丁不受影响。
- 传送台共用工具抽取：保持 `CompTeleportPad` 现有行为不变（纯函数提取，调用点等价替换）。

## 9. 验收链路（Dev 实机）

1. 建造迷宫传送门 → 选中 3 名殖民者 → 进入第 1 层（迷宫生成、怪物落位、无奖励堆）。
2. 清怪 → 出口出现下行门 → 连下 9 层 → 威胁/XP 逐层放大（InspectString/日志核对系数）。
3. 第 10 层出 Boss（守巢、段位缩放、词缀）→ 击杀 → 巢穴掉落（III 档构成）。
4. 深入 → 第 11 层层级系数含一次阶跃（×1.5）。
5. 返回门回基地 → 重置 → 层数归 1、快照清空。
6. 存档读档：层数进度、快照、图内门状态完整恢复。
