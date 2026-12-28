# MMT 机械强化参考设计（参照 MechCalamity / 机械灾厄）

> 手工维护设计文档（非生成物）。2026-12-25 初稿。
> **状态：待实施**。本文只记录调研结论与落地规格，代码/XML/贴图尚未改动。
> 落地时数值一律进 XML，C# 只保留机制与兜底默认值；新机制必须配 `MMTSettings` 开关。

## 0. 一句话结论

MechCalamity（机械灾厄）最值得借鉴的是**改变战斗节奏的机制词条**（次数格挡、残血无敌窗口+受击叠伤、按攻击者递增免疫、EMP 亡语、召唤物超频）；最不该借鉴的是它的 `Guardian*`/JIT 防杀回滚网、无成本 1% 最大生命真伤、反晕炮塔 10 秒和按财富百万强发词条。

MMT 的最佳接入点不是另起一套敌方强化系统，而是把新机制挂进**现成的 `MMT_EliteAffixDef` 词缀体系**（自动获得位阶门槛、互斥组、`rewardFactor` 经验/掉落回馈，以及副本、委托、世界 Boss、迷宫 Boss 和迷宫剩余预算叠词缀的全部调用点）；己方机械强化则优先走**机械集控核心（`MechControlHub`）的模块槽网络广播**，复用已有带宽/模块/电力体系。

推荐实施顺序：**P0 三件套（相位屏障词缀 → 过载核心词缀 → 集控网络模块）→ P1（自适应免疫、EMP 亡语、超频敢死队、一次性护盾复用）→ P2 可选（主题机械袭击事件、单兵战利品核心）**。

---

## 1. 参考 Mod 调研摘要（反编译核实结论）

### 1.1 来源

- 目录：`D:\steamcmd\steamapps\workshop\content\294100\3825125190`
- Mod：机械灾厄（MechCalamity），packageId `com.user.mechspawncontrol`，程序集 `MechSpawnControl.dll`（`1.7/Assemblies/`，另有 `1.6/` 旧版程序集）。
- 机制载体：XML HediffDef（`1.7/Defs/HediffDefs/MSC_Reinforce.xml`、`MSC_TrueDamage.xml`）+ C# Harmony 补丁与 `GameComponent`（`MechSpawnControl.MechSpawnControl`、`MSC_ReinforceComponent`、`MscBuffRuntime` 等）。
- 敌我判定：强化主要发给 **`RaceProps.IsMechanoid` 且派系与玩家敌对** 的单位，不挑原版 defName，因此**其它 Mod 的机械兵种也会吃强化**；己方机械只能通过「词条核心」道具安装削弱/冷却版词条。

### 1.2 五层强化结构

1. **选兵池与财富权重**：接管机械族 `PawnGroupMaker`，按兵种 `allow/weight/raidCost` 过滤与改权重；财富 1 万~100 万算 `wealthFactor` 抬升高权重精英出现率、压杂兵；把机械族 `maxPawnCostPerTotalPointsCurve` 改为恒 `99999`（注意它的 `DefaultWeight = combatPower/100`，代码默认权重其实战力越高越大，和简介“越强越稀有”字面相反，是被财富因子修正后才体现精英化）。
2. **全局真实伤害**（`Patch_TrueDamage` 挂 `Pawn.PreApplyDamage` Prefix）：-
   - 普通机械体攻击者：本击伤害 **≥ 100** 时，额外附加 `本次伤害 × 2%`（最低 2）的 `MSC_TrueDamage` 伤口。
   - 带「湮灭弹芯」的攻击者：**无 100 门槛**，比例 `5%`（最低 2）。
   - `MSC_TrueDamage` 是直接 `AddHediff` 到部位的 `Hediff_Injury` 子类（pain 0.0125/点、bleed 0.06/点），**不走 `TakeDamage`，无视护甲/护盾/减伤**，同部位未包扎伤口合并。
3. **8 个随机机制词条**（财富 ≥ 100 万后小兵出生掷词条；普通/困难/噩梦/神级/自定义难度上限不同）：

| 词条 defName | 名称 | 敌方原版机制（C# 常量/实现核实） | 备注 |
|---|---|---|---|
| `MSC_AnnihilationCore` | 湮灭弹芯 | 附 5% 真伤且无 100 伤害门槛 | 见 §1.2-2 |
| `MSC_DetonationProtocol` | EMP 冲击协议 | 死亡时半径 **6** 格敌对单位**眩晕 5 秒**（300t），不造成伤害（不调原版 EMP 对机械/护盾效果） | `OnDeath` 在 `Kill` Postfix 链触发 |
| `MSC_VoidWeapon` | 虚空压制 | 命中敌方叠 `MSC_VoidSuppress` 1 层，满 **10** 层触发 `MSC_VoidSuppressed` 持续 **3 分钟**（10800t）：目标非外伤/非缺失/非义体 Hediff **全部封存摘除**，到期恢复 | **高危机制，不照搬** |
| `MSC_RebuildProtocol` | 重构协议 | 伤害 ≥ 当前血量时把伤害锁到 `num3-1`，恢复全部缺失部位并满血，随后禁用本词条（一次性） | 己方版冷却 1 天（60000t） |
| `MSC_OverloadCore` | 过载核心 | HP < 30% 或单次伤害足以致命/≥50 时**预判触发并清零本次伤害**（每只一次）：锁当前血百分比 + **10 秒无敌**（600t）+ 移速 +50%；无敌期每挨打叠 `MSC_OverloadSurge`（每层 +5% 近战/远程伤害，上限 **50 层 = +250%**），挡下秒杀额外 +10 层并续 10 秒无敌 | 己方版持续 1 小时（2500t）冷却 1 天 |
| `MSC_PhaseBarrier` | 相位屏障 | 完全免疫 **5 次**攻击，用尽后每 **15 秒**（900t）重置回 5 次 | `TryMitigate` 内结算 |
| `MSC_RepairField` | 修复力场 | 每 60t 恢复全身部位最大生命总和的 **0.1%**，若带机械护盾同步按 0.1% 修盾 | `FieldTick` 驱动 |
| `MSC_AdaptiveImmunity` | 自适应免疫 | 对同一攻击者的完全免疫概率每次命中 +5%（上限 **80%**），命中则本次伤害清零；该攻击者 **5 秒**（300t）未打它则清零 | 按攻击者 `thingIDNumber` 独立计数 |

   - 难度词条数上限（`BossBuffCap`/`MinionBuffCap`）：普通 2/1、困难 4/2、噩梦 Boss `999`（=满 8）/小兵 4、神级全部 `999`（全员满词条）且 Boss 池把重构协议替换为 `MSC_MechShield`（机械护盾，容量=全身最大生命 100%）。
   - 小兵条数公式：`1 + (财富-100万)/100万`，封顶难度上限；属于当前地图权重最高兵种时 `×2`（再封顶）。
   - 注意：机械护盾吸伤代码位于 `Patch_SuperBossSecondDamageCap.Prefix` 内，该方法对非超级 Boss（且未开开发者战斗模式受保护 Boss）直接 `return true`，因此普通 Boss 拿到机械护盾时吸伤路径与普通超级 Boss 不同。

4. **Boss / 超级 Boss**：普通/困难财富 ≥ 100 万每批 1 Boss；神级全场全 Boss + 1 金色超级 Boss。
   - Boss 被动：能力下限锁 1.0（`CalculateCapacityLevel` Postfix）、属性下限、免眩晕/精神/改派系/俘虏、拦截扒装备/销毁/丢弃/移出地图；单次伤害上限 `max(80, 全身最大生命×20%)`，处决/未知来源伤害压到 100。
   - 不死开关 `enableBossImmortal`（噩梦/神级默认开）：死/销毁/摘核心后原地复活满血（`BossReviveTick`/`BossWatchTick` 等多套看守循环）。
   - 超级 Boss 独有：**60t 滑窗承伤上限 = 全身最大生命 5%**（超出吸收为 0，并在此结算机械护盾吸伤）、免疫敌方负面 Hediff、每次命中附目标最大生命 1% 真伤+晕 1 秒、挨打反晕攻击者 1 秒/反晕炮塔 10 秒、累计真伤软/硬阈值（默认 10/20 倍生命基准）反杀清算。
