# MMT 副本/据点生成设计方案

> 手工维护的设计文档（非脚本生成物）。副本/据点生成专项设计：难度分层、敌人类型、物品奖励、地图建筑。
> 状态：**已实现**（v1：五档扫描（段位门控）/派系守卫/分档奖励池/程序化布局/设置与校验；任务链三幕已实现（`mmt-rpg-design.md` §3.3）；
> v2：Boss 改为池化选取——原版/Mod 全库 Boss 按财富预算抽选、可多只，见 §4.7；
> v3：威胁/段位/Boss 预算/精英词缀接入 EDL 难度体系，见 `mmt-progression-difficulty-design.md` §4，本文 §1.1/§1.2 已同步）。
> 本文是 `mmt-rpg-design.md` §3（支柱三）的展开与细化，遵循其 §0 硬性规则；稀有度掷点 `Roll(tier)`、Boss 掉落表、任务链三幕等以 rpg 文档为准，本文不重复定义。

## 0. 跨 Mod 兼容总原则（全文最高优先级）

副本/据点的所有内容必须对其它 mod 开放且安全：

1. **清单一律走 XML**：敌人派系、奖励物品、布局建筑的清单一律定义在 XML（DefModExtension / Def 引用），C# 零硬编码 defName；其它 mod 可用 XPath 补丁向清单追加自己的内容，MMT 代码无需感知其存在。
2. **惰性解析 + 静默回退**：所有跨程序集/可能缺失的 Def 引用用 `GetNamedSilentFail` 式惰性解析，解析失败静默降级（先例：`Exploration.cs` 的 `MechClusterPart`）。
3. **绝不自写判敌/生成逻辑**：敌意、lord、派系装备全走原版机制；守卫经宿主派系 `PawnGroupMaker` 产出，mod 单位随派系自动出现。
4. **性能**：所有生成只发生在据点地图 `PostMapGenerate` 瞬间，无新增 per-tick 全图扫描。
5. **存档兼容**：新字段带默认值，关开关不删既有数据；defName 加 `MMT_` 前缀，label/description 中文写死。

---

## 1. 难度分层（扫描时选档）

### 1.1 五档难度（段位门控）

深空扫描仪 gizmo 从单一按钮改为 FloatMenu 选档，玩家主动选择挑战强度。IV/V 档为难度体系扩展（`mmt-progression-difficulty-design.md` §4），按殖民地段位（EDL 位阶）解锁：

| 档位 | label | 声纳模块 | 扫描天数系数 | 解锁段位（minTierIndex） | 装备品质地板 |
|---|---|---|---|---|---|
| I | 浅层扫描 | ×1 | ×1.0 | F（0） | 良好 ~ 极佳 |
| II | 深层扫描 | ×2 | ×1.5 | D（2） | 极佳 ~ 大师 |
| III | 全域扫描 | ×3 | ×2.0 | B（4） | 大师 ~ 传奇 |
| IV | 深渊扫描 | ×5 | ×2.8 | S（6） | 大师 ~ 传奇 |
| V | 绝境扫描 | ×7 | ×3.5 | SS（7） | 传奇 ~ 传奇 |

- 蓄电规则不变（充满后一次清空）；声纳模块数、扫描天数系数与 `minTierIndex` 段位门控写入 `CompProperties_DeepSpaceScanner` 的 XML `scanTiers` 列表，C# 只读表；未达段位的档位在 FloatMenu 中灰显并提示所需位阶。
- 档位不再自带威胁系数：威胁统一走 §1.2 的段位公式（选档菜单实时显示当前威胁乘区）。
- **Boss 巢穴（`MMT_SitePart_BossLair`）低概率进扫描随机池**（权重 4/104 ≈ 3.8%，类型系数 ×2.0），受 `bossEncountersEnabled` 设置门控（`requiresBossEncounters` 条目字段）；Dev 模式扫描仪 gizmo 仍可直接生成验收。

### 1.2 威胁点公式（与殖民地袭击完全统一口径）

```
threatPoints = Clamp(BaseThreatPoints(homeMap) × 据点类型系数, 0, MaxSiteThreatPoints=20000)
BaseThreatPoints = DefaultThreatPointsNow(homeMap)：原版主体钳到 ≤10000，RaidThreatScaling postfix 再乘位阶 threatFactor（F 0.5 → SSS 2.0），故 BaseThreatPoints 最高 10000×2.0=20000
```

- 2026-12-11 起副本不再自建 `clamp(财富/100, 800~5000)` 基底：与殖民地袭击共用同一原版威胁点入口，难度威胁系数由原版内建（不再重复乘算），位阶缩放由 postfix 统一施加（受设置 `raidEdlScalingEnabled` 开关控制）。2026-12-28 起在类型系数之后再统一钳到 `MaxSiteThreatPoints=20000`，非有限输入消毒为 0。
- 据点类型系数沿用 rpg 文档 §3.1：试炼场 ×1.2 / 职业圣殿 ×1.4 / Boss 巢穴 ×2.0（既有三类探索据点 ×0.5/×1/×1.6 不变，视为零档资源点）。扫描选档菜单显示的「威胁×X」是相对原版威胁点的总倍率（位阶系数 × 当前可入池类型系数 `ScanSiteEntry.threatFactor` 的权重加权均值；单种据点的实际总倍率 = 位阶系数 × 该类型系数，再受 20000 点总上限约束）。扫描档位不再乘威胁系数。
- **Boss 预算**在 T 内部按 `smoothBbf` 份额与位阶 `bossMinBudget` 取大后封顶 `MaxBossBudgetShareOfT=0.6` 切分（`bossBudgetFactor` XML 仍为 F 0.2 → SSS 2.6，预算公式用 `smoothBbf=0.5+0.5×bbf` 减双重低折；非正时 Boss 预算为 0），守卫落位按位阶掷精英词缀（`eliteGuardChance`）。
- **队伍快照**：建点时把当时殖民地段位打包进 `SitePartParams.randomValue`（`PackRandomValue(tier, snapshotTier) = tier + 段位×100`），进入地图时按该 part 自己的 `randomValue` 结算奖励与 Boss/精英快照（同 def 多 part 各有自己的快照），防止"低段位建点、高段位进图"或反向刷奖；旧存档（randomValue<100）回退当前殖民地段位。
- 财富缩放走原版 `wealthWatcher` 机制：修改财富计算或袭击强度的 mod 自动生效，无需特例适配。
- 选档即玩家对"威胁 ↑ ⇄ 奖励 ↑"的主动权衡，符合 rpg 文档 §0"正面/主动触发型默认开"的规则。

