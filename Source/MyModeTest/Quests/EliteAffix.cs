using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    // 精英词缀系统（mmt-progression-difficulty-design.md §5.2）与 Boss 分级缩放挂点（§5.1）：
    // 词缀 Def 数值全走 XML（MMT_EliteAffixes.xml），C# 只留机制；
    // 属性/触发型走 Hediff_MMT_Affix.CurStage 注入（零补丁），光环/再生走 HediffComp 定时器，
    // 吸血/荆棘走 Pawn.PostApplyDamage postfix，技能型挂词缀时授予 SkillFX AbilityDef；
    // 击杀 XP 倍率（Patch_ProgressKillXp）与额外装备掉落（Patch_AffixKillLoot 独立结算）读词缀 rewardFactor。

    /// <summary>词缀效果类型。</summary>
    public enum MMTAffixKind
    {
        /// <summary>属性型：CurStage 注入词缀 statFactors/statOffsets。</summary>
        Stat,
        /// <summary>触发型：HP% 阈值切换休眠/激活。</summary>
        Trigger,
        /// <summary>持续型：吸血/荆棘/再生（补丁或 Comp 结算）。</summary>
        Sustain,
        /// <summary>光环型：Comp 定时对半径内同派系友军刷新短时增益。</summary>
        Aura,
        /// <summary>技能型：授予 SkillFX AbilityDef。</summary>
        Skill,
    }

    /// <summary>精英词缀定义（数值唯一权威，XML 见 MMT_EliteAffixes.xml）。</summary>
    public class MMT_EliteAffixDef : Def
    {
        /// <summary>抽取权重。</summary>
        public float weight = 10f;
        /// <summary>出现段位门槛（tierIndex ≥ 此值才入池）。</summary>
        public int minTierIndex = 5;
        /// <summary>互斥组：同组一个体最多 1 条（空串 = 不互斥）。</summary>
        public string conflictGroup = "";
        /// <summary>击杀 XP 倍率（多条乘算）兼词缀掉落期望权重（每条期望贡献 (rewardFactor-1)×0.5 件掉落）。</summary>
        public float rewardFactor = 1.5f;
        /// <summary>血条词缀标签色（#RRGGBB）。</summary>
        public string hexColor = "#FFFFFF";
        /// <summary>效果类型。</summary>
        public MMTAffixKind effectKind = MMTAffixKind.Stat;
        /// <summary>触发型：HP% 阈值（summaryHealth 低于此值激活）。</summary>
        public float triggerHpPct = 0.3f;
        /// <summary>属性/触发型：注入 hediff stage 的属性系数与偏移。</summary>
        public List<StatModifier> statFactors;
        public List<StatModifier> statOffsets;
        /// <summary>光环型：半径与对友军施加的短时 hediff defName。</summary>
        public float auraRadius = 8f;
        public string auraHediffDefName;
        /// <summary>技能型：授予的 AbilityDef defName。</summary>
        public string grantAbilityDefName;
        /// <summary>持续型参数：吸血比例/荆棘反弹比例/再生量（每 120 tick）。</summary>
        public float leechFactor;
        public float thornsFactor;
        public float regenAmount;

        private Color? parsedColor;

        /// <summary>词缀标签色（hexColor 解析失败回退白色）。</summary>
        public Color AffixColor
        {
            get
            {
                if (!parsedColor.HasValue)
                {
                    Color c = Color.white;
                    if (!hexColor.NullOrEmpty())
                    {
                        try
                        {
                            c = new Color(
                                System.Convert.ToInt32(hexColor.Substring(1, 2), 16) / 255f,
                                System.Convert.ToInt32(hexColor.Substring(3, 2), 16) / 255f,
                                System.Convert.ToInt32(hexColor.Substring(5, 2), 16) / 255f);
                        }
                        catch
                        {
                        }
                    }
                    parsedColor = c;
                }
                return parsedColor.Value;
            }
        }
    }

    /// <summary>Boss 分级缩放承载 hediff：severity = tierIndex（F=0），重写 ShouldRemove=false 防止 F 档 severity 0
    /// 被 Pawn_HealthTracker 健康 tick 移除（否则 BossRankOf 回退 -1、血条 HUD 丢失）。</summary>
    public class Hediff_MMTBossRank : HediffWithComps
    {
        public override bool ShouldRemove
        {
            get { return false; }
        }
    }

    /// <summary>词缀承载 hediff：一个 HediffDef 承载全部词缀，实例字段 affixDefName 记录词缀。
    /// 触发型用 triggerActive 布尔切换（不用 severity，避免 severity 0 触发原版移除逻辑）。</summary>
    public class Hediff_MMT_Affix : HediffWithComps
    {
        /// <summary>词缀 defName（存档字段，挂词缀时写入）。</summary>
        public string affixDefName;

        /// <summary>触发型：当前是否已激活（存档字段；Comp 每 30 tick 维护）。</summary>
        public bool triggerActive;

        private MMT_EliteAffixDef affix;
        private HediffStage activeStage;
        private static readonly HediffStage EmptyStage = new HediffStage();

        public MMT_EliteAffixDef Affix
        {
            get
            {
                if (affix == null && !affixDefName.NullOrEmpty())
                {
                    affix = DefDatabase<MMT_EliteAffixDef>.GetNamedSilentFail(affixDefName);
                }
                return affix;
            }
        }

        public override string Label
        {
            get { return Affix != null ? Affix.label : base.Label; }
        }

        public override bool ShouldRemove
        {
            get { return false; }
        }

        /// <summary>禁止原生同 def 合并：否则多条词缀会并成第一条、仅累加 severity 导致后续词缀失效。</summary>
        public override bool TryMergeWith(Hediff other)
        {
            return false;
        }

        /// <summary>词缀属性注入：属性型常驻生效；触发型仅激活时生效（休眠返回空 stage）。</summary>
        public override HediffStage CurStage
        {
            get
            {
                MMT_EliteAffixDef a = Affix;
                if (a == null || (a.effectKind != MMTAffixKind.Stat && a.effectKind != MMTAffixKind.Trigger))
                {
                    return EmptyStage;
                }
                if (a.effectKind == MMTAffixKind.Trigger && !triggerActive)
                {
                    return EmptyStage;
                }
                if (activeStage == null)
                {
                    activeStage = new HediffStage
                    {
                        statFactors = a.statFactors,
                        statOffsets = a.statOffsets,
                    };
                }
                return activeStage;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref affixDefName, "affixDefName");
            Scribe_Values.Look(ref triggerActive, "triggerActive");
        }
    }

    // ==================== HediffComp：触发 / 光环 / 再生 / 短时增益过期 ====================

    public class HediffCompProperties_EliteTrigger : HediffCompProperties
    {
        public HediffCompProperties_EliteTrigger()
        {
            compClass = typeof(HediffComp_EliteTrigger);
        }
    }

    /// <summary>触发型词缀：每 30 tick 按整体健康度 summaryHealth.SummaryHealthPercent 切换 triggerActive。</summary>
    public class HediffComp_EliteTrigger : HediffComp
    {
        private const int Interval = 30;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (Find.TickManager.TicksGame % Interval != 0)
            {
                return;
            }
            Hediff_MMT_Affix affixHediff = parent as Hediff_MMT_Affix;
            MMT_EliteAffixDef affix = affixHediff?.Affix;
            if (affix == null || affix.effectKind != MMTAffixKind.Trigger || affixHediff.pawn == null)
            {
                return;
            }
            bool active = affixHediff.pawn.health.summaryHealth.SummaryHealthPercent <= affix.triggerHpPct;
            if (active != affixHediff.triggerActive)
            {
                affixHediff.triggerActive = active;
                // 触发词缀的 stage 属性走缓存系统，状态切换时脏标记刷新
                affixHediff.pawn.health.hediffSet.DirtyCache();
            }
        }
    }

    public class HediffCompProperties_EliteAura : HediffCompProperties
    {
        public HediffCompProperties_EliteAura()
        {
            compClass = typeof(HediffComp_EliteAura);
        }
    }

    /// <summary>光环型词缀：每 60 tick 对半径内同派系友军刷新短时增益（过期由 TimedExpire 处理）。</summary>
    public class HediffComp_EliteAura : HediffComp
    {
        private const int Interval = 60;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (Find.TickManager.TicksGame % Interval != 0)
            {
                return;
            }
            Hediff_MMT_Affix affixHediff = parent as Hediff_MMT_Affix;
            MMT_EliteAffixDef affix = affixHediff?.Affix;
            Pawn pawn = affixHediff?.pawn;
            if (affix == null || affix.effectKind != MMTAffixKind.Aura
                || pawn?.Map == null || affix.auraHediffDefName.NullOrEmpty())
            {
                return;
            }
            HediffDef buffDef = DefDatabase<HediffDef>.GetNamedSilentFail(affix.auraHediffDefName);
            if (buffDef == null)
            {
                return;
            }
            foreach (Pawn ally in pawn.Map.mapPawns.AllPawnsSpawned)
            {
                if (ally == pawn || ally.Faction != pawn.Faction || ally.Dead)
                {
                    continue;
                }
                if (ally.Position.DistanceTo(pawn.Position) > affix.auraRadius)
                {
                    continue;
                }
                Hediff buff = ally.health.hediffSet.GetFirstHediffOfDef(buffDef);
                if (buff == null)
                {
                    buff = HediffMaker.MakeHediff(buffDef, ally);
                    ally.health.AddHediff(buff);
                }
                buff.Severity = 1f;
                if (buff is HediffWithComps withComps)
                {
                    withComps.GetComp<HediffComp_TimedExpire>()?.ResetTimer();
                }
            }
        }
    }

    public class HediffCompProperties_EliteRegen : HediffCompProperties
    {
        public HediffCompProperties_EliteRegen()
        {
            compClass = typeof(HediffComp_EliteRegen);
        }
    }

    /// <summary>再生词缀：每 120 tick（2 秒）愈合最重伤势 regenAmount。</summary>
    public class HediffComp_EliteRegen : HediffComp
    {
        private const int Interval = 120;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (Find.TickManager.TicksGame % Interval != 0)
            {
                return;
            }
            Hediff_MMT_Affix affixHediff = parent as Hediff_MMT_Affix;
            MMT_EliteAffixDef affix = affixHediff?.Affix;
            if (affix != null && affix.effectKind == MMTAffixKind.Sustain && affix.regenAmount > 0f
                && affixHediff.pawn != null)
            {
                EliteAffixUtil.HealWorstInjury(affixHediff.pawn, affix.regenAmount);
            }
        }
    }

    /// <summary>短时增益过期参数（光环 buff 用）。</summary>
    public class HediffCompProperties_TimedExpire : HediffCompProperties
    {
        /// <summary>过期时间（tick，到期移除 hediff）。</summary>
        public int expireTicks = 90;

        public HediffCompProperties_TimedExpire()
        {
            compClass = typeof(HediffComp_TimedExpire);
        }
    }

    /// <summary>短时增益过期：倒计时结束移除 hediff（光环 Comp 刷新会重置倒计时）。</summary>
    public class HediffComp_TimedExpire : HediffComp
    {
        private int ticksLeft;

        private HediffCompProperties_TimedExpire Props
        {
            get { return (HediffCompProperties_TimedExpire)props; }
        }

        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            ticksLeft = Props.expireTicks;
        }

        /// <summary>光环刷新等外部续期调用：重置剩余存活 tick。</summary>
        public void ResetTimer()
        {
            ticksLeft = Props.expireTicks;
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (--ticksLeft <= 0 && parent.pawn != null)
            {
                parent.pawn.health.RemoveHediff(parent);
            }
        }

        public override void CompExposeData()
        {
            Scribe_Values.Look(ref ticksLeft, "ticksLeft");
        }
    }

    // ==================== 吸血 / 荆棘伤害补丁 ====================

    /// <summary>吸血/荆棘结算：伤害施加后检查受害者荆棘词缀（近战反弹）与攻击者吸血词缀（转治疗）。
    /// totalDamageDealt 为护甲结算后的实际伤害，反弹/吸血均按实际值比例折算。</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PostApplyDamage))]
    public static class Patch_EliteAffixSustain
    {
        private static int thornReflectDepth;

        public static void Postfix(Pawn __instance, DamageInfo dinfo, float totalDamageDealt)
        {
            if (totalDamageDealt <= 0f || __instance == null || dinfo.Instigator == null)
            {
                return;
            }
            // 荆棘：受害者词缀 → 反弹给近战攻击者
            float thorns = EliteAffixUtil.SustainFactor(__instance, MMTAffixKind.Sustain, a => a.thornsFactor);
            if (thornReflectDepth == 0 && thorns > 0f && IsMelee(dinfo))
            {
                Thing attacker = dinfo.Instigator;
                DamageInfo reflect = new DamageInfo(dinfo.Def, totalDamageDealt * thorns, 0f, -1f, __instance);
                thornReflectDepth++;
                try
                {
                    attacker.TakeDamage(reflect);
                }
                finally
                {
                    thornReflectDepth--;
                }
            }
            // 吸血：攻击者词缀 → 按实际伤害转治疗
            Pawn instigator = dinfo.Instigator as Pawn;
            float leech = instigator != null
                ? EliteAffixUtil.SustainFactor(instigator, MMTAffixKind.Sustain, a => a.leechFactor)
                : 0f;
            if (leech > 0f)
            {
                EliteAffixUtil.HealWorstInjury(instigator, totalDamageDealt * leech);
            }
        }

        /// <summary>近战判定：武器 def 为近战武器，或伤害 def 非远程（身体部位/徒手）。</summary>
        private static bool IsMelee(DamageInfo dinfo)
        {
            if (dinfo.Weapon != null)
            {
                return dinfo.Weapon.IsMeleeWeapon;
            }
            return dinfo.Def != null && !dinfo.Def.isRanged;
        }
    }

    // ==================== 工具：挂词缀 / 缩放 / 奖励 ====================

    /// <summary>词缀与 Boss 缩放的统一挂点工具。</summary>
    public static class EliteAffixUtil
    {
        /// <summary>世界 Boss 缩放 severity（= tierIndex 8 之上的第 9 档）。</summary>
        public const int WorldBossSeverity = 9;

        private static HediffDef bossRankDef;
        private static bool bossRankSearched;

        public static HediffDef BossRankDef
        {
            get
            {
                if (!bossRankSearched)
                {
                    bossRankSearched = true;
                    bossRankDef = DefDatabase<HediffDef>.GetNamedSilentFail("MMT_BossRank");
                }
                return bossRankDef;
            }
        }

        /// <summary>挂 Boss 分级缩放（全段位挂 MMT_BossRank，severity = tierIndex；F/E 为白板标记档）
        /// + 按段位掷词缀 + 按位阶表 bossSkillCount 授予技能池技能 + bossPhaseEnabled 段挂通用阶段化 hediff。
        /// 副本 worker / Boss 召唤器 / 委托 / 世界 Boss 共用；同时注册到 Boss 血条 HUD。
        /// （mmt-boss-tier-design §5.1：2026-12-17 起去掉 tierIndex≥5 门槛，低段头领怪获得完整 Boss 待遇。）</summary>
        public static void ApplyBossRank(Pawn pawn, int tierIndex)
        {
            if (pawn?.health?.hediffSet == null)
            {
                return;
            }
            tierIndex = Mathf.Clamp(tierIndex, 0, WorldBossSeverity);
            bool isNewApplication = true;
            if (BossRankDef != null)
            {
                Hediff existingRank = pawn.health.hediffSet.GetFirstHediffOfDef(BossRankDef);
                if (existingRank != null)
                {
                    isNewApplication = false;
                    if (existingRank.Severity < tierIndex)
                        existingRank.Severity = tierIndex;
                }
                else
                {
                    Hediff rank = HediffMaker.MakeHediff(BossRankDef, pawn);
                    rank.Severity = tierIndex;
                    pawn.health.AddHediff(rank);
                }
            }
            if (isNewApplication)
            {
                MMT_ProgressionTierDef tier = ProgressionProfile.TierByIndex(Mathf.Min(tierIndex, 8));
                if (Rand.Chance(tier.affixChance))
                {
                    RollAffixes(pawn, tierIndex, Mathf.Max(1, tier.affixCountRange.RandomInRange));
                }
                // 技能池授予（§9：C 段起 bossSkillCount>0；池空/无 abilities 静默跳过）
                BossSkillPool.GrantBossSkills(pawn, tierIndex, tier.bossSkillCount);
                // 通用阶段化（§5.2：S/SS/SSS 段；世界 Boss 走自己的 MMT_WorldBoss hediff，不经此口）
                if (tier.bossPhaseEnabled)
                {
                    HediffDef phaseDef = DefDatabase<HediffDef>.GetNamedSilentFail("MMT_BossPhase");
                    if (phaseDef != null && !pawn.health.hediffSet.HasHediff(phaseDef))
                    {
                        pawn.health.AddHediff(HediffMaker.MakeHediff(phaseDef, pawn));
                    }
                }
                // Boss 装备走精英/Boss 掷点（只升等级不覆盖词条；迷宫内自动跳过）；仅首次挂接掷一次，重复调用幂等
                LootRoll.RollEliteGearForPawn(pawn, Mathf.Min(tierIndex, 8), true);
            }
            pawn.Map?.GetComponent<MMT_MapComponent_BossHud>()?.Register(pawn);
        }

        /// <summary>精英守卫掷点（§5.2：仅类人守卫，A 段 10% 起步每段 +10%，掷中挂 1 条词缀 + 精英装备强化附魔）。</summary>
        public static void ApplyEliteGuard(Pawn pawn, int tierIndex)
        {
            if (pawn?.RaceProps == null || !pawn.RaceProps.Humanlike || tierIndex < 5)
            {
                return;
            }
            MMT_ProgressionTierDef tier = ProgressionProfile.TierByIndex(tierIndex);
            if (Rand.Chance(tier.eliteGuardChance))
            {
                RollAffixes(pawn, tierIndex, 1);
                LootRoll.RollEliteGearForPawn(pawn, tierIndex, false);
            }
        }

        /// <summary>掷词缀：从可用池（minTierIndex ≤ 段位）按 weight 抽 count 条，同互斥组去重；
        /// excludeDefNames 可选排除指定 defName 词缀（如世界 Boss 排除承伤触底/痛阈无效的减伤词条），不传时行为不变。</summary>
        public static void RollAffixes(Pawn pawn, int tierIndex, int count, IEnumerable<string> excludeDefNames = null)
        {
            if (pawn == null || count <= 0)
            {
                return;
            }
            HashSet<string> excluded = excludeDefNames == null
                ? null
                : new HashSet<string>(excludeDefNames);
            List<MMT_EliteAffixDef> pool = new List<MMT_EliteAffixDef>();
            foreach (MMT_EliteAffixDef a in DefDatabase<MMT_EliteAffixDef>.AllDefsListForReading)
            {
                if (a.minTierIndex <= tierIndex && (excluded == null || !excluded.Contains(a.defName)))
                {
                    pool.Add(a);
                }
            }
            // 已有词缀的互斥组不再入池（防重复挂同组）
            HashSet<string> usedGroups = new HashSet<string>();
            foreach (MMT_EliteAffixDef existing in AffixesOf(pawn))
            {
                if (!existing.conflictGroup.NullOrEmpty())
                {
                    usedGroups.Add(existing.conflictGroup);
                }
            }
            pool.RemoveAll(a => !a.conflictGroup.NullOrEmpty() && usedGroups.Contains(a.conflictGroup));
            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                MMT_EliteAffixDef pick = pool.RandomElementByWeight(a => a.weight);
                ApplyAffix(pawn, pick);
                if (!pick.conflictGroup.NullOrEmpty())
                {
                    pool.RemoveAll(a => a.conflictGroup == pick.conflictGroup);
                }
                else
                {
                    pool.Remove(pick);
                }
            }
        }

        /// <summary>挂单条词缀：实例化 Hediff_MMT_Affix 并记录词缀 defName；
        /// 技能型同步授予 AbilityDef；类人个体词缀前缀写入昵称（「狂暴的·张三」）。</summary>
        public static void ApplyAffix(Pawn pawn, MMT_EliteAffixDef affixDef)
        {
            if (pawn == null || affixDef == null)
            {
                return;
            }
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("MMT_EliteAffix");
            if (def == null)
            {
                return;
            }
            bool alreadyHas = false;
            foreach (Hediff h in pawn.health.hediffSet.hediffs)
            {
                if (h is Hediff_MMT_Affix ah && ah.affixDefName == affixDef.defName)
                {
                    alreadyHas = true;
                    break;
                }
            }
            if (!alreadyHas)
            {
                Hediff_MMT_Affix hediff = (Hediff_MMT_Affix)HediffMaker.MakeHediff(def, pawn);
                hediff.affixDefName = affixDef.defName;
                pawn.health.AddHediff(hediff);
            }
            if (affixDef.effectKind == MMTAffixKind.Skill && !affixDef.grantAbilityDefName.NullOrEmpty()
                && pawn.abilities != null)
            {
                AbilityDef abilityDef = DefDatabase<AbilityDef>.GetNamedSilentFail(affixDef.grantAbilityDefName);
                if (abilityDef != null && pawn.abilities.GetAbility(abilityDef) == null)
                {
                    pawn.abilities.GainAbility(abilityDef);
                }
            }
            // 类人个体：词缀前缀写入昵称（多条词缀取首条前缀，避免越长越怪）
            if (pawn.RaceProps != null && pawn.RaceProps.Humanlike && pawn.Name is NameTriple triple
                && !triple.Nick.NullOrEmpty() && !triple.Nick.Contains("·"))
            {
                pawn.Name = new NameTriple(triple.First, affixDef.label + "·" + triple.Nick, triple.Last);
            }
        }

        /// <summary>向已有列表填充 pawn 的词缀（复用列表，避免高频 UI/结算重复 new List）。</summary>
        public static void FillAffixes(Pawn pawn, List<MMT_EliteAffixDef> result)
        {
            result.Clear();
            if (pawn?.health?.hediffSet == null)
            {
                return;
            }
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is Hediff_MMT_Affix affixHediff && affixHediff.Affix != null)
                {
                    result.Add(affixHediff.Affix);
                }
            }
        }

        /// <summary>pawn 身上的词缀清单（低频调用；高频路径请用 FillAffixes 复用列表或直接遍历 hediffs）。</summary>
        public static List<MMT_EliteAffixDef> AffixesOf(Pawn pawn)
        {
            List<MMT_EliteAffixDef> result = new List<MMT_EliteAffixDef>();
            FillAffixes(pawn, result);
            return result;
        }

        /// <summary>Boss 缩放段位（MMT_BossRank severity；无缩放返回 -1）。</summary>
        public static int BossRankOf(Pawn pawn)
        {
            if (pawn?.health?.hediffSet == null || BossRankDef == null)
            {
                return -1;
            }
            Hediff rank = pawn.health.hediffSet.GetFirstHediffOfDef(BossRankDef);
            return rank != null ? Mathf.RoundToInt(rank.Severity) : -1;
        }

        /// <summary>某类词缀的数值合计（吸血/荆棘结算用；取最大者，多条不叠乘）。直接扫 hediff 列表，不分配临时 List。</summary>
        public static float SustainFactor(Pawn pawn, MMTAffixKind kind, System.Func<MMT_EliteAffixDef, float> selector)
        {
            float best = 0f;
            List<Hediff> hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null)
            {
                return best;
            }
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is Hediff_MMT_Affix ah && ah.Affix != null
                    && ah.Affix.effectKind == kind)
                {
                    float v = selector(ah.Affix);
                    if (v > best)
                        best = v;
                }
            }
            return best;
        }

        /// <summary>击杀 XP 倍率：词缀 rewardFactor 乘积（§5.2 显示与奖励）。</summary>
        public static float KillRewardFactor(Pawn victim)
        {
            float factor = 1f;
            List<Hediff> hediffs = victim?.health?.hediffSet?.hediffs;
            if (hediffs == null)
            {
                return factor;
            }
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is Hediff_MMT_Affix ah && ah.Affix != null)
                    factor *= ah.Affix.rewardFactor;
            }
            return factor;
        }

        /// <summary>词缀额外掉落（§5.2）：按各词缀 rewardFactor 折算期望件数（(rewardFactor-1)×0.5）随机取整，
        /// 单次击杀最多掉 2 件（概率制防多条词缀必掉多件滚雪球）；奖励 Band 与品质随 Boss 段位收敛在 1~3 / Good~Masterwork。
        /// 迷宫内默认由 Patch_Maze_NoAffixLoot 拦截。</summary>
        public static void DropAffixLoot(Pawn victim)
        {
            List<MMT_EliteAffixDef> affixes = AffixesOf(victim);
            Map map = victim?.MapHeld ?? victim?.Map;
            if (affixes.Count == 0 || map == null || !victim.PositionHeld.IsValid)
            {
                return;
            }
            float expected = 0f;
            foreach (MMT_EliteAffixDef a in affixes)
            {
                if (a != null)
                    expected += Mathf.Max(0f, a.rewardFactor - 1f) * 0.5f;
            }
            int drops = Mathf.FloorToInt(expected);
            if (Rand.Chance(expected - drops))
                drops++;
            drops = Mathf.Clamp(drops, 0, 2);
            if (drops <= 0)
                return;

            int rank = BossRankOf(victim);
            int lootTier = rank >= 7 ? 3 : (rank >= 4 ? 2 : 1);
            QualityCategory qMin = rank >= 5 ? QualityCategory.Excellent : QualityCategory.Good;
            for (int i = 0; i < drops; i++)
            {
                ThingWithComps gear = DungeonGearGen.Generate(DungeonGearKind.Any, lootTier,
                    qMin, QualityCategory.Masterwork);
                if (gear != null)
                {
                    GenPlace.TryPlaceThing(gear, victim.PositionHeld, map, ThingPlaceMode.Near);
                }
            }
        }

        /// <summary>词缀前缀合成称号（血条/inspect 展示：「狂暴的·不屈的·」）。</summary>
        public static string AffixPrefix(Pawn pawn)
        {
            List<MMT_EliteAffixDef> affixes = AffixesOf(pawn);
            return BuildAffixPrefix(affixes);
        }

        /// <summary>由已有词缀列表拼接前缀字符串（StringBuilder 一次成形）。</summary>
        public static string BuildAffixPrefix(List<MMT_EliteAffixDef> affixes)
        {
            if (affixes == null || affixes.Count == 0)
            {
                return "";
            }
            System.Text.StringBuilder sb = new System.Text.StringBuilder(affixes.Count * 8);
            for (int i = 0; i < affixes.Count; i++)
            {
                sb.Append(affixes[i].label).Append('·');
            }
            return sb.ToString();
        }

        /// <summary>愈合最重伤势（再生/吸血共用）：severity 归零时移除伤势。</summary>
        public static void HealWorstInjury(Pawn pawn, float amount)
        {
            if (pawn?.health?.hediffSet == null || amount <= 0f)
            {
                return;
            }
            Hediff_Injury worst = null;
            foreach (Hediff h in pawn.health.hediffSet.hediffs)
            {
                if (h is Hediff_Injury injury && !injury.IsPermanent() && injury.Severity > 0f
                    && (worst == null || injury.Severity > worst.Severity))
                {
                    worst = injury;
                }
            }
            if (worst == null)
            {
                return;
            }
            worst.Severity -= amount;
            if (worst.Severity <= 0.01f)
            {
                pawn.health.RemoveHediff(worst);
            }
        }
    }

    /// <summary>词缀额外装备掉落独立击杀结算（Pawn.Kill Postfix）：不依赖 dinfo 非空或击杀者挂 CompPawnProgress，
    /// 炮塔/机械/宠物击杀与无 Boss 字样普通怪词缀携带者均可正常掉落；迷宫内仍由 Patch_Maze_NoAffixLoot 拦截。</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_AffixKillLoot
    {
        public static void Postfix(Pawn __instance)
        {
            if (__instance != null)
            {
                EliteAffixUtil.DropAffixLoot(__instance);
            }
        }
    }
}
