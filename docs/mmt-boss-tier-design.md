# MMT 分级 Boss 难度设计（F~SSS 机制分层模型）

> 手工维护设计文档（非生成物）。2026-12-03 初稿。
> **状态：设计定稿、未实施**（仅文档，代码/XML 未动；实施时按 §6 落地清单执行，
> 并同步更新 `mmt-progression-difficulty-design.md` §5 与 `mmt-boss-framework.md` §7 口径）。
> 定位：把 Boss 难度从"只有数值缩放一个维度"扩展为"数值 + 机制复杂度"双维度梯度，
> 让 F~SSS 每个段位的 Boss 战都有清晰的区分度。

## 1. 背景与现状断层诊断

位阶表 `MMT_ProgressionTiers.xml` 已覆盖 F~SSS 九段（tierIndex 0~8），委托/副本/Boss 三系统统一查表。
但 Boss 难度体系存在三条断层：

1. **缩放档 A 段起步**：`MMT_BossRank` Hediff 只有 severity 5~9 五档
   （A/S/SS/SSS/世界Boss，`1.7/Defs/HediffDefs/MMT_Hediffs_BossRank.xml`），
   `EliteAffixUtil.ApplyBossRank`（`Source/MyModeTest/Quests/EliteAffix.cs`）对 tierIndex<5 不挂缩放——
   F~B 段 Boss 无任何个体加成，也不上血条 HUD（追踪键就是这个 hediff）。
2. **Boss 池门槛卡死低段**：`BossPool.AutoScanMinCombatPower = 150`（`Source/MyModeTest/Quests/BossPool.cs`），
   而 F~B 段 `combatPowerRange` 是 0~155——低段副本的 Boss 预算
   （`threatPoints × bossBudgetFraction × bossBudgetFactor`，`Dungeon.cs` `TrySpawnBoss`）
   在 E/D 段只有几十到一百出头，抽不出任何 ≥150 战力的 Boss，`bossBudgetFactor` 0.3/0.6 形同虚设。
3. **词缀 A 段起步**：位阶表 `affixChance` F~B 全 0，词缀 def 的 `minTierIndex` 全部 ≥5
   （`1.7/Defs/Misc/MMT_EliteAffixes.xml`）——低段 Boss 无任何机制差异。

另外：阶段化 Comp（`HediffCompProperties_BossPhase`，`WorldBoss.cs`）目前为世界 Boss 专用，
普通段位 Boss 没有阶段机制；S~SSS 段之间也只有数值差。

## 2. 设计目标与原则

- **双维度梯度**：数值强度（缩放档）与机制复杂度（词缀数/技能数/阶段化/召唤波）同步随段位提升；
- **数值全走 XML，C# 只留机制**（仓库约定）：新增梯度参数全部落位阶表与词缀 def；
- **复用现成积木**，不发明新机制：BossRank 缩放 hediff、精英词缀五型、hediff 授予 abilities、
  BossPhase 阶段 Comp、SkillFX 技能桶、血条 HUD、魔物派系——全部为已落地验证的部件；
- **世界 Boss 保持顶点不动**：本设计只铺 F~SSS 普通段位，世界 Boss（severity 9）作为终局参照保留现状。

## 3. F~SSS 难度梯度总表

| 段 | tierIndex | 定位 | 缩放档（血量/伤害/护甲/移速） | 词缀 | 技能数 | 阶段化 | 渲染放大 | 血条色 |
|---|---|---|---|---|---|---|---|---|
| F | 0 | 教学·头领怪 | 白板档（×1.0，纯标记+血条） | 无 | 0 | 无 | ×1.0 | 灰 |
| E | 1 | 教学·头领怪 | 白板档 | 无 | 0 | 无 | ×1.0 | 灰 |
| D | 2 | 入门·精英头目 | 轻缩放 ×1.1 / ×1.0 / +2% / ×1.0 | 15%×1 | 0 | 无 | ×1.0 | 绿 |
| C | 3 | 入门·精英头目 | 轻缩放 ×1.1 / ×1.05 / +2% / ×1.0 | 30%×1 | 1 | 无 | ×1.05 | 绿 |
| B | 4 | 中坚·精英 Boss | ×1.2 / ×1.1 / +5% / ×1.0 | 50%×1 | 1 | 无 | ×1.1 | 蓝 |
| A | 5 | 中坚·精英 Boss | ×1.2 / ×1.1 / +5% / ×1.0（现状） | 30%×1（现状） | 1 | 无 | ×1.15 | 金 |
| S | 6 | 高阶·霸主 | ×1.5 / ×1.2 / +10% / ×1.05（现状） | 50%×1~2（现状） | 2 | HP<30% 狂暴 | ×1.2 | 橙 |
| SS | 7 | 高阶·霸主 | ×2.0 / ×1.35 / +15% / ×1.1（现状） | 75%×2（现状） | 2 | HP<60% 召唤波 + HP<30% 狂暴 | ×1.35 | 红 |
| SSS | 8 | 巅峰·灾厄 | ×2.8 / ×1.5 / +20% / ×1.15（现状） | 100%×2~3（现状） | 3 | 完整 P1/P2/P3 | ×1.5 | 紫 |
| 世界Boss | 9 | 终局 | ×5.0 / ×1.8 / +25% / ×1.2（现状，不动） | 固定 3 条 | 阶段技能组 | P1/P2/P3 + 召唤波（现状） | ×1.5（现状） | 彩虹 |