### 1.3 档位与奖励稀有度的对接

档位决定装备箱 `RollForTier` 的稀有度地板（rpg 文档 §1.1/§1.3）：I 档保底精良、II 档保底稀有、III 档保底史诗，传说仅在 III 档与 Boss 掉落中出现。

---

## 2. 敌人类型（兼容 mod）

### 2.1 派系选取（守卫宿主）

1. 从 `Find.FactionManager` 枚举满足以下条件的派系：对玩家敌对 + 拥有可用 `PawnGroupMaker`（options 非空，覆盖人类/机械/虫族/魔物及 mod 自定义怪物派系，不按原版袭击曲线筛权重）；
2. 经设置项 `dungeonFactionBlacklist`（defName 逗号列表，默认空）过滤；
3. **预算可用性预检**：优先保留「至少一个普通战斗 `PawnGroupMaker`（`PawnGroupKindWorker_Normal` 且 kindDef 为 `Combat`/`Settlement`、含有效 fighter options）在其守卫预算 `[guardPoints, 1.15×guardPoints]` 下通过 `CanGenerateFrom`」的派系；严格池为空时回退到「有非空 options 即可」的宽松池；
4. 随机选定据点宿主派系（60% 概率沿用上次的宿主派系，其余重抽）。

其它 mod 注册的敌对派系天然进入枚举，mod 单位经其自带 PawnGroupMaker 自动出现，MMT 不做任何 mod 感知代码。`GenerateDungeonSite` 传给 `PickHostFaction` 的是拆分后的 `guardBudget` 而非全额 T。

### 2.2 威胁预算拆分（统一 T 账，守卫+工事+Boss = T）

总预算 `T`（单 part 为 `part.parms.threatPoints` 消毒钳到 `[0,20000]` 后除以站点内 `DungeonLayoutExtension` part 数 `multiCount`，防同 Site 多副本 part 各拿全额 T）经 `ComputeBudgetSplit` 拆分：

```
smoothBbf   = 0.5 + 0.5 × bossBudgetFactor               // 消除已含 threatFactor 的 T 上的双重低折
shareBudget = T × Clamp(bossBudgetFraction × smoothBbf, 0, 0.6)
bossBudget  = HasBossNest && bbf > 0 && T > 0
              ? min(T × 0.6, max(shareBudget, bossMinBudget))  // 与位阶最低 Boss 预算取大，整体仍封顶 60% T
              : 0                                        // 位阶 bossMinBudget：F80/E110/D150/C220/B350/A550/S850/SS1300/SSS1900
nonBoss     = T - bossBudget         // 非 Boss 份额（始终 ≥40% T，守卫/工事预算让出差额，总预算不膨胀）
程序化布局：guardBudget = nonBoss × 0.7，fortBudget = nonBoss × 0.3（GuardBudgetFraction/FortBudgetFraction 为内部相对比例）
蓝图/AUR 图：guardBudget = nonBoss，   fortBudget = 0（蓝图自带工事、不走 BuildPosts，30% 工事份额并入守卫不蒸发）
```

- **守卫**：主守卫预算 = `guardBudget - anchorReserve`，其中守卫锚点预留 `anchorReserve = min(guardBudget×0.35, 蓝图守卫锚点数×GuardAnchorMaxPoints)`（蓝图锚点条目在盖章时全量入列，故盖章前即可精确预估数量）。守卫锚点小队单队申请 200~400（`GuardAnchorMinPoints/MaxPoints`），上限 `min(roll, anchorBudgetLeft)`，生成后按实际小队 CP 扣减 `anchorBudgetLeft`，余额 ≤20 停。主守卫先抽人用于墙体材质采样再落位。
- **防御工事**：程序化布局 `BuildPosts` 将 `fortBudget` 按 `FortMarketValuePerThreatPoint=10`（1 威胁点折 10 银市价）换成 `fortBudgetMV`，哨位顺序摆放、每次只抽当前剩余市价预算买得起的炮塔，摆放成功才扣 `costMarketValue`（`max(10, BaseMarketValue)`）。
- **Boss**：Boss 锚点先花共享 `bossBudget`（`EffectiveBossCost(kind) ≤ bossBudgetLeft` 才生成，成功后扣减），剩余预算交给随机 Boss 池 `TrySpawnBoss`（不再与守卫/工事并列额外白叠）。
- **守卫抽组 `GenerateGuards`**：仅收普通战斗 maker（`Combat`/`Settlement` + `PawnGroupKindWorker_Normal`），过滤有效 fighter options，先 `CanGenerateFrom` 预检再按 `commonality` 权重抽；预算严格在 `[points, min(1.15×points, maxTotalPoints)]` 内（尊重 `MinPointsToGenerateAnything` 但**取消旧 500 固定下限**，防 `float.MaxValue`/NaN 膨胀）。PGM 产空时 options 兜底按 CP（`PawnGenOption.Cost`）从第 1 只起严格记账：仅第 1 只在最便宜 option ≤ `budget×1.15` 时允许拿一次 cheapest，其余时间买不起即停；单种上限 `min(12, max(2, ceil(budget/max(30,minCost))))`、总数 `<32`、迭代 `<64`。
- **防空图保底**：非 MechCluster 图若预算本应有怪（`guardBudget>0` 或 `bossBudget>0`）而结束时全图无任何敌对 pawn，用 `Faction.OfMechanoids` 的 `Mech_Scyther` 按守卫预算补 1~8 只挂 `LordJob_SitePawns`，避免纯送奖励空图。
- **装备预算缩放抑制**：`PostMapGenerate` 主体（含守卫生成、炮塔/建筑、Boss 与词缀、保底机械）整段包在 `EnemyGearBudgetUtil.PushSuppress()` / `finally PopSuppress()` 内，抑制 `PawnWeaponBudgetPatch` 的 `weaponMoney/apparelMoney` 动态预算放大，固定 CP 预算不被叙事者点数二次抬高。