5. **终焉要塞 / 空中舰队 / 机械狂潮**：
   - `MSC_Mech_Terminus`：血量倍率 200、体型 24、三防 3.8/4.2/6.0、75 射程 8 连发核爆主炮；单发上限平时 180、每 30 秒排热 6 秒窗口内放宽到 800；10 格近战反震（击退最多 10 格+25 钝伤）；免 EMP；直接抹除挡路岩石建筑；空投召唤全 Mod 各 Mod 战力前 3 机械并挂「深空虚空超频」（移速 +3.5、远程冷却 -50%、瞄准时间 -50%，亡语殉爆）。
   - 空中舰队 6 舰（3500~30000 血）：高空 `Skyfaller` 层悬停，独立护盾条，自身用 `AirKit` 跑简化版词条（屏障次数/过载叠层/重构/护盾过滤）；默认非普通难度开启，每日 3% 概率、30 天保底。
   - 定时加袭：每天 10% 额外一场 1 倍点数袭击、每 7 天必额外一场 2 倍点数袭击；机械狂潮财富 ≥100 万入随机池（3 天最多 12 波空投）；终焉之战财富 ≥200 万每跨 100 万档且冷却 60 天触发 1 只。
6. **己方战利品核心**（`MSC_BuffCore`）：击杀终焉掉落，随机给己方机械装一条；虚空压制己方版只有 +10% 移速；过载/重构改冷却制；`PlayerBuffCap` 普通 1 / 困难 2 / 噩梦 4 / 神级 8。

---

## 2. MMT 现有底座与差距（接入前必读）

| 现有资产 | 位置 | 与本设计的关系 |
|---|---|---|
| 词缀定义 `MMT_EliteAffixDef`（5 型 `Stat/Trigger/Sustain/Aura/Skill`）与 `Hediff_MMT_Affix`（一个 HediffDef `MMT_EliteAffix` 承载全部词缀，`affixDefName` 区分实例，`ShouldRemove=false`、`TryMergeWith=false`） | `Source/MyModeTest/Quests/EliteAffix.cs`、`1.7/Defs/HediffDefs/MMT_Hediffs_EliteAffix.xml`、`1.7/Defs/Misc/MMT_EliteAffixes.xml` | **新机制词缀直接复用该载体**。现有 `CurStage` 只对 `Stat/Trigger` 注入属性；新增类型或新 Comp 机制不能依赖 `CurStage` 自动生效 |
| 词缀抽取与挂接 `EliteAffixUtil.ApplyBossRank / RollAffixes / ApplyAffix` | `EliteAffix.cs:433/497/538` | 自动处理 `minTierIndex` 过滤、`conflictGroup` 去重、`weight` 加权；已接入副本 Boss、委托头领、世界 Boss、迷宫 Boss 与迷宫剩余预算叠词缀（`MazeLeftoverUpgrade.cs`） |
| `rewardFactor` 奖励回路 | `EliteAffix.cs` `Patch_ProgressKillXp` / `Patch_AffixKillLoot` → `DropAffixLoot` | 新词缀按强度填 `rewardFactor`（建议 1.5~1.7），敌人变强同时多掉装备/给经验 |
| 词缀 Comp 范例 `HediffComp_EliteTrigger`（30t 切 `triggerActive` 后 `DirtyCache()`）/ `HediffComp_EliteAura`（60t 刷增益） | `EliteAffix.cs:188/224` | 新 `HediffComp` 挂到 `MMT_EliteAffix.comps`，在 `CompPostTick` 或伤害补丁里先判 `affix.effectKind` 再工作 |
| 亡语模板 `HediffComp_Kamikaze.Notify_PawnDied` | `Source/MyModeTest/Raid/EliteShield.cs:170-200` | **亡语机制直接重写 `HediffComp.Notify_PawnDied` 实现，绝不 patch `Pawn.Kill` 强拦** |
| 护盾吸收 `MMT_EliteShieldAbsorbPatch`（`PreApplyDamage` Prefix，默认优先级；Boss 护盾同理） | `EliteShield.cs:145`、`BossShield.cs` | 注意：这些 Prefix 先于原版 `PreApplyDamage` 方法体（含原版护盾）执行；新格挡/无敌窗口要用更低优先级排在它们后面 |
| `HediffCompProperties_MMTShield` 已支持 `regenPerSecond = 0`（注释注明“0 = 不回充（群体临时护盾）”） | `EliteShield.cs:16` | “一次性破盾不恢复”优先复用现有参数，实施时核对破盾后 `breakDownticks` 结束不会重置护盾值，必要时补布尔字段 `permanentBreak` |
| Boss 单核心门控 `BossKernel`（`ShouldBeDead`/`ShouldBeDowned` Postfix，核心缺毁才死、全程不倒地） | `Source/MyModeTest/Quests/BossKernel.cs` | 相位格挡/过载无敌用 `PreApplyDamage` 减伤或清零实现，**不碰 `ShouldBeDead` 与 `Kill`**，即与 `BossKernel` 零冲突 |
| 属性/数值护栏 `IsekaiStatCapBridge`（机械生命/伤害/护甲/远程倍率帽、人物 `IncomingDamageFactor` 合并下限默认 0.2） | `Source/MyModeTest/Progression/IsekaiStatCapBridge.cs` | 己方机械网络增益走机制/回复，不堆会被帽子夹掉的面板；敌方增伤走攻击方系数乘算而非给受击方写破下限 |
| 机械集控核心 `CompMechControlHub`：`dummyPawn` 虚拟机械师（Overseer 关系 `mech.GetOverseer() == dummyPawn`）、`MechanitorActive => PoweredOn && CurrentBandwidth > 0`、`CompModuleSlots.GetEffectSum(key)`、`TryGetHub(overseer, out hub)`、模块插拔信号 `CompModuleSlots.SignalModulesChanged`、250t `IsHashIntervalTick` 兜底轮询 | `Source/MyModeTest/Raid/MechControlHub.cs`、`1.7/Defs/ThingDefs_Buildings/MMT_Buildings_MechControl.xml` | 己方网络协议模块直接挂进该 Comp 与 `slotLimits` |
| 模块槽规则：`ModuleExtension.slotKey` 必须匹配建筑 `CompProperties_ModuleSlots.slotLimits` 的 `key`；`effects` 的 `key/valuePerItem` 数值加总，常量集中在 `ModuleEffectKeys` | `Source/MyModeTest/Rpg/ModuleSystem.cs:7-36, 257-261` | 新增网络模块需要新 `slotKey` + 在核心建筑 XML `slotLimits` 加同名条目 |
| 暴击/特殊机制开关范例 `enableWeaponExplode` 等 | `Source/MyModeTest/Core/MMTSettings.cs` | 新词缀机制开关照此命名风格 |

**MMT 当前差距**：现有 10 个词缀全是属性、HP 阈值属性切换、光环、回复/吸血/荆棘和主动技能，**没有“格挡 N 次”“无敌窗口叠层”“按攻击者递增免疫”“亡语触发”四类战斗事件机制**，导致高强化 Boss 战容易退化成纯血条/护甲对轰。补这四类恰好补在短板上。

---

## 3. 采纳优先级总表

| 优先级 | 项目 | 类型 | 落点 | 预计改动量 |
|---|---|---|---|---|
| P0-1 | 相位屏障（次数格挡） | 敌方词缀 | `MMT_EliteAffix` + 新 `HediffComp` + `PreApplyDamage` 格挡补丁 | 小 |
| P0-2 | 过载核心（残血无敌窗口 + 受击叠伤） | 敌方词缀 | `MMT_EliteAffix` + 新 `HediffComp` + 伤害补丁 | 中 |
| P0-3 | 集控网络协议模块（战损自修 / 应急超频 / 网络屏障） | 己方机械强化 | `MechControlHub` + `CompModuleSlots` + 新模块/配方/Hediff | 中 |
| P1-1 | 自适应免疫（按攻击者递增闪避/免疫） | 敌方词缀 | 同上词缀 Comp + `PreApplyDamage` | 中（序列化略繁琐） |
| P1-2 | EMP 冲击亡语 | 敌方词缀 | 词缀 Comp 重写 `Notify_PawnDied`（纯 C# 内部结算，无 Kill 补丁） | 小 |
| P1-3 | 超频敢死队（Boss 召唤波小怪加速减冷却+死亡小爆） | 召唤物增益 | 新 `HediffDef` XML + 复用/参数化 `HediffComp_Kamikaze` + 阶段召唤挂载点 | 小 |
| P1-4 | 一次性破盾不恢复护盾 | 敌方护盾补充 | 核对并复用 `HediffComp_MMTShield`（`regenPerSecond=0`） | 极小 |
| P2-1 | 主题机械袭击事件（铁潮近战海/齐射阵线等独立 Incident） | 袭击内容 | 新 `IncidentDef` + `IncidentWorker` + 设置开关 | 中 |
| P2-2 | 单兵战利品「超频核心」（Boss 掉落直植己方机械） | 战利品道具 | 参照 `Collectibles` 基因液 `CompTargetEffect` 直植模式 | 中 |
| 不采纳 | Guardian/JIT 防杀网、虚空压制全 Hediff 摘除、1% 生命真伤/反晕炮塔 10s、全局 cost 99999、50 层叠伤 | — | 见 §8 | — |