梯度读法：F~E 段 Boss 是"有血条的大怪"（教学仪式感），D~C 开始有词缀与技能，B~A 进入完整的
"缩放+词缀+技能"三件套，S 段引入阶段触发（狂暴），SS 加召唤波，SSS 用满阶段化——
玩家每跨一段都能感到"打法变了"，而不只是"血更厚了"。

说明：
- 「技能数」指生成时按段位从 Boss 自身 abilities 截取授予的数量（§5.3），低段抽到无技能的怪时静默回退纯数值；
- 血量缩放换算为承伤系数（原版无最大生命属性，同现档口径）：×1.1≈0.91、×1.2≈0.83、×1.5≈0.67、×2≈0.5、×2.8≈0.36；
- 词缀概率/条数走位阶表 `affixChance`/`affixCountRange`（§5.5），A~SSS 维持现值不动。

## 4. 位阶表扩字段（机制复杂度入表）

`MMT_ProgressionTierDef`（`Source/MyModeTest/Progression/ProgressionProfile.cs`）新增四个字段，
`1.7/Defs/Misc/MMT_ProgressionTiers.xml` 九段逐段填值（C# 回退表 `FallbackTiers` 同步补默认值）：

| 字段 | 类型 | 含义 | F | E | D | C | B | A | S | SS | SSS |
|---|---|---|---|---|---|---|---|---|---|---|---|
| `bossSkillCount` | int | 生成时授予 Boss 的技能数上限 | 0 | 0 | 0 | 1 | 1 | 1 | 2 | 2 | 3 |
| `bossPhaseEnabled` | bool | 是否挂阶段化 Comp | - | - | - | - | - | - | √ | √ | √ |
| `bossSummonWave` | bool | 阶段化是否含 HP<60% 召唤波 | - | - | - | - | - | - | × | √ | √ |
| `bossRenderScale` | float | 渲染放大系数（drawSize 倍率） | 1.0 | 1.0 | 1.0 | 1.05 | 1.1 | 1.15 | 1.2 | 1.35 | 1.5 |

同时按 §5.5 词缀下放调整既有字段：`affixChance` 改 D 0.15 / C 0.3 / B 0.5，
`affixCountRange` D~B 为 1~1（A~SSS 现值不动）；F/E 维持 0。

## 5. 五项机制详细设计

### 5.1 BossRank Hediff 补 severity 0~4 档（`MMT_Hediffs_BossRank.xml`）

在现 5~9 档之前插入五个低段档，**severity = tierIndex 的映射不变**（现档与新档共用一条 hediff，
`ApplyBossRank` 去掉 `tierIndex >= 5` 的门槛即可；世界 Boss severity 9 不受影响）：

| severity | 段 | 承伤 | 伤害 | 护甲(钝/利) | 移速 | 备注 |
|---|---|---|---|---|---|---|
| 0 | F | 1.0 | 1.0 | — | 1.0 | 白板档：纯标记，触发血条 HUD 与词缀掉落口径 |
| 1 | E | 1.0 | 1.0 | — | 1.0 | 白板档 |
| 2 | D | 0.91 | 1.0 | +2% | 1.0 | 轻缩放 |
| 3 | C | 0.91 | 1.05 | +2% | 1.0 | 轻缩放 |
| 4 | B | 0.83 | 1.1 | +5% | 1.0 | 与现 A 档同值（B~A 数值同档，差异在机制层） |
| 5~9 | A~世界Boss | 现值不动 | | | | |

