using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using IsekaiDungeons;
using IsekaiLeveling.MobRanking;
using IsekaiLeveling.Quests;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 迷宫全 mod 混编池（普通怪 + Boss）：
    /// 层级段位达到 mixStartTier（默认 B）起，普通怪/Boss/随从都按 icSpawnShareFromMixTier
    /// （默认 0.5）抽 Isekai Creatures 池，其余抽「其它全 mod 池」（含原版动物/机械族/虫族/
    /// 异形（Anomaly 实体）/其它 mod 生物，以及 MMT 自己的 MO/Summons/GCF/火元素 Boss）。
    /// 低于 mixStartTier 不拦截，完全走原 mod 提供者链。
    ///
    /// 与其它池口径（和副本一致）：
    /// - Boss 候选 = BossPool.AutoScan（MMT 副本 Boss 自动扫描，含 MMT 全部自建 Boss）
    ///   ∪ 全库其它高战力非人形战斗生物 ∪ XML 白名单，且严格排除 Isekai Creatures 种类（与 IC 半池不重叠）。
    /// - 普通怪候选 = 全库通过 Isekai 任务安全过滤的非人形战斗生物（额外保留 Isekai 原本排除的
    ///   Anomaly 异形，但剔除夜魇/金属恐怖/灵能球/血肉核等迷宫卡关或基地外溢风险个体，外加 XML 黑名单）。
    /// - 非 IC 半边 Boss 在 NormalizeRank 后追加副本同款 EliteAffixUtil.ApplyBossRank（霸主威压/词缀/技能/阶段）；
    ///   所有迷宫怪都登记进 DungeonDwellerRegistry 内部 ids（含 MMT_Monster 派系单位），
    ///   使 AreAllies 对全体迷宫住民生效，混编怪群在 GenHostility.HostileTo 层互不残杀。
    /// - MMT 挂 DefModExtension_MMTMonsterFaction 的单位生成时直接给 MMT_Monster 派系（同副本），
    ///   保证 CompMOSummonBossAI / CompSummonBossAI 的派系门禁通过、技能正常施放。
    /// </summary>
    public static class MazeSpawnPool
    {
        private static SpawnProvider_IsekaiCreatures icProvider;
        private static bool built;
        private static HashSet<string> icKindNames = new HashSet<string>();
        private static HashSet<string> blacklist = new HashSet<string>();
        private static List<PawnKindDef> allNormal = new List<PawnKindDef>();
        private static List<PawnKindDef>[] normalByTier = new List<PawnKindDef>[10];
        private static List<PawnKindDef>[] bossByTier = new List<PawnKindDef>[10];
        private static List<PawnKindDef> allBoss = new List<PawnKindDef>();

        // IsekaiHunt 私有静态过滤辅助（进程内反射缓存一次，池构建时每个 kind 只调一次）
        private static MethodInfo miVehicle, miTransform, miFactionDisabled, miSuicideMech,
            miUserBlack, miUserWhite, miRoM, miMoSummon, miQuestDisabled;

        private static FieldInfo dwellerInstanceField;
        private static FieldInfo dwellerIdsField;
        private static bool dwellerReflectFailed;
        private static bool loggedBossRankFail;

        // 每层混编统计（用于生成后一条日志核对占比）
        public static int GenIcNormal, GenOtherNormal, GenIcBoss, GenOtherBoss;
        public static bool GenMixedActive;

        /// <summary>当前层地图生成周期内已确认「生成抛错/返回 null」的 PawnKindDef（每层 GenStep 开始清空，不跨层永久拉黑；
        /// 房间无可站立落点属于落点不足，不记入本集合）。</summary>
        public static readonly HashSet<PawnKindDef> FailedSpawnKinds = new HashSet<PawnKindDef>();

        public static void MarkFailedSpawnKind(PawnKindDef kind)
        {
            if (kind != null)
                FailedSpawnKinds.Add(kind);
        }

        /// <summary>每层迷宫地图刷怪 GenStep 开始前清空失败名单，避免单层房间拥挤误拉黑污染后续层。</summary>
        public static void ClearFailedSpawnKindsForMap(Map map)
        {
            if (map == null || MMTMazeBridge.IsMazeMap(map))
                FailedSpawnKinds.Clear();
        }

        private static readonly List<PawnKindDef> ScratchFit = new List<PawnKindDef>();

        public static void EnsureBuilt()
        {
            if (built)
                return;
            built = true;

            icProvider = new SpawnProvider_IsekaiCreatures();

            // Isekai Creatures 种类集合（ForcedRanks 的 key = PawnKindDef defName）
            try
            {
                Type ranksType = AccessTools.TypeByName("IsekaiCreatures.IsekaiCreatureRanks");
                FieldInfo f = ranksType != null ? AccessTools.Field(ranksType, "ForcedRanks") : null;
                if (f?.GetValue(null) is IDictionary dict)
                {
                    foreach (object k in dict.Keys)
                    {
                        if (k is string s && !string.IsNullOrEmpty(s))
                            icKindNames.Add(s);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[MMT] 迷宫读取 Isekai Creatures 种类表失败（仅影响去重/BOSS 判定口径）：" + ex.Message);
            }

            blacklist = new HashSet<string>();
            List<string> bl = MazeTier.Cfg.poolKindBlacklist ?? DefaultPoolBlacklist();
            foreach (string s in bl)
            {
                if (!string.IsNullOrEmpty(s))
                    blacklist.Add(s);
            }

            CacheHuntFilters();
            for (int i = 0; i < 10; i++)
            {
                normalByTier[i] = new List<PawnKindDef>();
                bossByTier[i] = new List<PawnKindDef>();
            }

            HashSet<string> normalExplicit = ToSet(MazeTier.Cfg.normalPoolKindNames);
            HashSet<string> bossExplicit = ToSet(MazeTier.Cfg.bossPoolKindNames);

            // 全库 PawnKindDef 扫描：普通怪池 + Boss 池候选
            foreach (PawnKindDef kind in DefDatabase<PawnKindDef>.AllDefsListForReading)
            {
                if (kind?.race == null || kind.RaceProps == null || kind.race.category != ThingCategory.Pawn)
                    continue;
                if (icKindNames.Contains(kind.defName))
                    continue; // IC 半边由 IC 提供者出，池子不重叠
                if (blacklist.Contains(kind.defName) || blacklist.Contains(kind.race.defName))
                    continue;

                bool isMmt = kind.HasModExtension<DefModExtension_MMTMonsterFaction>();
                bool explicitNormal = normalExplicit.Contains(kind.defName);

                // 普通怪：非人形（手动白名单除外）、isFighter、combatPower>0，过滤安全项（保留 Anomaly 异形）
                bool normalOk = kind.isFighter && kind.combatPower > 0f
                    && (!kind.RaceProps.Humanlike || explicitNormal)
                    && !kind.RaceProps.Dryad
                    && (isMmt || !kind.RaceProps.neverIncludeInQuests)
                    && PassesSafety(kind, isMmt, explicitNormal);
                if (normalOk)
                {
                    allNormal.Add(kind);
                    int nt = (int)NaturalTier(kind.combatPower);
                    normalByTier[nt].Add(kind);
                    if (nt < 9 && kind.combatPower >= 600f)
                        normalByTier[9].Add(kind);
                }

                // Boss 池：非人形高战力怪（>=40 CP，和副本 AutoScan 地板一致）+ 副本 AutoScan 候选
                bool bossOk = kind.isFighter && kind.combatPower >= BossPool.AutoScanMinCombatPower
                    && (isMmt || !kind.RaceProps.neverIncludeInQuests)
                    && PassesSafety(kind, isMmt, false)
                    && PassesHumanMutantSanity(kind);
                if (bossOk || bossExplicit.Contains(kind.defName))
                    AddBossCandidate(kind);
            }

            // 副本 BossPool 自动扫描池全量并入（副本 Boss 口径的直接来源）
            foreach (PawnKindDef kind in BossPool.AutoScan(BossPool.AutoScanMinCombatPower))
            {
                if (kind == null || icKindNames.Contains(kind.defName))
                    continue;
                if (blacklist.Contains(kind.defName) || (kind.race != null && blacklist.Contains(kind.race.defName)))
                    continue;
                if (!PassesHumanMutantSanity(kind) || !PassesCommonNonBlacklisted(kind))
                    continue;
                AddBossCandidate(kind);
            }

            // 排序稳定，保证同档位随机池顺序固定
            allNormal.Sort((a, b) => a.combatPower.CompareTo(b.combatPower));
            allBoss.Sort((a, b) => a.combatPower.CompareTo(b.combatPower));
            Log.Message($"[MMT] 迷宫全 mod 混编池就绪：普通怪候选 {allNormal.Count} 种，BOSS 候选 {allBoss.Count} 种，"
                + $"Isekai Creatures 种类 {icKindNames.Count} 种；从段位 {MazeTier.Cfg.mixStartTier} 起混编（IC 占比 {IcShare:P0}）。");
        }

        public static float IcShare => Mathf.Clamp01(MazeTier.Cfg.icSpawnShareFromMixTier);

        public static bool IsIsekaiCreatureKind(PawnKindDef kind)
        {
            EnsureBuilt();
            return kind != null && icKindNames.Contains(kind.defName);
        }

        private static List<string> DefaultPoolBlacklist()
        {
            return new List<string> { "Nociosphere", "FleshmassNucleus", "Revenant", "Metalhorror" };
        }

        private static HashSet<string> ToSet(List<string> list)
        {
            HashSet<string> s = new HashSet<string>();
            if (list != null)
            {
                foreach (string item in list)
                {
                    if (!string.IsNullOrEmpty(item))
                        s.Add(item);
                }
            }
            return s;
        }

        private static void CacheHuntFilters()
        {
            Type t = typeof(IncidentWorker_IsekaiHunt);
            miVehicle = AccessTools.Method(t, "IsVehicleDef");
            miTransform = AccessTools.Method(t, "IsTransformingCreature");
            miFactionDisabled = AccessTools.Method(t, "IsFactionDisabled");
            miSuicideMech = AccessTools.Method(t, "IsSuicidalMech");
            miUserBlack = AccessTools.Method(t, "IsUserBlacklistedMod");
            miUserWhite = AccessTools.Method(t, "IsUserWhitelistedMod");
            miRoM = AccessTools.Method(t, "IsRoMCreature");
            miMoSummon = AccessTools.Method(t, "IsManaOdysseySummon");
            miQuestDisabled = AccessTools.Method(t, "IsQuestDisabledByOtherMod");
        }

        private static bool CallBoolFilter(MethodInfo mi, object arg, bool fallback)
        {
            if (mi == null)
                return fallback;
            try
            {
                object r = mi.Invoke(null, new[] { arg });
                return r is bool b ? b : fallback;
            }
            catch
            {
                return fallback;
            }
        }

        /// <summary>安全过滤：沿用 IsekaiHunt 的载具/幼体变形/派系禁用/自爆机械/黑白名单/RoM 过滤；
        /// 但保留异形实体，且对 MMT 自有单位豁免 MO 召唤物排除、VEF 任务排除和 neverIncludeInQuests。</summary>
        private static bool PassesCommonNonBlacklisted(PawnKindDef kind)
        {
            return kind != null && kind.race != null && !blacklist.Contains(kind.defName)
                && !blacklist.Contains(kind.race.defName);
        }

        private static bool PassesSafety(PawnKindDef kind, bool isMmt, bool explicitWhitelist)
        {
            if (kind?.race == null)
                return false;
            if (blacklist.Contains(kind.defName) || blacklist.Contains(kind.race.defName))
                return false;
            if (explicitWhitelist)
                return kind.isFighter && kind.combatPower > 0f;

            if (CallBoolFilter(miVehicle, kind.race, false))
                return false;
            if (CallBoolFilter(miTransform, kind, false))
                return false;
            if (CallBoolFilter(miFactionDisabled, kind, false))
                return false;
            if (CallBoolFilter(miSuicideMech, kind, false))
                return false;
            if (CallBoolFilter(miUserBlack, kind, false))
                return false;
            if (miUserWhite != null && !CallBoolFilter(miUserWhite, kind, true))
                return false;
            if (CallBoolFilter(miRoM, kind, false))
                return false;

            string dn = kind.defName ?? "";
            if (dn.IndexOf("shambler", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            if (!isMmt)
            {
                if (CallBoolFilter(miMoSummon, kind, false))
                    return false; // MO 原版召唤物无召唤师站桩，不进池
                if (CallBoolFilter(miQuestDisabled, kind, false))
                    return false; // VEF 施法者绑定召唤物（骷髅/构装体等）不进池
            }
            return true;
        }

        /// <summary>Human race 上通过 MutantDef 才成立的种类（尸鬼/食尸鬼/Horaxian 奴仆）：普通 PawnGenerator 不带
        /// MutantDef 生成会变成错误的人形单位或行为异常，Boss 池排除之。</summary>
        private static bool PassesHumanMutantSanity(PawnKindDef kind)
        {
            if (kind?.RaceProps == null || !kind.RaceProps.Humanlike)
                return true;
            string dn = kind.defName ?? "";
            return !(dn == "Ghoul" || dn.StartsWith("Shambler", StringComparison.OrdinalIgnoreCase)
                || dn.StartsWith("Horaxian_", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>确定性自然位阶（按 combatPower 走 RankBandTable 原始阈值，不叠难度偏移与个体浮动）。</summary>
        private static MobRankTier NaturalTier(float combatPower)
        {
            IReadOnlyList<(float power, MobRankTier tier)> bands = MobRankCalculator.RankBandTable;
            for (int i = 0; i < bands.Count; i++)
            {
                if (combatPower >= bands[i].power)
                    return bands[i].tier;
            }
            return MobRankTier.F;
        }

        private static void AddBossCandidate(PawnKindDef kind)
        {
            if (kind == null || allBoss.Contains(kind))
                return;
            allBoss.Add(kind);

            if (kind.RaceProps != null && kind.RaceProps.Humanlike)
            {
                // 类人 Boss 数值由 NormalizeHumanlikeRank 按层段位重算，CP 不代表强度，各档均可入选但权重降低
                for (int t = 0; t < 10; t++)
                    bossByTier[t].Add(kind);
                return;
            }

            int nt = (int)NaturalTier(kind.combatPower);
            bossByTier[nt].Add(kind);
            if (nt < 9 && kind.combatPower >= 600f)
                bossByTier[9].Add(kind); // Nation 池并入 SSS 及以上候选
        }

        // ==================== 混编抽取 ====================

        /// <summary>普通怪/随从混编：从 B 层（调用方保证）起，按 icSpawnShare 先抽 IC 或「其它」池；
        /// 任一侧空则回退另一侧，均失败返回 false 交还原 mod 链兜底。</summary>
        public static bool TryPickMixedCreature(MobRankTier tier, float budgetLeft, out PawnKindDef kind)
        {
            EnsureBuilt();
            kind = null;
            bool icAvailable = icProvider != null && icProvider.Available;
            bool firstIc = icAvailable && Rand.Chance(IcShare);

            if (firstIc)
            {
                if (icProvider.TryPickCreature(tier, budgetLeft, out kind) && kind != null)
                {
                    GenIcNormal++;
                    GenMixedActive = true;
                    return true;
                }
                if (TryPickOtherCreature(tier, budgetLeft, out kind))
                {
                    GenOtherNormal++;
                    GenMixedActive = true;
                    return true;
                }
            }
            else
            {
                if (TryPickOtherCreature(tier, budgetLeft, out kind))
                {
                    GenOtherNormal++;
                    GenMixedActive = true;
                    return true;
                }
                if (icAvailable && icProvider.TryPickCreature(tier, budgetLeft, out kind) && kind != null)
                {
                    GenIcNormal++;
                    GenMixedActive = true;
                    return true;
                }
            }
            kind = null;
            return false;
        }

        private static bool TryPickOtherCreature(MobRankTier tier, float budgetLeft, out PawnKindDef kind, bool strictCap = false)
        {
            kind = null;
            int tIdx = Mathf.Clamp((int)tier, 0, 9);
            float capBudget = strictCap ? Mathf.Max(0f, budgetLeft) : Mathf.Max(20f, budgetLeft);
            if (strictCap && capBudget <= 0f)
            {
                ScratchFit.Clear();
                return false;
            }

            // 优先：自然位阶在 [t-1, t+1] 窗口内且 CP 适配剩余预算的种类（种类多样性）
            PickNormalFit(tIdx - 1, tIdx + 1, capBudget);
            if (ScratchFit.Count == 0)
                PickNormalFit(Mathf.Max(0, tIdx - 3), Math.Min(9, tIdx + 2), capBudget);
            if (ScratchFit.Count == 0)
            {
                // 窗口全空时兜底：全池任一类但须 CP 适配预算且未失败过，避免塞入超预算强怪打断房间预算循环
                for (int i = 0; i < allNormal.Count; i++)
                {
                    PawnKindDef k = allNormal[i];
                    if (!FailedSpawnKinds.Contains(k) && DungeonSpawnResolver.CombatPowerOf(k) <= capBudget)
                        ScratchFit.Add(k);
                }
            }
            if (ScratchFit.Count == 0)
            {
                // 严格预算模式（Boss 随从）：最便宜候选也 > cap 时返回 false，绝不塞贵怪充数
                PawnKindDef cheapest = null;
                float minCost = float.MaxValue;
                for (int i = 0; i < allNormal.Count; i++)
                {
                    PawnKindDef k = allNormal[i];
                    if (k == null || FailedSpawnKinds.Contains(k))
                        continue;
                    float cost = DungeonSpawnResolver.CombatPowerOf(k);
                    if (cost < minCost)
                    {
                        minCost = cost;
                        cheapest = k;
                    }
                }
                if (cheapest == null || (strictCap && minCost > capBudget + 0.01f))
                    return false;
                ScratchFit.Add(cheapest);
            }
            kind = ScratchFit[Rand.Range(0, ScratchFit.Count)];
            ScratchFit.Clear();
            return kind != null;
        }

        /// <summary>随从硬预算判定：成本 ≤ cap（仅容 0.01 浮点尾差）且未在本层失败名单中。</summary>
        public static bool IsMinionWithinCap(PawnKindDef kind, float cap)
        {
            return kind != null && cap > 0f && !FailedSpawnKinds.Contains(kind)
                && DungeonSpawnResolver.CombatPowerOf(kind) <= cap + 0.01f;
        }

        /// <summary>Boss 随从严格预算混编（供 Boss 预算作用域内 Patch_Maze_MixedTryPickCreature 调用）：
        /// IC provider 在其档位内买不起时会返回档位最便宜种（可能 > cap），因此返回值必须再核成本；
        /// 超 cap 时改选其它池 cost ≤ cap 候选，两侧均买不起返回 false 交原 SpawnBoss 跳过随从。</summary>
        public static bool TryPickMinionWithinBudget(MobRankTier tier, float cap, out PawnKindDef kind)
        {
            EnsureBuilt();
            kind = null;
            if (cap <= 0f)
                return false;

            bool icAvailable = icProvider != null && icProvider.Available;
            bool firstIc = icAvailable && Rand.Chance(IcShare);
            for (int step = 0; step < 2; step++)
            {
                bool tryIc = firstIc ? step == 0 : step == 1;
                if (tryIc)
                {
                    if (icAvailable && icProvider.TryPickCreature(tier, cap, out PawnKindDef icKind)
                        && IsMinionWithinCap(icKind, cap))
                    {
                        kind = icKind;
                        GenIcNormal++;
                        GenMixedActive = true;
                        return true;
                    }
                }
                else if (TryPickOtherCreature(tier, cap, out kind, true))
                {
                    GenOtherNormal++;
                    GenMixedActive = true;
                    return true;
                }
            }
            kind = null;
            return false;
        }

        private static void PickNormalFit(int minTier, int maxTier, float budget)
        {
            ScratchFit.Clear();
            minTier = Mathf.Max(0, minTier);
            maxTier = Math.Min(9, maxTier);
            for (int t = minTier; t <= maxTier; t++)
            {
                List<PawnKindDef> bucket = normalByTier[t];
                if (bucket == null)
                    continue;
                for (int i = 0; i < bucket.Count; i++)
                {
                    PawnKindDef k = bucket[i];
                    if (!FailedSpawnKinds.Contains(k) && DungeonSpawnResolver.CombatPowerOf(k) <= budget)
                        ScratchFit.Add(k);
                }
            }
        }

        /// <summary>BOSS 混编：从 B 层起，IC 半边用原 IC PickBoss，其它半边用全 mod/副本口径 Boss 池按自然位阶桶抽选。</summary>
        public static PawnKindDef PickMixedBoss(MobRankTier rank)
        {
            EnsureBuilt();
            bool icAvailable = icProvider != null && icProvider.Available;
            bool firstIc = icAvailable && Rand.Chance(IcShare);

            PawnKindDef pick = null;
            if (firstIc)
            {
                pick = icProvider.PickBoss(rank);
                if (pick != null)
                {
                    GenIcBoss++;
                    GenMixedActive = true;
                    return pick;
                }
                pick = PickOtherBoss(rank);
                if (pick != null)
                {
                    GenOtherBoss++;
                    GenMixedActive = true;
                    return pick;
                }
            }
            else
            {
                pick = PickOtherBoss(rank);
                if (pick != null)
                {
                    GenOtherBoss++;
                    GenMixedActive = true;
                    return pick;
                }
                if (icAvailable)
                {
                    pick = icProvider.PickBoss(rank);
                    if (pick != null)
                    {
                        GenIcBoss++;
                        GenMixedActive = true;
                        return pick;
                    }
                }
            }
            return null;
        }

        private static readonly List<PawnKindDef> ScratchBossBudget = new List<PawnKindDef>();

        /// <summary>Boss 本体选种类预算 kindBudget：B_boss 受 bossKindMaxBudget（>0 时）软顶与 20 点下限约束。</summary>
        public static float KindBudgetFor(float budget)
        {
            float kindBudget = budget;
            if (MazeTier.Cfg.bossKindMaxBudget > 0f)
                kindBudget = Mathf.Min(kindBudget, MazeTier.Cfg.bossKindMaxBudget);
            return Mathf.Max(20f, kindBudget);
        }

        /// <summary>预算选 Boss（固定选 1 只种类的候选）：IC 侧与其它池共用同一窗口上限 kindBudget × bossKindBudgetTolerance
        /// （默认 1.0 不超预算）；两侧窗口内都无候选或最便宜候选也超窗时返回 null，交由调用方在预算内保底/安全处理，
        /// 绝不接受超窗候选或超预算的最便宜怪充数。</summary>
        public static PawnKindDef PickBossByBudget(MobRankTier rank, float budget, HashSet<PawnKindDef> exclude)
        {
            EnsureBuilt();
            float kindBudget = KindBudgetFor(budget);

            bool icAvailable = icProvider != null && icProvider.Available;
            bool firstIc = icAvailable && Rand.Chance(IcShare);

            if (firstIc)
                return PickIcBossFitBudget(rank, kindBudget, exclude) ?? PickOtherBossByBudget(kindBudget, exclude);
            return PickOtherBossByBudget(kindBudget, exclude)
                ?? (icAvailable ? PickIcBossFitBudget(rank, kindBudget, exclude) : null);
        }

        private static PawnKindDef PickIcBossFitBudget(MobRankTier rank, float kindBudget,
            HashSet<PawnKindDef> exclude)
        {
            float acceptCap = kindBudget * MazeTier.BossKindBudgetTolerance;
            PawnKindDef bestFit = null;
            float bestFitDiff = float.MaxValue;
            const int samples = 24;
            for (int i = 0; i < samples; i++)
            {
                PawnKindDef k = icProvider.PickBoss(rank);
                if (k == null || FailedSpawnKinds.Contains(k) || (exclude != null && exclude.Contains(k)))
                    continue;
                float cost = DungeonSpawnResolver.CombatPowerOf(k);
                if (cost > acceptCap)
                    continue; // 超窗候选直接丢弃，不再累计超支候选
                float diff = Mathf.Abs(cost - kindBudget);
                if (diff < bestFitDiff - 0.01f || (Mathf.Abs(diff - bestFitDiff) <= 0.01f && (bestFit == null || cost > DungeonSpawnResolver.CombatPowerOf(bestFit))))
                {
                    bestFitDiff = diff;
                    bestFit = k;
                }
            }
            if (bestFit != null)
            {
                GenIcBoss++;
                GenMixedActive = true;
            }
            return bestFit;
        }

        private static PawnKindDef PickOtherBossByBudget(float kindBudget, HashSet<PawnKindDef> exclude)
        {
            float maxAccept = kindBudget * MazeTier.BossKindBudgetTolerance;
            ScratchBossBudget.Clear();
            for (int i = 0; i < allBoss.Count; i++)
            {
                PawnKindDef k = allBoss[i];
                if (k == null || FailedSpawnKinds.Contains(k) || (exclude != null && exclude.Contains(k)))
                    continue;
                float cost = DungeonSpawnResolver.CombatPowerOf(k);
                if (cost <= maxAccept)
                    ScratchBossBudget.Add(k);
            }
            if (ScratchBossBudget.Count > 0)
            {
                float kb = kindBudget;
                PawnKindDef pick = ScratchBossBudget.RandomElementByWeight(k =>
                {
                    float cost = DungeonSpawnResolver.CombatPowerOf(k);
                    float w = 1f / (1f + Mathf.Abs(cost - kb) / Mathf.Max(kb, 100f));
                    return k.RaceProps != null && k.RaceProps.Humanlike ? w * 0.5f : w;
                });
                ScratchBossBudget.Clear();
                GenOtherBoss++;
                GenMixedActive = true;
                return pick;
            }
            ScratchBossBudget.Clear();
            // 窗口为空：仅当全池未失败最便宜候选本身也不超 maxAccept 时才选它，否则返回 null 绝不超预算充数
            return PickCheapestFromPool(maxAccept, exclude);
        }

        /// <summary>作用域内预算内最便宜的可生成其它池 Boss（供 PickBoss 预算兜底与回退超窗替换）：
        /// 成本 ≤ max(kindBudget × tolerance, 20) 且未被本层/本作用域失败名单排除，找不到返回 null。</summary>
        public static PawnKindDef PickCheapestBossWithinBudget(float kindBudget, HashSet<PawnKindDef> exclude)
        {
            EnsureBuilt();
            float cap = Mathf.Max(kindBudget * MazeTier.BossKindBudgetTolerance, 20f);
            PawnKindDef cheapest = PickCheapestFromPool(cap, exclude);
            if (cheapest != null)
            {
                GenOtherBoss++;
                GenMixedActive = true;
            }
            return cheapest;
        }

        private static PawnKindDef PickCheapestFromPool(float cap, HashSet<PawnKindDef> exclude)
        {
            PawnKindDef cheapest = null;
            float minCost = float.MaxValue;
            for (int i = 0; i < allBoss.Count; i++)
            {
                PawnKindDef k = allBoss[i];
                if (k == null || FailedSpawnKinds.Contains(k) || (exclude != null && exclude.Contains(k)))
                    continue;
                float cost = DungeonSpawnResolver.CombatPowerOf(k);
                if (cost < minCost)
                {
                    minCost = cost;
                    cheapest = k;
                }
            }
            return cheapest != null && minCost <= cap + 0.01f ? cheapest : null;
        }

        private static PawnKindDef PickOtherBoss(MobRankTier rank)
        {
            int tIdx = Mathf.Clamp((int)rank, 0, 9);
            // 首选本档桶（桶内已按自然位阶归位，>=600 的并入 Nation），空则向下降档扩窗；跳过已确认生成失败的种类
            List<PawnKindDef> usable = ScratchFit;
            for (int floor = tIdx; floor >= Mathf.Max(0, tIdx - 3); floor--)
            {
                List<PawnKindDef> bucket = bossByTier[floor];
                if (bucket == null || bucket.Count == 0)
                    continue;
                usable.Clear();
                for (int i = 0; i < bucket.Count; i++)
                {
                    if (!FailedSpawnKinds.Contains(bucket[i]))
                        usable.Add(bucket[i]);
                }
                if (usable.Count > 0)
                {
                    PawnKindDef pick = usable.RandomElementByWeight(
                        k => k.RaceProps != null && k.RaceProps.Humanlike ? 0.5f : 1f);
                    usable.Clear();
                    return pick;
                }
            }
            usable.Clear();
            for (int i = 0; i < allBoss.Count; i++)
            {
                if (!FailedSpawnKinds.Contains(allBoss[i]))
                    usable.Add(allBoss[i]);
            }
            PawnKindDef result = usable.Count > 0 ? usable[Rand.Range(0, usable.Count)] : null;
            usable.Clear();
            return result;
        }

        /// <summary>直接抽一只 IC 怪（供生成失败兜底用）：优先预算贴合且未在本层失败过的 IC 种类；
        /// hardCap ≥ 0 时（Boss 随从补位）连最后放开失败名单的兜底抽也必须通过 hardCap 成本过滤。</summary>
        public static bool TryPickIcFallback(MobRankTier tier, float budgetLeft, out PawnKindDef kind,
            float hardCap = -1f, PawnKindDef excludeKind = null)
        {
            EnsureBuilt();
            kind = null;
            if (icProvider == null || !icProvider.Available)
                return false;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                PawnKindDef pick;
                if (icProvider.TryPickCreature(tier, budgetLeft, out pick) && pick != null
                    && !FailedSpawnKinds.Contains(pick) && pick != excludeKind
                    && (hardCap < 0f || DungeonSpawnResolver.CombatPowerOf(pick) <= hardCap + 0.01f))
                {
                    kind = pick;
                    return true;
                }
            }
            // 8 次随机仍撞同一失败种时放开失败名单再抽一次，但仍须过成本上限与本次失败 kind 排除
            if (icProvider.TryPickCreature(tier, budgetLeft, out kind) && kind != null && kind != excludeKind
                && (hardCap < 0f || DungeonSpawnResolver.CombatPowerOf(kind) <= hardCap + 0.01f))
                return true;
            kind = null;
            return false;
        }

        // ==================== 生成后处理：互殴保护 + 副本 Boss 待遇 ====================

        /// <summary>把迷宫内所有己方/敌对阵营的怪都登记进 DungeonDwellerRegistry 的 ids，
        /// 使 GenHostility.HostileTo 后缀 AreAllies 对它们全部返回 true（官方只收 null/古怨/实体/镜像派系，
        /// MMT_Monster 会被挡在门外，这里补齐，保证 MMT 魔物派系与机械/虫/古怨同房间不内讧）。</summary>
        public static void RegisterAsDwellerAlly(Pawn pawn)
        {
            if (pawn == null || pawn.Faction == Faction.OfPlayer)
                return;
            try
            {
                // 先调官方 Add（faction=null 的原生路径也会被它收录）
                DungeonDwellerRegistry.Add(pawn);

                if (dwellerIdsField == null)
                {
                    dwellerInstanceField = AccessTools.Field(typeof(DungeonDwellerRegistry), "instance");
                    dwellerIdsField = AccessTools.Field(typeof(DungeonDwellerRegistry), "ids");
                }
                if (dwellerIdsField == null || dwellerInstanceField == null || dwellerReflectFailed)
                    return;
                if (dwellerInstanceField.GetValue(null) is object inst
                    && dwellerIdsField.GetValue(inst) is HashSet<int> ids)
                {
                    ids.Add(pawn.thingIDNumber);
                }
            }
            catch (Exception ex)
            {
                if (!dwellerReflectFailed)
                    Log.Warning("[MMT] 迷宫登记住民互不残杀集合失败（可能版本变化）：" + ex.Message);
                dwellerReflectFailed = true;
            }
        }

        /// <summary>NormalizeRank 之后调用：非 IC 半边 Boss 挂副本同款霸主威压/词缀/技能池（和副本怪物一致）。</summary>
        public static void ApplyOtherBossScalingIfNeeded(Pawn pawn, MobRankTier tier)
        {
            if (pawn?.health?.hediffSet == null || !MazeTier.Cfg.applyMmtBossRankToOtherBosses)
                return;
            if (IsIsekaiCreatureKind(pawn.kindDef))
                return;
            HediffDef bossRankDef = EliteAffixUtil.BossRankDef;
            if (bossRankDef == null || pawn.health.hediffSet.HasHediff(bossRankDef))
                return;
            try
            {
                int tierIndex = Mathf.Clamp((int)tier, 0, EliteAffixUtil.WorldBossSeverity);
                EliteAffixUtil.ApplyBossRank(pawn, tierIndex);
            }
            catch (Exception ex)
            {
                if (!loggedBossRankFail)
                    Log.Warning("[MMT] 迷宫其它池 Boss 挂副本缩放/词缀失败（保留位阶属性缩放继续）：" + ex.Message);
                loggedBossRankFail = true;
            }
        }

        /// <summary>判定 IC 单位是否处在已苏醒的迷宫房间内（未苏醒不自主穿墙狂暴；非房间个体一律压制）。</summary>
        public static bool IsInAwakeMazeRoom(Pawn pawn)
        {
            Map map = pawn?.MapHeld ?? pawn?.Map;
            if (!MMTMazeBridge.IsMazeMap(map) || !pawn.Spawned)
                return true; // 非迷宫图不干预
            DungeonMapComponent dc = map.GetComponent<DungeonMapComponent>();
            if (dc?.rooms == null)
                return false;
            List<DungeonRoom> rooms = dc.rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                DungeonRoom room = rooms[i];
                if (room != null && room.rect.Contains(pawn.Position))
                    return room.aggroed;
            }
            return false;
        }
    }

    // ==================== 迷宫生成接缝补丁 ====================

    /// <summary>普通怪/随从混编：Boss 预算作用域内全部按「随从严格预算」处理（本体走 PickBoss，此处全是随从调用，
    /// 按选中 kind 实际 CP 对 minionPoolLeft 只扣一次，买不起返回 false 让原 SpawnBoss 跳出随从循环）；
    /// 非 Boss 作用域时在层段位达到 mixStartTier 后接管普通房 TryPickCreature。
    /// 注意原方法返回 bool 表示“是否抽中”：Prefix 跳过原方法成功出怪时必须把 ref __result 置 true。</summary>
    [HarmonyPatch(typeof(DungeonSpawnResolver), nameof(DungeonSpawnResolver.TryPickCreature))]
    public static class Patch_Maze_MixedTryPickCreature
    {
        public static bool Prefix(MobRankTier tier, float budgetLeft, out PawnKindDef kind, ref bool __result)
        {
            kind = null;
            if (MazeBossBudget.BossScopeActive)
            {
                float cap = MazeBossBudget.EffectiveMinionCap();
                if (cap <= 0f || !MazeSpawnPool.TryPickMinionWithinBudget(tier, cap, out PawnKindDef minionPick)
                    || !MazeSpawnPool.IsMinionWithinCap(minionPick, cap))
                {
                    __result = false;
                    return false;
                }
                kind = minionPick;
                __result = true;
                MazeBossBudget.ConsumeMinionPool(DungeonSpawnResolver.CombatPowerOf(minionPick));
                return false;
            }
            if (!MMTMazeBridge.InMazeGeneration)
                return true;
            int floorTier = (int)((MMTMazeBridge.GeneratingMazeMap?.Parent as DungeonMapParent)?.rank ?? tier);
            if (floorTier < (int)MazeTier.Cfg.mixStartTier)
                return true;
            PawnKindDef picked;
            if (MazeSpawnPool.TryPickMixedCreature(tier, budgetLeft, out picked) && picked != null)
            {
                kind = picked;
                __result = true;
                return false;
            }
            return true; // 两池均失败回退原提供者链
        }
    }

    /// <summary>Boss 房随从预算改写：原 mod SpawnBoss 抽随从传 float.MaxValue（完全不看袭击点），
    /// 在 Boss 预算作用域（含回退有界作用域）内把 budgetLeft 改写为 min(剩余随从池 minionPoolLeft, B_boss × bossMinionBudgetShare)，
    /// 池耗尽给极小值 1 配合下游严格成本过滤保证不再刷出贵随从。Priority.First 保证先于混编 Prefix 改参。</summary>
    [HarmonyPatch(typeof(DungeonSpawnResolver), nameof(DungeonSpawnResolver.TryPickCreature))]
    public static class Patch_Maze_MinionRaidBudget
    {
        [HarmonyPriority(Priority.First)]
        public static bool Prefix(ref float budgetLeft)
        {
            if (!MazeBossBudget.BossScopeActive)
                return true;
            budgetLeft = Mathf.Max(1f, MazeBossBudget.EffectiveMinionCap());
            return true;
        }
    }

    /// <summary>花名册随从护栏：原 SpawnBoss 抽随从优先调 DungeonRoster.TryPickFromRoster 且传 float.MaxValue，
    /// 其内部买不起同样会返回花名册最便宜种。Boss 预算作用域内的 TryPickFromRoster 全是随从调用：
    /// 成本 ≤ 当前随从额度则按本体 CP 扣池放行；超 cap 或超池则置 false 交回 DungeonSpawnResolver.TryPickCreature 预算链。</summary>
    [HarmonyPatch(typeof(DungeonRoster), nameof(DungeonRoster.TryPickFromRoster))]
    public static class Patch_Maze_MinionRosterBudget
    {
        public static void Postfix(ref bool __result, ref PawnKindDef kind)
        {
            if (!__result || !MazeBossBudget.BossScopeActive)
                return;
            float cap = MazeBossBudget.EffectiveMinionCap();
            if (cap > 0f && MazeSpawnPool.IsMinionWithinCap(kind, cap))
            {
                MazeBossBudget.ConsumeMinionPool(DungeonSpawnResolver.CombatPowerOf(kind));
                return;
            }
            __result = false;
            kind = null;
        }
    }

    /// <summary>花名册 Boss 护栏（PickBossFromRoster / ThemedStandInBoss / StrongestThemedKind 共用逻辑）：
    /// 用户若在迷宫 kind XML 自填 bosses/roster，原 SpawnBoss 会不经 DungeonSpawnResolver.PickBoss 直接选 Boss；
    /// 在 Boss 尚未登记且超本体预算窗口时置 null，交回 SpawnBoss 的 ?? 链到已接入预算的 PickBoss。</summary>
    public static class MazeBossRosterGuard
    {
        public static void CheckBudget(ref PawnKindDef __result)
        {
            if (__result == null || !MMTMazeBridge.InMazeGeneration || !MazeBossBudget.CurrentBossPending)
                return;
            float kindBudget = MazeSpawnPool.KindBudgetFor(MazeBossBudget.CurrentBudget);
            float cap = kindBudget * MazeTier.BossKindBudgetTolerance;
            HashSet<PawnKindDef> failed = MazeBossBudget.FailedInScope;
            if (DungeonSpawnResolver.CombatPowerOf(__result) > cap + 0.01f || (failed != null && failed.Contains(__result)))
                __result = null;
        }
    }

    [HarmonyPatch(typeof(DungeonRoster), nameof(DungeonRoster.PickBossFromRoster))]
    public static class Patch_Maze_RosterPickBossBudget
    {
        public static void Postfix(ref PawnKindDef __result)
        {
            MazeBossRosterGuard.CheckBudget(ref __result);
        }
    }

    [HarmonyPatch(typeof(DungeonRoster), nameof(DungeonRoster.ThemedStandInBoss))]
    public static class Patch_Maze_ThemedStandInBossBudget
    {
        public static void Postfix(ref PawnKindDef __result)
        {
            MazeBossRosterGuard.CheckBudget(ref __result);
        }
    }

    [HarmonyPatch(typeof(DungeonRoster), nameof(DungeonRoster.StrongestThemedKind))]
    public static class Patch_Maze_StrongestThemedKindBudget
    {
        public static void Postfix(ref PawnKindDef __result)
        {
            MazeBossRosterGuard.CheckBudget(ref __result);
        }
    }

    /// <summary>BOSS 选池接缝：层段位达到 mixStartTier 后接管 PickBoss。
    /// Boss 预算作用域内（非回退）：优先 TryPickInScope，失败也只回退到预算内最便宜 Boss，
    /// 仍找不到则 __result=null 并拦截原方法（已反编译确认原 SpawnBoss 对 PickBoss 返回 null 安全：
    /// 依次回退 promotionCandidate → Thrumbo，循环首行判 val==null break），绝不落入无预算 PickMixedBoss/原 PickBoss。
    /// 回退有界模式：放行原 PickBoss 原生抽取，Postfix 复核本体成本超窗即替换为预算内 Boss。</summary>
    [HarmonyPatch(typeof(DungeonSpawnResolver), nameof(DungeonSpawnResolver.PickBoss))]
    public static class Patch_Maze_MixedPickBoss
    {
        public static bool Prefix(MobRankTier rank, ref PawnKindDef __result)
        {
            if (MazeBossBudget.BossScopeActive)
            {
                if (MazeBossBudget.VanillaFallback)
                    return true; // 有界回退：先走原 PickBoss，Postfix 负责预算窗口复核
                if (MazeBossBudget.TryPickInScope(rank, out PawnKindDef budgetPick) && budgetPick != null)
                {
                    __result = budgetPick;
                    return false;
                }
                float kindBudget = MazeSpawnPool.KindBudgetFor(MazeBossBudget.CurrentBudget);
                __result = MazeSpawnPool.PickCheapestBossWithinBudget(kindBudget, MazeBossBudget.FailedInScope);
                return false; // 找不到时 __result=null，同样拦截原无预算选池
            }
            if (!MMTMazeBridge.InMazeGeneration)
                return true;
            if ((int)rank < (int)MazeTier.Cfg.mixStartTier)
                return true;
            PawnKindDef pick = MazeSpawnPool.PickMixedBoss(rank);
            if (pick != null)
            {
                __result = pick;
                return false;
            }
            return true;
        }

        public static void Postfix(MobRankTier rank, ref PawnKindDef __result)
        {
            if (!MazeBossBudget.BossScopeActive || !MazeBossBudget.VanillaFallback || __result == null)
                return;
            float kindBudget = MazeSpawnPool.KindBudgetFor(MazeBossBudget.CurrentBudget);
            float cap = kindBudget * MazeTier.BossKindBudgetTolerance;
            if (DungeonSpawnResolver.CombatPowerOf(__result) <= cap + 0.01f)
                return;
            __result = MazeSpawnPool.PickCheapestBossWithinBudget(kindBudget, MazeBossBudget.FailedInScope)
                ?? MazeSpawnPool.PickBossByBudget(rank, MazeBossBudget.CurrentBudget, MazeBossBudget.FailedInScope);
        }
    }

    /// <summary>MMT 自建魔物派系单位在迷宫内生成时直接挂 MMT_Monster 派系（与副本 SpawnOneBoss 一致），
    /// 保证 MO/Summons Boss 技能 AI 门禁通过；同房间和平由 DwellerRegistry 登记保证。</summary>
    [HarmonyPatch(typeof(DungeonHostility), nameof(DungeonHostility.FactionFor))]
    public static class Patch_Maze_FactionFor
    {
        public static void Postfix(PawnKindDef kind, ref Faction __result)
        {
            if (!MMTMazeBridge.InMazeGeneration || kind == null)
                return;
            if (!kind.HasModExtension<DefModExtension_MMTMonsterFaction>())
                return;
            Faction monster = MMTMonsterFaction.Get;
            if (monster != null)
                __result = monster;
        }
    }

    /// <summary>NormalizeRank 统一后处理（Prefix 跳过原方法时 Postfix 仍会执行）：
    /// 所有迷宫非玩家怪登记进住民互不残杀集合；非 IC 半边 Boss 追加副本 Boss 待遇。</summary>
    [HarmonyPatch(typeof(DungeonSpawnResolver), nameof(DungeonSpawnResolver.NormalizeRank))]
    public static class Patch_Maze_NormalizePost
    {
        public static void Postfix(Pawn pawn, MobRankTier tier)
        {
            Map map = pawn?.MapHeld ?? pawn?.Map;
            if (!MMTMazeBridge.IsMazeMap(map))
                return;
            MazeSpawnPool.RegisterAsDwellerAlly(pawn);

            DungeonMapComponent dc = map.GetComponent<DungeonMapComponent>();
            if (dc != null && ReferenceEquals(dc.boss, pawn))
                MazeSpawnPool.ApplyOtherBossScalingIfNeeded(pawn, tier);
        }
    }

    /// <summary>迷宫内词缀额外装备掉落开关（默认关，防穿透预算版清层奖励；XML allowAffixLoot=true 可放行）。</summary>
    [HarmonyPatch(typeof(EliteAffixUtil), nameof(EliteAffixUtil.DropAffixLoot))]
    public static class Patch_Maze_NoAffixLoot
    {
        public static bool Prefix(Pawn victim)
        {
            Map map = victim?.MapHeld ?? victim?.Map;
            return map == null || !MMTMazeBridge.IsMazeMap(map) || MazeTier.Cfg.allowAffixLoot;
        }
    }

    /// <summary>原 mod 补 Boss 兜底路径（TrySpawnReplacementBoss）不在 GenStep.Generate 内，
    /// 单独挂生成作用域，保证混编与位阶口径同样生效。</summary>
    [HarmonyPatch(typeof(GenStep_DungeonPopulation), "TrySpawnReplacementBoss")]
    public static class Patch_Maze_ReplacementBossScope
    {
        public static void Prefix(Map map, out Map __state)
        {
            __state = MMTMazeBridge.PushGenMap(map);
        }

        public static void Finalizer(Map __state)
        {
            MMTMazeBridge.PopGenMap(__state);
        }
    }

    /// <summary>迷宫运行期战斗中新生成的非玩家单位（如副本霸主阶段 BossPhase 召唤波、法术召唤物）：
    /// 一并登记进住民互不残杀集合，避免新生成物与周围怪群内讧。生成期内的正常刷怪走房间原管理流程不额外干预。</summary>
    [HarmonyPatch(typeof(GenSpawn), nameof(GenSpawn.Spawn), new Type[] { typeof(Thing), typeof(IntVec3), typeof(Map), typeof(WipeMode) })]
    public static class Patch_Maze_SpawnedAddDweller4
    {
        public static void Postfix(Thing newThing, Map map)
        {
            MazeRuntimeSpawnHelper.OnSpawned(newThing, map);
        }
    }

    [HarmonyPatch(typeof(GenSpawn), nameof(GenSpawn.Spawn), new Type[] { typeof(Thing), typeof(IntVec3), typeof(Map), typeof(Rot4), typeof(WipeMode), typeof(bool), typeof(bool) })]
    public static class Patch_Maze_SpawnedAddDweller7
    {
        public static void Postfix(Thing newThing, Map map)
        {
            MazeRuntimeSpawnHelper.OnSpawned(newThing, map);
        }
    }

    public static class MazeRuntimeSpawnHelper
    {
        public static void OnSpawned(Thing thing, Map map)
        {
            if (!(thing is Pawn pawn) || pawn.Faction == Faction.OfPlayer)
                return;
            if (!MMTMazeBridge.IsMazeMap(map) || MMTMazeBridge.InMazeGeneration)
                return;
            try
            {
                MazeSpawnPool.RegisterAsDwellerAlly(pawn);
                // 迷宫外新刷且无 MO 召唤 hediff 的 MMT Boss 技能型个体：补狂暴让它们主动索敌而不是站在原地
                if (pawn.RaceProps == null || pawn.RaceProps.Humanlike || pawn.InMentalState)
                    return;
                bool hasMoSummoned = false;
                if (pawn.health?.hediffSet != null)
                {
                    foreach (Hediff h in pawn.health.hediffSet.hediffs)
                    {
                        if (h?.def != null && h.def.defName == "MO_Summoned")
                        {
                            hasMoSummoned = true;
                            break;
                        }
                    }
                }
                if (hasMoSummoned)
                    return;
                if (pawn.GetComp<CompMOSummonBossAI>() != null || pawn.GetComp<CompSummonBossAI>() != null)
                {
                    pawn.mindState?.mentalStateHandler?.TryStartMentalState(
                        MentalStateDefOf.ManhunterPermanent, null, forced: true, forceWake: true,
                        causedByMood: false, otherPawn: null, transitionSilently: true);
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[MMT] 迷宫运行时召唤物登记失败：" + ex.Message, 0x4D5A_7711);
            }
        }
    }

    /// <summary>生成落图兜底：任何迷宫怪在 SpawnCreatureInRoom 中返回 null 时先区分「落点不足」与「真生成失败」：
    /// - 房间 rect 内无可站立格且非原 mod 已判 unspawnable 的 kind → 判定落点不足，不记黑名单、不 NotifyBossKindFailed，
    ///   改在房间矩形外扩 1~2 格相邻可站立格尝试落位原 kind（成功则正常返回 __result 交调用方登记），仍放不下安静跳过；
    /// - 房内本有落点或已被原 mod 判坏（PawnGenerator/TrySpawn 真失败）→ 才 MarkFailedSpawnKind；
    ///   Boss 本体（BossScopeActive 且 comp.boss 未登记，覆盖借用 Combat 房情形）只留 null 交 SpawnBoss 重试与有界回退，
    ///   不用 IC 普通怪顶替 Boss；普通怪/随从才换同段位 IC 补位（Boss 作用域内受剩余随从池成本硬约束）。</summary>
    [HarmonyPatch(typeof(GenStep_DungeonPopulation), "SpawnCreatureInRoom")]
    public static class Patch_Maze_SpawnFallbackIC
    {
        [ThreadStatic] private static bool inFallback;
        private static FieldInfo fiUnspawnable;
        private static HashSet<PawnKindDef> modUnspawnable;

        public static void Postfix(Map map, DungeonRoom room, PawnKindDef kind, ref Pawn __result)
        {
            if (__result != null || inFallback || map == null || room == null)
                return;
            if (!MMTMazeBridge.IsMazeMap(map))
                return;

            DungeonMapComponent comp = map.GetComponent<DungeonMapComponent>();
            bool inBossScope = MazeBossBudget.BossScopeActive;
            bool isBossBody = comp != null && (comp.boss == null || comp.boss.Dead)
                && (inBossScope || room.role == DungeonRoomRole.Boss);

            bool standableInRoom = CellFinder.TryFindRandomCellInsideWith(room.rect,
                c => c.InBounds(map) && c.Standable(map), out _);
            if (!standableInRoom && !IsModUnspawnable(kind))
            {
                inFallback = true;
                try
                {
                    Pawn placed = TrySpawnInExpandedRect(map, room.rect, kind, 1)
                        ?? TrySpawnInExpandedRect(map, room.rect, kind, 2);
                    if (placed != null)
                    {
                        __result = placed;
                        Log.Message($"[MMT] 迷宫房间 {room.index} 内无站立空位（落点不足非 kind 坏档），已在矩形外相邻格落位 {kind?.defName}，不记失败黑名单。");
                    }
                    else
                    {
                        Log.WarningOnce($"[MMT] 迷宫房间 {room.index} 外扩 1~2 格仍无落点，跳过 {(kind != null ? kind.defName : "null")}（落点不足，不拉黑不触发换 Boss）。",
                            (room.index + 1) * 397 ^ map.GetHashCode());
                    }
                }
                catch (Exception ex)
                {
                    Log.WarningOnce($"[MMT] 迷宫房间 {room.index} 扩格落位异常（按落点不足跳过）：{ex.Message}", 0x4D5A_9001 ^ room.index);
                }
                finally
                {
                    inFallback = false;
                }
                return;
            }

            // 真生成失败：Boss 本体不拿 IC 普通怪顶替，标记失败种类后留 null 交 SpawnBoss 换种/有界回退
            MazeSpawnPool.MarkFailedSpawnKind(kind);
            if (isBossBody)
            {
                if (inBossScope)
                    MazeBossBudget.NotifyBossKindFailed(kind);
                return;
            }

            inFallback = true;
            try
            {
                MobRankTier floorRank = comp?.Rank
                    ?? (map.Parent as DungeonMapParent)?.rank ?? MobRankTier.F;
                int ramp = DungeonTunables.RoomTierRampDepth;
                double depth = Mathf.Clamp01(room.depthFrac);
                int raw = (int)floorRank - ramp + (int)Math.Round(ramp * depth) + room.tierOffset;
                int top = Mathf.Clamp((int)floorRank, 0, 9);
                MobRankTier tier = (MobRankTier)Mathf.Clamp(raw, 0, top);

                float budgetHint;
                float minionCap = -1f;
                if (inBossScope)
                {
                    // Boss 作用域内补位全是随从：用真实剩余随从池/单只份额上限，不再用旧公式 TargetRoomBudget×2
                    // 原选中随从在 TryPickCreature 阶段已扣过池但未落地：先退还本次失败 kind 的 CP，随后按补位成功怪重扣
                    MazeBossBudget.RefundMinionPool(DungeonSpawnResolver.CombatPowerOf(kind));
                    minionCap = MazeBossBudget.EffectiveMinionCap();
                    if (minionCap <= 0f)
                        return; // 随从预算已耗尽，不补超支怪（finally 会复位 inFallback）
                    budgetHint = minionCap;
                }
                else
                {
                    int layer = (map.Parent as MultiFloorMapParent)?.floor ?? MMTMazeBridge.GeneratingMazeLayer;
                    budgetHint = MazeTier.TargetRoomBudgetForMap(layer, MMTMazeBridge.SnapshotEdlTier(), map);
                }

                Pawn spawned = null;
                string mode = "IC 怪物";
                for (int attempt = 0; attempt < 6 && spawned == null; attempt++)
                {
                    if (!MazeSpawnPool.TryPickIcFallback(tier, budgetHint, out PawnKindDef icKind, minionCap, kind)
                        || icKind == null)
                        break;
                    if (minionCap >= 0f && !MazeSpawnPool.IsMinionWithinCap(icKind, minionCap))
                        continue;
                    spawned = TrySpawnDirect(map, room, icKind);
                }

                if (spawned == null && PawnKindDefOf.Thrumbo != null && PawnKindDefOf.Thrumbo != kind
                    && (minionCap < 0f || MazeSpawnPool.IsMinionWithinCap(PawnKindDefOf.Thrumbo, minionCap)))
                {
                    mode = "原版 Thrumbo 保底";
                    spawned = TrySpawnDirect(map, room, PawnKindDefOf.Thrumbo);
                }

                if (spawned != null)
                {
                    __result = spawned;
                    if (minionCap >= 0f)
                        MazeBossBudget.ConsumeMinionPool(DungeonSpawnResolver.CombatPowerOf(spawned.kindDef));
                    Log.Message($"[MMT] 迷宫房间 {room.index} 的 {(kind != null ? kind.defName : "null")} 生成失败，已回退补入{mode} {spawned.kindDef.defName}（段位 {tier}）。");
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[MMT] 迷宫 IC 兜底生成异常（房间由后续保底/补 Boss 流程继续）：" + ex.Message);
            }
            finally
            {
                inFallback = false;
            }
        }

        private static bool IsModUnspawnable(PawnKindDef kind)
        {
            if (kind == null)
                return true;
            try
            {
                if (fiUnspawnable == null)
                {
                    fiUnspawnable = AccessTools.Field(typeof(GenStep_DungeonPopulation), "unspawnable");
                    modUnspawnable = fiUnspawnable?.GetValue(null) as HashSet<PawnKindDef>;
                }
                return modUnspawnable != null && modUnspawnable.Contains(kind);
            }
            catch
            {
                return false;
            }
        }

        private static readonly List<IntVec3> ExpandedCells = new List<IntVec3>();

        private static Pawn TrySpawnInExpandedRect(Map map, CellRect rect, PawnKindDef kindDef, int expandBy)
        {
            CellRect grown = rect.ExpandedBy(expandBy);
            ExpandedCells.Clear();
            foreach (IntVec3 c in grown)
            {
                if (!rect.Contains(c) && c.InBounds(map) && c.Standable(map))
                    ExpandedCells.Add(c);
            }
            for (int attempt = 0; attempt < 3 && ExpandedCells.Count > 0; attempt++)
            {
                int idx = Rand.Range(0, ExpandedCells.Count);
                IntVec3 cell = ExpandedCells[idx];
                ExpandedCells.RemoveAt(idx);
                Pawn p = SpawnAtCell(map, cell, kindDef);
                if (p != null)
                    return p;
            }
            return null;
        }

        private static Pawn TrySpawnDirect(Map map, DungeonRoom room, PawnKindDef kindDef)
        {
            if (CellFinder.TryFindRandomCellInsideWith(room.rect, c => c.InBounds(map) && c.Standable(map), out IntVec3 cell))
                return SpawnAtCell(map, cell, kindDef);
            return null;
        }

        /// <summary>在指定可站立格直接生成 pawn（不回调已打补丁的 SpawnCreatureInRoom，杜绝递归）。
        /// 仅在确认可站立格后 GeneratePawn 返回 null/抛错或 GenSpawn 抛错时记失败 kind；找不到格子返回 null 不拉黑。</summary>
        private static Pawn SpawnAtCell(Map map, IntVec3 cell, PawnKindDef kindDef)
        {
            try
            {
                if (kindDef == null || !cell.InBounds(map) || !cell.Standable(map))
                    return null;
                Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                    kindDef, DungeonHostility.FactionFor(kindDef), PawnGenerationContext.NonPlayer,
                    forceGenerateNewPawn: true));
                if (p == null)
                {
                    MazeSpawnPool.MarkFailedSpawnKind(kindDef);
                    return null;
                }
                GenSpawn.Spawn(p, cell, map);
                return p;
            }
            catch (Exception ex)
            {
                MazeSpawnPool.MarkFailedSpawnKind(kindDef);
                Log.WarningOnce($"[MMT] 兜底生成 {kindDef?.defName} 抛错：" + ex.Message, (kindDef?.defName ?? "").GetHashCode());
                return null;
            }
        }
    }

    /// <summary>迷宫非人形怪在所属房间苏醒前不能自行开门串房（原 PawnCanOpen 为 true 时拦截；
    /// 人形怪与原设计放行、玩家开门后房间即 aggroed 也恢复放行，保证怪能追出已开的门）。</summary>
    [HarmonyPatch(typeof(Building_DungeonDoor), nameof(Building_DungeonDoor.PawnCanOpen))]
    public static class Patch_Maze_DoorClosedForSleepers
    {
        public static void Postfix(Building_DungeonDoor __instance, Pawn p, ref bool __result)
        {
            if (!__result || p == null || p.RaceProps == null || p.RaceProps.Humanlike)
                return;
            if (p.Faction == Faction.OfPlayer)
                return;
            if (!MMTMazeBridge.IsMazeMap(__instance?.Map))
                return;
            if (!MazeSpawnPool.IsInAwakeMazeRoom(p))
                __result = false;
        }
    }

    /// <summary>MMT MO / Summons Boss 技能 AI 在所属迷宫房间苏醒前不自行施放（避免隔着岩壁与迷雾先远程轰炸未开房；
    /// 房间一被玩家踏入或受击苏醒后恢复完整技能循环）。</summary>
    [HarmonyPatch(typeof(CompMOSummonBossAI), nameof(CompMOSummonBossAI.CompTickInterval))]
    public static class Patch_Maze_MOSummonAIAwakeOnly
    {
        public static bool Prefix(CompMOSummonBossAI __instance)
        {
            Pawn p = __instance?.parent as Pawn;
            Map map = p?.MapHeld ?? p?.Map;
            if (!MMTMazeBridge.IsMazeMap(map))
                return true;
            return MazeSpawnPool.IsInAwakeMazeRoom(p);
        }
    }

    [HarmonyPatch(typeof(CompSummonBossAI), nameof(CompSummonBossAI.CompTickInterval))]
    public static class Patch_Maze_SummonAIAwakeOnly
    {
        public static bool Prefix(CompSummonBossAI __instance)
        {
            Pawn p = __instance?.parent as Pawn;
            Map map = p?.MapHeld ?? p?.Map;
            if (!MMTMazeBridge.IsMazeMap(map))
                return true;
            return MazeSpawnPool.IsInAwakeMazeRoom(p);
        }
    }

    // ==================== Isekai Creatures 软补丁（未装 IC 时静默跳过） ====================

    /// <summary>Isekai Creatures 穿透迷宫原生命周期的三处补丁，全部走反射手工挂载，IC 缺席不影响迷宫运行：
    /// 1. CompCreatureAggro.TryEnterManhunter：迷宫内只允许在所属房间已苏醒后转狂暴（含 Archangel wholeMapAggro），
    ///    根除隔岩壁 20~40 格穿墙透视提前唤醒未开房；
    /// 2. CompForceMobRank.Notify_Killed：迷宫内不触发 1% 血统蛋掉落与稀有掉落信；
    /// 3. Pawn_Kill_LegendarySpawnPatch 的 TryWyvernKillSpawn / OnValkyrieKilled：迷宫内击杀翼龙/女武神不刷地图边缘游离传奇怪，
    ///    也不消耗全档一次性「天使长降临」名额与击杀计数。</summary>
    public static class MazeCreatureModCompat
    {
        public static void TryPatch(Harmony harmony)
        {
            if (harmony == null)
                return;
            try
            {
                Type aggroType = AccessTools.TypeByName("IsekaiCreatures.CompCreatureAggro");
                MethodBase tryAggro = aggroType != null ? AccessTools.Method(aggroType, "TryEnterManhunter") : null;
                if (tryAggro != null)
                {
                    harmony.Patch(tryAggro,
                        prefix: new HarmonyMethod(typeof(MazeCreatureModCompat), nameof(TryEnterManhunterPrefix)));
                }

                Type rankCompType = AccessTools.TypeByName("IsekaiCreatures.CompForceMobRank");
                MethodBase notifyKilled = rankCompType != null ? AccessTools.Method(rankCompType, "Notify_Killed") : null;
                if (notifyKilled != null)
                {
                    harmony.Patch(notifyKilled,
                        prefix: new HarmonyMethod(typeof(MazeCreatureModCompat), nameof(NotifyKilledEggPrefix)));
                }

                Type legType = AccessTools.TypeByName("IsekaiCreatures.Pawn_Kill_LegendarySpawnPatch");
                if (legType != null)
                {
                    MethodBase wyvern = AccessTools.Method(legType, "TryWyvernKillSpawn");
                    if (wyvern != null)
                    {
                        harmony.Patch(wyvern,
                            prefix: new HarmonyMethod(typeof(MazeCreatureModCompat), nameof(WyvernKillSpawnPrefix)));
                    }
                    MethodBase valkyrie = AccessTools.Method(legType, "OnValkyrieKilled");
                    if (valkyrie != null)
                    {
                        harmony.Patch(valkyrie,
                            prefix: new HarmonyMethod(typeof(MazeCreatureModCompat), nameof(ValkyrieKillCountPrefix)));
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[MMT] 迷宫 Isekai Creatures 软兼容补丁挂载失败（不影响迷宫基础运行）：" + ex.Message);
            }
        }

        public static bool TryEnterManhunterPrefix(Pawn pawn)
        {
            Map map = pawn?.MapHeld ?? pawn?.Map;
            if (!MMTMazeBridge.IsMazeMap(map))
                return true;
            return MazeSpawnPool.IsInAwakeMazeRoom(pawn);
        }

        public static bool NotifyKilledEggPrefix(Map prevMap)
        {
            return !MMTMazeBridge.IsMazeMap(prevMap);
        }

        public static bool WyvernKillSpawnPrefix(Map map)
        {
            return !MMTMazeBridge.IsMazeMap(map);
        }

        public static bool ValkyrieKillCountPrefix(Map map)
        {
            return !MMTMazeBridge.IsMazeMap(map);
        }
    }
}