### 2.3 回退链（全程静默，不报错不红字）

```
黑名单过滤 + CanGenerateFrom 预检后的敌对派系枚举（空则宽松 options 池）
  → 仍为空且 guardBudget > 0：原版 MechCluster SitePart（parms.threatPoints 覆盖原版 750 下限 = guardBudget，不再拿 100% T）
    → MechClusterPart 缺失（无 Royalty）或 guardBudget = 0：不加机械集群 part；副本 worker 视情况触发防空图保底机械守卫
```

机械族/虫族等无标准 `Combat`/`Settlement` maker 的派系不会被强行抽组（严格池筛不到则靠其它派系或 MechCluster 回退）。

### 2.4 与稀有度系统的联动

守卫装备经原版 `PawnWeaponGenerator.TryGenerateWeaponFor` 生成，rpg 文档 §1.3 的稀有度掷点 postfix 自动生效——**mod 派系的 mod 武器同样掷出随机词条**（装备 comp 经 XPath 补丁挂全体武器/防具）。击杀守卫的掉落因此成为副本的第二条奖励线（见 §3.4），跨 mod 一致性闭环。

---

## 3. 物品奖励

### 3.1 档位奖励池（XML 驱动）

奖励从现有静态资源堆升级为**按档位组织的奖励池**：池子全部在 XML 定义（扩展 `StockpileRewardExtension`，每条目加 `minTier` 字段表示出现的最低档位），C# 只按据点档位选池 + 掷数量，不持有任何物品清单。其它 mod 可 XPath 往奖励池追加自己的物品条目。

### 3.2 各档奖励构成（定稿，五档）

| 档位 | 装备箱 | MMT 自产材料 | 消耗品 | 凭证类 | 附魔模块 |
|---|---|---|---|---|---|
| I | 精良~稀有随机词条装备 ×1 | 远古合金 ×10~15 | 历练书（+800 XP）×1~2 | — | 0~1（低级池） |
| II | 稀有~史诗随机词条装备 ×1~2 | 远古合金 ×8~12 + 远古碎晶 ×4~6 | 历练书 ×2~3 | 职业凭证碎片 ×1~2（职业圣殿必出） | ×1（低+中池） |
| III | 史诗~传说随机词条装备 ×2 | 远古碎晶 ×6~10 + 远古合金 ×5~8 | 历练书 ×3~4 | 职业凭证碎片 ×2~3（职业圣殿必出） | 1~2（低+中+高池） |
| IV | 大师~传说随机词条装备 ×3 | 在 III 档叠加基础上 +远古碎晶 ×4~8 | 历练书 ×3~4 | 职业凭证碎片 ×2~3（职业圣殿必出） | ×2（中+高+极品池） |
| V | 传说随机词条装备 ×4 | 在 IV 档叠加基础上 +远古碎晶 ×6~10 + 远古数据核心 ×1 | 历练书 ×3~4 | 职业凭证碎片 ×3~4（职业圣殿必出） | 2~3（高+极品池） |

- 叠加语义：高档总奖励 = 低档未封顶条目 + 本档条目（`maxTier` 未写默认 5 即延伸到最高档）；IV/V 档数量是在 III 档构成上叠加增量，装备品质地板/天花板随档上移（IV 大师~传说 / V 传说保底）。
- **附魔模块掉落（五档新增）**：数量 = 档位基础（`scanTiers.moduleDrops`，见上表）+ 快照段位难度加成（C 段 +1、S 段及以上 +2，`DungeonRewardGen.SnapshotModuleBonus`）；模块档位池随扫描档位收窄上移（`LootRoll.RollModuleDrop`：I 低级 / II 低+中 / III 低+中+高 / IV 中+高+极品 / V 高+极品），武器/防具模块各半，极品/危险词条权重减半沿用掷点规则。副本与三类据点共用（SpawnTiered 统一出口）。
- 装备箱武器从玩家科技等级可用的 weaponTags 池抽（沿用 `PawnWeaponGenerator` 技术等级过滤思路），防具同理；稀有度按 §1.3 地板掷点。
- Boss 巢穴高档奖励由档位奖励池承担（档位地板锁 III：任意档扫到巢穴至少按 III 档构成发奖，IV/V 档叠加碎晶/装备箱/数据核心增量，见 SitePartDef XML 与 `DungeonSiteGen.BossLairTierFloor`）；任务链第三幕的空投奖励（传说装备/凭证/数据核心）为任务奖励，与巢穴战利品叠加（rpg 文档 §3.3）。
- 职业凭证碎片合成配方（3 碎片 → 1 凭证，工作台配方）以 rpg 文档 §3.1 为准。

### 3.3 难度收益对等