---

## 4. P0 详细执行规格

### 4.1 `MMT_EliteAffixDef` 新增 XML 字段（统一定义一次）

文件：`Source/MyModeTest/Quests/EliteAffix.cs`（`MMT_EliteAffixDef` 类）。以下字段全部带 C# 默认值兜底，XML 显式填写权威值：

```csharp
// —— 相位屏障（Barrier）——
public int barrierCharges = 3;            // 格挡次数上限/每次重置恢复次数
public int barrierResetTicks = 900;       // 用尽后重置间隔（tick），<=0 表示一次性不重置
public bool barrierBlockEmp = false;      // 是否格挡 EMP 类伤害（默认不格挡 EMP，给 EMP 留反制手段）

// —— 过载核心（Overload）——
public float overloadTriggerHpPct = 0.3f; // 触发阈值（整体健康度 summaryHealth）
public int overloadInvulnTicks = 480;     // 无敌/伤害吸收窗口（8 秒），不要照抄 600 也可自行调
public float overloadMoveFactor = 1.3f;   // 过载窗口移速倍率（写入窗口 Hediff stage 或直接用于显示）
public float overloadSurgePerStack = 0.06f; // 每层全伤害加成（攻击方乘算 1 + stacks*perStack）
public int overloadSurgeMaxStacks = 20;   // 层数硬上限（20 层 = +120%，远低于原作 250%）
public int overloadCooldownTicks = 0;     // 0 = 每只一次（敌方默认）；>0 表示冷却后可再次触发（留给特殊玩法，谨慎）

// —— 自适应免疫（AdaptiveImmunity）——
public float immunityStep = 0.04f;        // 同一攻击者每命中一次递增概率（4%）
public float immunityMax = 0.45f;         // 概率上限（45%）
public int immunityResetTicks = 240;      // 该攻击者停手多少 tick 清零（4 秒）

// —— EMP 亡语（DeathEmp）——
public float empRadius = 6f;              // 脉冲半径
public int empStunTicks = 180;            // 对人物眩晕 tick（默认 3 秒）
public float empDamage = 30f;             // 施加给机械/炮塔/护盾的原版 EMP 伤害量（对机械瘫痪与护盾耗电由原版 EMP 伤害逻辑处理）
public int empSelfFactionImmune = 1;      // 1 = 不影响与携带者同派系单位（建议恒 1）
```

**`MMTAffixKind` 扩展与 `CurStage` 注意点**：
- 新增枚举值 `Barrier, Overload, AdaptiveImmunity, DeathEmp`（放在枚举末尾，避免改变已有值序号；`MMT_EliteAffixDef` 按 defName 引用，枚举序号本身不入档，但保持尾追加是好习惯）。
- `Hediff_MMT_Affix.CurStage` 现状只放行 `Stat` 和 `Trigger`（`EliteAffix.cs:149`）。`Overload` 若用独立窗口 Hediff 提供移速属性，则主词缀 `CurStage` 继续返回 `EmptyStage`；若选择直接往 `Hediff_MMT_Affix` 的 stage 写 `MoveSpeed`，必须同步把 `Overload` 加进 `CurStage` 白名单且只在 `triggerActive`（此处复用为“过载窗口激活中”）时返回——**二选一，推荐独立窗口 Hediff**，让过载窗口在健康面板单独可见并自带 `HediffCompProperties_Disappears` 倒计时（到期自删，主 Comp 只需读窗口 Hediff 是否存在）。
- `Overload` 状态字段（`overloadUsed` 或 `overloadNextReadyTick`）放 `HediffComp` 字段并 `CompExposeData`（或加在 `Hediff_MMT_Affix` 并 `ExposeData`），不要放静态字典。

### 4.2 P0-1 相位屏障词缀

XML 条目（追加到 `1.7/Defs/Misc/MMT_EliteAffixes.xml`）：

| 字段 | 值 |
|---|---|
| defName / label | `MMT_Affix_PhaseBarrier` / `相位屏障` |
| weight / minTierIndex | `8` / `4`（B 段起） |
| conflictGroup | `barrier`（需同步 `elite_affixes.py` 白名单；同组至少 2 条规则见 §7.3，或暂用 `stat` 组——**建议复用 `stat` 或新组配两条**，见下方说明） |
| rewardFactor / hexColor | `1.6` / `#44DDFF` |
| effectKind | `Barrier` |
| barrierCharges / barrierResetTicks / barrierBlockEmp | `3` / `900` / `false` |

> `conflictGroup` 注意：`elite_affixes.py` 目前校验 `conflictGroup` 必须属于固定白名单且**同组至少 2 条词缀**（否则判“互斥无意义”失败）。因此两个选择：
> - 方案 A（省事，推荐初版）：相位屏障与过载核心都用已有组 `trigger` 或 `stat`（相位归 `stat`、过载归 `trigger` 最自然——过载和狂暴/不屈本来就互斥），无需新增互斥组；
> - 方案 B：若坚持独立 `barrier` 组，需在同组再放第 2 条词缀（例如后续「棱镜偏转」），并扩充校验脚本白名单。本文默认采用方案 A。

Comp 与结算规格：
- 新文件建议 `Source/MyModeTest/Quests/EliteAffixCombat.cs`（把本批 4 个机制 Comp 与伤害补丁集中放一处，避免 `EliteAffix.cs` 继续膨胀）。
- `HediffCompProperties_AffixBarrier` / `HediffComp_AffixBarrier`：
  - 字段：`int chargesLeft; int refillAtTick = -1;`（`CompExposeData` 持久化）。
  - 初始化：`CompPostPostAdd` 时 `chargesLeft = Props?` 不取 Comp Props 数值（数值在 `MMT_EliteAffixDef`），读 `(parent as Hediff_MMT_Affix).Affix.barrierCharges`。
  - `CompPostTick`（每 60t 检查一次即可）：`refillAtTick >= 0 && now >= refillAtTick` 时 `chargesLeft = affix.barrierCharges; refillAtTick = -1;`。
  - 方法 `bool TryBlock(float incomingAmount)`：`chargesLeft > 0` 时扣 1 次；扣到 0 且 `barrierResetTicks > 0` 时 `refillAtTick = now + barrierResetTicks`；返回 true 表示本次伤害被完全抵消。
- 伤害拦截补丁 `Patch_AffixBarrierPreApplyDamage`（`Pawn.PreApplyDamage` Prefix）：
  - 优先级 `[HarmonyPriority(Priority.Low)]`（让护盾类吸收补丁先跑；被原版/MMT 护盾吸收完的伤害才消耗格挡次数——这也避免“打护盾白嫖屏障层数”）。
  - 跳过条件（第一行廉价 bool）：`__instance.Dead || dinfo.Amount <= 0f`；若 `dinfo.Def == DamageDefOf.EMP && !affix.barrierBlockEmp` 放行；跳过非 `Pawn` 来源自伤（`dinfo.Instigator == __instance`）。
  - 遍历 `__instance.health.hediffSet.hediffs` 找 `Hediff_MMT_Affix` 且 `Affix?.effectKind == MMTAffixKind.Barrier`，调对应 Comp `TryBlock`；命中则 `dinfo.SetAmount(0f)`、`absorbed = true`、`return false`，并播一个短促闪光 mote（复用原版 `Mote_ExplosionFlash` 或小型护盾 mote，无需新贴图；可在地格 `MoteMaker.ThrowText` 轻提示“屏障格挡”，加 20t 节流防刷屏）。

### 4.3 P0-2 过载核心词缀

XML 条目：

