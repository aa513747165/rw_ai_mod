using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace MyModeTest
{
    // 世界 Boss 事件（mmt-progression-difficulty-design.md §5.3）：殖民地段位 SSS 解锁；
    // 触发 = 委托池低权重 + 每年至多 1 次事件兜底；15~60 格建 Site（28 天过期 = 7 天接受期 + 21 天完成期）；
    // Boss = MMT 魔物派系熔火元素领主，挂 §5.1 世界 Boss 行缩放（severity 9）+ 固定 3 条词缀
    // + Hediff_MMTWorldBoss 阶段化（P1 常规 / P2<60% 大招+召唤波 / P3<30% 狂暴词缀）+ 渲染放大 ×1.5。

    /// <summary>阶段化 Boss hediff 接口：CurrentPhase（1-3）由 HediffComp_BossPhase 维护，
    /// 血条 HUD 经此接口显示阶段徽记（世界 Boss 与通用段位 Boss 通吃，mmt-boss-tier-design §5.2）。</summary>
    public interface IMMTBossPhaseHediff
    {
        int CurrentPhase { get; set; }
    }

    /// <summary>世界 Boss 阶段 hediff：CurrentPhase（1-3）由 HediffComp_BossPhase 维护，血条 HUD 读它显示阶段标记。</summary>
    public class Hediff_MMTWorldBoss : HediffWithComps, IMMTBossPhaseHediff
    {
        /// <summary>当前阶段（存档字段）。</summary>
        public int CurrentPhase = 1;

        int IMMTBossPhaseHediff.CurrentPhase
        {
            get { return CurrentPhase; }
            set { CurrentPhase = value; }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref CurrentPhase, "worldBossPhase", 1);
        }
    }

    /// <summary>通用段位 Boss 阶段 hediff（S/SS/SSS 段，ApplyBossRank 挂接；与世界 Boss 同构但 tierDriven，
    /// 阶段特性按 BossRank severity 查位阶表）。</summary>
    public class Hediff_MMTBossPhase : HediffWithComps, IMMTBossPhaseHediff
    {
        /// <summary>当前阶段（存档字段）。</summary>
        public int CurrentPhase = 1;

        int IMMTBossPhaseHediff.CurrentPhase
        {
            get { return CurrentPhase; }
            set { CurrentPhase = value; }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref CurrentPhase, "bossPhase", 1);
        }
    }

    /// <summary>世界 Boss 阶段化参数（XML 可配，见 MMT_Hediffs_BossRank.xml）。</summary>
    public class HediffCompProperties_BossPhase : HediffCompProperties
    {
        /// <summary>P2 解锁 HP% 阈值（低于此值进入 P2）。</summary>
        public float phase2HpPct = 0.6f;
        /// <summary>P3 狂暴 HP% 阈值。</summary>
        public float phase3HpPct = 0.3f;
        /// <summary>P1 授予技能（常规）。</summary>
        public List<string> p1Abilities;
        /// <summary>P2 追加技能（大招）。</summary>
        public List<string> p2Abilities;
        /// <summary>P2 召唤小怪波 PawnKindDef defName 与数量。</summary>
        public string summonWaveKindDefName;
        public int summonWaveCount = 3;
        /// <summary>P3 激活的狂暴词缀 defName。</summary>
        public string berserkAffixDefName;

        /// <summary>tierDriven（mmt-boss-tier-design §5.2，通用段位 Boss 用）：阶段特性按 BossRank severity
        /// 查位阶表——召唤波仅在 bossSummonWave 段触发（SS/SSS）；召唤物未指定 summonWaveKindDefName 时
        /// 由代码从 Boss 派系战斗组选非 Boss 限时随从（不再克隆 Boss 自身），池空回退原版小怪；
        /// false（世界 Boss）时完全按本 props 的固定参数走。</summary>
        public bool tierDriven;

        /// <summary>tierDriven 且 SSS 段（位阶表 bossSkillCount ≥ 3）时，P2 从 Boss 技能池追加授予的技能数。</summary>
        public int p2PoolAbilityCount;

        public HediffCompProperties_BossPhase()
        {
            compClass = typeof(HediffComp_BossPhase);
        }
    }

    /// <summary>阶段化 Comp：每 30 tick 按 HP% 切阶段——P1 常规技能；P2 解锁大招+召唤小怪波；
    /// P3 狂暴词缀激活（技能经 hediff 授予，ThinkTree 不变）。阶段切换一次性结算，读档后按当前 HP 重新评估。</summary>
    public class HediffComp_BossPhase : HediffComp
    {
        private const int Interval = 30;

        /// <summary>阶段召唤小怪的存活时长（30000 tick = 0.5 游戏天），到期由召唤时限 Comp 自动消散。</summary>
        private const int PhaseWaveDurationTicks = 30000;

        private bool p1Applied;
        private bool p2Applied;
        private bool berserkApplied;

        private HediffCompProperties_BossPhase Props
        {
            get { return (HediffCompProperties_BossPhase)props; }
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (Find.TickManager.TicksGame % Interval != 0)
            {
                return;
            }
            Pawn pawn = parent.pawn;
            if (pawn == null || pawn.Dead)
            {
                return;
            }
            float hp = pawn.health.summaryHealth.SummaryHealthPercent;
            int phase = hp <= Props.phase3HpPct ? 3 : hp <= Props.phase2HpPct ? 2 : 1;
            IMMTBossPhaseHediff phaseHediff = parent as IMMTBossPhaseHediff;
            if (phaseHediff != null)
            {
                phaseHediff.CurrentPhase = phase;
            }
            if (!p1Applied)
            {
                p1Applied = true;
                GrantAbilities(Props.p1Abilities);
            }
            if (phase >= 2 && !p2Applied)
            {
                p2Applied = true;
                GrantAbilities(Props.p2Abilities);
                // tierDriven：SSS 段（bossSkillCount ≥ 3）P2 从技能池追加授予（§5.2）
                MMT_ProgressionTierDef tier = TierOf(pawn);
                if (Props.tierDriven && tier != null && tier.bossSkillCount >= 3 && Props.p2PoolAbilityCount > 0)
                {
                    BossSkillPool.GrantBossSkills(pawn, tier.tierIndex, Props.p2PoolAbilityCount);
                }
                // tierDriven：仅 bossSummonWave 段（SS/SSS）召唤；固定模式照旧召唤
                if (!Props.tierDriven || tier == null || tier.bossSummonWave)
                {
                    SpawnWave(pawn);
                }
            }
            if (phase >= 3 && !berserkApplied)
            {
                berserkApplied = true;
                ApplyBerserk(pawn);
            }
        }

        /// <summary>tierDriven 模式下按 BossRank severity 查位阶表（无段位信息返回 null，按固定参数处理）。</summary>
        private MMT_ProgressionTierDef TierOf(Pawn pawn)
        {
            if (!Props.tierDriven)
            {
                return null;
            }
            int rank = EliteAffixUtil.BossRankOf(pawn);
            return rank >= 0 ? ProgressionProfile.TierByIndex(Mathf.Min(rank, 8)) : null;
        }

        /// <summary>授予技能（已有同名技能跳过，读档重复评估安全）。</summary>
        private void GrantAbilities(List<string> abilityDefNames)
        {
            if (abilityDefNames == null || parent.pawn?.abilities == null)
            {
                return;
            }
            foreach (string defName in abilityDefNames)
            {
                AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(defName);
                if (def != null && parent.pawn.abilities.GetAbility(def) == null)
                {
                    parent.pawn.abilities.GainAbility(def);
                }
            }
        }

        /// <summary>P2 召唤小怪波：在 Boss 身边刷若干限时小怪（派系随 Boss）。
        /// 优先用 summonWaveKindDefName 指定的 kind；未指定（通用 MMT_BossPhase tierDriven 默认）时从 Boss 派系
        /// 战斗组选非 Boss 随从池随机混编，不再取 boss.kindDef 克隆自身；派系池为空回退原版小怪。</summary>
        private void SpawnWave(Pawn boss)
        {
            if (boss == null || boss.Map == null)
            {
                return;
            }
            PawnKindDef fixedKind = Props.summonWaveKindDefName.NullOrEmpty()
                ? null
                : DefDatabase<PawnKindDef>.GetNamedSilentFail(Props.summonWaveKindDefName);
            List<PawnKindDef> followerPool = fixedKind == null ? CollectWaveFollowerPool(boss) : null;
            HediffDef durationDef = MMTSummonUtil.SummonAnimalHediff;
            for (int i = 0; i < Props.summonWaveCount; i++)
            {
                PawnKindDef kind = fixedKind != null
                    ? fixedKind
                    : followerPool != null && followerPool.Count > 0 ? followerPool.RandomElement() : null;
                if (kind == null)
                {
                    // 派系无可用战斗组时（如 MMT_Monster 魔物派系 pawnGroupMakers 为空）回退原版战斗小怪：
                    // 机械 Boss 用机械剪刀手，非机械用 Megascarab（CP 低、无武器需求、原版通用怪）
                    bool mechanoidBoss = boss.RaceProps != null && boss.RaceProps.IsMechanoid;
                    kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(mechanoidBoss ? "Mech_Scyther" : "Megascarab");
                }
                // 兜底防自克隆：任何分支都绝不刷 Boss 自身 kind
                if (kind == null || kind == boss.kindDef)
                {
                    continue;
                }
                Pawn add;
                // 波次刷怪为固定召唤物，压栈抑制敌方装备预算缩放（防高财富局小怪拿超预算装备）
                EnemyGearBudgetUtil.PushSuppress();
                try
                {
                    add = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, boss.Faction,
                        PawnGenerationContext.NonPlayer, boss.Map.Tile, mustBeCapableOfViolence: true));
                }
                finally
                {
                    EnemyGearBudgetUtil.PopSuppress();
                }
                if (add == null)
                {
                    continue;
                }
                IntVec3 cell;
                if (!CellFinder.TryFindRandomSpawnCellForPawnNear(boss.Position, boss.Map, out cell, 6))
                {
                    cell = boss.Position;
                }
                GenSpawn.Spawn(add, cell, boss.Map);
                if (add.Faction == null)
                {
                    add.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.ManhunterPermanent);
                }
                else if (boss.Faction != null && add.Faction == boss.Faction)
                {
                    // 挂入 Boss 所在 Lord，随从才会围绕 Boss 驻守/协防而非各自游荡
                    Lord lord = boss.GetLord() ?? boss.Map?.lordManager?.LordOf(boss);
                    lord?.AddPawn(add);
                }
                // 挂限时召唤 Hediff（照 SkillSummon.SummonAnimal 用法填 comp.ticksLeft）：
                // HediffComp_MMTSummonAnimal.CompPostTickInterval 每 tick 扣减，归零后 Pawn.Destroy(Vanish) 消散
                if (durationDef != null)
                {
                    Hediff duration = HediffMaker.MakeHediff(durationDef, add);
                    HediffComp_MMTSummonAnimal durationComp = duration.TryGetComp<HediffComp_MMTSummonAnimal>();
                    if (durationComp != null)
                    {
                        durationComp.ticksLeft = PhaseWaveDurationTicks;
                    }
                    add.health.AddHediff(duration);
                }
            }
        }

        /// <summary>从 Boss 派系 pawnGroupMakers 的战斗组收集普通随从候选：CP 20~200、isFighter、非 Boss、
        /// 非 MMT 两系克隆 Boss、不禁止入任务，且通过 FactionSupportsKind 校验；排除 Boss 自身 kind。</summary>
        private static List<PawnKindDef> CollectWaveFollowerPool(Pawn boss)
        {
            List<PawnKindDef> result = new List<PawnKindDef>();
            List<PawnGroupMaker> makers = boss.Faction?.def?.pawnGroupMakers;
            if (makers == null)
            {
                return result;
            }
            foreach (PawnGroupMaker maker in makers)
            {
                if (maker?.options == null || maker.kindDef == null)
                {
                    continue;
                }
                if (maker.kindDef != PawnGroupKindDefOf.Combat
                    && !(maker.kindDef.Worker is PawnGroupKindWorker_Normal))
                {
                    continue;
                }
                foreach (PawnGenOption o in maker.options)
                {
                    PawnKindDef k = o?.kind;
                    if (k == null || k.defName == null || !k.isFighter
                        || k.combatPower < 20f || k.combatPower > 200f
                        || k.isBoss || k == boss.kindDef
                        || k.defName.StartsWith("MMT_MOBoss_")
                        || k.defName.StartsWith("MMT_SummonBoss_")
                        || k.RaceProps == null || k.RaceProps.neverIncludeInQuests
                        || result.Contains(k))
                    {
                        continue;
                    }
                    if (!BossPool.FactionSupportsKind(boss.Faction, k))
                    {
                        continue;
                    }
                    result.Add(k);
                }
            }
            return result;
        }

        /// <summary>P3 狂暴：挂狂暴词缀并立即置为激活状态。</summary>
        private void ApplyBerserk(Pawn boss)
        {
            if (Props.berserkAffixDefName.NullOrEmpty())
            {
                return;
            }
            MMT_EliteAffixDef affix = DefDatabase<MMT_EliteAffixDef>.GetNamedSilentFail(Props.berserkAffixDefName);
            if (affix == null)
            {
                return;
            }
            EliteAffixUtil.ApplyAffix(boss, affix);
            foreach (Hediff h in boss.health.hediffSet.hediffs)
            {
                if (h is Hediff_MMT_Affix affixHediff && affixHediff.affixDefName == affix.defName)
                {
                    affixHediff.triggerActive = true;
                }
            }
        }

        public override void CompExposeData()
        {
            Scribe_Values.Look(ref p1Applied, "p1Applied");
            Scribe_Values.Look(ref p2Applied, "p2Applied");
            Scribe_Values.Look(ref berserkApplied, "berserkApplied");
        }
    }

    /// <summary>Boss 渲染放大（mmt-progression-difficulty-design §5.3 + mmt-boss-tier-design §3）：
    /// postfix GraphicFor 缩放 drawSize——世界 Boss 特判 ×1.5 保留；其余按 BossRank severity
    /// 读位阶表 bossRenderScale（F~D=1.0 不放大 … SSS=×1.5）。不改 def。</summary>
    [HarmonyPatch(typeof(PawnRenderNode), nameof(PawnRenderNode.GraphicFor))]
    public static class Patch_WorldBossRenderScale
    {
        private static HediffDef worldBossDef;

        /// <summary>缩放后的 Graphic 缓存（按原共享 Graphic + 倍率复用，避免每次 GraphicFor 都 GetCopy 新建对象）。</summary>
        private static readonly Dictionary<Graphic, KeyValuePair<float, Graphic>> scaledCache =
            new Dictionary<Graphic, KeyValuePair<float, Graphic>>();

        public static void Postfix(Pawn pawn, ref Graphic __result)
        {
            if (__result == null || pawn?.health?.hediffSet == null)
            {
                return;
            }
            if (worldBossDef == null)
            {
                worldBossDef = DefDatabase<HediffDef>.GetNamedSilentFail("MMT_WorldBoss");
            }
            HediffDef rankDef = EliteAffixUtil.BossRankDef;
            // 单趟扫描同时找世界 Boss 标记与 BossRank（原版两份方法各扫一遍）
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            bool isWorld = false;
            bool foundRank = false;
            int rank = -1;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (worldBossDef != null && h.def == worldBossDef)
                {
                    isWorld = true;
                    break;
                }
                if (rankDef != null && h.def == rankDef && !foundRank)
                {
                    foundRank = true;
                    rank = Mathf.RoundToInt(h.Severity);
                }
            }

            float scale = 1f;
            if (isWorld)
            {
                scale = 1.5f;
            }
            else
            {
                if (rank < 0 || rank >= EliteAffixUtil.WorldBossSeverity)
                {
                    return;
                }
                scale = ProgressionProfile.TierByIndex(rank).bossRenderScale;
                if (scale <= 1.01f)
                {
                    return;
                }
            }

            if (scaledCache.TryGetValue(__result, out KeyValuePair<float, Graphic> kv)
                && kv.Key == scale && kv.Value != null)
            {
                __result = kv.Value;
                return;
            }
            Graphic copy = __result.GetCopy(__result.drawSize * scale);
            if (scaledCache.Count > 256)
                scaledCache.Clear();
            scaledCache[__result] = new KeyValuePair<float, Graphic>(scale, copy);
            __result = copy;
        }
    }

    /// <summary>世界 Boss 站点内容生成：中央刷魔物派系 Boss（世界 Boss 行缩放 severity 9 + 固定 3 条词缀
    /// + 阶段 hediff）与 3 只小怪护卫；登记到 GameComponent 与血条 HUD。</summary>
    public class SitePartWorker_MMT_WorldBoss : SitePartWorker
    {
        public override void PostMapGenerate(Map map)
        {
            base.PostMapGenerate(map);
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("MMT_BossFireElementalLord");
            if (kind == null || map == null)
            {
                return;
            }
            // 世界 Boss 与护卫生成期间压栈抑制装备预算缩放，避免高财富局生成超预算装备
            EnemyGearBudgetUtil.PushSuppress();
            try
            {
                Faction faction = BossPool.ResolveBossFaction(kind, null);
                IntVec3 cell;
                if (!CellFinder.TryFindRandomSpawnCellForPawnNear(map.Center, map, out cell, 8))
                {
                    cell = map.Center;
                }
                Pawn boss = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, faction,
                    PawnGenerationContext.NonPlayer, map.Tile, mustBeCapableOfViolence: true));
                if (boss == null)
                {
                    return;
                }
                GenSpawn.Spawn(boss, cell, map);
                if (boss.Faction == null)
                {
                    boss.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.ManhunterPermanent);
                }
                // 世界 Boss 行缩放（severity 9）+ 固定 3 条词缀 + 阶段 hediff
                if (EliteAffixUtil.BossRankDef != null)
                {
                    Hediff rank = HediffMaker.MakeHediff(EliteAffixUtil.BossRankDef, boss);
                    rank.Severity = EliteAffixUtil.WorldBossSeverity;
                    boss.health.AddHediff(rank);
                }
                // 排除死词条 Tough / Indomitable：BossRank severity 9 的 IncomingDamageFactor 已为 0.2，
                // 触底 IsekaiStatCapBridge 承伤合并下限（默认 0.2），两条词缀的减伤因子再乘也被钳回 0.2；
                // 同时 BossKernel 禁止倒地，词缀附带的痛阈偏移（PainShockThreshold）同样零收益，挂上纯属占词缀名额。
                EliteAffixUtil.RollAffixes(boss, 8, 3,
                    new HashSet<string> { "MMT_Affix_Tough", "MMT_Affix_Indomitable" });
                HediffDef worldBossDef = DefDatabase<HediffDef>.GetNamedSilentFail("MMT_WorldBoss");
                if (worldBossDef != null)
                {
                    boss.health.AddHediff(HediffMaker.MakeHediff(worldBossDef, boss));
                }
                boss.Map?.GetComponent<MMT_MapComponent_BossHud>()?.Register(boss);
                GameComponent_WorldBoss.Current?.RegisterBoss(boss);
                // 护卫小怪（火元素四件套的小火元素）
                List<Pawn> sitePawns = new List<Pawn> { boss };
                PawnKindDef lesser = DefDatabase<PawnKindDef>.GetNamedSilentFail("MMT_FireElementalLesser");
                if (lesser != null)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        Pawn add = PawnGenerator.GeneratePawn(new PawnGenerationRequest(lesser, faction,
                            PawnGenerationContext.NonPlayer, map.Tile, mustBeCapableOfViolence: true));
                        if (add == null)
                        {
                            continue;
                        }
                        IntVec3 addCell;
                        if (!CellFinder.TryFindRandomSpawnCellForPawnNear(cell, map, out addCell, 6))
                        {
                            addCell = cell;
                        }
                        GenSpawn.Spawn(add, addCell, map);
                        if (add.Faction == null)
                        {
                            add.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.ManhunterPermanent);
                        }
                        sitePawns.Add(add);
                    }
                }
                // 给 Boss 与护卫挂 Lord（同派系共享一个 LordJob_SitePawns，不同派系分别建，已有 Lord 则复用）
                AttachSiteLords(map, cell, sitePawns);
            }
            finally
            {
                EnemyGearBudgetUtil.PopSuppress();
            }
        }

        private static void AttachSiteLords(Map map, IntVec3 center, List<Pawn> pawns)
        {
            Dictionary<Faction, Lord> lordsByFaction = new Dictionary<Faction, Lord>();
            foreach (Pawn pawn in pawns)
            {
                if (pawn == null || pawn.Faction == null)
                {
                    continue;
                }
                Faction f = pawn.Faction;
                Lord lord = pawn.GetLord() ?? map.lordManager?.LordOf(pawn);
                if (lord == null)
                {
                    if (!lordsByFaction.TryGetValue(f, out lord) || lord == null)
                    {
                        lord = LordMaker.MakeNewLord(f,
                            new LordJob_SitePawns(f, center, Rand.RangeInclusive(2500, 5000)), map);
                        if (lord != null)
                        {
                            lordsByFaction[f] = lord;
                        }
                    }
                }
                if (lord != null && pawn.GetLord() != lord)
                {
                    lord.AddPawn(pawn);
                }
            }
        }
    }

    /// <summary>世界 Boss 事件调度（§5.3）：SSS 段位解锁，委托池低权重 + 每年 1 次兜底；
    /// 站点 15~60 格、28 天过期（7 天接受期 + 21 天完成期）；Boss 死亡结算顶格奖励。</summary>
    public class GameComponent_WorldBoss : GameComponent
    {
        /// <summary>事件冷却（1 游戏年 = 60 天）。</summary>
        private const int CooldownTicks = 60 * 60000;

        /// <summary>站点过期（7 天接受期 + 21 天完成期）。</summary>
        private const int SiteTimeoutTicks = 28 * 60000;

        public static GameComponent_WorldBoss Current
        {
            get { return Verse.Current.Game?.GetComponent<GameComponent_WorldBoss>(); }
        }

        private int lastEventTick = -1;
        private Site site;
        private Pawn boss;
        private bool rewarded;

        public GameComponent_WorldBoss(Game game)
        {
        }

        public void RegisterBoss(Pawn pawn)
        {
            boss = pawn;
            rewarded = false;
        }

        /// <summary>事件可触发：Boss 巢穴开关开、无进行中存活站点（已 Destroyed 的残留引用不算）、殖民地段位 ≥ SSS（tierIndex 8）。</summary>
        private bool Eligible(Map home)
        {
            return home != null && MMTSettings.BossEncountersEnabled && (site == null || site.Destroyed)
                && boss == null && ProgressionProfile.TierOf(home).tierIndex >= 8;
        }

        private bool CooledDown
        {
            get { return lastEventTick < 0 || Find.TickManager.TicksGame - lastEventTick >= CooldownTicks; }
        }

        /// <summary>触发世界 Boss 事件（委托池/年度兜底共用入口）。</summary>
        public bool TryTriggerEvent()
        {
            Map home = Find.AnyPlayerHomeMap;
            if (!Eligible(home) || !CooledDown)
            {
                return false;
            }
            return SpawnSite(home);
        }

        /// <summary>DEV 调试入口：跳过段位/开关/冷却门控直接触发（仅 DebugAction 调用，站点已存在时不重复建）。</summary>
        public bool DevTriggerEvent()
        {
            Map home = Find.AnyPlayerHomeMap;
            if (home == null || (site != null && !site.Destroyed))
            {
                return false;
            }
            site = null;
            return SpawnSite(home);
        }

        /// <summary>实际建站：15~60 格找格、MakeSite、28 天过期、发信。返回是否成功。</summary>
        private bool SpawnSite(Map home)
        {
            if (site != null && site.Destroyed)
            {
                site = null;
            }
            SitePartDef partDef = DefDatabase<SitePartDef>.GetNamedSilentFail("MMT_SitePart_WorldBoss");
            if (partDef == null || !home.Tile.Valid
                || !TileFinder.TryFindNewSiteTile(out PlanetTile tile, home.Tile, 15, 60, true,
                    null, 0f, false, TileFinderMode.Random, false, false, null, null))
            {
                return false;
            }
            List<SitePartDefWithParams> parts = new List<SitePartDefWithParams>
            {
                new SitePartDefWithParams(partDef, new SitePartParams()),
            };
            site = SiteMaker.MakeSite(parts, tile, null, false, null);
            if (site == null)
            {
                return false;
            }
            // 每次新世界 Boss 必须重置发奖标记，否则第一次发奖后 rewarded=true 会让后续世界 Boss 永不发奖
            rewarded = false;
            site.customLabel = "世界 Boss 巢穴";
            Find.WorldObjects.Add(site);
            site.GetComponent<TimeoutComp>()?.StartTimeout(SiteTimeoutTicks);
            lastEventTick = Find.TickManager.TicksGame;
            Find.LetterStack.ReceiveLetter("世界 Boss 现身：熔火元素领主",
                "深空监测网捕捉到一股前所未有的元素波动——一头熔火元素领主在荒野中苏醒。\n\n"
                + "它正不断汇聚元素之力，若不加以讨伐，迟早会成燎原之患。\n\n"
                + "巢穴坐标已标注在世界地图（28 天后信号消失）。讨伐成功可获得顶格段位奖励。",
                LetterDefOf.ThreatBig, new LookTargets(site));
            return true;
        }

        public override void GameComponentTick()
        {
            base.GameComponentTick();
            if (Find.TickManager.TicksGame % 2500 != 0)
            {
                return;
            }
            // 站点消亡后清理引用（含站点已销毁但 Scribe 引用仍挂着的旧档情况）
            if (site != null && site.Destroyed)
            {
                site = null;
            }
            // Boss 死亡结算（顶格奖励，只发一次；GiveReward 内部对 boss.Map==null 有 AnyPlayerHomeMap 兜底）
            if (boss != null && boss.Dead && !rewarded)
            {
                GiveReward();
            }
            // 清理悬空 Boss 引用，避免站点 28 天超时销毁后 boss 字段仍非空而永久锁死 Eligible：
            // Boss 已销毁/已丢弃，或站点已不存在（site==null）时不再追踪旧 Boss；
            // 站点仍存活期间保留存活 Boss 追踪（玩家离开副本地图 Deinit 时 Map 引用仍保留，不误清）。
            if (boss != null && (boss.Dead || boss.Destroyed || boss.Discarded || site == null))
            {
                boss = null;
            }
            // 年度兜底：SSS 段位且冷却结束后自动触发一次
            if (CooledDown && Eligible(Find.AnyPlayerHomeMap))
            {
                TryTriggerEvent();
            }
        }

        /// <summary>顶格奖励（§5.3 + 2026-12-23 随机化：装备箱 1~2 件 + 三档凭证各 0~1 张 + 能量结晶 1~6 个，空投到 Boss 阵亡处/殖民地）。</summary>
        private void GiveReward()
        {
            rewarded = true;
            Map dropMap = boss != null && boss.Map != null ? boss.Map : Find.AnyPlayerHomeMap;
            IntVec3 cell = boss != null && boss.Corpse != null && boss.Corpse.PositionHeld.IsValid
                ? boss.Corpse.PositionHeld
                : dropMap != null ? dropMap.Center : IntVec3.Invalid;
            if (dropMap != null && cell.IsValid)
            {
                List<Thing> drops = new List<Thing>();
                int gearCount = Rand.Range(1, 3);
                for (int i = 0; i < gearCount; i++)
                {
                    ThingWithComps gear = DungeonGearGen.Generate(DungeonGearKind.Any, 5,
                        QualityCategory.Masterwork, QualityCategory.Legendary);
                    if (gear != null)
                    {
                        drops.Add(gear);
                    }
                }
                foreach (string tokenDefName in new[] { ManaTokenTiers.PrimaryDefName, ManaTokenTiers.AdvancedDefName, ManaTokenTiers.LegendaryDefName })
                {
                    int tokenCount = Rand.Range(0, 2);
                    ThingDef tokenDef = DefDatabase<ThingDef>.GetNamedSilentFail(tokenDefName);
                    if (tokenDef != null && tokenCount > 0)
                    {
                        Thing token = ThingMaker.MakeThing(tokenDef);
                        token.stackCount = tokenCount;
                        drops.Add(token);
                    }
                }
                ThingDef crystalDef = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_EnergyCrystal");
                if (crystalDef != null)
                {
                    Thing crystal = ThingMaker.MakeThing(crystalDef);
                    crystal.stackCount = Rand.Range(1, 7);
                    drops.Add(crystal);
                }
                CollectibleLoot.AppendWorldBossRewards(drops, dropMap);
                if (drops.Count > 0)
                {
                    DropPodUtility.DropThingsNear(cell, dropMap, drops, 5, false, false, false);
                }
            }
            // 合并开启时兜底 Boss 附魔模块掉落（Pawn.Kill 已触发过会按 thingIDNumber 防重跳过）
            if (boss != null)
                IsekaiForgeMerge.DropBossEnchantModule(boss, 8, dropMap, cell);
            Find.LetterStack.ReceiveLetter("世界 Boss 讨伐成功",
                "熔火元素领主被讨伐了！元素位面的躁动暂时平息。战利品已空投至战场——这是公会授予的顶格段位奖励。",
                LetterDefOf.PositiveEvent);
            boss = null;
            site = null;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref lastEventTick, "worldBossLastEventTick", -1);
            Scribe_References.Look(ref site, "worldBossSite");
            Scribe_References.Look(ref boss, "worldBossPawn");
            Scribe_Values.Look(ref rewarded, "worldBossRewarded");
        }
    }
}