奖励堆总市场价值 ≈ `threatPoints × 价值系数`（初始定稿 ×1.2，实现期可只调常量）。档位越高威胁越大、奖励价值越大，防止"低难度刷高级奖励"或"高难度无收益"。

### 3.4 第二条奖励线：守卫掉落

击杀守卫按袭击者规则正常掉装备（§2.4 联动稀有度掷点），工事被拆/占领后可回收材料。奖励设计不把全部价值压在奖励堆上，鼓励清图而非偷鸡。

---

## 4. 地图建筑（自定义 worker 程序化布局）

### 4.1 `SitePartWorker_MMT_Dungeon`

新增 worker（替换/包裹现有 `SitePartWorker_MMT_Stockpile` 模式），在 `PostMapGenerate` 程序化生成布局：

```
┌─────────────────────────┐
│  外墙（围合，1~2 处入口）  │
│  ┌─────┐   ┌────────┐  │
│  │奖励库房│   │守卫哨位 ×N│  │
│  │(奖励堆)│   │(沙袋/炮塔)│  │
│  └─────┘   └────────┘  │
│        内部道路/照明      │
└─────────────────────────┘
```

布局要素：

- **外墙**：围合据点核心区，留 1~2 处入口（门口配守卫哨位）；
- **奖励库房**：独立小房间（墙+门），内部生成 §3 奖励堆；
- **守卫哨位**：沙袋/掩体 + 可选炮塔，数量与位置按威胁预算（§2.2 工事部分）；
- **照明/杂项**：火把或落地灯点缀，提升据点可读性；
- **Boss 巢穴**：同一 worker + 更大型布局参数 + 中央 Boss 巢位（开阔区，Boss 初始休眠/巡逻由 lord 机制决定）。

### 4.2 布局参数全部 XML 化

布局参数写在各 SitePartDef 的 `DungeonLayoutExtension`（DefModExtension）里：

| 参数 | 说明 |
|---|---|
| `wallDef` / `wallStuffDef` | 墙体与材质（默认原版 `Wall` + 石材） |
| `doorDef` | 门（默认原版 `Door`） |
| `coverDefs` | 掩体列表（默认 `Sandbags`，可多项加权） |
| `turretDefs` | 炮塔白名单（兜底/人工追加用，默认空；优先级低于 §4.4 派系自适应扫描） |
| `lightDefs` | 照明列表（默认 `TorchLamp`） |
| `wallRadiusRange` / `vaultSizeRange` / `postCountRange` | 布局尺寸区间 |

所有 def 引用惰性解析、缺失静默跳过（该条目不入生成，不报错）。默认清单**只用原版 + MMT def，不预置任何第三方 mod 引用**；其它 mod 可 XPath 往 `coverDefs`/`turretDefs`/`lightDefs` 追加自己的建筑。宿主为 mod 派系时，墙体材质与炮塔由 §4.4 派系自适应机制优先推导，本表仅兜底。

### 4.3 派系与敌意

防御建筑（炮塔/门）生成时 `SetFaction` 为据点宿主派系，敌意与目标选取全走原版 lord/攻击机制；墙体/沙袋中立无阵营（沿用现有沙袋模式）。

### 4.4 派系自适应材料与炮塔（mod 派系宿主）

当宿主派系来自其它 mod 时，据点建筑的画风应跟着派系走，且全程零 mod 感知代码：

**墙体/掩体材质：从守卫装备采样推导**

守卫生成时（§2.2 小队部分）顺手统计其武器/服装的 StuffDef 出现频次，得票最高的 stuff 用作外墙与掩体材质。mod 派系的小人装备 mod 材料制品，据点墙自然用 mod 材料砌——代码只统计生成实例的 StuffDef，不读任何 mod 标识。采不到 stuff（机械族等无 stuff 装备的派系）回退 XML `wallStuffDef` 默认材质。

**炮塔：全库扫描 + 同包加权 + 预算过滤**

`FactionDef` 不携带炮塔清单，改为运行时推导：

1. 扫描 `DefDatabase<ThingDef>`，筛自动开火炮塔（`building.turretGunDef != null`）：排除泡沫炮塔（`Building_TurretFoam`/`Turret_FoamTurret`）、`TurretGunUtility.NeedsShells` 迫击炮，以及含任意子类的 `CompMannable`/`CompInitiatable`/`CompCanBeDormant`/`CompInteractable` comp（用 `IsAssignableFrom` 扫 `compClass`，排除火箭巢 `CompInteractableRocketswarmLauncher`）；科技过滤取有效 `techLevel`（`def.techLevel == Undefined` 时回退 `turretGunDef.techLevel`）≤ 宿主派系 `techLevel`（任一为 Undefined 不卡）；
2. **同包优先加权**：`ThingDef.modContentPack == factionDef.modContentPack` 者权重 ×3（同 mod 派系与同 mod 炮塔大概率同一美术体系）；
3. 按真实市价造价 `max(10, BaseMarketValue)` ≤ 当前剩余工事市价预算（`fortBudget × 10`）过滤后加权随机选取。候选池与 XML `turretDefs` 白名单两条分支统一执行安全、科技与造价过滤；蓝图/AUR 盖章仅给 `turretGunDef != null` 且无 `CompMannable`（含子类）的自动炮塔挂宿主派系，避免迫击炮等操炮建筑影响清剿判定。

扫描结果静态缓存一次（Def 库运行期不变），无每据点重复扫描开销。

**守卫**：已由 PawnGroupMaker 保证 mod 派系出 mod 单位，无需任何附加逻辑。

**回退与优先级**（全程静默）：

```
炮塔：扫描+预算过滤命中 → XML turretDefs 白名单 → 沙袋纯人力哨位
材质：守卫采样命中 → XML wallStuffDef 默认石材
```