| 字段 | 值 |
|---|---|
| defName / label | `MMT_Affix_OverloadCore` / `过载核心` |
| weight / minTierIndex | `6` / `6`（S 段起，机制复杂度与 S 段狂暴阶段对齐） |
| conflictGroup | `trigger`（与狂暴的、不屈的互斥，直接满足“同组至少 2 条”） |
| rewardFactor / hexColor | `1.7` / `#FF6A33` |
| effectKind | `Overload` |
| overloadTriggerHpPct / overloadInvulnTicks | `0.3` / `480` |
| overloadMoveFactor / overloadSurgePerStack / overloadSurgeMaxStacks | `1.3` / `0.06` / `20` |

机制与数据结构：
- 窗口增益 Hediff：新增 `HediffDef MMT_OverloadWindow`（放 `1.7/Defs/HediffDefs/MMT_Hediffs_EliteAffix.xml`），继承常规良性 Hediff 写法：`hediffClass` 用 `HediffWithComps`，`isBad=false`、`everCurableByItem=false`、`keepOnBodyPartRestoration=true`（防原版恢复流程误清），`<comps>` 挂 `HediffCompProperties_Disappears`（`disappearsAfterTicks` 给一个兜底值，如 600，C# 在授予时把 `Disappears` 的 `ticksToDisappear` 精确设为 `affix.overloadInvulnTicks`），stage 里写 `<statFactors><MoveSpeed>1.3</MoveSpeed></statFactors>`（若希望严格读 `affix.overloadMoveFactor` XML 数值，则由主 Comp 授予时动态构造 stage 或把窗口移速固定由 XML stage 写死并在 `MMT_EliteAffixDef` 不重复配 `overloadMoveFactor`——**推荐后者：窗口移速直接写在 `MMT_OverloadWindow` stage XML 里，删掉重复字段**，避免两处不一致）。
- `HediffComp_AffixOverload`（挂在 `MMT_EliteAffix.comps`）：
  - 序列化字段：`bool used; int stacks;`。
  - `CompPostTick`（每 30t，与 `HediffComp_EliteTrigger` 同节奏）：
    - 若 `!used` 且 `pawn.health.summaryHealth.SummaryHealthPercent <= affix.overloadTriggerHpPct` → 触发 `Activate()`。
    - 若窗口 Hediff 已不存在且 `stacks != 0` → 清零 `stacks = 0`（窗口结束层数清零）。
  - `Activate()`：`used = true; stacks = 0;` 授予 `MMT_OverloadWindow` 并设到期 tick；给屏幕可见反馈（mote 文字“过载！”、爆炸闪光）。
- 伤害减免与叠层（同一补丁 `Patch_AffixOverloadDamage` 处理，减少扫描次数）：
  - 防守侧 `Pawn.PreApplyDamage` Prefix（`Priority.Low`）：若目标有激活中的过载窗口（`MMT_OverloadWindow`）或刚在本次受伤前满足触发条件（预判触发：在 Prefix 内先检查 `HP - dinfo.Amount` 折算后的 `summaryHealth` 或 `dinfo.Amount >= 当前总血当量`，简单口径用 `summaryHealth <= triggerHpPct || dinfo.Amount >= pawn.HitPoints * 0.15f`——**推荐简化：只按 HP% 阈值在 Comp Tick 触发，不做复杂 HitPoints 折算预判；若想保留防秒杀感，另加一条“本次伤害会把血量打到 0 时若未触发过过载，先触发过载并享受本次无敌”，实现只需比较 `SummaryHealthPercent` 与粗估伤害比例**），则把 `dinfo.Amount` 置 0、`absorbed = true`、`return false`，并给 `HediffComp_AffixOverload.stacks` +1（上限 `overloadSurgeMaxStacks`）。**即使本次伤害被无敌挡掉也叠层**（还原“无敌期间挨打叠层”核心手感），层数增伤在攻击方结算。
  - 攻击方增伤：由于原版无通用远程伤害加成 StatDef，统一在 `Pawn.PreApplyDamage` 攻击方侧（`dinfo.Instigator is Pawn attacker`，且非 `attacker == target` 自伤）检查 `attacker.health.hediffSet` 上所有 `Overload` 词缀 Comp 的 `stacks`，总倍率 `mult = 1f + sum(stacks) * affix.overloadSurgePerStack`，`dinfo.SetAmount(dinfo.Amount * mult)`。近战/远程/爆炸统一吃这个系数，不再分两套（近战也不另挂 `MeleeDamageFactor`，避免近战双重加成）。
  - 无敌/吸收优先级说明：过载无敌窗口的 `Prefix` 与相位屏障同在 `Priority.Low` 时，若目标同时带两种词缀（因为不同 `conflictGroup` 完全可能同时抽到），先耗相位格挡还是先吃无敌由 Harmony 同优先级执行序决定——为确定性，显式标注：相位格挡用 `Priority.Low + 10`（先判格挡次数，不叠过载层？不——**若无敌和格挡同时生效，被格挡掉的攻击最好也算“挨了一次打”叠层**，建议顺序：过载无敌最先判（在 `Priority.Low`），把伤害清零并叠层后返回 false；这样相位格挡次数不会在无敌期被白白消耗，逻辑最干净）。

### 4.4 P0-3 集控核心「网络协议模块」（己方机械强化）

设计目标：不动玩家每只机械的手术/装备栏，通过给集控核心插模块，让**受控于本核心的己方机械体**获得机制型协议增益；断电/停机/拔模块即失效。同时给 MMT 现有电子/合金/零件产能与模块制造添终端需求。

#### A. XML 改动

1. 建筑槽位白名单 `1.7/Defs/ThingDefs_Buildings/MMT_Buildings_MechControl.xml`：
   - 在 `CompProperties_ModuleSlots.slotLimits`（当前只有 `MechBandwidth` max 4 与 `MechControlGroup` max 3，L79-82）新增：
     `<li><key>MechNetworkProtocol</key><max>3</max></li>`（单台核心最多插 3 个协议模块，不同协议靠新 key 区分，想多插同类高级模块可各自 `valuePerItem` 叠加；初版建议每种协议槽 key 各给上限 1，直接防叠：拆成 3 个独立槽 key `MechNetRepair` / `MechNetBarrier` / `MechNetOverclock`，每个 `max=1`，最直观也不会叠数值——**推荐拆 3 个独立槽 key，各 max=1**）。
   - 注意该 ThingDef 的 `defName` 带 `MayRequire`（照原文件现有写法保持，不要改动原属性），新增 `slotLimits` 不受 Biotech 缺席影响（整栋建筑本身随 `MayRequire` 走）。同步更新建筑 `<description>` 与注释说明新槽位。
2. 模块物品 `1.7/Defs/ThingDefs_Resources/MMT_Items_MechControlModules.xml`（沿用现有 `ResourceBase` 父类、`ModuleExtension` 扩展、`MMT_ElectronicsCat` 分类）：

| 模块 defName | label | slotKey | effects（key / valuePerItem / scaleWithRarity） |
|---|---|---|---|
| `MMT_MechNetRepairModule` | 网络自修协议模块 | `MechNetRepair` | `MechNetRepairHp` / `3`（每次脉冲回复 HP）/ `false` |
| `MMT_MechNetBarrierModule` | 网络相位屏障模块 | `MechNetBarrier` | `MechNetBarrierCharges` / `2`（共享格挡次数基数，固定整数）/ `false` |
| `MMT_MechNetOverclockModule` | 网络应急超频模块 | `MechNetOverclock` | `MechNetOverclockTicks` / `180`（超频持续 tick，固定）/ `false` |

   - 每个 `ModuleExtension` 填 `<effectReport>` 中文说明（如“受控机械体每 5 秒自修 +3 HP，最多插 1 个”）；`scaleWithRarity` 必须显式写 `false`（协议固定参数，避免模块稀有度把冷却/次数缩放得失控，除非日后想接模块升稀体系再单独设计曲线）。
   - `ModuleEffectKeys`（`Source/MyModeTest/Rpg/ModuleSystem.cs`）补对应 3~4 个字符串常量。
3. 配方与研究：
   - 配方放 `1.7/Defs/RecipeDefs/MMT_Recipes_MechControl.xml`，研究门槛挂机械控制链已有研究（查 `MMT_Research_MechControl.xml` 的 defName 直接复用，不另开新研究节点），材料建议吃现有产能/闲置资源：`MMT_Microchip` 或微芯片类资源（执行时查 `MMT_Items_*.xml` 实际 defName，不凭记忆写）+ `Steel`/`Plasteel` + `MMT_AncientAlloy`（远古合金，可选，量大再议）。模块 `MarketValue` 与现有带宽模块对齐档位（查现有模块 XML 数值）。
   - 贴图：复用 `Things/Item/MMT/MMT_Electronics/MechBandwidthModule` 临时占位或新建 `MechNet*Module.png` Pillow 占位图，并在提示词文档写 AI 提示词（见 §7.2）。

