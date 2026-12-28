# MMT 分级 Boss 难度设计（F~SSS 机制分层模型）

> 手工维护设计文档（非生成物）。2026-12-03 初稿。
> **状态：已实施（2026-12-17）**——§6 落地清单全部执行完毕，并追加 §9 Boss 技能池（30 技能）。
> 实施偏差记录：①Boss 技能施放 AI 不走 ThinkTree（§5.3 原案），改由 `MMT_BossRank` hediff 上的
> `HediffComp_BossSkillAI` 驱动（45 tick 节流 + `ability.GetJob` 原版路径，Boss 种族杂不碰思维树）；
> ②`bossBudgetFactor` F 段 0→0.2，副本 Boss 预算 F 起步（配合 §5.4 池门槛 40 才有怪可抽）；
> ③委托狩猎（非讨伐类）首个目标挂 `ApplyBossRank` 成"头领怪"，F 段起委托/扫描即出 Boss；
> ④血条 HUD 回退识别门槛独立为 `BossPool.HudFallbackMinCombatPower=150`（§5.4 保守结论维持）。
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
| F | 0 | 教学·头领怪 | 属性白板档（×1.0，纯标记+血条，仍享 Boss 装备掷点） | 无 | 0 | 无 | ×1.0 | 灰 |
| E | 1 | 教学·头领怪 | 属性白板档（仍享 Boss 装备掷点） | 无 | 0 | 无 | ×1.0 | 灰 |
| D | 2 | 入门·精英头目 | 轻缩放 ×1.1 / ×1.0 / +2% / ×1.0 | 15%×1 | 0 | 无 | ×1.0 | 绿 |
| C | 3 | 入门·精英头目 | 轻缩放 ×1.1 / ×1.05 / +2% / ×1.0 | 30%×1 | 1 | 无 | ×1.05 | 绿 |
| B | 4 | 中坚·精英 Boss | ×1.2 / ×1.1 / +5% / ×1.0 | 50%×1 | 1 | 无 | ×1.1 | 蓝 |
| A | 5 | 中坚·精英 Boss | ×1.2 / ×1.1 / +5% / ×1.0 | 60%×1 | 1 | 无 | ×1.15 | 金 |
| S | 6 | 高阶·霸主 | ×1.5 / ×1.2 / +10% / ×1.05 | 70%×1~2 | 2 | HP<30% 狂暴 | ×1.2 | 橙 |
| SS | 7 | 高阶·霸主 | ×2.0 / ×1.35 / +15% / ×1.1 | 80%×2 | 2 | HP<60% 召唤波 + HP<30% 狂暴 | ×1.35 | 红 |
| SSS | 8 | 巅峰·灾厄 | ×2.8 / ×1.5 / +20% / ×1.15 | 100%×2~3 | 3 | 完整 P1/P2/P3 | ×1.5 | 紫 |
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
`affixCountRange` D~B 为 1~1；F/E 维持 0。（后续曲线修平：D 0.15 / C 0.3 / B 0.5 / A 0.6 / S 0.7 / SS 0.8 / SSS 1.0，消除 B→A 倒挂。）

## 5. 五项机制详细设计

### 5.1 BossRank Hediff 补 severity 0~4 档（`MMT_Hediffs_BossRank.xml`）

在现 5~9 档之前插入五个低段档，**severity = tierIndex 的映射不变**（现档与新档共用一条 hediff，
`ApplyBossRank` 去掉 `tierIndex >= 5` 的门槛即可；世界 Boss severity 9 不受影响）：

| severity | 段 | 承伤 | 伤害 | 护甲(钝/利) | 移速 | 备注 |
|---|---|---|---|---|---|---|
| 0 | F | 1.0 | 1.0 | — | 1.0 | 属性白板档：纯标记，触发血条 HUD 与词缀掉落/经验口径（仍享 Boss 装备掷点） |
| 1 | E | 1.0 | 1.0 | — | 1.0 | 属性白板档（仍享 Boss 装备掷点） |
| 2 | D | 0.91 | 1.0 | +2% | 1.0 | 轻缩放 |
| 3 | C | 0.91 | 1.05 | +2% | 1.0 | 轻缩放 |
| 4 | B | 0.83 | 1.1 | +5% | 1.0 | 与现 A 档同值（B~A 数值同档，差异在机制层） |
| 5~9 | A~世界Boss | 现值不动 | | | | |