XML `turretDefs`/`wallStuffDef` 从"唯一来源"降级为**兜底与人工修正口**：玩家/整合包作者可对个别不平衡的 mod 炮塔用黑名单（复用 `dungeonFactionBlacklist` 同风格的 defName 列表，新增 `dungeonTurretBlacklist`，默认空）排除，或往白名单追加。总体原则：**派系自适应优先，XML 清单兜底**。

### 4.5 性能

全部生成逻辑只在据点地图 `PostMapGenerate` 瞬间执行一次；无 Comp、无 per-tick 扫描，符合 rpg 文档 §5 性能规则。

### 4.6 玩家蓝图布局（已实现）

玩家可自建据点布局替代程序化生成：

- **捕捉**：建筑师菜单「副本蓝图」分类（`MMT_Cat_DungeonBlueprint`，`specialDesignatorClasses` 零补丁挂载）→「保存为副本蓝图」框选矩形 → 捕捉矩形内全部已建成建筑（排除 Frame/未建成蓝图，单边上限 40 格，多格建筑只记 Position 一次），记录 defName/材质/朝向/相对偏移（选区左下角为原点）→ 命名弹窗保存（重名确认覆盖）。
- **存储**：跨存档全局，存 `MMTSettings.dungeonBlueprints`（Scribe Deep 序列化）；恢复默认设置不清除。
- **副本类型开关**：每张蓝图带 `enabledSiteParts`（SitePartDef defName 列表）——**只有勾选的据点类型才能随机选用该蓝图**；另带 `enabledTiers` 档位开关（I/II/III，默认全档），生成时按"类型 + 档位"双重过滤（`PickFor(sitePart, tier)`），旧存档蓝图自动补全档。管理在 Mod 设置【副本蓝图】（缩略图 + 类型开关 + 档位开关 + 删除）。缩略图按条目类别着色逐格绘制（炮塔红/门黄/满格墙灰/用电橙/其它蓝灰），运行时生成并缓存。
- **生成接入**：`SitePartWorker_MMT_Dungeon.PostMapGenerate` 先查 `DungeonBlueprintStore.PickFor(sitePart, tier)`（该类型该档启用蓝图随机抽一；无可用 → 程序化布局兜底，完全静默）。蓝图路径：外接矩形定中心 → 逐条 `TrySpawnBuilding`（炮塔挂宿主派系、其余中立、材质缺失用 GenStuff 默认）→ 奖励散布据点内部空格（无独立库房）→ 哨位取炮塔/门格。守卫（PawnGroupMaker 动态生成）/lord/Boss/威胁公式/分档奖励全部不变；蓝图含需电建筑仍走 `GenStep_Power`。
- 蓝图中的炮塔不过 `dungeonTurretBlacklist`（玩家显式设计），也不计工事预算。

### 4.7 Boss 池化选取（v2，已实现）

Boss 不再绑定单一 MMT 独占单位，改为从**原版 + Mod 全库 Boss 池按财富预算选取**，预算允许时一处巢穴可出**多个 Boss**：

- **候选池**（`BossPool.cs`）：XML 白名单（各 SitePartDef `DungeonLayoutExtension.bossPawnKindDefNames`，惰性解析、缺失静默跳过，其它 mod 可 XPath 追加；普通副本与圣所仅登记已实装项如 `MMT_BossFireElementalLord`，未实装的 `MMT_BossAncientGuardian` 已清理；白名单只卡 `isFighter`/`minCombatPower`/硬黑名单，豁免自动扫池排除项）∪ 高 CP 宽放自动扫描（`isFighter` 且 CP ≥ `AutoScanMinCombatPower=40`，不要求 `isBoss` 以兼容第三方 Boss；经 `IsExcludedFromAutoScan` 排除异常黑名单、Dryad、MO_/Summons_ 召唤前缀与非 MMT `neverIncludeInQuests`、MMT 特战裸兵与限时火元素、超高 `weaponMoney`/`apparelMoney` NPC），均受 `minCombatPower` 与预算约束。
- **预算**：`bossBudget` 由 `ComputeBudgetSplit` 计算（`max(T×clamp(frac×(0.5+0.5×bbf),0,0.6), bossMinBudget)` 后再封顶 `0.6×T`），与 Boss 锚点共享同一份预算，不是守卫之外的额外叠加。`bossBudgetFraction > 0` 即视为有 Boss 巢位（库房偏移、中央留开阔巢区）。预算扣费成本统一为 `BossPool.EffectiveBossCost(kind) = max(CP, 核心HP×0.5)`（避免高血量低 CP 怪计价失真）。
- **选取**（`BossPool.PickBosses`）：先 `SpawnAnchorBosses`（显式锚点优先，传 `indoorCells` 使 AUR 锚点 Boss 只落室内，逐只校验 `EffectiveBossCost ≤ bossBudgetLeft` 并扣减）再 `TrySpawnBoss` 随机池；随机池调 `PickBosses(remainingBossBudget, bossCountRange, whitelist, MinCombatPowerForTier(snapshotTier), excludeKinds: spawnedKinds)`，数量上限 `bossCountRange`（巢穴 1~3）。槽位生成失败最多重抽 3 次：每次以 `remainingBudget = max(0, bossBudgetLeftTotal - spentBossCost)` 重抽，`excludeKinds` 累计排除 `kinds[i]`、本槽失败过的 alt kind 与 `spawnedKinds`（已成功 Boss 种类）。`PickBosses` 首轮无预算内候选时保底返回 1 只 cheapest；`TrySpawnBoss` 在巢穴尚无 Boss 生成时允许这只保底 Boss 落图，一旦已有 Boss 在场则所有后续槽位/重抽严格 `EffectiveBossCost ≤ remainingBudget`。
- **派系**（副本内 `SitePartWorker_MMT_Dungeon.ResolveDungeonBossFaction` + `BossPool.ResolveBossFaction`）：**尽量与宿主同派系**（类人 Boss 仅在宿主为 `humanlikeFaction` 且背景类别非空时挂宿主；非人类 Boss 优先直接挂宿主派系入守卫 lord）；**不同派系时必须保证互不敌对**——候选（BossPool 自然派系→同 def 世界其它派系实例→MMT_Monster 魔物派系→全库兼容派系）逐一过滤：对玩家敌对、无背景/非人类派系红字风险、与宿主派系及本据点已入场派系（守卫锚点/其它 Boss）全部互不敌对（判敌走 `RelationWith(other, true)` 安全双向检查，避免缺关系条目触发原版 `Log.Error`）。Boss 与宿主同派系入守卫 lord，不同但互不敌对挂共享守巢 lord（`LordJob_SitePawns`）；类人 Boss 抽中无兼容派系时最多重抽 3 次其它 Boss 种类补位。非副本调用方 `BossPool.ResolveBossFaction` 同样保证类人只进兼容 `humanlikeFaction`（背景类别非空），魔物派系标记仅对非人类生效（避免人类进非 humanlike 派系报红字）。
- **后继新增 Boss**：定义并实装 PawnKindDef 后把 defName 登记进巢穴白名单（或挂 `DefModExtension_MMTBossPoolExtension` 走自动扫描）即入池按预算参选，代码零改动——新 Boss 一律走本池化设计，不再单写挂载逻辑；未实装占位 defName 不入白名单。


