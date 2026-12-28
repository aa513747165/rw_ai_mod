using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>Boss 池显式标记扩展：第三方或 MMT 新 Boss 在 PawnKindDef 的 modExtensions 挂本扩展即可加入自动扫描池。</summary>
    public class DefModExtension_MMTBossPoolExtension : DefModExtension
    {
        public bool enabled = true;
    }

    /// <summary>
    /// Boss 池（mmt-dungeon-design.md §4.7）：候选 = XML 白名单 ∪ 高 CP 宽放自动扫描，按威胁预算选取，可多只。
    /// 自动扫描宽放收 CP≥40 的战斗单位（兼容其它 Mod 不写 isBoss 的 Boss），但排除异常黑名单、Dryad 树精仆从、
    /// 原版/MO 召唤物（MO_Summon_/Summons_ 前缀及非 MMT 的 neverIncludeInQuests）、MMT 特战裸兵与限时小火元素、
    /// 以及超高武器/防具预算 NPC（防天价装备掉落离群）。minCombatPower/maxCombatPower 按名义 CP 过滤，
    /// 预算扣费与可负担判断按 EffectiveBossCost，首轮预算内无候选时保底出 1 只最便宜 Boss。
    /// 池构建结果静态缓存一次（Def 库运行期不变），选取只发生在据点地图生成瞬间。
    /// </summary>
    public static class BossPool
    {
        /// <summary>自动扫描战力门槛（mmt-boss-tier-design §5.4：150→40，F 段 combatPowerRange 上限，
        /// 低段副本即可抽到低战力"头领怪"；更高门槛由 PickBosses/AutoScan 参数过滤）。</summary>
        public const float AutoScanMinCombatPower = 40f;

        /// <summary>血条 HUD 回退识别门槛（§5.4 保守项：未挂 BossRank hediff 的个体维持高门槛，
        /// 避免低段普通敌怪误上血条；Boss 一律由 BossRank hediff 追踪）。</summary>
        public const float HudFallbackMinCombatPower = 150f;

        /// <summary>自动扫描超高装备预算 NPC 过滤阈值：排除带天价武器/护甲的离群 NPC（如 CP5000 配十几万银法杖单位）。</summary>
        public const float MaxAutoBossWeaponMoney = 20000f;
        public const float MaxAutoBossApparelMoney = 40000f;

        /// <summary>非 Boss 的特战裸兵与限时召唤小怪：不入自动池（也不经普通白名单误放；无条件菜单白名单除外）。</summary>
        private static readonly HashSet<string> ExcludedAutoSupportAndSummonDefNames = new HashSet<string>
        {
            "MMT_EliteMedic", "MMT_EliteShieldbearer", "MMT_EliteKamikaze", "MMT_EliteWarcaller",
            "MMT_EliteBreacher", "MMT_FireElementalLesser"
        };

        /// <summary>特殊异常实体黑名单：脱离 Bossgroup 有卡关或计价失真风险，BossPool 路径强制排除。</summary>
        private static readonly HashSet<string> ExcludedBossDefNames = new HashSet<string>
        {
            "Revenant", "Metalhorror", "Nociosphere", "FleshmassNucleus"
        };

        private static List<PawnKindDef> scanCache;

        private static readonly float[] TierMinBossCombatPower =
        {
            40f, 40f, 40f, 60f, 90f, 130f, 180f, 260f, 360f
        };

        /// <summary>段位化最低战力档：平缓曲线 F~D 40 / C 60 / B 90 / A 130 / S 180 / SS 260 / SSS 360。
        /// combatPowerRange 是普通委托目标区间，直接拿来当 Boss 下限会在低段跳档滤光便宜 Boss（如 D=55 滤掉 CP45 档）。</summary>
        public static float MinCombatPowerForTier(int tierIndex)
        {
            int i = Mathf.Clamp(tierIndex, 0, TierMinBossCombatPower.Length - 1);
            return TierMinBossCombatPower[i];
        }

        /// <summary>MMT 自建 Boss 判定（MO 召唤兽克隆、Summon 克隆、火元素领主与 GCF 巨兽 Boss）。</summary>
        public static bool IsMmtBossKind(PawnKindDef kind)
        {
            if (kind?.defName == null)
                return false;
            string name = kind.defName;
            return name.StartsWith("MMT_MOBoss_", System.StringComparison.Ordinal)
                || name.StartsWith("MMT_SummonBoss_", System.StringComparison.Ordinal)
                || name == "MMT_BossFireElementalLord"
                || name == "MMT_BossGiantFireColossus"
                || name == "MMT_BossGiantFortress";
        }

        /// <summary>异常黑名单判定（对 BossPool 自动扫描、普通白名单与预算抽选强制生效）。</summary>
        public static bool IsExcludedBossKind(PawnKindDef kind)
        {
            return kind == null || (kind.defName != null && ExcludedBossDefNames.Contains(kind.defName));
        }

        /// <summary>自动扫描排除项（异常黑名单、Dryad 树精仆从、召唤物、特战裸兵/限时小怪、超高装备预算 NPC）。</summary>
        public static bool IsExcludedFromAutoScan(PawnKindDef kind)
        {
            if (kind?.RaceProps == null)
                return true;
            if (IsExcludedBossKind(kind))
                return true;
            string name = kind.defName ?? "";
            if (kind.RaceProps.Dryad || name.IndexOf("Dryad", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (ExcludedAutoSupportAndSummonDefNames.Contains(name))
                return true;
            if (!IsMmtBossKind(kind))
            {
                if (kind.RaceProps.neverIncludeInQuests)
                    return true;
                if (name.StartsWith("MO_Summon_", System.StringComparison.Ordinal)
                    || name.StartsWith("Summons_", System.StringComparison.Ordinal))
                    return true;
            }
            if (kind.weaponMoney.max > MaxAutoBossWeaponMoney || kind.apparelMoney.max > MaxAutoBossApparelMoney)
                return true;
            return false;
        }

        /// <summary>
        /// 全库自动扫描（按 AutoScanMinCombatPower 缓存一次；更高门槛从缓存过滤）：高 CP 宽放收 CP≥40 的战斗单位，
        /// 兼容不写 isBoss 的第三方 Boss；排除项见 IsExcludedFromAutoScan。返回副本不改坏缓存。
        /// </summary>
        public static List<PawnKindDef> AutoScan(float minCombatPower)
        {
            if (scanCache == null)
            {
                scanCache = new List<PawnKindDef>();
                foreach (PawnKindDef kind in DefDatabase<PawnKindDef>.AllDefsListForReading)
                {
                    if (kind?.RaceProps == null || !kind.isFighter)
                        continue;
                    if (kind.combatPower < AutoScanMinCombatPower || !IsHostileCapable(kind) || IsExcludedFromAutoScan(kind))
                        continue;
                    scanCache.Add(kind);
                }
                // 战力降序；同战力按 defName 稳定排序
                scanCache.Sort((a, b) =>
                {
                    int cmp = b.combatPower.CompareTo(a.combatPower);
                    return cmp != 0 ? cmp : string.CompareOrdinal(a.defName, b.defName);
                });
            }
            if (minCombatPower <= AutoScanMinCombatPower)
                return new List<PawnKindDef>(scanCache);
            return scanCache.FindAll(k => k.combatPower >= minCombatPower);
        }

        /// <summary>
        /// 可敌对化判定：种族信息存在即可入池——非人形可由 ResolveDungeonBossFaction 分配宿主派系或
        /// MMT_Monster（requiredCountAtGameStart=1 保证存在）变成真正敌对 Boss，人形在生成时经
        /// FactionSupportsKind 筛选兼容敌对派系。召唤物与特战非 Boss 单位由 IsExcludedFromAutoScan 排除。
        /// </summary>
        public static bool IsHostileCapable(PawnKindDef kind)
        {
            return kind?.RaceProps != null;
        }

        /// <summary>
        /// 候选池 = XML 白名单（惰性解析，缺失静默跳过）∪ 自动扫描，按 defName 去重，返回新列表不改缓存。
        /// whitelistUnconditional 为 false 时白名单只按 isFighter/种族存在/硬黑名单/minCombatPower 过滤
        /// （显式点名豁免自动扫池的 neverQ/高装备/召唤前缀排除，让第三方真 Boss 可正常指定）；为 true 时只做非 null 解析。
        /// </summary>
        public static List<PawnKindDef> Candidates(IEnumerable<string> whitelist, float minCombatPower,
            bool whitelistUnconditional = false)
        {
            Dictionary<string, PawnKindDef> kinds = new Dictionary<string, PawnKindDef>();
            if (whitelist != null)
            {
                foreach (string name in whitelist)
                {
                    if (name.NullOrEmpty())
                        continue;
                    PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(name);
                    if (kind == null)
                        continue;
                    if (!whitelistUnconditional)
                    {
                        if (!kind.isFighter || kind.RaceProps == null || !IsHostileCapable(kind)
                            || IsExcludedBossKind(kind) || kind.combatPower < minCombatPower)
                            continue;
                    }
                    kinds[kind.defName] = kind;
                }
            }
            foreach (PawnKindDef kind in AutoScan(minCombatPower))
                kinds[kind.defName] = kind;
            List<PawnKindDef> list = new List<PawnKindDef>(kinds.Values);
            list.Sort((a, b) =>
            {
                int cmp = b.combatPower.CompareTo(a.combatPower);
                return cmp != 0 ? cmp : string.CompareOrdinal(a.defName, b.defName);
            });
            return list;
        }

        /// <summary>
        /// Boss 预算成本：取名义 combatPower（至少 1）与核心满血估计的一半（核心 hitPoints × baseHealthScale × 0.5）的较大值。
        /// 防止克隆 Boss 名义 CP 低但核心血量虚高（如 MO 克隆）时按 CP 低估实际强度；非有限值回退名义 CP 下限。
        /// </summary>
        public static float EffectiveBossCost(PawnKindDef kind)
        {
            if (kind == null)
                return 1f;
            float baseCost = Mathf.Max(1f, kind.combatPower);
            float coreHp = 0f;
            if (kind.RaceProps != null && kind.RaceProps.body != null
                && kind.RaceProps.body.corePart != null && kind.RaceProps.body.corePart.def != null)
                coreHp = kind.RaceProps.body.corePart.def.hitPoints * kind.RaceProps.baseHealthScale;
            float cost = Mathf.Max(baseCost, coreHp * 0.5f);
            if (float.IsNaN(cost) || float.IsInfinity(cost))
                return baseCost;
            return cost;
        }

        /// <summary>
        /// 按威胁预算选取 Boss（可多只）：minCombatPower/maxCombatPower 过滤按名义 combatPower，
        /// 预算扣费与可负担判断按 EffectiveBossCost（单只成本 ≤ 剩余预算，首轮无候选时保底出 1 只最便宜 Boss）。
        /// 权重围绕目标成本 target = min(剩余预算, 当前可负担最高成本) 高次衰减，预算充裕时强烈偏向高价强 Boss；
        /// 已选种类不重复。预算非有限或 ≤0、抽不出任何 Boss 返回空表（调用方静默退化为大型据点）。
        /// </summary>
        public static List<PawnKindDef> PickBosses(float budget, IntRange countRange, IEnumerable<string> whitelist,
            float minCombatPower = -1f, float maxCombatPower = float.PositiveInfinity,
            IEnumerable<PawnKindDef> excludeKinds = null, bool excludeHumanlike = false)
        {
            List<PawnKindDef> picked = new List<PawnKindDef>();
            if (budget <= 0f || float.IsNaN(budget) || float.IsInfinity(budget))
                return picked;
            float minCp = minCombatPower < 0f ? AutoScanMinCombatPower : minCombatPower;
            List<PawnKindDef> pool = Candidates(whitelist, minCp, whitelistUnconditional: false);
            bool filterMaxCp = !float.IsNaN(maxCombatPower) && !float.IsInfinity(maxCombatPower) && maxCombatPower >= 0f;
            HashSet<PawnKindDef> excluded = excludeKinds != null
                ? new HashSet<PawnKindDef>(excludeKinds) : null;
            pool = pool.FindAll(k =>
            {
                if (k == null || IsExcludedBossKind(k))
                    return false;
                if (filterMaxCp && k.combatPower > maxCombatPower)
                    return false;
                if (excluded != null && excluded.Contains(k))
                    return false;
                if (excludeHumanlike && k.RaceProps != null && k.RaceProps.Humanlike)
                    return false;
                return true;
            });
            if (pool.Count == 0)
                return picked;
            int maxCount = Mathf.Max(1, countRange.RandomInRange);
            float spent = 0f;
            for (int i = 0; i < maxCount && pool.Count > 0; i++)
            {
                float rem = budget - spent;
                if (rem <= 0f)
                    break;
                List<PawnKindDef> eligible = pool.FindAll(k => EffectiveBossCost(k) <= rem);
                if (eligible.Count == 0 && i == 0)
                {
                    // 首轮保底：预算>0 且池非空时必出 1 只最便宜 Boss（仅此一只可能超预算，spend 后 rem≤0 次轮即停）
                    PawnKindDef cheapest = null;
                    float cheapestCost = 0f;
                    foreach (PawnKindDef k in pool)
                    {
                        float c = EffectiveBossCost(k);
                        if (cheapest == null || c < cheapestCost)
                        {
                            cheapest = k;
                            cheapestCost = c;
                        }
                    }
                    if (cheapest != null)
                        eligible.Add(cheapest);
                }
                if (eligible.Count == 0)
                    break;
                float eligibleMaxCost = 0f;
                foreach (PawnKindDef k in eligible)
                    eligibleMaxCost = Mathf.Max(eligibleMaxCost, EffectiveBossCost(k));
                float target = Mathf.Min(rem, eligibleMaxCost);
                float spread = Mathf.Max(target * 0.25f, 25f);
                PawnKindDef pick = eligible.RandomElementByWeight(
                    k => 1f / Mathf.Pow(1f + Mathf.Abs(EffectiveBossCost(k) - target) / spread, 2f));
                if (pick == null)
                    break;
                picked.Add(pick);
                pool.Remove(pick);
                spent += EffectiveBossCost(pick);
            }
            return picked;
        }

        /// <summary>
        /// Boss 派系解析（按优先级）：非人类且带 DefModExtension_MMTMonsterFaction 的 PawnKindDef →
        /// MMT_Monster 魔物派系（对玩家永久敌对、对其它 NPC 派系中立）；类人 → 兼容的类人派系
        /// （优先 siteFaction，其次对玩家敌对且带背景类别的类人派系，绝不挂进非 humanlikeFaction 防红字）；
        /// 机械族/虫族/异常实体挂各自原版派系（原生对玩家敌对）；其余返回 null。
        /// </summary>
        public static Faction ResolveBossFaction(PawnKindDef kind, Faction siteFaction)
        {
            if (kind?.RaceProps == null)
                return null;
            if (kind.RaceProps.Humanlike)
            {
                // 类人必须挂 humanlikeFaction 且有背景类别（kind 或派系至少一方带 backstoryFilters），
                // 否则原版 GetBackstoryCategoryFiltersFor / Notify_PawnJoined 连发红字
                if (FactionSupportsKind(siteFaction, kind))
                    return siteFaction;
                Faction fallback = null;
                if (Find.FactionManager != null)
                {
                    foreach (Faction f in Find.FactionManager.AllFactions)
                    {
                        if (!FactionSupportsKind(f, kind) || !IsHostileToPlayerSafe(f))
                            continue;
                        if (siteFaction == null || !AreHostileToEachOther(f, siteFaction))
                            return f;
                        if (fallback == null)
                            fallback = f;
                    }
                }
                return fallback;
            }
            if (kind.HasModExtension<DefModExtension_MMTMonsterFaction>())
            {
                Faction monster = MMTMonsterFaction.Get;
                if (monster != null)
                    return monster;
            }
            if (kind.RaceProps.IsMechanoid)
                return Faction.OfMechanoids;
            if (kind.RaceProps.Insect)
                return Find.FactionManager?.FirstFactionOfDef(FactionDefOf.Insect);
            if (ModsConfig.AnomalyActive && kind.RaceProps.IsAnomalyEntity)
                return Faction.OfEntities;
            return null;
        }

        /// <summary>派系能否无红字容纳该单位：人类单位必须进 humanlikeFaction 且背景类别非空；非人类单位无派系限制。</summary>
        public static bool FactionSupportsKind(Faction f, PawnKindDef kind)
        {
            if (f?.def == null || kind?.RaceProps == null)
                return false;
            if (!kind.RaceProps.Humanlike)
                return true;
            if (!f.def.humanlikeFaction)
                return false;
            return HasBackstoryFilters(kind.backstoryFiltersOverride) || HasBackstoryFilters(kind.backstoryFilters)
                || HasBackstoryFilters(f.def.backstoryFilters);
        }

        private static bool HasBackstoryFilters(List<BackstoryCategoryFilter> list) => list != null && list.Count > 0;

        /// <summary>安全判敌（双向）：走 allowNull:true 的 RelationWith，不会像原版 HostileTo 那样在缺关系条目时打红字。
        /// 缺关系条目时原版 HostileTo 返回默认 kind=Hostile，故这里同样按敌对处理以保证共存的守军/Boss 不互殴。</summary>
        public static bool AreHostileToEachOther(Faction a, Faction b)
        {
            if (a == null || b == null || a == b)
                return false;
            FactionRelation r1 = a.RelationWith(b, true);
            FactionRelation r2 = b.RelationWith(a, true);
            return (r1 == null || r1.kind == FactionRelationKind.Hostile)
                || (r2 == null || r2.kind == FactionRelationKind.Hostile);
        }

        /// <summary>安全判定对玩家敌对（不触发 Log.Error，不访问可能为 null 的 Faction.OfPlayer）。</summary>
        public static bool IsHostileToPlayerSafe(Faction f)
        {
            Faction player = Faction.OfPlayerSilentFail;
            if (f == null || player == null || f == player)
                return false;
            FactionRelation r = f.RelationWith(player, true);
            return r != null && r.kind == FactionRelationKind.Hostile;
        }
    }
}