低段档的意义不只是数值：挂上 hediff 即被血条 HUD 追踪（现追踪键不变）、
`BossRankOf` 返回 ≥0 参与词缀掉落 tier 判定、击杀 XP 走 Boss 口径——低段"头领怪"获得完整 Boss 待遇。

防回归（2026-12-24）：`MMT_BossRank` 的 `hediffClass` 改为 `MyModeTest.Hediff_MMTBossRank`（继承 `HediffWithComps`，重写 `ShouldRemove => false`），否则 F 档 severity=0 会在健康 tick 被 `Hediff.ShouldRemove`（`Severity <= 0`）移除，导致 `BossRankOf` 变 -1、血条追踪丢失；`ApplyBossRank` 仅首次挂接（原本无 BossRank hediff）时掷词缀/技能池/阶段与装备掷点，重复调用只升 severity 不重复叠加词缀与技能。
注：「属性白板」指 F/E stage 无属性系数、词缀概率 0、技能名额 0；Boss 装备仍走 `RollEliteGearForPawn(isBoss: true)`（`eliteBands` F/E 档武器保底 1 附魔），属装备层口径。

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

扫描缓存门槛已降为 **40**（F 段 combatPowerRange 上限），`AutoScan(min)` 保持"缓存一次（返回副本）、高门槛过滤"结构。
后续池纯度与计价修订（`BossPool.cs`）：

- **池口径（高 CP 宽放 + 黑名单）**：实测第三方 Mod 几乎不写 `<isBoss>`，自动扫描不再硬性要求 `isBoss`/`MMT` 前缀，
  改收 `isFighter`、可敌对化（`IsHostileCapable`）且 `combatPower ≥ 40` 的战斗单位，由 `IsExcludedFromAutoScan` 排除：
  异常黑名单（`Revenant`/`Metalhorror`/`Nociosphere`/`FleshmassNucleus`）、Dryad 树精仆从、召唤物
  （`MO_Summon_`/`Summons_` 前缀，及非 MMT 的 `neverIncludeInQuests`）、MMT 特战裸兵与限时小火元素
  （`MMT_EliteMedic/Shieldbearer/Kamikaze/Warcaller/Breacher`、`MMT_FireElementalLesser`）、
  超高装备预算 NPC（`weaponMoney.max > 20000` 或 `apparelMoney.max > 40000`，防天价装备掉落离群）。
  `IsHostileCapable` 放宽为种族信息存在即可（非人形由 `ResolveDungeonBossFaction` 分配宿主派系或 `MMT_Monster`，
  兼容动物体型的第三方 Boss 如 `GCF_Valstrax`）。白名单（`whitelistUnconditional: false`）只卡 `isFighter`、
  `minCombatPower` 与硬黑名单，豁免自动扫池的 neverQ/召唤前缀/高装备排除（显式点名即可进）；召唤器菜单 `whitelistUnconditional: true`。
- **抽选下限**：`MinCombatPowerForTier(tierIndex)` 用平缓档位数组 `TierMinBossCombatPower`：
  F~D 40、C 60、B 90、A 130、S 180、SS 260、SSS 360（不直接搬普通委托区间 `combatPowerRange.min`，防 D=55 滤光 CP45 档造成跳档断层）。
- **预算计价与过滤分离**：`minCombatPower`/`maxCombatPower` 过滤按名义 `combatPower`，预算扣费与可负担判断
  按 `EffectiveBossCost`（`max(combatPower, 核心满血估计 × 0.5)`），避免低 CP 高核心血量克隆 Boss 吃预算失真；
  `PickBosses` 另支持 `maxCombatPower`、`excludeKinds`、`excludeHumanlike` 可选参数。