#### B. C# 结算规格（`MechControlHub.cs` 或新建 `Raid/MechControlNetwork.cs`）

- 同步时机：在 `CompMechControlHub` 上扩展（若不想改大文件可加 partial 或新 Comp，**推荐直接小改 `MechControlHub.cs` 委托调用新静态类 `MechNetworkProtocols.Sync(hub)`**，保持模块/电力/开关判断在一处）：
  - 入口 1：`CompTickInterval` 现有 250t 轮询内调用（低频周期维持，开销极小）。
  - 入口 2：收到 `CompModuleSlots.SignalModulesChanged` 时立即调用一次（`MechControlHub.cs:186` 已有处理分支，直接在末尾追加一行调用），插拔模块立即生效。
- 生效门禁：`hub.MechanitorActive`（现有属性，`PoweredOn && CurrentBandwidth > 0`，必要时再加 `PowerOn`/`Flick` 检查以 `PoweredOn` 现有定义为准）且 `MMTSettings.mechHubNetworkModulesEnabled` 开启；不满足则**移除本核心颁发的所有协议 Hediff**。
- 受控机械体枚举：`parent.Map` 下遍历 `map.mapPawns.AllPawnsSpawned`，条件 `m != null && !m.Dead && m.RaceProps != null && m.RaceProps.IsMechanoid && m.GetOverseer() == hub.dummyPawn`（严格以 Overseer 关系认定受控，不要用单纯派系判断，避免增益到非本核心接管的机械）。
- **多核心交接防互刷**：每台机械只有一个 `GetOverseer()`，天然只有一个来源核心；协议 Hediff 上用自定义 `Hediff_MMTMechProtocol : HediffWithComps` 存 `public int sourceCoreThingId;`（`ExposeData` 序列化）。
  - 同步规则（对每种协议独立执行）：当前核心 `active && 槽 key 有模块` 且 `m.GetOverseer() == hub.dummyPawn` → 若无该协议 Hediff 则创建并写 `sourceCoreThingId = hub.parent.thingIDNumber`（有则确保值正确），按 `valuePerItem` 刷新参数；若当前核心对某机械“本不再该给此协议”（如本核心有协议但模块已拔，或核心失效）→ **仅当该 Hediff 的 `sourceCoreThingId == 本核心 id`** 时移除，绝不动别的核心刚挂上的 Hediff。彻底消除 A/B 两台核心交接时的互刷抖动。

三个协议 Hediff（均新建在 `MMT_Hediffs_EliteAffix.xml` 或新建 `MMT_Hediffs_MechNetwork.xml` 放 Defs/HediffDefs，文件命名守 `MMT_Hediffs_<主题>.xml` 约定）：

1. `MMT_MechNetRepair`（网络自修）：
   - `HediffCompProperties_MechNetRepair`（参数 `healAmount` 由同步时写入 Comp 或写入 stage？**Comp 字段 `public float healAmount;` 直接序列化最省事**，同步时写 `comp.healAmount = hub 槽合计`）。
   - `CompPostTick` 每 300 tick（5 秒）触发一次：调用现有 `Heal` 模式——找 `pawn.health.hediffSet.hediffs` 中 `Hediff_Injury` 且 `Severity > 0` 的伤势，按 `Severity = Mathf.Max(0, Severity - healAmount)` 减量（可一次性多部位各减或挑最重的 1~3 个，建议“最重伤势优先减 healAmount，溢出顺延下一处”，与 MMT 现有 `regenAmount` 实现口径一致，参考 `EliteAffix.cs` 的 `HediffComp_EliteRegen`）。同时可清一部分轻微创伤，**不要**直接恢复缺失部位（恢复缺失部位留给大修/原版手段，避免廉价化）。
2. `MMT_MechNetBarrier`（网络相位屏障）：
   - `HediffComp_MechNetBarrier`：存 `charges`、`refillAt`。规则与敌方相位屏障同源（可共用内部工具函数，但**己方冷却更长、次数更少**：如 2 次、耗尽后 20 秒恢复）。伤害拦截补丁与敌方相位屏障共用同一个 `PreApplyDamage` Prefix（补丁内分别识别两种 Hediff/Comp，不重复扫列表两次）。
   - 模块 `MechNetBarrierCharges` 值经 `GetEffectSum` 读取作为每次恢复次数（插 1 个 = 2 次）。
3. `MMT_MechNetOverclock`（网络应急超频）：
   - 协议 Hediff 本身常驻作为“已获得协议资格”标记；真正触发超频时另挂短时窗口 Hediff `MMT_MechNetOverclockActive`（持续 tick = 模块给的 `MechNetOverclockTicks`，默认 180t = 3 秒，太短可调模块 `valuePerItem` 到 `300`）。
   - 触发条件：机械体 `summaryHealth.SummaryHealthPercent < 0.35f` 且距离上次触发超过冷却（冷却字段 `nextReadyTick` 存协议 Hediff 实例，固定默认 **2 天 = 120000 tick**，写常量到 XML Comp Properties 或 HediffDef 字段，别写死 C#）。效果：短时移速 +30%（stage `statFactors`）+ `IncomingDamageFactor` 乘 0.7（只作用于该 Hediff 自身 stage，注意会汇入 `IsekaiStatCapBridge` 的合并下限 0.2，不会把减伤堆破帽）+ 下一次近战/射击命中或激活瞬间小范围冲击可有可无（初版不加，保持纯防御应急）。

---

## 5. P1 详细执行规格

### 5.1 自适应免疫词缀（P1-1）

- XML：defName `MMT_Affix_AdaptiveImmunity`，label `自适应免疫`，`weight=6`、`minTierIndex=6`（S 起）、`conflictGroup="adaptive"`？——同样受“同组至少 2 条”限制，**初版 `conflictGroup` 留空字符串 `""`**（`elite_affixes.py` 对空串的合法性通常放行，但需核对白名单检查代码；若校验把空串也拦，则并入 `stat` 组），`rewardFactor=1.6`、`hexColor=#B388FF`、`effectKind=AdaptiveImmunity`。字段填 §4.1 的 `immunityStep=0.04`、`immunityMax=0.45`、`immunityResetTicks=240`。
- `HediffComp_AffixAdaptive`：
  - 持久化方式：RimWorld 的 `Scribe_Collections.Look` 不支持嵌套复杂字典直接一把梭（支持 `List<T>` 配合 `IExposable` 或平行列表）。最稳写法：两个平行 `List<int>`：`attackerIds`、`attackerTicks`，外加 `List<int>` 存层数（或直接由 `(lastTick)` 计算层数不存：存 `ids` + `stacks` + `lastTicks` 三个 `List<int>`，`CompExposeData` 里三次 `Scribe_Collections.Look` 序列化，简单可靠）。
  - 命中判定（放在 `Patch_AffixBarrierPreApplyDamage` 同一个低优先级 `PreApplyDamage` 扫描循环里，一次遍历同时处理 Barrier/Overload/Adaptive 三种词缀，性能最好）：
    - 取 `key = dinfo.Instigator?.thingIDNumber`（兼容小人、炮塔、投射物来源 Thing；`Instigator == null` 时不计，直接放行）。
    - 查平行列表找到 index：若 `now - lastTicks[idx] > affix.immunityResetTicks`，`stacks[idx] = 0`；然后先按**当前已累计概率** `p = Mathf.Min(affix.immunityMax, stacks[idx] * affix.immunityStep)` 掷 `Rand.Chance(p)`（“先掷后加”比原作“先加后掷”更温和，初版推荐先掷后加）。
    - 若免疫命中：`dinfo.SetAmount(0f); absorbed = true; return false;`（节流 mote 文字“适应免疫”）。
    - 未免疫或掷完都执行 `stacks[idx]++`、`lastTicks[idx] = now`；列表长度超 32 时清理过期条目（防长存档膨胀）。
  - 与过载无敌同时存在：若过载无敌窗口先生效已 `return false`，自适应不会重复掷骰也不会把免疫概率攒得离谱，符合预期。

### 5.2 EMP 冲击亡语词缀（P1-2）

