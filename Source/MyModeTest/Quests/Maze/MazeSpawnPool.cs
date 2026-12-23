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

        /// <summary>进程内已确认在本机生成落图失败的 PawnKindDef（抽池阶段直接跳过，避免反复踩同一个坏 kind）。</summary>
        public static readonly HashSet<PawnKindDef> FailedSpawnKinds = new HashSet<PawnKindDef>();

        public static void MarkFailedSpawnKind(PawnKindDef kind)
        {
            if (kind != null)
                FailedSpawnKinds.Add(kind);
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

        private static bool TryPickOtherCreature(MobRankTier tier, float budgetLeft, out PawnKindDef kind)
        {
            kind = null;
            int tIdx = Mathf.Clamp((int)tier, 0, 9);
            float capBudget = Mathf.Max(20f, budgetLeft);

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
                for (int i = 0; i < allNormal.Count; i++)
                {
                    if (!FailedSpawnKinds.Contains(allNormal[i]))
                    {
                        ScratchFit.Add(allNormal[i]);
                        break; // allNormal 按 combatPower 升序，取最便宜的可用种
                    }
                }
                if (ScratchFit.Count == 0)
                    return false;
            }
            kind = ScratchFit[Rand.Range(0, ScratchFit.Count)];
            ScratchFit.Clear();
            return kind != null;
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

        /// <summary>预算选 Boss（固定选 1 只种类的候选）：先按层段位桶向下 3 档找「CP 贴合预算窗口」且未失败的 Boss，
        /// 权重偏向贴预算者；窗口内无候选时扩全池贴合或最便宜兜底，保证其它池不返回空。
        /// 返回的种类仍交由原 mod SpawnBoss 负责生成/登记/位阶/随从，生成失败由原流程与 BossBudget 回退接管。</summary>
        public static PawnKindDef PickBossByBudget(MobRankTier rank, float budget, HashSet<PawnKindDef> exclude)
        {
            EnsureBuilt();
            float kindBudget = budget;
            if (MazeTier.Cfg.bossKindMaxBudget > 0f)
                kindBudget = Mathf.Min(kindBudget, MazeTier.Cfg.bossKindMaxBudget);
            kindBudget = Mathf.Max(20f, kindBudget);

            bool icAvailable = icProvider != null && icProvider.Available;
            bool firstIc = icAvailable && Rand.Chance(IcShare);

            if (firstIc)
                return PickIcBossFitBudget(rank, kindBudget, exclude) ?? PickOtherBossByBudget(kindBudget, exclude)
                    ?? PickIcBossFitBudget(rank, kindBudget, exclude, true);
            return PickOtherBossByBudget(kindBudget, exclude)
                ?? (icAvailable ? PickIcBossFitBudget(rank, kindBudget, exclude, true) : null);
        }

        private static PawnKindDef PickIcBossFitBudget(MobRankTier rank, float kindBudget,
            HashSet<PawnKindDef> exclude, bool allowOvershootFallback = false)
        {
            PawnKindDef bestFit = null;
            float bestFitDiff = float.MaxValue;
            PawnKindDef bestOvershoot = null;
            float bestOvershootVal = float.MaxValue;
            const int samples = 24;
            for (int i = 0; i < samples; i++)
            {
                PawnKindDef k = icProvider.PickBoss(rank);
                if (k == null || FailedSpawnKinds.Contains(k) || (exclude != null && exclude.Contains(k)))
                    continue;
                float cost = DungeonSpawnResolver.CombatPowerOf(k);
                if (cost <= kindBudget * 1.25f)
                {
                    float diff = Mathf.Abs(cost - kindBudget);
                    if (diff < bestFitDiff - 0.01f || (Mathf.Abs(diff - bestFitDiff) <= 0.01f && (bestFit == null || cost > DungeonSpawnResolver.CombatPowerOf(bestFit))))
                    {
                        bestFitDiff = diff;
                        bestFit = k;
                    }
                    continue;
                }
                float overshoot = cost - kindBudget;
                if (overshoot < bestOvershootVal)
                {
                    bestOvershootVal = overshoot;
                    bestOvershoot = k;
                }
            }
            if (bestFit != null)
            {
                GenIcBoss++;
                GenMixedActive = true;
                return bestFit;
            }
            if (bestOvershoot != null && allowOvershootFallback)
            {
                GenIcBoss++;
                GenMixedActive = true;
                return bestOvershoot;
            }
            return null;
        }

        private static PawnKindDef PickOtherBossByBudget(float kindBudget, HashSet<PawnKindDef> exclude)
        {
            float maxAccept = Mathf.Max(20f, kindBudget * 1.2f);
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
            // 预算极低：全池未失败中最便宜的一种保底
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
            if (cheapest != null)
            {
                GenOtherBoss++;
                GenMixedActive = true;
            }
            return cheapest;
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

        /// <summary>直接抽一只 IC 怪（供生成失败兜底用）：优先预算贴合且未在本机失败过的 IC 种类。</summary>
        public static bool TryPickIcFallback(MobRankTier tier, float budgetLeft, out PawnKindDef kind)
        {
            EnsureBuilt();
            kind = null;
            if (icProvider == null || !icProvider.Available)
                return false;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                PawnKindDef pick;
                if (icProvider.TryPickCreature(tier, budgetLeft, out pick) && pick != null
                    && !FailedSpawnKinds.Contains(pick))
                {
                    kind = pick;
                    return true;
                }
            }
            // 8 次随机仍撞同一失败种时直接放开失败名单再抽一次，保证总能出一只 IC 怪
            return icProvider.TryPickCreature(tier, budgetLeft, out kind) && kind != null;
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

    /// <summary>普通怪混编：层段位达到 mixStartTier 后在迷宫生成作用域内接管 TryPickCreature。
    /// 注意原方法返回 bool 表示“是否抽中”：Prefix 跳过原方法时（return false）必须把 ref __result 置 true，
    /// 否则默认 false 会让原 PopulateCombatRoom 误判“无提供者出怪”直接空房退出。</summary>
    [HarmonyPatch(typeof(DungeonSpawnResolver), nameof(DungeonSpawnResolver.TryPickCreature))]
    public static class Patch_Maze_MixedTryPickCreature
    {
        public static bool Prefix(MobRankTier tier, float budgetLeft, out PawnKindDef kind, ref bool __result)
        {
            kind = null;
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

    /// <summary>Boss 房随从按袭击点份额选怪：原 mod SpawnBoss 抽随从时传 float.MaxValue 预算（完全不看袭击点），
    /// 这里在迷宫生成 + Boss 预算作用域内优先把 budgetLeft 改写为 max(20, B_boss × bossMinionBudgetShare)，
    /// 再放行给后续混编 Prefix / 原方法；设 bossMinionBudgetShare≤0 恢复原版不限预算。Priority.First 保证先于混编 Prefix 改参。</summary>
    [HarmonyPatch(typeof(DungeonSpawnResolver), nameof(DungeonSpawnResolver.TryPickCreature))]
    public static class Patch_Maze_MinionRaidBudget
    {
        [HarmonyPriority(Priority.First)]
        public static bool Prefix(ref float budgetLeft)
        {
            if (!MMTMazeBridge.InMazeGeneration || !MazeBossBudget.BossScopeActive)
                return true;
            float share = MazeTier.Cfg.bossMinionBudgetShare;
            if (share <= 0f || budgetLeft < float.MaxValue * 0.5f)
                return true;
            budgetLeft = Mathf.Max(20f, MazeBossBudget.CurrentBudget * share);
            return true;
        }
    }

    /// <summary>BOSS 混编：层段位达到 mixStartTier 后接管 PickBoss（普通层守层领主与每10层领主巢穴都走这里）。</summary>
    [HarmonyPatch(typeof(DungeonSpawnResolver), nameof(DungeonSpawnResolver.PickBoss))]
    public static class Patch_Maze_MixedPickBoss
    {
        public static bool Prefix(MobRankTier rank, ref PawnKindDef __result)
        {
            if (!MMTMazeBridge.InMazeGeneration)
                return true;
            // 预算 BOSS 作用域：优先用守卫余下份额预算抽 Boss；预算池返回空才继续往下走
            if (MazeBossBudget.TryPickInScope(rank, out PawnKindDef budgetPick) && budgetPick != null)
            {
                __result = budgetPick;
                return false;
            }
            if (MazeBossBudget.VanillaFallback)
                return true; // 原 mod BOSS 回退生成中：完全不拦截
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

    /// <summary>生成落图兜底：任何迷宫怪（普通房怪、BOSS 随从乃至 BOSS）在 SpawnCreatureInRoom 中返回 null
    /// （PawnGenerator 抛错、生成后被组件销毁、无合法落点等）时，不让原代码 break 留下空房，
    /// 直接换同房间段位的 IC 怪重新生成补入；IC 也不可用/失败时才退原版 Thrumbo 保底。</summary>
    [HarmonyPatch(typeof(GenStep_DungeonPopulation), "SpawnCreatureInRoom")]
    public static class Patch_Maze_SpawnFallbackIC
    {
        [ThreadStatic] private static bool inFallback;

        public static void Postfix(Map map, DungeonRoom room, PawnKindDef kind, ref Pawn __result)
        {
            if (__result != null || inFallback || map == null || room == null)
                return;
            if (!MMTMazeBridge.IsMazeMap(map))
                return;
            if (MazeBossBudget.VanillaFallback)
                return; // 原 mod 回退中：保持 100% 原 mod SpawnCreatureInRoom 原生结果

            // 预算 BOSS 作用域内「守层 BOSS 本体」首次落图失败：不拿 IC 普通怪顶替 Boss，
            // 标记失败种类后留 null 交还 SpawnBoss 原生重试/Postfix 回退原 mod 生成逻辑（Boss 随从不受影响照常 IC 兜底）。
            if (room.role == DungeonRoomRole.Boss && MazeBossBudget.BossScopeActive
                && map.GetComponent<DungeonMapComponent>()?.boss == null)
            {
                MazeSpawnPool.MarkFailedSpawnKind(kind);
                MazeBossBudget.NotifyBossKindFailed(kind);
                return;
            }

            MazeSpawnPool.MarkFailedSpawnKind(kind);
            inFallback = true;
            try
            {
                // 房间段位公式与 GenStep_DungeonPopulation.TierFor 一致（层 rank - 爬坡 + 深度插值 + tierOffset）
                MobRankTier floorRank = map.GetComponent<DungeonMapComponent>()?.Rank
                    ?? (map.Parent as DungeonMapParent)?.rank ?? MobRankTier.F;
                int ramp = DungeonTunables.RoomTierRampDepth;
                double depth = Mathf.Clamp01(room.depthFrac);
                int raw = (int)floorRank - ramp + (int)Math.Round(ramp * depth) + room.tierOffset;
                int top = Mathf.Clamp((int)floorRank, 0, 9);
                MobRankTier tier = (MobRankTier)Mathf.Clamp(raw, 0, top);

                float budgetHint = Mathf.Max(120f, MazeTier.TargetRoomBudget(
                    (map.Parent as MultiFloorMapParent)?.floor ?? MMTMazeBridge.GeneratingMazeLayer,
                    MMTMazeBridge.SnapshotEdlTier()) * 2f);

                Pawn spawned = null;
                string mode = "IC 怪物";
                for (int attempt = 0; attempt < 6 && spawned == null; attempt++)
                {
                    if (!MazeSpawnPool.TryPickIcFallback(tier, budgetHint, out PawnKindDef icKind) || icKind == null)
                        break;
                    spawned = TrySpawnDirect(map, room, icKind);
                }

                if (spawned == null && PawnKindDefOf.Thrumbo != null)
                {
                    mode = "原版 Thrumbo 保底";
                    spawned = TrySpawnDirect(map, room, PawnKindDefOf.Thrumbo);
                }

                if (spawned != null)
                {
                    __result = spawned;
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

        /// <summary>在房间 rect 内找可站立格直接生成（不回调已打补丁的 SpawnCreatureInRoom，杜绝递归）。</summary>
        private static Pawn TrySpawnDirect(Map map, DungeonRoom room, PawnKindDef kindDef)
        {
            IntVec3 cell = IntVec3.Invalid;
            try
            {
                if (!CellFinder.TryFindRandomCellInsideWith(room.rect, c => c.Standable(map), out cell))
                    cell = room.rect.CenterCell;
                if (!cell.InBounds(map) || !cell.Standable(map))
                    return null;

                Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                    kindDef, DungeonHostility.FactionFor(kindDef), PawnGenerationContext.NonPlayer,
                    forceGenerateNewPawn: true));
                if (p == null)
                    return null;
                GenSpawn.Spawn(p, cell, map);
                return p;
            }
            catch (Exception ex)
            {
                MazeSpawnPool.MarkFailedSpawnKind(kindDef);
                Log.WarningOnce($"[MMT] 兜底生成 {kindDef?.defName} 失败：" + ex.Message, (kindDef?.defName ?? "").GetHashCode());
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