- **权重锚点与首轮保底**：围绕 `target = min(剩余预算, 当前可负担最高成本)` 做平方反比衰减，预算充裕时明显偏向高价强 Boss；
  首轮预算内无任何可买候选且 `budget>0`、池非空时，**无条件保底出 1 只池内最便宜 Boss**（仅此一只可超预算，不再卡 1.5 倍门槛导致巢穴 0 Boss）。
- 血条 HUD 回退识别门槛维持 `BossPool.HudFallbackMinCombatPower = 150`（低段 Boss 已由 BossRank hediff 追踪）。

### 5.5 词缀梯度下放（D 段起）

位阶表 `affixChance`（已修平单调曲线）：D 0.15 / C 0.3 / B 0.5 / A 0.6 / S 0.7 / SS 0.8 / SSS 1.0（F/E 为 0），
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
   （后续又补 `maxCombatPower`/`excludeKinds`/`excludeHumanlike` 与 `EffectiveBossCost` 计价，见 §5.4）；
   `Dungeon.cs`/`GuildQuest.cs` 调用点按位阶传档；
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

## 9. Boss 技能池（30 技能，2026-12-17 落地）

独立于 §5.3 的 kindDef 截取授予：`ApplyBossRank` 先补授 kindDef 自带技能，剩余名额从
**Boss 技能池**按权重不重复抽取（`BossSkillPool.GrantBossSkills`，`Source/MyModeTest/Quests/BossSkillPool.cs`）。
池条目 = 挂 `DefModExtension_MMTBossSkill`（minTierIndex/weight/aiMode/scanRadius/minAllies/
minInjurySeverity）的 AbilityDef（`1.7/Defs/AbilityDefs/MMT_Abilities_BossPool.xml`），
C# 扫 `DefDatabase<AbilityDef>` 缓存——新增技能加 XML 即入池，零注册代码。
效果桶全部走 SkillFX 既有 comp（BuffFX 挂 hediff / SkillHeal 治疗池 / Aura 光环+力场盾），
hediff 全部在 `1.7/Defs/HediffDefs/MMT_Hediffs_BossSkills.xml`（24 个，带原版 Disappears 时限）。
施放 AI 五模式：SelfBuff（敌情出现对自身）/ AllyBuffAura（以自己为中心，光环敌我筛选走
targetFriendly；7 个友方光环 `minAllies` 统一为 2，至少 2 名附近友军才放群体增益）/ EnemyDebuffAura（敌方减益光环专用，
光环半径内敌人数 ≥ `minAllies`（1）时对 Boss 自身施放——光环实体本就跟随 Boss，避免旧口径把敌方光环当友方光环检查而卡死）/ Heal（在 `min(scanRadius, EffectiveRange)` 内筛 `CanHitTarget` 可达的最重伤友军/自身，伤势须 ≥ max(`minInjurySeverity`, 总最大生命×5%) 防擦伤浪费 CD；治疗池按目标总最大生命 `maxHpFraction` 计算，消除按 HealthScale 时人形一口上千、大血池非人形只回几十的脱节）/ Debuff（射程内 `CanHitTarget` 可达敌对目标，不追击）。校验套件 `tools/validate/bossskillpool.py`。

