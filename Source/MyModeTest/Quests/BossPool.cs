using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// Boss 池（mmt-dungeon-design.md §4.7）：Boss 一律从「XML 白名单 ∪ 全库自动扫描」的池子里
    /// 按威胁预算（由财富公式推导）选取，预算允许时一处巢穴可出多个 Boss。
    /// 自动扫描零 mod 感知代码（isFighter + combatPower 门槛 + 可敌对化判定，原版/Mod 敌对 Boss 通吃）；
    /// 后继新增 MMT Boss 只需把 defName 登记进据点/召唤器的 XML 白名单即入池参选，代码零改动。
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

        /// <summary>低财富兜底容忍度：池内最弱 Boss 不超过预算的该倍数时仍出 1 只（避免巢穴永远无 Boss）。</summary>
        private const float FallbackBudgetTolerance = 1.5f;

        private static List<PawnKindDef> scanCache;

        /// <summary>段位化最低战力档（§5.4）：F~D 段 40 / B~A 段 110 / S 段以上 150。
        /// 副本 TrySpawnBoss 与委托 Boss 讨伐共用此档位值作为抽选下限。</summary>
        public static float MinCombatPowerForTier(int tierIndex)
        {
            if (tierIndex <= 2)
                return 40f;
            return tierIndex <= 5 ? 110f : 150f;
        }

        /// <summary>全库自动扫描（按 AutoScanMinCombatPower 缓存一次；更高门槛从缓存过滤）。只收可敌对化的单位，见 IsHostileCapable。</summary>
        public static List<PawnKindDef> AutoScan(float minCombatPower)
        {
            if (scanCache == null)
            {
                scanCache = new List<PawnKindDef>();
                foreach (PawnKindDef kind in DefDatabase<PawnKindDef>.AllDefsListForReading)
                {
                    if (kind?.RaceProps == null || !kind.isFighter)
                        continue;
                    if (kind.combatPower >= AutoScanMinCombatPower && IsHostileCapable(kind))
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
                return scanCache;
            return scanCache.FindAll(k => k.combatPower >= minCombatPower);
        }

        /// <summary>
        /// 可敌对化判定（与 ResolveBossFaction 的派系解析一一对应）：魔物派系标记/类人（据点宿主派系）/
        /// 机械族/虫族/异常实体才能变成真正的敌对 Boss。其余（动物及各类 Mod 召唤物，如 MO 原版召唤兽）
        /// 派系解析为 null，生成后不索敌不参战，不算敌对 Boss，不进自动扫描池。
        /// </summary>
        public static bool IsHostileCapable(PawnKindDef kind)
        {
            if (kind?.RaceProps == null)
                return false;
            if (kind.HasModExtension<DefModExtension_MMTMonsterFaction>())
                return true;
            return kind.RaceProps.Humanlike || kind.RaceProps.IsMechanoid || kind.RaceProps.Insect
                || (ModsConfig.AnomalyActive && kind.RaceProps.IsAnomalyEntity);
        }

        /// <summary>候选池 = XML 白名单（惰性解析，缺失静默跳过）∪ 自动扫描，按 defName 去重。</summary>
        public static List<PawnKindDef> Candidates(IEnumerable<string> whitelist, float minCombatPower)
        {
            Dictionary<string, PawnKindDef> kinds = new Dictionary<string, PawnKindDef>();
            if (whitelist != null)
            {
                foreach (string name in whitelist)
                {
                    if (name.NullOrEmpty())
                        continue;
                    PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(name);
                    if (kind != null)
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
        /// 按威胁预算选取 Boss（可多只）：逐只抽选，单只 combatPower ≤ 剩余预算，
        /// 数量上限 countRange（实际只数受预算约束）；权重偏向战力贴近剩余预算者（财富越高越容易出强 Boss），
        /// 已选种类不重复（保证多 Boss 时有变化）。预算抽不出任何 Boss 返回空表（调用方静默退化为大型据点）。
        /// minCombatPower 为抽选战力下限（默认缓存门槛；调用方按段位传 MinCombatPowerForTier 档位值）。
        /// </summary>
        public static List<PawnKindDef> PickBosses(float budget, IntRange countRange, IEnumerable<string> whitelist,
            float minCombatPower = -1f)
        {
            List<PawnKindDef> picked = new List<PawnKindDef>();
            if (budget <= 0f)
                return picked;
            if (minCombatPower < 0f)
                minCombatPower = AutoScanMinCombatPower;
            List<PawnKindDef> pool = Candidates(whitelist, minCombatPower);
            if (pool.Count == 0)
                return picked;
            int maxCount = Mathf.Max(1, countRange.RandomInRange);
            float spent = 0f;
            for (int i = 0; i < maxCount && pool.Count > 0; i++)
            {
                float remaining = budget - spent;
                List<PawnKindDef> eligible = pool.FindAll(k => k.combatPower <= remaining);
                if (eligible.Count == 0 && i == 0)
                {
                    // 低财富兜底：最弱候选在容忍度内仍出 1 只
                    PawnKindDef cheapest = null;
                    foreach (PawnKindDef k in pool)
                    {
                        if (cheapest == null || k.combatPower < cheapest.combatPower)
                            cheapest = k;
                    }
                    if (cheapest != null && cheapest.combatPower <= budget * FallbackBudgetTolerance)
                        eligible.Add(cheapest);
                }
                if (eligible.Count == 0)
                    break;
                float rem = remaining;
                PawnKindDef pick = eligible.RandomElementByWeight(
                    k => 1f / (1f + Mathf.Abs(k.combatPower - rem) / Mathf.Max(rem, 100f)));
                picked.Add(pick);
                pool.Remove(pick);
                spent += pick.combatPower;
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