低段档的意义不只是数值：挂上 hediff 即被血条 HUD 追踪（现追踪键不变）、
`BossRankOf` 返回 ≥0 参与词缀掉落 tier 判定、击杀 XP 走 Boss 口径——低段"头领怪"获得完整 Boss 待遇。

### 5.2 阶段化 Comp 通用化（S/SS/SSS 段）

把世界 Boss 的 `HediffCompProperties_BossPhase`（`WorldBoss.cs`）推广为按段位参数化的通用 Boss 阶段机制：

- **新 HediffDef `MMT_BossPhase`**（独立于 `MMT_WorldBoss`，世界 Boss 不动），
  hediffClass 复用/扩展 `Hediff_MMTWorldBoss` 的 CurrentPhase 字段供血条 HUD 显示阶段徽记；
- Comp 参数化三档：
  - **S 段**：单触发——HP<30% 激活狂暴词缀（`berserkAffixDefName`，现成机制）；
  - **SS 段**：双触发——HP<60% 召唤一波小怪（`summonWaveKindDefName`/`summonWaveCount`，
    召唤物从 Boss 自身同族或预设低阶 kind 取，派系随 Boss），HP<30% 狂暴；
  - **SSS 段**：完整 P1/P2/P3——P1 授予 `bossSkillCount` 内技能，P2（HP<60%）追加技能 + 召唤波，
    P3（HP<30%）狂暴（与世界 Boss 同构，参数从位阶表/词条化 XML 读）；
- 技能授予走 hediff `GainAbility`（现成机制，ThinkTree 不变）；
- 兼容口径：`MMT_WorldBoss` hediff 与其 Comp 原样保留；血条 HUD 的阶段徽记读取改为
  "任意带 CurrentPhase 字段的阶段 hediff"，世界 Boss 显示不变。

### 5.3 技能截取授予（`bossSkillCount`）

副本/委托/Boss 召唤器生成 Boss 后，按位阶表 `bossSkillCount`：

1. 读 Boss pawn 自身 `abilities` 已满则跳过；
2. 从该 PawnKindDef 的 `abilities` 列表（1.7 原生授予表）截取前 N 个未授予者 `GainAbility`；
3. 该 kind 无 abilities（全库扫描来的普通怪大多没有）时静默跳过——低段"白板怪"合法存在，
   机制差异由词缀与阶段化补足；
4. AI 施放走现成 ThinkTree `JobGiver_AIAbilityFight` 链路（自产 Boss）；
   扫描来的怪若 ThinkTree 无施法节点，技能授予无害（不报错、只是不放），不为其改思维树。

### 5.4 Boss 池分档（门槛按段动态化）

`BossPool.AutoScan(minCombatPower)` 已有参数通道但缓存下限锁死 150：

- 扫描缓存门槛降为 **40**（F 段 combatPowerRange 上限），`AutoScan(min)` 保持"缓存一次、高门槛过滤"结构；
- `PickBosses` 增加 `minCombatPower` 参数，调用方传位阶表 `combatPowerRange.min` 的档位化值
  （F~D 段 40 / B~A 段 110 / S+ 段 150 现状），低段即可抽到低战力"头领怪"；
- 委托 Boss 讨伐（`GuildQuest.cs`，预算 = `combatPowerRange.max × bossBudgetFactor`）与副本
  （`Dungeon.cs` `TrySpawnBoss`）同一参数通道；
- 血条 HUD 回退识别门槛（`BossHud.IsBoss` 的 150）同步改为读段位档位值，避免低段怪误上血条——
  低段 Boss 已由 BossRank hediff 追踪，回退识别维持高门槛即可，**此项可不改**（保守：不动）。

### 5.5 词缀梯度下放（D 段起）

位阶表 `affixChance`：D 0.15 / C 0.3 / B 0.5（A~SSS 现值 0.3/0.5/0.75/1.0 不动），
`affixCountRange` D~B = 1~1。

词缀 def `minTierIndex` 分层（`MMT_EliteAffixes.xml`）：

