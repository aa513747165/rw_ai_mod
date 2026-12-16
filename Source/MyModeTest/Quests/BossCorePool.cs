using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// Boss 核心血池（仅非 GCF Boss：召唤兽 Boss×11、MO 召唤生物 Boss、世界 Boss 熔火元素领主）：
    /// Boss 不再因个别部位（头/心脏/躯干）被打穿而提前死亡——血条即唯一真实血量。
    /// 机制：comp 持有「核心血池」= 初始化时 Σ全部位最大HP × poolFactor；
    /// 一切实际伤害（护盾吸收之外）按减免前火力 1:1 扣池，池空 = 唯一常规死法
    /// （池空后 ShouldBeDead 门控放行，由原版 CheckForStateChange 走正常死亡结算）。
    /// 主干（解剖根部件 body.corePart）命中被全额吞掉：主干 = 核心承载体、永不损毁，
    /// 防「主干 HP 远小于池」导致的提前致死与全部件缺失僵尸态；
    /// 其余部位照常受伤/打断（封招、减移速）但不再致死；Boss 全程不倒地（疼痛休克/断腿仅表现为战力折损）。
    /// 防僵尸兜底：主干缺毁或意识归零（脑毁）→ 池清零立即死亡（正常路径已被吞伤+门控覆盖，此为双保险）。
    /// 回血同步：回复技能只奶部位、不经伤害通道，每 47 tick 轮询 Σ部位当前HP，
    /// 正差值（净治疗量）× healFactor 加回池（封顶池上限），负差值忽略（伤害已单独记账）。
    /// 共享种族（Summons/MO 原作生物）挂 comp 时须 requireMonsterFaction=true：
    /// 仅魔物派系（MMT_Monster）或带 Boss 段位 hediff 的个体激活，玩家侧召唤物同种族但 comp 全程静默。
    /// 血条 HUD / 世界 Boss 阶段 / 词缀触发 / 斩杀判定统一经 MMTBossCorePoolUtil.HealthPercent 读取
    /// （无池个体回退原版 SummaryHealthPercent，对非 Boss 零影响）。
    /// GCF 巨兽（熔核巨像/钢铁环垒）不挂本 comp——其阶段化与致死逻辑由 GCF onlyDieWhenCoreDestroyed 体系负责。
    /// </summary>
    public class CompProperties_MMTBossCorePool : CompProperties
    {
        /// <summary>池上限系数：池 = Σ全部位最大HP × 本系数（默认 1.0 = 全身血量总和）。</summary>
        public float poolFactor = 1f;

        /// <summary>共享种族门禁：仅魔物派系/Boss 段位个体激活（Summons、MO 等原作种族挂 comp 时必开）。</summary>
        public bool requireMonsterFaction = false;

        /// <summary>回血入账系数：Boss 回复技能奶回部位时，净治疗量（部位HP正差值）× 本系数加回池（默认 1.0）。</summary>
        public float healFactor = 1f;

        public CompProperties_MMTBossCorePool()
        {
            compClass = typeof(CompMMTBossCorePool);
        }
    }

    public class CompMMTBossCorePool : ThingComp
    {
        /// <summary>防僵尸兜底巡检间隔（tick）。</summary>
        private const int WatchdogInterval = 120;

        /// <summary>回血同步轮询间隔（tick，质数错开看门狗节拍）。</summary>
        private const int HealSyncInterval = 47;

        private float poolCur = -1f;
        private float poolMax = -1f;
        private float cachedHealthScale = -1f;

        /// <summary>上次轮询的 Σ部位当前HP 快照（-1 = 未取样）。</summary>
        private float lastPartHpSum = -1f;

        private Pawn Pawn => parent as Pawn;

        public CompProperties_MMTBossCorePool Props => (CompProperties_MMTBossCorePool)props;

        /// <summary>comp 是否处于激活状态（宿主为存活 pawn 且通过派系门禁）。</summary>
        public bool Active
        {
            get
            {
                Pawn p = Pawn;
                if (p == null || p.Dead)
                {
                    return false;
                }
                if (!Props.requireMonsterFaction)
                {
                    return true;
                }
                return (p.Faction != null && p.Faction == MMTMonsterFaction.Get)
                    || EliteAffixUtil.BossRankOf(p) >= 0;
            }
        }

        public float PoolCur
        {
            get { EnsureInit(); return Mathf.Max(0f, poolCur); }
        }

        public float PoolMax
        {
            get { EnsureInit(); return Mathf.Max(1f, poolMax); }
        }

        /// <summary>池百分比（血条/阶段/词缀统一口径）。</summary>
        public float HealthPercent
        {
            get
            {
                EnsureInit();
                return poolMax > 0f ? Mathf.Clamp01(poolCur / poolMax) : 1f;
            }
        }

        public bool PoolDepleted
        {
            get { EnsureInit(); return poolCur <= 0f; }
        }

        /// <summary>惰性初始化：池上限 = Σ全部位最大HP × poolFactor。
        /// 惰性到首次读取（而非 PostSpawnSetup）以等 Boss 段位缩放 hediff 落位后再取样 HealthScale；
        /// 初始化后 HealthScale 再变化时按比例同步缩放池。</summary>
        private void EnsureInit()
        {
            Pawn p = Pawn;
            if (p?.RaceProps?.body == null)
            {
                return;
            }
            float hs = p.HealthScale;
            if (poolMax > 0f)
            {
                if (cachedHealthScale > 0f && !Mathf.Approximately(hs, cachedHealthScale))
                {
                    float ratio = hs / cachedHealthScale;
                    poolMax *= ratio;
                    poolCur *= ratio;
                    if (lastPartHpSum > 0f)
                    {
                        lastPartHpSum *= ratio;
                    }
                    cachedHealthScale = hs;
                }
                return;
            }
            float sum = 0f;
            var parts = p.RaceProps.body.AllParts;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i]?.def != null)
                {
                    sum += parts[i].def.GetMaxHealth(p);
                }
            }
            poolMax = Mathf.Max(1f, sum * Props.poolFactor);
            poolCur = poolMax;
            cachedHealthScale = hs;
        }

        /// <summary>伤害记账：扣池；池空则触发原版状态检查（ShouldBeDead 门控放行 → 正常死亡）。</summary>
        public void NotifyDamage(float amount, Pawn pawn, DamageInfo dinfo)
        {
            if (amount <= 0f || pawn == null || pawn.Dead)
            {
                return;
            }
            EnsureInit();
            poolCur -= amount;
            if (poolCur <= 0f)
            {
                poolCur = 0f;
                pawn.health?.CheckForStateChange(dinfo, null);
            }
        }

        /// <summary>周期驱动：回血同步轮询 + 防僵尸兜底巡检（主干缺毁/意识归零 → 池清零立即死亡）。</summary>
        public override void CompTick()
        {
            base.CompTick();
            Pawn p = Pawn;
            if (p == null || p.Dead || !p.Spawned)
            {
                return;
            }
            bool healTick = p.IsHashIntervalTick(HealSyncInterval);
            bool watchTick = p.IsHashIntervalTick(WatchdogInterval);
            if ((!healTick && !watchTick) || !Active)
            {
                return;
            }
            if (healTick)
            {
                SyncHealing(p);
            }
            if (watchTick && FoundationDestroyed(p))
            {
                poolCur = 0f;
                p.Kill(null, null);
            }
        }

        /// <summary>回血同步：Boss 回复技能只奶部位、不经伤害通道，池需轮询对齐——
        /// 对比 Σ部位当前HP 与上次快照，正差值（净治疗量）× healFactor 加回池（封顶池上限）；
        /// 负差值（受伤）忽略：伤害已按减免前火力在伤害通道单独记账，不重复扣池。</summary>
        private void SyncHealing(Pawn p)
        {
            EnsureInit();
            if (poolMax <= 0f || p.RaceProps?.body == null || p.health?.hediffSet == null)
            {
                return;
            }
            float sum = 0f;
            var parts = p.RaceProps.body.AllParts;
            HediffSet hediffs = p.health.hediffSet;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i]?.def != null)
                {
                    sum += hediffs.GetPartHealth(parts[i]);
                }
            }
            if (lastPartHpSum < 0f)
            {
                lastPartHpSum = sum;
                return;
            }
            float delta = sum - lastPartHpSum;
            lastPartHpSum = sum;
            if (delta > 0f && poolCur > 0f)
            {
                poolCur = Mathf.Min(poolMax, poolCur + delta * Props.healFactor);
            }
        }

        /// <summary>根基损毁判定：主干（解剖根部件）缺毁，或意识归零（脑毁）。</summary>
        public static bool FoundationDestroyed(Pawn pawn)
        {
            if (pawn?.health?.hediffSet == null)
            {
                return false;
            }
            BodyPartRecord root = pawn.RaceProps?.body?.corePart;
            if (root != null && pawn.health.hediffSet.PartIsMissing(root))
            {
                return true;
            }
            return pawn.health.capacities != null
                && !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Consciousness);
        }

        /// <summary>查看面板显示核心血池（激活时）。</summary>
        public override string CompInspectStringExtra()
        {
            if (!Active)
            {
                return null;
            }
            return "核心血池：" + PoolCur.ToString("F0") + " / " + PoolMax.ToString("F0");
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref poolCur, "mmtBossCorePoolCur", -1f);
            Scribe_Values.Look(ref poolMax, "mmtBossCorePoolMax", -1f);
            Scribe_Values.Look(ref cachedHealthScale, "mmtBossCorePoolHealthScale", -1f);
        }
    }

    /// <summary>Boss 血量统一口径：带激活核心血池的个体读池，否则回退原版 SummaryHealthPercent。</summary>
    public static class MMTBossCorePoolUtil
    {
        public static CompMMTBossCorePool GetActive(Pawn pawn)
        {
            if (pawn == null)
            {
                return null;
            }
            CompMMTBossCorePool comp = pawn.GetComp<CompMMTBossCorePool>();
            return comp != null && comp.Active ? comp : null;
        }

        public static float HealthPercent(Pawn pawn)
        {
            CompMMTBossCorePool comp = GetActive(pawn);
            if (comp != null)
            {
                return comp.HealthPercent;
            }
            return pawn?.health?.summaryHealth?.SummaryHealthPercent ?? 1f;
        }
    }

    /// <summary>
    /// 核心血池伤害记账补丁：PreApplyDamage 前置（低优先级 = 跑在 Boss/精英护盾吸收之后，
    /// 被护盾全额吸收的伤害不扣池）。池按减免前火力 1:1 记账（与血条同口径，过量伤害计入核心）；
    /// 命中主干（解剖根部件）的伤害记账后全额吞掉——主干永不损毁（核心=总血量的承载体）。
    /// </summary>
    [HarmonyPatch(typeof(Pawn), "PreApplyDamage")]
    [HarmonyPriority(Priority.Low)]
    public static class MMT_BossCorePoolDamagePatch
    {
        public static bool Prefix(Pawn __instance, ref DamageInfo dinfo, ref bool absorbed)
        {
            if (absorbed)
            {
                return true;
            }
            CompMMTBossCorePool comp = MMTBossCorePoolUtil.GetActive(__instance);
            if (comp == null)
            {
                return true;
            }
            if (dinfo.Def == null || !dinfo.Def.harmsHealth || dinfo.Amount <= 0f)
            {
                return true;
            }
            comp.NotifyDamage(dinfo.Amount, __instance, dinfo);
            if (__instance.Dead)
            {
                absorbed = true;
                return false;
            }
            BodyPartRecord root = __instance.RaceProps?.body?.corePart;
            if (root != null && dinfo.HitPart == root)
            {
                absorbed = true;
                return false;
            }
            return true;
        }
    }

    /// <summary>
    /// 核心血池死亡门控：激活血池的 Boss 仅当 池空 / Destroyed / 根基损毁（主干缺毁或脑毁）时死亡，
    /// 其余致死途径（致命部位缺毁、失血、累计伤害阈值）一律拦截。
    /// </summary>
    [HarmonyPatch(typeof(Pawn_HealthTracker), "ShouldBeDead")]
    public static class MMT_BossCorePoolShouldBeDeadPatch
    {
        public static void Postfix(Pawn ___pawn, ref bool __result)
        {
            CompMMTBossCorePool comp = MMTBossCorePoolUtil.GetActive(___pawn);
            if (comp == null || ___pawn.Destroyed)
            {
                return;
            }
            __result = comp.PoolDepleted || CompMMTBossCorePool.FoundationDestroyed(___pawn);
        }
    }

    /// <summary>
    /// 核心血池倒地门控：激活血池的 Boss 全程不倒地——血条未空前不存在"打瘫"捷径，
    /// 疼痛休克/断腿仅表现为战力折损（移速/操作下降），战斗以池空为唯一终点。
    /// </summary>
    [HarmonyPatch(typeof(Pawn_HealthTracker), "ShouldBeDowned")]
    public static class MMT_BossCorePoolShouldBeDownedPatch
    {
        public static void Postfix(Pawn ___pawn, ref bool __result)
        {
            if (__result && MMTBossCorePoolUtil.GetActive(___pawn) != null && !___pawn.Destroyed)
            {
                __result = false;
            }
        }
    }
}
