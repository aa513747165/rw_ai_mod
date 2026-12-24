using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MyModeTest
{
    // Boss 技能池（mmt-boss-tier-design.md §9）：30 种以 增益/减益/加血/减伤/光环 为主的支援向技能，
    // 池条目 = 挂 DefModExtension_MMTBossSkill 的 AbilityDef（数值/段位门槛全走 XML
    // MMT_Abilities_BossPool.xml，C# 只留机制；新增技能加 XML 即入池，零注册代码）。
    // 授予：ApplyBossRank 按位阶表 bossSkillCount 从「kindDef 未授予技能 → 池加权随机」截取；
    // 施放：MMT_BossRank hediff 上的 HediffComp_BossSkillAI 驱动（仿 CompSummonBossAI 成熟模式——
    // 友方技能走不了原版 JobGiver_AIAbilityFight，且 Boss 种族杂不碰 ThinkTree）。

    /// <summary>池技能 AI 施放模式。</summary>
    public enum MMTBossSkillAI
    {
        /// <summary>自身增益/减伤/护盾：敌情出现时对自身施放。</summary>
        SelfBuff,
        /// <summary>群体增益/光环（以自己为中心）：敌情出现且身边友军达标时对自身施放。</summary>
        AllyBuffAura,
        /// <summary>治疗：自己或身边友军伤势总量达标时，对最重伤友军（含自己）施放。</summary>
        Heal,
        /// <summary>减益：对射程内敌对目标施放（不追击，走位交给原战斗 AI）。</summary>
        Debuff,
        /// <summary>敌方减益光环（以自身为中心、光环目标为敌对）：范围内敌人数达标时对自身施放。</summary>
        EnemyDebuffAura,
    }

    /// <summary>Boss 技能池条目（挂 AbilityDef.modExtensions；数值唯一权威为 XML）。</summary>
    public class DefModExtension_MMTBossSkill : DefModExtension
    {
        /// <summary>出现段位门槛（tierIndex ≥ 此值才入池）。</summary>
        public int minTierIndex = 3;
        /// <summary>抽取权重。</summary>
        public float weight = 10f;
        /// <summary>AI 施放模式。</summary>
        public MMTBossSkillAI aiMode = MMTBossSkillAI.SelfBuff;
        /// <summary>敌情/目标扫描半径（格）。</summary>
        public float scanRadius = 25f;
        /// <summary>群体增益/光环：身边（技能半径内）最少同派系友军数才施放。</summary>
        public int minAllies = 1;
        /// <summary>治疗：目标可治疗伤势总量低于此值不放（防治擦伤浪费 CD）。</summary>
        public float minInjurySeverity = 6f;
    }

    /// <summary>Boss 技能池：扫描缓存 + 按段位授予。</summary>
    public static class BossSkillPool
    {
        private static List<AbilityDef> poolCache;

        /// <summary>全部池技能（Def 库运行期不变，缓存一次；按 minTierIndex 升序稳定排序）。</summary>
        public static List<AbilityDef> Pool
        {
            get
            {
                if (poolCache == null)
                {
                    poolCache = new List<AbilityDef>();
                    foreach (AbilityDef def in DefDatabase<AbilityDef>.AllDefsListForReading)
                    {
                        if (def != null && def.HasModExtension<DefModExtension_MMTBossSkill>())
                        {
                            poolCache.Add(def);
                        }
                    }
                    poolCache.Sort((a, b) =>
                    {
                        int cmp = a.GetModExtension<DefModExtension_MMTBossSkill>().minTierIndex
                            .CompareTo(b.GetModExtension<DefModExtension_MMTBossSkill>().minTierIndex);
                        return cmp != 0 ? cmp : string.CompareOrdinal(a.defName, b.defName);
                    });
                }
                return poolCache;
            }
        }

        /// <summary>按段位授予 Boss 技能（§5.3/§9）：优先补授 kindDef 自带但未获得的技能，
        /// 剩余名额从技能池（minTierIndex ≤ 段位）按权重不重复抽取；静默回退纯数值（池空/无 abilities）。</summary>
        public static void GrantBossSkills(Pawn pawn, int tierIndex, int count)
        {
            if (pawn?.abilities == null || count <= 0)
            {
                return;
            }
            int granted = 0;
            // 1. kindDef 自带技能：截取前 N 个未授予者（1.7 原生授予表，已授予的跳过）
            if (pawn.kindDef?.abilities != null)
            {
                foreach (AbilityDef def in pawn.kindDef.abilities)
                {
                    if (granted >= count)
                    {
                        break;
                    }
                    if (def != null && pawn.abilities.GetAbility(def) == null)
                    {
                        pawn.abilities.GainAbility(def);
                        granted++;
                    }
                }
            }
            // 2. 技能池加权补齐（不重复，已持有的技能不入池）
            if (granted < count)
            {
                List<AbilityDef> pool = new List<AbilityDef>();
                foreach (AbilityDef def in Pool)
                {
                    DefModExtension_MMTBossSkill ext = def.GetModExtension<DefModExtension_MMTBossSkill>();
                    if (ext != null && ext.minTierIndex <= tierIndex && ext.weight > 0f
                        && pawn.abilities.GetAbility(def) == null)
                    {
                        pool.Add(def);
                    }
                }
                while (granted < count && pool.Count > 0)
                {
                    AbilityDef pick = pool.RandomElementByWeight(
                        d => d.GetModExtension<DefModExtension_MMTBossSkill>().weight);
                    pawn.abilities.GainAbility(pick);
                    granted++;
                    pool.Remove(pick);
                }
            }
        }
    }

    /// <summary>非池精英技能 AI 标记（如唤雷词缀的连锁闪电）：挂此扩展的技能由 HediffComp_BossSkillAI /
    /// HediffComp_EliteSkillAI 按单体索敌逻辑施放，但不进入 Boss 随机技能池（不影响 30 池名单）。</summary>
    public class DefModExtension_MMTEliteSkillAI : DefModExtension
    {
    }

    public class HediffCompProperties_BossSkillAI : HediffCompProperties
    {
        public HediffCompProperties_BossSkillAI()
        {
            compClass = typeof(HediffComp_BossSkillAI);
        }
    }

    public class HediffCompProperties_EliteSkillAI : HediffCompProperties
    {
        public HediffCompProperties_EliteSkillAI()
        {
            compClass = typeof(HediffComp_EliteSkillAI);
        }
    }

    /// <summary>非 Boss 词缀携带者的精英技能施放 AI（挂 MMT_EliteAffix 宿主 hediff）：
    /// 每只怪只由首个词缀 hediff 驱动一次（防多词缀重复扫描），带 BossRank 的由 BossSkillAI 统一驱动故跳过。</summary>
    public class HediffComp_EliteSkillAI : HediffComp
    {
        private const int Interval = 45;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent.pawn;
            if (pawn == null || !pawn.IsHashIntervalTick(Interval))
            {
                return;
            }
            if (pawn.Dead || pawn.Downed || !pawn.Spawned || pawn.Map == null
                || pawn.InMentalState || pawn.abilities == null || pawn.CurJobDef == JobDefOf.CastAbilityOnThing)
            {
                return;
            }
            if (pawn.health?.hediffSet == null || pawn.health.hediffSet.GetFirstHediffOfDef(parent.def) != parent)
            {
                return;
            }
            if (EliteAffixUtil.BossRankDef != null && pawn.health.hediffSet.HasHediff(EliteAffixUtil.BossRankDef))
            {
                return;
            }
            HediffComp_BossSkillAI.TryCastMarkedEliteSkills(pawn);
        }
    }

    /// <summary>Boss 技能池施法 AI（挂在 MMT_BossRank hediff 上）：45 tick 哈希节流，
    /// 从 pawn 已持有技能中找带池扩展且冷却就绪者，按 aiMode 评估触发条件后
    /// ability.GetJob + TryTakeOrderedJob 施放（与原版 gizmo 同路径，CD 由原版 Ability 管理）。
    /// 无池技能的 Boss 每轮一次空遍历即返回，开销可忽略；读档后行为不变（无状态）。</summary>
    public class HediffComp_BossSkillAI : HediffComp
    {
        private const int Interval = 45;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent.pawn;
            if (pawn == null || !pawn.IsHashIntervalTick(Interval))
            {
                return;
            }
            if (pawn.Dead || pawn.Downed || !pawn.Spawned || pawn.Map == null
                || pawn.InMentalState || pawn.abilities == null)
            {
                return;
            }
            // 正在施法/读条中不插队
            if (pawn.CurJobDef == JobDefOf.CastAbilityOnThing)
            {
                return;
            }
            List<Ability> abilities = pawn.abilities.abilities;
            for (int i = 0; i < abilities.Count; i++)
            {
                Ability ab = abilities[i];
                if (ab == null || ab.OnCooldown || !ab.verb.Available())
                {
                    continue;
                }
                DefModExtension_MMTBossSkill ext = ab.def?.GetModExtension<DefModExtension_MMTBossSkill>();
                if (ext != null && TryCast(pawn, ab, ext))
                {
                    return;
                }
            }
            TryCastMarkedEliteSkills(pawn);
        }

        /// <summary>尝试施放带非池精英技能标记（DefModExtension_MMTEliteSkillAI）的已学技能；成功施放返回 true。</summary>
        public static bool TryCastMarkedEliteSkills(Pawn pawn)
        {
            if (pawn?.abilities == null)
                return false;
            List<Ability> abilities = pawn.abilities.abilities;
            for (int i = 0; i < abilities.Count; i++)
            {
                Ability ab = abilities[i];
                if (ab?.def == null || ab.OnCooldown || !ab.verb.Available()
                    || !ab.def.HasModExtension<DefModExtension_MMTEliteSkillAI>())
                {
                    continue;
                }
                Pawn enemy = FindEnemyTarget(pawn, ab.verb.EffectiveRange, ab);
                if (enemy != null && CastAt(pawn, ab, enemy))
                    return true;
            }
            return false;
        }

        /// <summary>按模式评估并施放（成功返回 true）。</summary>
        private static bool TryCast(Pawn pawn, Ability ab, DefModExtension_MMTBossSkill ext)
        {
            switch (ext.aiMode)
            {
                case MMTBossSkillAI.SelfBuff:
                    // 敌情出现才对自身施放（避免脱战空放）
                    return FindEnemyTarget(pawn, ext.scanRadius) != null && CastAt(pawn, ab, pawn);
                case MMTBossSkillAI.AllyBuffAura:
                {
                    if (FindEnemyTarget(pawn, ext.scanRadius) == null)
                    {
                        return false;
                    }
                    float radius = AoERadius(ab);
                    int allies = 0;
                    foreach (Pawn ally in AlliesInRange(pawn, radius))
                    {
                        if (ally != pawn)
                        {
                            allies++;
                        }
                    }
                    return allies >= ext.minAllies && CastAt(pawn, ab, pawn);
                }
                case MMTBossSkillAI.EnemyDebuffAura:
                {
                    float radius = AoERadius(ab);
                    int enemies = 0;
                    foreach (Pawn p in pawn.Map.mapPawns.AllPawnsSpawned)
                    {
                        if (p == pawn || p.Dead || !p.Spawned)
                            continue;
                        if (!p.HostileTo(pawn) && !pawn.HostileTo(p))
                            continue;
                        if (p.Position.DistanceTo(pawn.Position) <= radius)
                            enemies++;
                    }
                    return enemies >= Mathf.Max(1, ext.minAllies) && CastAt(pawn, ab, pawn);
                }
                case MMTBossSkillAI.Heal:
                {
                    // 扫描圈与技能射程取小，且只选 CanHitTarget 可达目标，避免选中超射程盟友导致施放失败后不退选自身
                    float castRange = Mathf.Min(ext.scanRadius, ab.verb.EffectiveRange);
                    Pawn worst = null;
                    float worstSeverity = 0f;
                    foreach (Pawn ally in AlliesInRange(pawn, castRange))
                    {
                        float severity = TreatableSeverity(ally);
                        float threshold = Mathf.Max(ext.minInjurySeverity, MMTHealUtil.TotalMaxHealth(ally) * 0.05f);
                        if (severity < threshold || !ab.verb.CanHitTarget(ally))
                            continue;
                        if (severity > worstSeverity)
                        {
                            worstSeverity = severity;
                            worst = ally;
                        }
                    }
                    return worst != null && CastAt(pawn, ab, worst);
                }
                case MMTBossSkillAI.Debuff:
                {
                    // 只对射程内可命中目标施放（不追击，走位交给原战斗 AI）
                    Pawn enemy = FindEnemyTarget(pawn, ab.verb.EffectiveRange, ab);
                    return enemy != null && CastAt(pawn, ab, enemy);
                }
                default:
                    return false;
            }
        }

        /// <summary>对目标施放（目标校验 + GetJob + TryTakeOrderedJob）。</summary>
        private static bool CastAt(Pawn pawn, Ability ab, LocalTargetInfo target)
        {
            if (!ab.verb.CanHitTarget(target))
            {
                return false;
            }
            Job job = ab.GetJob(target, target);
            if (job == null)
            {
                return false;
            }
            return pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }

        /// <summary>敌对目标：优先当前攻击目标，其次扫描圈内最近敌对 pawn（双向 HostileTo 判，
        /// 兼容无派系永久狂暴 Boss）。传 ab 时额外要求 ab.verb.CanHitTarget（避免隔墙当前目标挡掉其它可命中敌人）。</summary>
        private static Pawn FindEnemyTarget(Pawn boss, float radius, Ability ab = null)
        {
            Thing current = boss.mindState?.enemyTarget;
            if (current is Pawn curPawn && !curPawn.Dead && !curPawn.Downed && curPawn.Spawned
                && curPawn.Position.DistanceTo(boss.Position) <= radius
                && (ab == null || ab.verb.CanHitTarget(curPawn)))
            {
                return curPawn;
            }
            Pawn best = null;
            float bestDist = radius;
            foreach (Pawn p in boss.Map.mapPawns.AllPawnsSpawned)
            {
                if (p == boss || p.Dead || p.Downed || !p.Spawned)
                {
                    continue;
                }
                if (!p.HostileTo(boss) && !boss.HostileTo(p))
                {
                    continue;
                }
                if (ab != null && !ab.verb.CanHitTarget(p))
                {
                    continue;
                }
                float d = p.Position.DistanceTo(boss.Position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>扫描圈内同派系存活友军（含自己；无派系 Boss 至少包含自身）。</summary>
        private static IEnumerable<Pawn> AlliesInRange(Pawn pawn, float radius)
        {
            foreach (Pawn p in pawn.Map.mapPawns.AllPawnsSpawned)
            {
                if (!p.Dead && !p.Downed && p.Spawned
                    && (p == pawn || (pawn.Faction != null && p.Faction == pawn.Faction))
                    && p.Position.DistanceTo(pawn.Position) <= radius)
                {
                    yield return p;
                }
            }
        }

        /// <summary>技能 AoE 半径（CompProperties_MMTAoETargetBase.radius；无 comp 兜底 5）。</summary>
        private static float AoERadius(Ability ab)
        {
            foreach (AbilityComp comp in ab.comps)
            {
                if (comp.props is CompProperties_MMTAoETargetBase aoe)
                {
                    return aoe.radius;
                }
            }
            return 5f;
        }

        /// <summary>可治疗伤势总量（非永久伤口 severity 合计）。</summary>
        private static float TreatableSeverity(Pawn pawn)
        {
            float sum = 0f;
            foreach (Hediff h in pawn.health.hediffSet.hediffs)
            {
                if (h is Hediff_Injury injury && !injury.IsPermanent() && injury.Severity > 0f)
                {
                    sum += injury.Severity;
                }
            }
            return sum;
        }
    }
}