| 词缀 | 现 minTierIndex | 调整后 | 理由 |
|---|---|---|---|
| 坚韧 / 迅捷 | 5 | **2（D 段起）** | 纯属性型，机制最简单，适合入门教学 |
| 狂暴 / 不屈 | 5 | **3（C 段起）** | 触发型，残血变数，入门段的"惊喜" |
| 吸血 / 荆棘 | 5 | **4（B 段起）** | 持续型，需要玩家理解应对（集火/换远程） |
| 再生 / 督战 / 庇佑 | 6 / 5 / 5 | 5~6（不动） | 光环/再生需要队伍规模支撑，留高段 |
| 唤雷者 | 6 | 6（不动） | 技能型最复杂，留高段 |

精英守卫掷点（`ApplyEliteGuard`）维持 A 段起步不动——低段只让"头目怪"带词缀，守卫保持白板，
避免低段副本整体难度膨胀。

## 6. 落地清单（实施时照此执行）

按依赖顺序：

1. `1.7/Defs/Misc/MMT_ProgressionTiers.xml`：九段补 `bossSkillCount`/`bossPhaseEnabled`/
   `bossSummonWave`/`bossRenderScale` 四字段 + `affixChance`/`affixCountRange` D~B 段调整；
2. `Source/MyModeTest/Progression/ProgressionProfile.cs`：`MMT_ProgressionTierDef` 加四字段，
   `FallbackTiers` 回退表同步补值；
3. `1.7/Defs/HediffDefs/MMT_Hediffs_BossRank.xml`：补 severity 0~4 五档（§5.1 数值表）；
4. `Source/MyModeTest/Quests/EliteAffix.cs`：`ApplyBossRank` 去掉 tierIndex≥5 门槛
   （全段位挂缩放+按表掷词缀）；
5. `Source/MyModeTest/Quests/BossPool.cs`：扫描缓存门槛 150→40，`PickBosses` 增 `minCombatPower`
   参数；`Dungeon.cs`/`GuildQuest.cs` 调用点按位阶传档；
6. 新 HediffDef `MMT_BossPhase` + Comp 通用化（§5.2），S/SS/SSS 段生成时按 `bossPhaseEnabled`/
   `bossSummonWave` 挂接；技能截取授予（§5.3）并入 `ApplyBossRank`；
7. 渲染放大：`Patch_WorldBossRenderScale`（`WorldBoss.cs`）扩展为读 `bossRenderScale` × BossRank
   severity 的通用放大（世界 Boss 特判 ×1.5 保留）；
8. 血条 HUD：`TierColor` 补 F~B 段色（灰/绿/蓝，§3 表）；阶段徽记读取通用化（§5.2）；
9. `1.7/Defs/Misc/MMT_EliteAffixes.xml`：词缀 `minTierIndex` 按 §5.5 表调整；
10. 校验扩展：`tools/validate/progression_tiers.py` 加新字段完备性 + 缩放档与位阶衔接检查；
    `tools/validate/elite_affixes.py` 加 minTierIndex 下放后的衔接检查；
11. 文档联动：`mmt-progression-difficulty-design.md` §5、`mmt-boss-framework.md` §7 更新口径，
    根 `AGENTS.md` Progression/Quests 条目同步。

## 7. 验证

- 编译：`dotnet build Source/MyModeTest/MyModeTest.csproj`；
- 校验：`python tools/validate_new.py all` 全绿（含上面两个套件的扩展断言）；
- 实机（Dev）：Boss 召唤器按殖民地段位自动结算（`BossSummoner.cs` 已按 `TierOf` 挂档）——
  逐段召唤 F / D / B / S / SSS Boss，核对：血条出现且段位色正确、词缀条数符合段位概率、
  技能数符合 `bossSkillCount`、S 段残血狂暴 / SS 段 60% 召唤波 / SSS 三段切换、渲染放大生效。

## 8. 边界与暂不做

- **世界 Boss 与世界事件不动**（`MMT_WorldBoss` hediff、Comp、站点、年度兜底全部保留现状），
  仅作为 SSS 之上的终局参照；
- **专属 Boss 谱系**（每段位手工设计 1~2 只魔物派系 Boss，火元素四件套模板）列入 backlog：
  本设计的机制框架先行，专属内容按段位逐步补（优先 F~B 低段空白）；
- 低段扫描怪无技能可授予属合法回退，不为其改 ThinkTree；
- 全袭击分级、第三方混战维持 `mmt-progression-difficulty-design.md` §7.7 的 backlog 结论，不在本文档范围。