| # | 技能 | 段 | 类型 | 效果（时长/CD） |
|---|---|---|---|---|
| 1 | 战意狂怒 WarFury | F | 自身增益 | 近战伤×1.1/瞄准×0.9，30s，CD40s |
| 2 | 疾风祝福 SwiftWind | E | 自身增益 | 移速×1.15/瞄准×0.9，30s，CD35s |
| 3 | 巨力灌注 GiantMight | C | 自身增益 | 近战伤×1.25/承伤×0.9，30s，CD45s |
| 4 | 群体狂怒 GroupRage | B | 群体增益 | 半径8友军攻击强化，30s，CD60s |
| 5 | 群体迅捷 GroupSwift | B | 群体增益 | 半径8友军移速/出手强化，30s，CD60s |
| 6 | 战争领主 Warlord | S | 群体增益 | 半径10友军攻防全面强化，30s，CD75s |
| 7 | 灭世狂暴 Annihilation | SSS | 自身增益 | 伤×1.4/承伤×0.8/出手×0.75，25s，CD90s |
| 8 | 迟缓诅咒 SlowCurse | F | 单体减益 | 敌移速×0.85，30s，射程25，CD30s |
| 9 | 虚弱诅咒 WeakCurse | E | 单体减益 | 敌近战伤×0.85/意识-8%，30s，CD30s |
| 10 | 破甲诅咒 ArmorBreak | D | 单体减益 | 敌护甲-0.1，30s，CD35s |
| 11 | 腐蚀吐息 CorrodeBreath | C | 单体减益 | 敌承伤×1.12/意识-10%，25s，CD45s |
| 12 | 恐惧咆哮 FearShout | C | 范围减益 | 半径5敌意识-15%/移速×0.85，20s，CD50s |
| 13 | 群体迟缓 GroupSlow | B | 范围减益 | 半径6敌移速×0.8/瞄准×1.15，25s，CD60s |
| 14 | 目盲迷雾 BlindFog | A | 范围减益 | 半径6敌命中×0.8/瞄准×1.2，25s，CD60s |
| 15 | 绝望领域 DespairRealm | S | 范围减益 | 半径8敌意识/移速/命中三压，25s，CD75s |
| 16 | 灵魂碾压 SoulCrush | SSS | 范围减益 | 半径10敌意识-18%/命中×0.75/移速×0.8，20s，CD90s |
| 17 | 自我愈合 SelfMend | D | 治疗 | 治疗池目标最大生命×10%（maxHpFraction=0.10），CD30s |
| 18 | 治愈之环 HealRing | C | 治疗 | 半径5治疗池目标最大生命×6%/人（maxHpFraction=0.06），射程13，CD40s |
| 19 | 群体圣愈 MassHeal | A | 治疗 | 半径8治疗池目标最大生命×8%/人（maxHpFraction=0.08），射程16，CD60s |
| 20 | 生命潮汐 LifeTide | SS | 治疗 | 半径10治疗池目标最大生命×12%/人（maxHpFraction=0.12），CD75s |
| 21 | 硬化甲壳 HardCarapace | D | 减伤 | 自身承伤×0.85/护甲+0.08，30s，CD40s |
| 22 | 屏障护体 BarrierShield | A | 护盾 | 自身 300 点力场护盾（原版拦截泡），20s，CD60s |
| 23 | 不灭壁垒 UnbreakableWall | S | 减伤 | 自身承伤×0.75/护甲+0.15，30s，CD60s |
| 24 | 能量护罩 EnergyAegis | SS | 护盾 | 自身 600 点力场护盾，25s，CD75s |
| 25 | 振奋光环 RallyAura | C | 光环（友） | 半径6友军移速×1.08/意识+5%，30s 脉冲，CD70s |
| 26 | 利刃光环 BladeAura | B | 光环（友） | 半径8友军近战伤×1.1，30s 脉冲，CD70s |
| 27 | 铁壁光环 IronWallAura | A | 光环（友） | 半径8友军承伤×0.9，30s 脉冲，CD70s |
| 28 | 威压光环 DreadAura | S | 光环（敌） | 半径8敌命中×0.9/意识-6%，30s 脉冲，CD70s |
| 29 | 凋零光环 WitherAura | SS | 光环（敌） | 半径9敌承伤×1.08/移速×0.9，30s 脉冲，CD80s |
| 30 | 霸主领域 OverlordDomain | SSS | 光环（友） | 半径10友军伤×1.15/承伤×0.85/移速×1.1，35s 脉冲，CD90s |

光环类实现说明：光环实体（`Thing_MMTSkillAuraBuff`）挂 Boss 自身随其移动，按
`refreshIntervalTicks`（60 tick）对范围内 pawn 脉冲施加 `MMT_BSHA_*` 短时效 hediff
（90~120 tick 自然消退），敌我筛选由 comp `targetFriendly` 控制。