- XML：defName `MMT_Affix_DeathEmp`，label `EMP殉爆`（或 `电磁殉爆`），`weight=7`、`minTierIndex=4`（B 段起）、`conflictGroup=""`、`rewardFactor=1.5`、`hexColor=#66CCFF`、`effectKind=DeathEmp`；参数 `empRadius=6`、`empStunTicks=180`、`empDamage=30`。
- `HediffComp_AffixDeathEmp`：重写 `public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit = null)`（与 `HediffComp_Kamikaze` 完全同一机制，由 HediffComp 原生回调驱动，零 Kill 补丁）。
  - 取 `Map map = parent.pawn?.Map`（注意死亡瞬间 pawn 可能还在地图上，参照 `HediffComp_Kamikaze` 的实现取 Map 方式；若 `Map == null` 直接 return）。
  - 遍历 `map.mapPawns.AllPawnsSpawned` 的副本或快照（先收集目标 List 再执行效果，防遍历中改集合）：跳过自身、`Dead`、与携带者**同派系或非敌对**（`FactionUtility.HostileTo(p.Faction, carrier.Faction)`）的目标；距离 `IntVec3Utility.DistanceTo(p.Position, pos) <= affix.empRadius`：
    - 若目标非机械（普通生物/人类）且有 `stances?.stunner`：`StunFor(affix.empStunTicks, carrier, false, true, false)`。
    - 若目标是机械体或炮塔/护盾单位：施加 `p.TakeDamage(new DamageInfo(DamageDefOf.EMP, affix.empDamage, 0f, -1f, carrier))`——**对机械用 EMP 伤害走原版逻辑**（原版 EMP 伤害对机械会转化为眩晕/瘫痪，比手写 stun 更兼容 `StunHandler`），注意不要在同一个目标上既 stun 又叠双重 EMP 导致过强；对机械只走 `TakeDamage(EMP)`，对生物只走 `StunFor` 或两者都走 EMP 伤害但降低数值——推荐统一走 `TakeDamage(DamageDefOf.EMP, empDamage)` 让原版自己处理人类 EMP 眩晕与机械 EMP 瘫痪，简洁且原版表现一致！仅需确认人类吃 EMP 伤害也会眩晕（原版 EMP 对人类 stun 由 `DamageWorker`/`StunHandler` 处理）。稳妥双保险写法：生物额外补 `StunFor` 时把 `empStunTicks` 只作用于无 `CompStunnable` 且非机械的 pawn 或按 XML 开关 `empAlsoStunBiologicals` 控制，默认开且时长 180t。
  - 视觉：复用原版 `Mote_ExplosionFlash` + `MoteMaker.ThrowMicroSparks` / `FleckMaker.ThrowMicroSparks` + 蓝色 `Mote_HeatGlow`（参照 `OnDeath` 的 mote 配方），音效用原版 EMP/电击音效 Def（`SoundDef` 有则用，`SoundDefOf` 存在的优先，如 `Explosion` 类或 `Shot_EMP` 相关，执行时核对实际 defName，不存在则不播音，不强写不存在的 SoundDef 字段）。

### 5.3 超频敢死队召唤增益（P1-3）

- 纯增益 Hediff `MMT_Hediff_VoidOverclock`（MMT 版命名如 `MMT_MechOverclockBuff`，label `虚空超频`）：
  - `HediffWithComps`、`isBad=false`、`everCurableByItem=false`；stage：
    - `<statOffsets><MoveSpeed>2.5</MoveSpeed></statOffsets>`（原版机械基础移速约 3~4，+2.5 已经很快，比原作 +3.5 略收敛）
    - `<statFactors><RangedWeapon_Cooldown>0.65</RangedWeapon_Cooldown><AimingDelayFactor>0.6</AimingDelayFactor></statFactors>`（用 factor 乘法写冷却/瞄准，注意原版 stat 的 factor/offset 应用顺序以 XML 其它现有 buff 写法为准）
    - 亡语殉爆：挂 `HediffCompProperties_Kamikaze`（现有类！字段 `damage=25`、`radius=2.5`、`deathDamageFactor=1`、`armorPenetration=0.2`、`timerDefName` 留它默认原值即可——先读 `EliteShield.cs:171-186` 与 `CompPostPostAdd` 看 `timerDefName` 是否为自爆兵计时器必需项；若 `timerDefName` 会导致非自爆兵种自动倒计时自爆，则**不要**直接挂原 `HediffComp_Kamikaze`，而是写个精简 `HediffCompProperties_DeathExplosion` 只做 `Notify_PawnDied` 单次爆炸）。**执行第一步先确认这一点，避免召出来 10 秒自己全炸光**。
- 挂载点：
  - `Source/MyModeTest/Quests/WorldBoss.cs` 阶段召唤波（`bossSummonWave` / `BossPhase` 召唤处）和 `BossSkillPool` 召唤类技能生成小怪之后：按 XML 配置的开关与概率给召唤出来的 `Pawn` `health.AddHediff` 本 Hediff。
  - 加 `MMTSettings.mechOverclockWaveEnabled`（默认 true，仅作用于 MMT 的 Boss 召唤波，不动原版袭击小怪，保证可控）。

### 5.4 一次性破盾护盾复用（P1-4）

- 执行时先读 `HediffComp_MMTShield`（`Source/MyModeTest/Raid/EliteShield.cs`）`TryAbsorb` 和 `CompPostTick`：确认 `regenPerSecond == 0` 时破盾进入 `breakDownticks` 后不会回充或重新满盾。
- 若现有逻辑只是“回充量为 0、瘫痪期后把 `Broken` 复位”导致半盾卡住或重满，则给 `HediffCompProperties_MMTShield` 加 `public bool permanentBreak;`（默认 `false` 完全不影响现有精英护盾/群体护盾）：`permanentBreak=true` 时护盾值归零后 `Broken` 永久保持，不再回充、不重置。
- 用途：作为 `MMT_EliteAffix` 的新 Comp 或 Boss 插件挂到特定机械 Boss/精英身上（容量按 `MaxHitPoints` 或固定 XML 值），为“先集火破盾、再输出本体”的 Boss 战服务。**不属于纯词缀池首批必抽项**，可先做底层字段备用。

---

## 6. P2 可选扩展规格（先做 P0/P1 再看是否需要）

### 6.1 主题机械袭击事件（P2-1）

- 不改原版机械 `PawnGroupMaker` 权重、不动 `maxPawnCostPerTotalPointsCurve`（防止破坏原版财富曲线与 MMT 现有袭击缩放 `raidEdlScalingEnabled`）。
- 新建独立 `IncidentDef`（如 `MMT_Incident_MechIronTide` 铁潮突袭、`MMT_Incident_MechFiringLine` 齐射阵线）：`category=ThreatBig`，`baseChance` 给小值（0.05~0.08），`minRefireDays` 45~60，自定义 `IncidentWorker`（放 `Source/MyModeTest/Quests/` 或新 `Raid/` 文件）：
  - `CanFireNowSub`：查 `MMTSettings.mechThemeRaidEnabled`（**默认 false**，符合 MMT“恶意事故类默认关”规则）+ 殖民地财富/EDL 位阶门槛（建议沿用 MMT `ProgressionProfile` 威胁点口径）。
  - 组波：用 `PawnGroupMakerParms` 指定 `groupKind` 或直接筛 `PawnKindDef`（原版机械 kind + `allow` 白名单筛选，**排除其它 Mod 超高 cost 异常单位**：加单兵种 `combatPower <= 上限` 与 `kindDef.combatPower > 0` 过滤，跨 Mod 机械只有明确白名单或 combatPower 合理范围内才抽，避免拉到其它 Mod 的 10 万战力隐藏 Boss）。
  - 可选给这批袭击兵挂 1 条低阶 MMT 词缀（调 `EliteAffixUtil.ApplyAffix` 显式指定，不走纯随机 `RollAffixes`）。

### 6.2 Boss 战利品「超频核心」单兵道具（P2-2）