---

## 5. 设置与校验

### 5.1 设置（并入 `MMTSettings.cs`，与 rpg 文档 §4 同表）

| 设置项 | 字段 | 默认 | 说明 |
|---|---|---|---|
| 副本派系黑名单 | dungeonFactionBlacklist | "" | defName 逗号分隔（rpg 文档已有） |
| 副本炮塔黑名单 | dungeonTurretBlacklist | "" | defName 逗号分隔，排除个别不平衡的 mod 炮塔（§4.4） |
| 档位成本倍率 | dungeonTierCostFactor | 1.0 | 0.5–3，整体缩放五档声纳模块/扫描天数成本 |

其余开关（`rpgQuestsEnabled`、`bossEncountersEnabled`、`ExplorationSitesEnabled`）沿用既有定义，不重复新增。

### 5.2 校验（`tools/validate/rpg_quests.py` 追加）

- 五档成本表字段完整（模块数 > 0、天数递增、minTierIndex 段位门控递增）；
- 奖励池条目 defName 有效、`minTier` ∈ {1,2,3}；
- `DungeonLayoutExtension` 引用的建筑 defName 在原版 + MMT 白名单内；
- 黑名单设置读取正确（rpg 文档 §3.4 已有）。

### 5.3 贴图

沿用 rpg 文档 §3.4：3 个据点世界图图标（`World/WorldObjects/Sites/MMT_Site*` 现有目录模式）+ Boss 贴图（无合适复用项再 AI 生成，先按 `.claude/skills/rw-texture-design/SKILL.md` 写贴图元素描述）。布局建筑全部复用原版/MMT 现有贴图，无新增需求。

---

## 6. 待定项（实现时回填）

- ~~是否在 `mmt-rpg-design.md` §3 头部加一行指向本文档~~（v1 回填：不加，保持默认）；
- ~~奖励池条目若数量区间/权重表达不足，升级为 ThingSetMakerDef~~（v1 回填：已加 `maxTier` 字段，
  各档构成按"叠加语义 + maxTier 封顶"表达（如装备箱 1@全档 + 0~1@II + 1@III → I×1 / II 1~2 / III×2），
  暂不升级 ThingSetMakerDef）；
- 奖励价值系数（§3.3，初始 ×1.2）与工事预算拆分（§2.2，初始 70%/30%）经游戏内实测后回填调整值
  （v1 实现定稿：70%/30% 写入 `DungeonSiteGen.GuardBudgetFraction/FortBudgetFraction` 作为非 Boss 份额内部相对比例；
  2026-12-28 起站点 T 统一上限 `MaxSiteThreatPoints=20000`（BaseThreatPoints 最高 20000 乘类型系数后再钳），
  Boss 名义份额上限 60%，守卫+工事+Boss ≤ T，蓝图路径 fortBudget 并入守卫；
  奖励价值 ×1.2 未做代码强制校验，待游戏内实测）；
- ~~Boss 巢位形态（开阔区 vs 半掩体）~~（v1 回填：开阔巢位——有 Boss 时库房偏移、中央留空；
  v2 回填：Boss 本体改 §4.7 池化选取，不再依赖单一自建 Boss；远古守卫者作为后续白名单登记项保留）。

## 7. v1 实现回填（实现期决策记录）

- **档位传递**：扫描档位写入 `SitePartParams.randomValue`（vanilla 未使用字段，存档安全），
  worker 读取时非法值按 I 档处理（旧存档据点无档位信息，不会误发高档奖励）；
- **据点池权重**（实现期选定，可调）：稀有资源点 28 / 轨道遗迹 22 / 机械据点 12 / 试炼场 22 / 职业圣殿 16 / Boss 巢穴 4（低概率 ≈3.8%，受 bossEncountersEnabled 门控）；
- **品质地板映射**（"精良~稀有"等 RPG 语 → 原版品质档）：I Good~Excellent / II Excellent~Masterwork / III Masterwork~Legendary，
  与 lootTier 1/2/3 一起写在扫描仪 comp 的 `scanTiers` XML 里；
