using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    // 统一难度体系·等级锚（mmt-progression-difficulty-design.md §2）：
    // EDL（有效难度等级）= 等级权重 × 殖民地等效等级 + 财富权重 × 财富等效等级（默认 5:5，设置可调）；
    // 位阶表 MMT_ProgressionTierDef 全 XML（数值唯一权威），F~SSS 九段，委托/副本/Boss 三系统统一查表；
    // EDL 走 10 天移动平均（§7.2 难度回落保护），由 GameComponent_Progression 每日采样存档；
    // XML 缺失时回退内置默认表（与 XML 同值，保证无 XML 也可运行）。

    /// <summary>位阶定义（mmt-progression-difficulty-design.md §2.4）：EDL 区间、选怪战力区间、
    /// 副本威胁系数、Boss 预算系数、委托奖励、词缀掷点参数，全部 XML 化。</summary>
    public class MMT_ProgressionTierDef : Def
    {
        /// <summary>段位序号（0=F … 8=SSS）。</summary>
        public int tierIndex;

        /// <summary>EDL 区间下限（[minEDL, 下一档 minEDL)）。</summary>
        public float minEDL;

        /// <summary>委托选怪 combatPower 区间。</summary>
        public FloatRange combatPowerRange = new FloatRange(0f, 40f);

        /// <summary>袭击/副本统一威胁系数（原版威胁点 × 本系数，线性 0.5（F）→ 2.0（SSS））。</summary>
        public float threatFactor = 1f;

        /// <summary>Boss 预算系数（0 = 不出 Boss）。</summary>
        public float bossBudgetFactor;

        /// <summary>副本 Boss 最低预算点（份额预算不足时从守卫/工事份额让出，整体仍受 MaxBossBudgetShareOfT 上限约束）。</summary>
        public float bossMinBudget;

        /// <summary>奖励倍率基准（XP/白银/掉落 tier 基准）。</summary>
        public float rewardFactor = 1f;

        /// <summary>委托 XP 总量（参与者均分）。</summary>
        public float xpReward;

        /// <summary>委托白银奖励。</summary>
        public int silverReward;

        /// <summary>B 级以上附能量结晶数。</summary>
        public int crystalCount;

        /// <summary>旧委托保底凭证数（2026-12-23 起位阶表全置 0，凭证改为 GuildQuestRank 概率掷点碎片/成品）。</summary>
        public int tokenCount;

        /// <summary>精英词缀掷点概率（Boss 与精英守卫共用，§5.2）。</summary>
        public float affixChance;

        /// <summary>精英词缀条数区间（Boss 掷中词缀时）。</summary>
        public IntRange affixCountRange = new IntRange(0, 0);

        /// <summary>精英守卫掷点概率（据点守卫类人个体，§5.2）。</summary>
        public float eliteGuardChance;

        /// <summary>【兼容保留，LootRoll 已不再读取】旧敌人装备强化出现概率；现行参数见 MMT_LootRollConfig.xml。</summary>
        public float lootEnhanceChance;

        /// <summary>【兼容保留，LootRoll 已不再读取】旧敌人装备强化等级上限；现行参数见 MMT_LootRollConfig.xml。</summary>
        public int lootMaxLevel = 3;

        /// <summary>【兼容保留，LootRoll 已不再读取】旧敌人装备附魔出现概率；现行参数见 MMT_LootRollConfig.xml。</summary>
        public float lootEnchantChance;

        /// <summary>生成时授予 Boss 的技能数上限（Boss 技能池，mmt-boss-tier-design §4；0 = 白板）。</summary>
        public int bossSkillCount;

        /// <summary>是否挂通用阶段化 hediff（MMT_BossPhase，S/SS/SSS 段）。</summary>
        public bool bossPhaseEnabled;

        /// <summary>阶段化是否含 HP<60% 召唤波（SS/SSS 段；S 段仅残血狂暴）。</summary>
        public bool bossSummonWave;

        /// <summary>Boss 渲染放大系数（drawSize 倍率；≤1.01 视为不放大）。</summary>
        public float bossRenderScale = 1f;

        /// <summary>解锁提示文本（信件/inspect 展示）。</summary>
        public string unlockHints;
    }

    /// <summary>统一难度锚（EDL）与位阶查表入口。</summary>
    public static class ProgressionProfile
    {
        /// <summary>财富映射渐近上限（§2.2：Lv_wealth = 150 × W / (W + 200万)；200 万 → 75 级）。</summary>
        public const float WealthLevelCap = 150f;

        private const float WealthLevelHalf = 2000000f;

        // ---- 位阶表（XML 优先，缺失回退内置默认；数值唯一权威是 XML） ----

        private static List<MMT_ProgressionTierDef> tierCache;

        /// <summary>全部位阶（按 minEDL 升序）。</summary>
        public static List<MMT_ProgressionTierDef> Tiers
        {
            get
            {
                if (tierCache == null)
                {
                    List<MMT_ProgressionTierDef> defs = DefDatabase<MMT_ProgressionTierDef>.AllDefsListForReading;
                    tierCache = defs != null && defs.Count > 0
                        ? defs.OrderBy(t => t.minEDL).ToList()
                        : FallbackTiers();
                }
                return tierCache;
            }
        }

        /// <summary>内置回退位阶表（与 MMT_ProgressionTiers.xml 同值；XML 缺失时兜底）。</summary>
        private static List<MMT_ProgressionTierDef> FallbackTiers()
        {
            // (index, minEDL, cpMin, cpMax, threat, bossBudget, xp, silver, crystal, token,
            //  affixChance, affixMin~affixMax, eliteGuardChance, lootEnhanceChance, lootMaxLevel, lootEnchantChance)
            (int idx, float edl, float cpMin, float cpMax, float threat, float boss, float xp, int silver, int crystal, int token, float affix, int affixMin, int affixMax, float elite, float lootCh, int lootLv, float lootEn)[] rows =
            {
                (0, 0f, 0f, 40f, 0.5f, 0.2f, 200f, 50, 0, 0, 0f, 0, 0, 0f, 0.10f, 3, 0f),
                (1, 4f, 35f, 60f, 0.69f, 0.3f, 800f, 90, 0, 0, 0f, 0, 0, 0f, 0.15f, 3, 0f),
                (2, 11f, 55f, 85f, 0.88f, 0.6f, 1800f, 162, 0, 0, 0.15f, 1, 1, 0f, 0.20f, 3, 0f),
                (3, 21f, 80f, 115f, 1.06f, 0.9f, 3200f, 292, 0, 0, 0.3f, 1, 1, 0f, 0.25f, 3, 0f),
                (4, 34f, 110f, 155f, 1.25f, 1.2f, 5000f, 525, 2, 0, 0.5f, 1, 1, 0f, 0.30f, 3, 0f),
                (5, 51f, 150f, 230f, 1.44f, 1.5f, 7200f, 945, 3, 0, 0.6f, 1, 1, 0.1f, 0.35f, 6, 0.35f),
                (6, 72f, 220f, 320f, 1.63f, 1.8f, 9800f, 1701, 4, 0, 0.7f, 1, 2, 0.2f, 0.40f, 9, 0.40f),
                (7, 98f, 300f, 620f, 1.81f, 2.2f, 12800f, 3062, 5, 0, 0.8f, 2, 2, 0.3f, 0.45f, 9, 0.45f),
                (8, 127f, 600f, 100000f, 2f, 2.6f, 16200f, 5511, 6, 0, 1f, 2, 3, 0.4f, 0.50f, 12, 0.50f),
            };
            // Boss 机制复杂度四字段（mmt-boss-tier-design §4）：技能数 / 阶段化 / 召唤波 / 渲染放大
            (int skills, bool phase, bool wave, float scale)[] bossRows =
            {
                (0, false, false, 1.0f), (0, false, false, 1.0f), (0, false, false, 1.0f),
                (1, false, false, 1.05f), (1, false, false, 1.1f), (1, false, false, 1.15f),
                (2, true, false, 1.2f), (2, true, true, 1.35f), (3, true, true, 1.5f),
            };
            float[] bossMinBudgetRows = { 80f, 110f, 150f, 220f, 350f, 550f, 850f, 1300f, 1900f };
            List<MMT_ProgressionTierDef> list = new List<MMT_ProgressionTierDef>();
            foreach ((int idx, float edl, float cpMin, float cpMax, float threat, float boss, float xp, int silver, int crystal, int token, float affix, int affixMin, int affixMax, float elite, float lootCh, int lootLv, float lootEn) r in rows)
            {
                list.Add(new MMT_ProgressionTierDef
                {
                    defName = "MMT_Tier_" + GuildQuestRankName(r.idx),
                    label = GuildQuestRankName(r.idx) + " 级",
                    tierIndex = r.idx,
                    minEDL = r.edl,
                    combatPowerRange = new FloatRange(r.cpMin, r.cpMax),
                    threatFactor = r.threat,
                    bossBudgetFactor = r.boss,
                    bossMinBudget = bossMinBudgetRows[r.idx],
                    rewardFactor = 1f,
                    xpReward = r.xp,
                    silverReward = r.silver,
                    crystalCount = r.crystal,
                    tokenCount = r.token,
                    affixChance = r.affix,
                    affixCountRange = new IntRange(r.affixMin, r.affixMax),
                    eliteGuardChance = r.elite,
                    lootEnhanceChance = r.lootCh,
                    lootMaxLevel = r.lootLv,
                    lootEnchantChance = r.lootEn,
                    bossSkillCount = bossRows[r.idx].skills,
                    bossPhaseEnabled = bossRows[r.idx].phase,
                    bossSummonWave = bossRows[r.idx].wave,
                    bossRenderScale = bossRows[r.idx].scale,
                });
            }
            return list;
        }

        private static string GuildQuestRankName(int index)
        {
            return GuildQuestRank.Names[Mathf.Clamp(index, 0, GuildQuestRank.Count - 1)];
        }

        /// <summary>EDL → 位阶（区间内最大 minEDL ≤ EDL 者；低于 F 下限按 F）。</summary>
        public static MMT_ProgressionTierDef TierForEDL(float edl)
        {
            List<MMT_ProgressionTierDef> tiers = Tiers;
            MMT_ProgressionTierDef best = tiers[0];
            for (int i = 0; i < tiers.Count; i++)
            {
                if (edl >= tiers[i].minEDL)
                {
                    best = tiers[i];
                }
            }
            return best;
        }

        /// <summary>按序号取位阶（钳到表内）。</summary>
        public static MMT_ProgressionTierDef TierByIndex(int index)
        {
            List<MMT_ProgressionTierDef> tiers = Tiers;
            index = Mathf.Clamp(index, 0, tiers.Count - 1);
            int target = Mathf.Clamp(index, tiers[0].tierIndex, tiers[tiers.Count - 1].tierIndex);
            foreach (MMT_ProgressionTierDef t in tiers)
            {
                if (t.tierIndex == target)
                {
                    return t;
                }
            }
            return tiers[index];
        }

        // ---- 等级锚（§2.1：max(平均, 最高×0.75)，与旧 GuildQuestRank.ForColony 同公式） ----

        private static int colonyLevelCacheTick = -1000;
        private static float colonyLevelCacheValue = 1f;

        /// <summary>殖民地等效历练等级（全部自由殖民者；15 tick 短缓存，避免位阶/EDL 查询反复跨图枚举殖民者）。</summary>
        public static float ColonyLevel()
        {
            int now = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            if (now >= colonyLevelCacheTick && now - colonyLevelCacheTick < 15)
                return colonyLevelCacheValue;
            colonyLevelCacheTick = now;
            colonyLevelCacheValue = SquadLevel(PawnsFinder.AllMaps_FreeColonists);
            return colonyLevelCacheValue;
        }

        /// <summary>队伍等效历练等级（§4.3 副本队伍快照口径：仅算到场的自由殖民者）。</summary>
        public static float SquadLevel(IEnumerable<Pawn> pawns)
        {
            float maxLevel = 1f;
            float sum = 0f;
            int n = 0;
            foreach (Pawn pawn in pawns)
            {
                if (pawn == null || pawn.Dead)
                {
                    continue;
                }
                CompPawnProgress comp = CompPawnProgress.Get(pawn);
                float lv = comp?.level ?? 1f;
                maxLevel = Mathf.Max(maxLevel, lv);
                sum += lv;
                n++;
            }
            return Mathf.Max(n > 0 ? sum / n : 1f, maxLevel * 0.75f);
        }

        // ---- 财富锚（§2.2：渐近曲线封顶 150，半饱和点 200 万） ----

        public static float WealthLevel(float wealth)
        {
            return WealthLevelCap * wealth / (wealth + WealthLevelHalf);
        }

        // ---- 合成（§2.3，权重走设置默认 7:3；× 难度系数设置） ----

        /// <summary>等级锚达到 SSS 的参考历练等级（等级 500 对应 EDL SSS）。</summary>
        public const float SssAnchorLevel = 500f;

        /// <summary>历练等级映射为 EDL 等级锚值：按 SSS 档 minEDL 与当前等级权重反算，使 level=500 时
        /// 零财富、难度系数 1 下的即时 EDL 恰好等于 SSS minEDL（127）；level 超过 500 后继续线性上升（位阶仍封顶 SSS）。</summary>
        public static float LevelEdlAnchor(float level)
        {
            MMT_ProgressionTierDef sss = TierByIndex(8);
            float sssMinEdl = sss != null ? sss.minEDL : 127f;
            float lw = Mathf.Clamp(MMTSettings.DifficultyLevelWeight, 0.05f, 1f);
            return sssMinEdl / lw * (level / SssAnchorLevel);
        }

        /// <summary>即时 EDL（不含移动平均；等级锚经 LevelEdlAnchor 映射）。</summary>
        public static float RawEDL(Map homeMap)
        {
            float levelWeight = MMTSettings.DifficultyLevelWeight;
            float edl = levelWeight * LevelEdlAnchor(ColonyLevel())
                + (1f - levelWeight) * WealthLevel(homeMap?.wealthWatcher?.WealthTotal ?? 0f);
            return edl * MMTSettings.DifficultyFactor;
        }

        /// <summary>EDL（10 天移动平均，§7.2 回落保护；无采样时取即时值）。</summary>
        public static float EDL(Map homeMap)
        {
            GameComponent_Progression comp = GameComponent_Progression.Current;
            if (comp == null || !comp.HasSamples)
            {
                return RawEDL(homeMap);
            }
            return comp.AverageEDL(RawEDL(homeMap));
        }

        /// <summary>当前殖民地段位（等级锚达到 500 时直接锁定 SSS，不等 10 天移动平均追平；否则按 EDL 区间查表）。</summary>
        public static MMT_ProgressionTierDef TierOf(Map homeMap)
        {
            if (ColonyLevel() >= SssAnchorLevel)
                return TierByIndex(8);
            return TierForEDL(EDL(homeMap));
        }

        /// <summary>袭击威胁系数（原版袭击统一缩放 postfix 用；副本同经此口——其基底就是 DefaultThreatPointsNow，
        /// 位阶缩放由 RaidThreatScaling postfix 统一施加；设置开关 raidEdlScalingEnabled 关/无图时回 1）。</summary>
        public static float RaidThreatFactor(Map homeMap)
        {
            if (!MMTSettings.RaidEdlScalingEnabled)
                return 1f;
            return TierOf(homeMap).threatFactor;
        }
    }

    /// <summary>EDL 移动平均采样（§7.2）：每日采样一次即时 EDL，保留最近 10 天取均值，
    /// 防止团灭后被高难度内容补刀、也防"故意送死降难度"。采样存档，读档后连续。</summary>
    public class GameComponent_Progression : GameComponent
    {
        /// <summary>采样间隔（1 游戏天）。</summary>
        private const int SampleIntervalTicks = 60000;

        /// <summary>保留采样天数（移动平均窗口）。</summary>
        private const int WindowDays = 10;

        public static GameComponent_Progression Current
        {
            get { return Verse.Current.Game?.GetComponent<GameComponent_Progression>(); }
        }

        private int lastSampleTick = -1;
        private List<float> edlSamples = new List<float>();

        public GameComponent_Progression(Game game)
        {
        }

        public bool HasSamples
        {
            get { return edlSamples.Count > 0; }
        }

        /// <summary>移动平均 EDL（窗口均值；窗口不满时均值含当前即时值）。</summary>
        public float AverageEDL(float currentRaw)
        {
            if (edlSamples.Count == 0)
            {
                return currentRaw;
            }
            float sum = currentRaw;
            foreach (float s in edlSamples)
            {
                sum += s;
            }
            return sum / (edlSamples.Count + 1);
        }

        /// <summary>当前即时 EDL 采样入窗（调试工具与每日 tick 共用）。</summary>
        public void SampleNow(Map homeMap)
        {
            edlSamples.Add(ProgressionProfile.RawEDL(homeMap));
            if (edlSamples.Count > WindowDays)
            {
                edlSamples.RemoveRange(0, edlSamples.Count - WindowDays);
            }
        }

        public override void GameComponentTick()
        {
            base.GameComponentTick();
            int now = Find.TickManager.TicksGame;
            if (now % SampleIntervalTicks != 0)
            {
                return;
            }
            Map home = Find.AnyPlayerHomeMap;
            if (home != null)
            {
                SampleNow(home);
            }
            lastSampleTick = now;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref lastSampleTick, "progressionLastSampleTick", -1);
            Scribe_Collections.Look(ref edlSamples, "progressionEdlSamples", LookMode.Value);
            if (edlSamples == null)
            {
                edlSamples = new List<float>();
            }
        }
    }
}