- 若玩家反馈“打机械 Boss 只掉了装备模块、想要直接强化单台王牌机械”再做。
- 掉落挂钩：参照 `Patch_AffixKillLoot`（`EliteAffix.cs:748`，挂 `Pawn` 死亡后 `Postfix` 或 Boss 掉落集中点 `LootRoll`）对机械系 MMT Boss / S 段以上带词缀机械 Boss 按小概率掉 1 个核心物品（掉率进 XML/设置）。
- 使用方式：参照 `Collectibles` 超凡基因液（`CompTargetable_SinglePawn` + 自定义 `CompTargetEffect`）：目标限定 `target.RaceProps.IsMechanoid && target.Faction == Faction.OfPlayer`，每台机械最多带 1 个“战利品核心”类 Hediff（用标签或统一基类判定，已有则拒绝使用不销毁道具）。
- 核心词条池（与敌方隔离，`MMT_EliteAffixDef` 不混用，单独一套小 HediffDef 或独立 `MMT_MechCoreAffixDef`）：
  - 相位屏障（3 次 / 20 秒重置）、自适应免疫（步长 3% / 上限 30%）、应急超频（残血 35% 触发 5 秒移速+减伤，冷却 2 天）、战损自修（同网络自修但数值更高，作为单兵豪华版）。数值全部写各自 HediffDef XML stage/comp 字段。

---

## 7. 工程配套硬性清单（不做到位会红校验或炸档）

### 7.1 `MMTSettings` 开关与设置界面

- `Source/MyModeTest/Core/MMTSettings.cs` 新增字段（在 `ExposeData` 用 `Scribe_Values.Look` 同步写上，旧档给默认值安全）：
  - `mechAffixExpandEnabled = true`（新机制词缀总开关：关闭时 `RollAffixes` 构建候选池处跳过本批新增 `MMT_EliteAffixDef`——给 `MMT_EliteAffixDef` 加一个 `public string poolGroup = "";` 字段，老 10 条留空，新 4 条填 `"mechCalamity"`，开关只过滤 `poolGroup == "mechCalamity"`，简单且不会误伤老词缀）。
  - `mechHubNetworkModulesEnabled = true`（集控网络模块效果开关，关闭时立即清除已发协议 Hediff）。
  - `mechOverclockWaveEnabled = true`（Boss 召唤物超频增益开关）。
  - `mechThemeRaidEnabled = false`（主题机械袭击事件开关，默认关）。
- `Source/MyModeTest/Core/MyModeTestMod.cs` `DoSettingsWindowContents`（L68 起，`Listing_Standard list`）：在现有分组（建议放「难度与词缀」或新建「机械灾厄机制」分组，先看该文件现有分组 label 风格跟随）添加 `list.CheckboxLabeled` 对应 4 个开关。界面 label 中文写清含义与默认状态。

### 7.2 贴图与 Boss HUD 图标（强校验卡点）

- Boss 血条词缀图标命名规则已由 `BossHud.cs:137` 写死：`"UI/BossHud/" + affix.defName.Replace("MMT_Affix_", "MMT_AffixIcon_")`。
  - 因此每个新词缀必须有对应 PNG（文件名必须与映射完全一致）：
    - `1.7/Textures/UI/BossHud/MMT_AffixIcon_PhaseBarrier.png`
    - `1.7/Textures/UI/BossHud/MMT_AffixIcon_OverloadCore.png`
    - `1.7/Textures/UI/BossHud/MMT_AffixIcon_AdaptiveImmunity.png`
    - `1.7/Textures/UI/BossHud/MMT_AffixIcon_DeathEmp.png`
  - `elite_affixes.py`（约 L205）直接查文件存在，运行时的“缺图回退”不能豁免校验。先用 Python Pillow 画 32×32 或 64×64 简洁占位图标（几何图形+配色与 `hexColor` 一致），同时新建 `docs/mmt-mech-reinforce-texture-prompts.md` 写 AI 出图提示词（图标元素先详述：屏障六边形护盾纹、过载核心齿轮裂纹红光、自适应渐变波纹盾、EMP 磁暴电弧环），后续终稿覆盖同名文件并在提示词文档标记已出图。模块物品图标同理（若新建独立 `texPath` 文件则补占位图；若初版复用现有模块贴图路径可不新增 PNG）。

### 7.3 `elite_affixes.py` 必改点（`tools/validate/elite_affixes.py`）

已核实现有断言位置，漏改任何一项都会校验失败：
1. `EXPECTED_AFFIXES` 列表（L33-36）目前精确断言 `set(affixes) == set(EXPECTED_AFFIXES)`（L66）：把新词缀 defName 加进去。
2. `conflictGroup` 合法集合（L91 附近，当前为 `trigger/stat/sustain/aura/skill`）：
   - 若按本文方案 A 全部复用 `trigger` / `stat` / `""`，确认脚本对空串 `""` 的处理（若脚本强制非空，则给 EMP 亡语与自适应免疫选一个合适已有组，如自适应归 `stat`、EMP 亡语也可归 `sustain` 或调整脚本允许空串——**推荐直接扩展脚本允许空串或加新组并补足同组成员，改脚本时读 L85-135 完整上下文再改**）。
   - 保留“同组至少 2 条”语义检查（L130），别为省事删掉这条有效检查。
3. `minTierIndex ∈ [2,8]` 且对应位阶 `affixChance > 0`：本文给的 `4` 和 `6` 均满足（B 段 `affixChance=0.5`、S 段 `0.7`，已核对 `mmt-boss-tier-design.md` 与 XML 一致）。
4. `effectKind` 字段-类型一致性分支：新增 `Barrier`（需 `barrierCharges>0`、`barrierResetTicks>=0`）、`Overload`（需 `overloadTriggerHpPct ∈ (0,1)`、`overloadInvulnTicks>0`、`overloadSurgeMaxStacks>0` 且窗口 Hediff `MMT_OverloadWindow` 存在）、`AdaptiveImmunity`（需 `immunityMax>0`、`immunityStep>0` 且 `immunityStep<=immunityMax`）、`DeathEmp`（需 `empRadius>0`、`empStunTicks>0`）。
5. `MMT_Hediffs_EliteAffix.xml` 的 `MMT_EliteAffix` `<comps>` 新增检查：确保挂上了 `HediffCompProperties_AffixBarrier` / `HediffCompProperties_AffixOverload` / `HediffCompProperties_AffixAdaptive` / `HediffCompProperties_AffixDeathEmp`，且 `EliteAffixCombat.cs` 含对应实现与 `PreApplyDamage`/`Notify_PawnDied` 接线 token。
6. 新图标 PNG 存在性（把 `EXPECTED_AFFIXES` 扩充后原有 L205 循环会自动检查所有新词缀图标——确认循环遍历的是 `affixes` 而非旧硬编码列表即可）。

### 7.4 其它校验套件同步

- `tools/validate/mechcontrol.py`：核心建筑 `slotLimits` 新 key 与上限断言；`MechControlHub`（或 `MechControlNetwork.cs`）包含同步函数、`TryGetHub`/`GetOverseer` 与信号刷新 token。
- `tools/validate/modules.py`：若它对模块 `slotKey` 有白名单或统计断言，把 `MechNetRepair` / `MechNetBarrier` / `MechNetOverclock` 与 `ModuleEffectKeys` 新 key 加进去；新模块配方/贴图存在性。
- `tools/validate/settings.py`：新 `MMTSettings` 字段与界面 checkbox 接线。
- 实施时验证命令（在 `D:\project\rw` 下运行）：
  ```bash
  dotnet build Source/MyModeTest/MyModeTest.csproj
  PYTHONIOENCODING=utf-8 python tools/validate_new.py elite_affixes mechcontrol modules settings
  ```
  若修改了迷宫 Boss 词缀权重影响迷宫测试，补跑 `python tools/validate_new.py maze` 与 `python tools/validate_mod.py`（旧链冻结校验，确认未误碰旧文件）。

### 7.5 性能与存档安全约束

- 扫描频率：所有词缀 Comp 的周期逻辑一律挂 `CompPostTick` 并用 `Find.TickManager.TicksGame % N == 0` 或 `IsHashIntervalTick` 节流（N ≥ 30），禁止每 tick 遍历 `mapPawns.AllPawnsSpawned`；光环/网络同步这类大范围遍历 N ≥ 120~250。
- 伤害补丁：每击只跑一次扫描（把 Barrier/Overload/Adaptive 合并到一个 Prefix 循环里按 `effectKind` 分支），不要写 3 个独立 Patch 各自遍历 `hediffs`。`PreApplyDamage` 热路径上禁止 `Log.Message` 或拼字符串。
- 静态缓存：`DefDatabase` 查表结果可静态缓存 `HediffDef`/`MMT_EliteAffixDef` 引用，但按 `GameComponent`/`Game` 生命周期或 `Mod` 加载后缓存即可，**存档相关的层数/冷却/计时全部放 Hediff/Comp 实例并 `ExposeData`**，禁止存静态 `Dictionary<Pawn, ...>` 导致换档串档。
- 不碰 `Pawn.Kill` Prefix 强拦、不碰 `ShouldBeDead` 全局改判、不碰 JIT/内存补丁；亡语只用 `HediffComp.Notify_PawnDied`。