- **炮塔供电**：布局完成后调用原版 `GenStep_Power`（与原版任务据点同机制，自动接发电机+电池+电缆）；
- **守卫 lord**：`LordJob_SitePawns`（原版任务据点守卫 lord：驻守 + 受击/超时后转反攻）；
- **历练书**：服用式使用品（右键"研读"，`IngestionOutcomeDoer_GiveProgressXp`，+800 XP）；
- **凭证碎片配方**：`MMT_CraftClassToken`（3 碎片 → 1 凭证）挂装备强化台（MMT_WeaponEnhanceBench）；
- **贴图**：3 个据点世界图标 + 历练书/凭证碎片物品图标已生成（PIL 代码绘制）；
  Boss 用池内原版/Mod 单位原生贴图，无新增需求（后续自建 Boss 再按 `.claude/skills/rw-texture-design/SKILL.md` 写贴图元素描述）；
- **校验**：`tools/validate/rpg_quests.py`（档位表/据点池/奖励池/布局白名单/Boss 池化字段/配方/设置接线）；
- **Boss 池化**（v2）：Boss 生成由"单 defName 挂载点"改为 §4.7 池化选取
  （`bossBudgetFraction`/`bossCountRange`/`bossPawnKindDefNames` 三字段替换旧 `bossPawnKindDefName`）；
- **Boss 召唤器**（dev 测试工具）：`MMT_BossSummoner`（`MMT_Buildings_Dungeon.xml`），
  仅 Dev 模式在建造菜单可见（`Designator_Build.Visible` postfix 强制隐藏）；
  gizmo 菜单候选复用 Boss 池（§4.7：XML 白名单 ∪ 全库自动扫描，原版与 Mod Boss 通吃，
  菜单标注战力与来源包，候选缓存只扫一次），目标选格生成；
  派系走 BossPool.ResolveBossFaction（带魔物派系标记的 MMT 自产 Boss → MMT_Monster 魔物派系，
  类人走副本宿主派系 + `LordJob_AssaultColony` 立即进攻，
  机械/虫/异常实体挂各自派系，动物无派系强制永久狂暴兜底）；
  DEV 操控放技能：Debug「MMT Boss → 操控放技能（选中有技能的单位）」（`DevBossControl`，
  BossSummoner.cs）列出目标全部技能（含剩余冷却）→ 原版瞄准 → `QueueCastingJob` 排入施法 job，
  无目标技能直接激活，Boss/召唤物/任意带技能单位通用；
  白名单登记已实装 Boss（如 `MMT_BossFireElementalLord`，旧预留的 `MMT_BossAncientGuardian` 已清理）。

## 城市废墟（Ancient urban ruins 可选软联动）

- **软依赖边界**：`Ancient urban ruins`（packageId `XMB.AncientUrbanrUins.MO`，程序集/命名空间 `AncientMarket_Libraray`）只在 `About.xml` 声明 `loadAfter`，不进 `modDependencies`，不编译期引用其 DLL，不打任何 AUR Harmony 补丁、不改 AUR 文件。AUR 自身的 Site、任务、`PocketMap` 跨层、市场/装备链与 `AM_ModSetting` 全部原样保留。
- **桥与图纸转换**：`Quests/DungeonUrbanRuinsBridge.cs` 运行时通过反射取 `DefDatabase<CustomMapDataDef>` 全部 42 张静态布局，转换为内存扩展蓝图 `DungeonBlueprint`（`layoutSource = "aur"`，`terrainGroups`/`roofGroups`/`entries` 带材质/耐久/数量/生长度/储电/品质/颜色 def），进程内惰性缓存一次、不批量写进 `MMTSettings`。
- **只使用地图（增强盖章 `StampUrbanRuinsBlueprint`）**：
  - 在铺地形与生成建筑前清理布局矩形内的旧屋顶、污垢、植物、可采矿体与无派系岩体建筑（带 Faction 的建筑如机械集群回退不误伤）；
  - 铺设 AUR 地形组与屋顶组（`RoofRockThick` 映射为 `RoofConstructed` 防坍塌），不铺全图 `fogged` 迷雾；
  - 剥离跨层入口/出口（`MapPortal`/`PocketMapExit` 子类）与物料电梯（`urbanRuinsExcludedClassNames`），`MapPortal` 原位可放 AUR 纯装饰封死楼梯 `AM_BlockedStairs`；
  - **不生成 AUR 原生箱子**（`AncientMarket_Libraray.Lootbox` 继承链全部识别，含纸箱/贩卖机/打捞箱），其格位收拢到**室内（有屋顶、可站立、无建筑）**落点并用室内格池补足去重后投 MMT 分档奖励与装备箱（奖励抽取后从池中移除防叠格）；
  - 忽略 AUR `ThingData.faction` 与 `pawns`：仅自动炮塔（`turretGunDef != null` 且无 `CompMannable` 子类）挂 MMT 宿主派系，其余建筑中立；**守卫/Boss 只落室内**（哨位取间距 ≥4 格的室内格池、Lord 驻守中心校正到最近室内格，`SpawnGuards`/`SpawnOneBoss`/`SpawnAnchorBosses` 在有室内格池时只投有屋顶格）；**不再触发原版 `GenStep_Power`**（防止在废墟外泥地另盖独立发电小屋且接不到房内炮塔）；AUR 使用拆分后的 `bossBudget`（`bossBudgetFraction` 经 `bossBudgetFactor` 与 0.6 上限缩放，并与 Boss 锚点共享）。守卫派系 `DungeonSiteGen.PickHostFaction` 为**全敌对敌人派系 Roll**（含人类/机械/虫族/魔物/其它 mod 怪物派系，不按原版袭击曲线偏向，带 `CanGenerateFrom` 预算预检与宽松回退、60% 概率沿用上次的同派系、支持黑名单），`GenerateGuards` 仅收普通战斗 `Combat`/`Settlement` maker、预算严格在 `[points, 1.15×points]`（无 500 下限），PawnGroupMaker 产空时回退按 `options` 以 CP 严格记账直接生成对应 `PawnKindDef`（过滤 `FactionSupportsKind` 防类人进非类人派系）以兼容 mod 自定义敌人；守卫锚点/随机 Boss/Boss 锚点共享 `usedFactions` 列表，任何额外派系加入前必须验证与宿主及已入场派系互不敌对且对玩家敌对（锚点显式指定派系若与宿主敌对则回退宿主同派系）。lord/词缀/清剿判定/30 天过期沿用 `SitePartWorker_MMT_Dungeon` 原链路。另：`MMT_Monster` 派系在 `MMTMonsterFaction.Get` 中幂等校正为对玩家 Hostile、对其它 NPC 派系 Neutral（原版 `permanentEnemy` 实为对所有派系 -100 好感，XML 注释的旧描述不准确，现已以代码关系修正保证不与守卫互殴）。
