 # MMT 召唤兽 Boss（硬依赖 RimWorld: Summons）

> 手工维护的架构文档。原作：`D:\SteamLibrary\steamapps\workshop\content\294100\3843714467`
> （RimWorld: Summons，Shuruna，**已获授权**）。
> 反编译参照：`docs/temp/summons_src/RimWorldSummons.decompiled.cs`（临时产物，勿在正式文档引用）。

## 架构（2026-12-11 重构）

**之前**：自研移植 10 只 Boss（MMT 种族/PawnKind/AbilityDef/ThinkTree/演出 C# 六件套）。
技能演出与原作差距大、维护成本高，已全部下线删除。

**现在**（2026-12-17 二次重构）：硬依赖原作 mod，但 Boss 改用 **MMT 全自建克隆 race/PawnKind**
（`MMT_SummonBoss_Varkhan` 等，生成物）——只借原作的贴图与技能 JobDriver/静态方法演出，
身体改为单核心结构（见 `BossKernel.cs`），原作 XML 零补丁零改动。MMT 只保留两层薄代码：

1. **AI 决策层** `Source/MyModeTest/SummonBoss/SummonBossAI.cs`（`CompSummonBossAI`）：
   - `CompTickInterval(30)` 周期决策，只服务敌对阵营 Boss（玩家阵营召唤物保持原作手动玩法）；
   - 冷却读原作 `CompSummoned` 的公开字段 `basicReadyTick/specialReadyTick/natureReadyTick`
     （**AI 只读**，写回由原作 JobDriver/静态方法自己负责）；
   - 技能触发表按克隆 race defName（`MMT_SummonBoss_*`）硬编码（21 个走 job + 7 个直接调静态方法，
     触发路径与原作 gizmo 完全相同：`TryTakeOrderedJob(JobMaker.MakeJob(SummonsDefOf.Summons_X, target))`）；
   - 终章（Ecstasy）原作靠 bond 充能，敌对 Boss 无 bond：MMT 用 `finaleDelayTicks`（进战 3600）
     + `finaleCooldownTicks`（18000）自定节奏；终章 driver 写的 `leaveAtTick` 对敌对 Boss 不生效
     （看门狗只扫玩家阵营），放完不离场继续战斗；
   - 跳过：MercenaryPrice（强依赖 bond 必 NRE+弹窗）、SkyFlight（纯手动运载）、
     MasterHand（目标须 IsColonist）；
   - Sisters 终章 PolarNight：原作 `SisterOf` 走 bond，敌对 Boss 找不到姐妹——
     AI 自行在图上找另一只存活姐妹，照原作顺序分别派 `Summons_PolarNightJoin`/`Summons_PolarNight` 双 job。
   - **Dev 操控**：技能表同时服务手动施放——`DevSkillList()`（含冷却剩余展示）+ `DevCast/DevCastInteractive()`
     （无视 AI 节奏与冷却门禁，施放仍走原作 JobDriver/静态方法）；DevMode 下选中敌对 Boss 显示
     技能 gizmo 面板（`CompGetGizmosExtra`，玩家阵营不注入以免与原作 gizmo 重复），
     Debug 菜单「MMT Boss → 操控放技能」对召唤兽 Boss 走本 API（`BossSummoner.cs` 的 `DevBossControl`）。
2. **克隆生成器** `tools/build_mmt_summon_bosses.py`（`--write`/`--check` 幂等），双产物：
   - `1.7/Defs/ThingDefs_Races/MMT_Races_SummonBoss.xml`：11 个克隆 race（`MMT_SummonBoss_*`），
     原作 CompSummoned/Glower comps 与 Presence/SummonFx/Nature/Blow/Stride modExtensions 全保留，
     另挂 `CompProperties_SummonBossAI` + `CompProperties_MMTBossEntrance`（登场音效用原作的
     `Summons_X_Entrance`）+ `DefModExtension_MMTBossKernel`；身体=共享单核心 `MMT_Body_BossCore`，
     PainShockThreshold 999；总血量按原作身体 Σ hitPoints 换算 baseHealthScale；
     姐妹（Seylune/Vaelith）经 `Summons_SisterBase` 基类深合并。
   - `1.7/Defs/PawnKindDefs/MMT_PawnKinds_SummonBoss.xml`：11 只克隆 kind，drawSize 翻倍 +
     `DefModExtension_MMTMonsterFaction` → BossPool 路由进 MMT 魔物派系 +
     `LordJob_AssaultColony` 主动进攻（战斗移动/近战由 LordDuty 子树驱动）+ 中文名写死。
3. **投放**：Dev Boss 召唤器白名单（`ThingDefs_Buildings/MMT_Buildings_Dungeon.xml`）
   用 `MMT_SummonBoss_*` defName；C# 零改动（BossPool 白名单+全库扫描链路原样复用）。

## 敌对 Boss 化的关键约束（反编译核实）

- **必须分配敌对阵营**：`SummonUtility.IsFoe` 走 `GenHostility.HostileTo`，Faction==null 时全 false 不索敌。
- **敌对 Boss 不显示技能 gizmo 属原作设计**：`CompSummoned.CompGetGizmosExtra` 硬门禁
  `Faction != Faction.OfPlayer` 或无 bond 即 `yield break`，技能图标只对玩家阵营已 bond 召唤物可见；
  MMT 侧用 `CompSummonBossAI` 的 DevMode gizmo/Dev 操控 API 补测试通道（见上），不向玩家暴露敌方技能按钮。
- **禁止走原作生成入口** `SummonUtility.Spawn/TryCall/Bind`：强制玩家阵营且 bond 缺失会 NRE；
  玩家阵营+无 bond 的召唤兽会被原作看门狗 20 tick 内没收（DeSpawn+PassToWorld）。MMT 走自己的
  `PawnGenerator.GeneratePawn` + `GenSpawn.Spawn` + 敌对阵营。
- Azrakh 是 anchored 站桩 Boss：原作有 StartPath 拦截补丁（禁止寻路），AI 不要给它派移动类 job；
  其 ThinkTree `Summons_Anchored` 的 `JobGiver_AnchoredFire` 无阵营门槛，敌对状态照常眼束输出。
- Boss 不会攻击玩家自己召唤的原作召唤物（`IsFoe` 豁免 IsSummon）——可接受的边界行为。
- 敌方 Varkhan 的 Rekindle 被动会给玩家木柴燃料设施加燃料（原作阵营判断如此），无害，不处理。

## 校验与测试

- 静态：`PYTHONIOENCODING=utf-8 python tools/validate_new.py summonbosses`
  （依赖声明/生成器幂等/克隆 race 与 kind 11 只全覆盖/白名单/AI 技能表 defName 与原作 XML 对齐，原作目录缺失时跳过原作核对）。
- 游戏内（需启用原作 mod）：Dev Boss 召唤器召 Varkhan（EmberRock/Doomstar 自动放）、
  Azrakh（站桩眼束+AbyssHold/Worldbreak）、Sisters 两只同框（PolarNight 联动）、
  Eiravel（治疗友军）；确认无红字、Boss 不消失、放完终章不离场。
  DevMode 下选中敌对 Boss 可见技能 gizmo；Debug 菜单「MMT Boss → 操控放技能」可逐个手动触发。

## 存档兼容

旧档残留的 `MMT_Boss*` 技能/`MMT_Summon*` hediff 引用读档时出红字并被游戏丢弃，不崩
（代码全走 GetNamedSilentFail）。个人开发档接受此代价，不保留废弃 def 壳。