---

## 8. 明确不采纳清单（后续执行勿改道照抄原作）

| 原作机制 | 不采纳原因 | MMT 替代方案 |
|---|---|---|
| `Guardian*` / `ContinuitySupervisor` / `ShieldWriteBarrier` / `DeveloperRuntimeBlocker`（拦 `Kill`/`Destroy`/字段直写回滚、JIT/IL 入口审计改写） | 体量巨大、与 MMT 自带免死（超凡免死、生命备份核心）和 `BossKernel` 冲突，极易引发死循环或误杀玩家正常击杀手段 | 用 `BossKernel`（`ShouldBeDead`/`ShouldBeDowned`）+ `PreApplyDamage` 单次伤害上限或滑窗限伤（仅个别世界 Boss 专用且写明 UI 提示） |
| 虚空压制：10 层叠满摘除目标全部非外伤 Hediff 3 分钟 | 打玩家会洗掉 Isekai 星座特质、MO 亲和/法师身份、超凡基因被动；打敌方直接废掉其它 Mod Boss 机制 | 若想要压制主题，降级成短时纯数值减益（如 `MMT_MechErosion` Hediff：叠层最多 5 层，每层 `IncomingDamageFactor` +0.04、`TendQuality` 不动、禁疗不做或只做护盾回充 -50% 用 `HediffComp` 处理护盾，持续 15~20 秒，过期自删） |
| 超级 Boss 每次命中附目标最大生命 1% 真伤 + 挨打反晕人 1s / 反晕炮塔 10s | 无视减伤真伤直接穿透 MMT 保护的减伤构筑（下限 0.2 等于失效）；反晕炮塔 10 秒对阵地流是纯负反馈 | 想要“反近战”用已有的 `thornsFactor`（荆棘词缀）或短 CD 击退小技能（Boss 技能池 `BossSkillPool` 里做可预警主动技）；EMP 亡语已提供针对护盾/机械的反制 |
| 过载 50 层 +250% 且挡秒杀再 +10 层续 10s 无敌 | 数值平方级膨胀、无敌滚雪球 | 上限 20 层、窗口固定不续杯（或续杯总时长也设上限），层数 XML 硬顶 |
| 全局 `maxPawnCostPerTotalPointsCurve = 99999` + 按财富百万给小兵发词条 | 破坏原版威胁点与 MMT 的 `raidEdlScalingEnabled` / 财富曲线，低财富可能刷高阶爹 | 全部走 `MMT_ProgressionTiers.xml` 位阶门槛与 `affixCountRange`；主题机械编成走独立 Incident（默认关） |
| 超级 Boss 每秒 5% 滑窗承伤上限泛化到普通 Boss | 玩家打高强化 Boss 时感觉伤害被凭空吞掉，除非明确展示否则体验很差 | 不放进普通词缀池；如终局世界 Boss 需要，做在专属 Boss Comp 并在 `BossHud`/描述明示 |

---

## 9. 分阶段实施步骤（后续执行按此顺序开工）

### Phase 1：P0 词缀两件套（相位屏障 + 过载核心）+ 总开关

1. `MMT_EliteAffixDef` 加字段（含 `poolGroup`），`MMTAffixKind` 尾追加 `Barrier, Overload`。
2. 新建 `Source/MyModeTest/Quests/EliteAffixCombat.cs`：实现 `HediffCompProperties_AffixBarrier`/`HediffComp_AffixBarrier`、`HediffCompProperties_AffixOverload`/`HediffComp_AffixOverload`、统一低优先级 `PreApplyDamage` 补丁（无敌优先于格挡，格挡/无敌后叠过载层逻辑按 §4.3 理顺）。
3. XML：`MMT_EliteAffixes.xml` 加 `MMT_Affix_PhaseBarrier`、`MMT_Affix_OverloadCore`（按本文表格，注意 `poolGroup` 填 `mechCalamity`）；`MMT_Hediffs_EliteAffix.xml` 给 `MMT_EliteAffix` 的 `comps` 补两个 Comp Properties，新增窗口 Hediff `MMT_OverloadWindow`（带 `HediffCompProperties_Disappears`，移速 stage 写 XML）。
4. 设置：`MMTSettings.cs` / `MyModeTestMod.cs` 加 `mechAffixExpandEnabled`，`EliteAffixUtil.RollAffixes` 池构建处按 `poolGroup` 过滤。
5. 贴图：Pillow 生成 `MMT_AffixIcon_PhaseBarrier.png`、`MMT_AffixIcon_OverloadCore.png` 占位，写 `docs/mmt-mech-reinforce-texture-prompts.md`。
6. 校验：更新 `tools/validate/elite_affixes.py`（`EXPECTED_AFFIXES`、字段类型断言、Comp 接线）与 `settings.py`。
7. 跑 `dotnet build Source/MyModeTest/MyModeTest.csproj` 与 `python tools/validate_new.py elite_affixes settings`，全绿后更新本文状态（如标“Phase 1 已实施”）。

### Phase 2：P0 集控网络协议模块（己方机械三协议）

1. `ModuleEffectKeys` 加新 key；`MMT_Buildings_MechControl.xml` `slotLimits` 加 `MechNetRepair`/`MechNetBarrier`/`MechNetOverclock`（各 max=1）并更新建筑描述。
2. `MMT_Items_MechControlModules.xml` 加 3 个 `ModuleExtension` 模块物品（`scaleWithRarity=false`），`MMT_Recipes_MechControl.xml` 加制造配方（材料 defName 执行时核实，挂现有机械研究）。
3. 新建 `Source/MyModeTest/Raid/MechControlNetwork.cs`：`Hediff_MMTMechProtocol`（含 `sourceCoreThingId`）、自修/屏障/超频协议 Hediff 与 Comp、协议同步器与屏障 `PreApplyDamage` 吸收（可并入 Phase 1 的统一 Prefix 或独立 `Priority.Low` Prefix）；在 `CompMechControlHub` 的 `CompTickInterval` 与 `SignalModulesChanged` 分支接入同步。
4. XML 新增协议 HediffDef（`MMT_Hediffs_MechNetwork.xml`），模块贴图占位或复用现有贴图（若新建文件则生成 Pillow 占位 + 提示词）。
5. 设置加 `mechHubNetworkModulesEnabled` 并接界面。
6. 更新 `tools/validate/mechcontrol.py`、`modules.py`、`settings.py`，跑 build + `mechcontrol modules settings` 校验。

### Phase 3：P1 扩充（自适应免疫 + EMP 亡语 + 超频敢死队 + 一次性破盾核对）

1. 词缀侧：`MMTAffixKind` 尾追加 `AdaptiveImmunity, DeathEmp`，`MMT_EliteAffixes.xml` 加两条新词缀（确定好合法 `conflictGroup`），`EliteAffixCombat.cs` 加两个 Comp 并把自适应免疫并入统一 `PreApplyDamage` 扫描循环；EMP 亡语实现 `Notify_PawnDied`（统一用原版 `DamageDefOf.EMP` 结算 + 必要的生物眩晕保险）。补 2 张 `MMT_AffixIcon_*` 占位图与提示词，更新 `elite_affixes.py` 的 `EXPECTED_AFFIXES` 与字段断言。
2. 超频敢死队：先核实 `HediffComp_Kamikaze` 的 `timerDefName` 是否会导致倒计时自爆（会则写纯亡语爆炸 Comp），新建 `MMT_MechOverclockBuff` HediffDef，在 `WorldBoss.cs` 阶段召唤波（和可选的 Boss 召唤技能）处按开关挂载，加 `mechOverclockWaveEnabled` 设置。
3. 一次性破盾：核对 `HediffComp_MMTShield` `regenPerSecond=0` 行为，必要时加 `permanentBreak` 字段（默认 false 不影响旧护盾），在精英护盾校验或新套件里补断言。
4. 跑 build + `elite_affixes settings bossskillpool` 等相关校验。

### Phase 4（按需）：P2 主题机械袭击事件与单兵战利品核心

- 依 §6 执行，默认开关策略不变（袭击事件默认关），完成后跑 `settings`、`enemypools`（若涉及兵种池扫描）及迷宫相关校验。