- **副本类型与地图替换**：
  - 新增 `MMT_SitePart_UrbanRuins`（城市废墟，`minMapSize (200,1,200)`，复用现有 `MMT_SiteOrbitalRuin` 世界图标）；
  - `MMT_SitePart_TrainingGround` / `MMT_SitePart_ClassShrine` / `MMT_SitePart_BossLair` 与新类型默认开启 `useUrbanRuinsMap`，AUR 布局与玩家勾选启用的普通蓝图同池抽取；抽到普通玩家蓝图走原 `StampBlueprint`，池空回退原程序化布局；
  - 世界 Boss 场地、公会狩猎场、三类 Stockpile 资源堆、多层迷宫不改地图；固定任务链「远古军械库」直建的试炼场/巢穴因地图替换开启默认使用城市图，任务阶段/奖励逻辑不变。

### 地图生命周期与防重复刷取（2026-12-28）

- 副本 XML（`MMT_WorldObjects_RpgDungeons.xml` 全部 SitePartDef）与圣所（`build_mmt_collectibles.py` 生成的 `MMT_WorldObjects_RelicHunt.xml`）均设置 `disallowsAutomaticDetectionTimerStart=true`：关闭原版 `TimedDetectionRaids`（原默认约 4 天后首次、之后每 18~24h 刷 `DefaultThreatPointsNow×1.5` 袭击），30 天 `TimeoutComp` 过期清理不受此字段影响。
- `DungeonMapLifetimePatch.cs` 对 `Site.ShouldRemoveMapNow` 写 Postfix：当原版返回 `__result=true` 且 `alsoRemoveWorldObject=false`、且 Site 含 `SitePartWorker_MMT_Dungeon`（或 `DungeonLayoutExtension`）part 时，改为 `__result=false` 保留地图，杜绝玩家离场重进时地图被 `DeinitAndRemoveMap` 后重进重刷一份守卫/Boss/奖励。Site 30 天到期 `Destroy()` 时仍由 `MapParent.PostRemove` 正常回收地图，不会永久泄漏。
- 跨地图兜底 `GameComponent_DungeonSpawnState`（随 Game 存档序列化 `spawnedSiteIds`）：`SitePartWorker_MMT_Dungeon.PostMapGenerate` 在判空 Site 后先调 `TryMarkGenerated(site)`，同一 `site.ID` 已生成过直接 return，即便外部逻辑强制重建地图也不会重发守卫/Boss/奖励。
- 星盘秘库（`ArchiteEffectRunner.ExecuteOpenStarVault`）调 `GenerateDungeonSite` 的 `homeMap` 优先取 `Find.AnyPlayerHomeMap ?? user.Map`，使财富/EDL 与选址圆心按主基地而非商队临时图结算；同 `homeMap` 口径也适用于其它经主基地建点的入口。
- **任务系统刷出**：`MMT_Buildings_Exploration.xml` `sitePool` 新增 `MMT_SitePart_UrbanRuins`（weight 20、threatFactor 1.3、`factionGuards=true`、`requiredModPackageId=XMB.AncientUrbanrUins.MO`）。`ScanSiteEntry.requiredModPackageId` 非空时，`EntryAvailable` 要求该 Mod 激活、`MMTSettings.urbanRuinsBridgeEnabled=true` 且 `DungeonUrbanRuinsBridge.IsAurActive`。深空扫描与公会委托直建新副本（`GenerateRandomSite` → `PickRandomSiteEntry`）共用同一池自动刷出；公会委托挂载既有未清剿据点（`MMT_SitePart_` 前缀过滤）与清剿完成判定自动兼容。
- **设置与蓝图互操作**（`MMTSettings` 均入 `ExposeData`）：
  - `urbanRuinsBridgeEnabled`（总开关，默认开）、`urbanRuinsReplaceExistingDungeons`（替换其它三类副本地图，默认开）、`urbanRuinsDisabledLayouts`（单图禁用 defName 列表）、`dungeonBlueprintMaxEdge`（手动框选蓝图边长上限，默认 40、范围 20~200，可调大以保存带 MMT 锚点的整片街区）；
  - 设置面板【城市废墟布局库】分页（每页 10 张）提供单图开关与「导出为可编辑蓝图」（`DungeonBlueprintStore.ExportFromLayout` 深拷贝地形/屋顶/属性条目，落盘进玩家蓝图列表并默认勾选城市废墟类型）；`PickFor(sitePart, tier, mapSize)` 现场合并候选不走缓存，开关立即生效；大图缩略图自动降像素倍率并铺地形底色。
- **校验**：`tools/validate/urban_ruins_bridge.py`（并同步 `dungeon_blueprint.py` PickFor 三参 token 与 `rpg_quests.py` 的 `DUNGEON_PARTS`）。
