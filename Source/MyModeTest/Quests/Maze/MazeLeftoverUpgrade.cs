using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using IsekaiDungeons;
using IsekaiLeveling;
using IsekaiLeveling.MobRanking;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 迷宫普通战斗房「剩余预算转化与压缩」：普通房按原版只数上限（默认 30）刷怪，因满上限或余额买不起下一只提前退出时，
    /// 把没用完的溢出预算压进已生成怪的个体强度而非整笔丢弃（参考 ERP 压缩模型，详见 docs/mmt-maze-design.md §2.4）：
    /// 1. 小额添头循环：装备强化等级补掷（LootRoll.UpgradeGearLevelOnly 只升等级不随机附魔）→ MMT 精英词缀（EliteAffixUtil.RollAffixes）→
    ///    Isekai 怪物精英化（MobRankComponent.SetEliteOverride(true)），各项均有次数上限；
    /// 2. 等级压缩分配：剩余点数经 MazeCompression.SolveLevels（复刻 ERP LevelBudgetSolver 增量分布算法）分配 L0~Lmax 等级，
    ///    装了 Elite Raid Plus（3598139446）时优先用 EliteEnhancementService.Apply 挂官方等级压缩精英 hediff；
    /// 3. MMT 无上限压缩兜底：ERP 未装/被拒/超出小怪档位上限与舍入残差，全部按同额点数投入 MMT_MazeCompression hediff；
    /// BOSS 本体 SpendForBoss 剩余预算同样全额压进 MMT_MazeCompression，预算 100% 落地。
    /// </summary>
    public static class MazeLeftoverUpgrade
    {
        private static bool erpSearched;
        private static MethodInfo erpApplyMethod;
        private static Type erpHediffType;
        private static readonly float[] erpDefaultRatios = { 0f, 2f, 3f, 4f, 5f, 6f, 8f, 10f, 15f, 20f, 40f };
        private static float[] erpRatios;

        // 本层统计（每层 GenStep 开始时清零，生成结束打一行汇总日志）
        public static int RoomsTouched;
        public static float TotalSpent;
        public static int GearRolls;
        public static int AffixesAdded;
        public static int ErpEnhanced;
        public static int IsekaiElitified;
        public static int MmtCompressed;
        public static float MmtCompressionPoints;
        public static readonly int[] ErpLevelHits = new int[11];

        public static void ResetFloorStats()
        {
            RoomsTouched = 0;
            TotalSpent = 0f;
            GearRolls = 0;
            AffixesAdded = 0;
            ErpEnhanced = 0;
            IsekaiElitified = 0;
            MmtCompressed = 0;
            MmtCompressionPoints = 0f;
            for (int i = 0; i < ErpLevelHits.Length; i++) ErpLevelHits[i] = 0;
        }

        public static string DescribeFloorStats()
        {
            if (RoomsTouched == 0)
                return null;
            string erpPart = ErpEnhanced > 0
                ? $"ERP压缩精英 {ErpEnhanced} 只（{BuildErpLevelDistText()}）"
                : "ERP压缩精英 0 只";
            string mmtPart = MmtCompressed > 0 || MmtCompressionPoints > 0.5f
                ? $"MMT压缩hediff {MmtCompressionPoints:F0} 点"
                : "MMT压缩hediff 0 点";
            return $"剩余预算转化：{RoomsTouched} 个房间投入 {TotalSpent:F0} 点 → 装备补掷 {GearRolls} 次、MMT词缀 {AffixesAdded} 条、"
                + $"{erpPart}、Isekai精英化 {IsekaiElitified} 只、{mmtPart}";
        }

        private static string BuildErpLevelDistText()
        {
            var parts = new List<string>();
            for (int lv = 1; lv < ErpLevelHits.Length; lv++)
                if (ErpLevelHits[lv] > 0)
                    parts.Add($"L{lv}×{ErpLevelHits[lv]}");
            return parts.Count > 0 ? string.Join("、", parts) : "无";
        }

        public static void SpendForRoom(Map map, DungeonRoom room, MobRankTier tier, float budget, int creaturesBefore)
        {
            MMT_MazeTierDef cfg = MazeTier.Cfg;
            if (!cfg.spendLeftoverBudgetOnUpgrades || room?.creatures == null || room.creatures.Count == 0)
                return;

            List<Pawn> spawned = new List<Pawn>();
            float spent = 0f;
            for (int i = Mathf.Max(0, creaturesBefore); i < room.creatures.Count; i++)
            {
                Pawn p = room.creatures[i];
                if (p == null || p.kindDef == null || p.Faction == Faction.OfPlayer)
                    continue;
                spawned.Add(p);
                spent += DungeonSpawnResolver.CombatPowerOf(p.kindDef);
            }
            float leftover = (budget - spent) * Mathf.Max(0f, cfg.leftoverUpgradeBudgetFraction);
            if (spawned.Count == 0 || leftover <= 1f)
                return;

            float budgetLeft = leftover;
            int baseTierIndex = Mathf.Clamp((int)tier, 0, 8);
            var invested = new Dictionary<Pawn, float>();
            var gearRounds = new Dictionary<Pawn, int>();
            var order = new List<Pawn>(spawned);

            EnsureErpInitialized();

            // 多轮轮流给怪升级（每只每轮最多升一项），强化在房内分布更均匀；无进展即退出防死循环
            for (int pass = 0; pass < 64 && budgetLeft > 1f; pass++)
            {
                float roundStart = budgetLeft;
                Shuffle(order);

                for (int i = 0; i < order.Count && budgetLeft > 1f; i++)
                {
                    Pawn p = order[i];
                    if (p == null || p.Dead)
                        continue;

                    float cp = Mathf.Max(20f, DungeonSpawnResolver.CombatPowerOf(p.kindDef));
                    float capSpend = cfg.leftoverMaxSpendPerPawnFactor > 0f
                        ? Mathf.Max(100f, cp * cfg.leftoverMaxSpendPerPawnFactor)
                        : float.MaxValue;
                    invested.TryGetValue(p, out float mySpent);
                    float myAllow = capSpend - mySpent;
                    if (myAllow < 1f)
                        continue;

                    // 1) 装备强化/附魔补掷（只对有可强化武器/防具的单位生效，只升不降）
                    int gearLimit = Mathf.Max(0, cfg.leftoverEquipRollsPerPawn);
                    gearRounds.TryGetValue(p, out int doneRounds);
                    float gearCost = Mathf.Max(1f, cfg.leftoverEquipRollCost);
                    if (doneRounds < gearLimit && MMTSettings.LootRollEnabled
                        && budgetLeft >= gearCost && myAllow >= gearCost && HasEnhanceableGear(p)
                        && TryGearRoll(p, baseTierIndex))
                    {
                        budgetLeft -= gearCost;
                        invested[p] = mySpent + gearCost;
                        gearRounds[p] = doneRounds + 1;
                        GearRolls++;
                        continue;
                    }

                    // 2) MMT 精英词缀
                    float affixCost = Mathf.Max(1f, cfg.leftoverAffixCost);
                    if (EliteAffixUtil.AffixesOf(p).Count < Mathf.Max(1, cfg.leftoverMaxAffixesPerPawn)
                        && budgetLeft >= affixCost && myAllow >= affixCost
                        && TryAddAffix(p, Mathf.Clamp(Mathf.Max(cfg.leftoverMinAffixTierIndex, baseTierIndex), 0, 8)))
                    {
                        budgetLeft -= affixCost;
                        invested[p] = mySpent + affixCost;
                        AffixesAdded++;
                        continue;
                    }

                    // 3) Isekai 怪物精英化（普通怪转精英；已是精英不重复收）
                    // ERP 压缩精英不再在添头循环随机挂等级，改由循环后 SolveLevels 按强度增量统一分配档位
                    float eliteCost = Mathf.Max(40f, cp * Mathf.Max(0.01f, cfg.leftoverIsekaiEliteCostFactor));
                    if (budgetLeft >= eliteCost && myAllow >= eliteCost)
                    {
                        MobRankComponent rc = null;
                        try { rc = p.GetMobRank(); } catch { }
                        if (rc != null && !rc.IsElite)
                        {
                            try { rc.SetEliteOverride(true); } catch { }
                            if (rc.IsElite)
                            {
                                budgetLeft -= eliteCost;
                                invested[p] = mySpent + eliteCost;
                                IsekaiElitified++;
                            }
                        }
                    }
                }

                if (budgetLeft >= roundStart - 0.01f)
                    break;
            }

            // 压缩主步骤：剩余预算全走「强度增量等级求解 → ERP 官方等级压缩 / MMT 无上限压缩 hediff → 残差均摊兜底」
            if (spawned.Count > 0 && budgetLeft > 1f)
            {
                int count = spawned.Count;
                var levels = MazeCompression.SolveLevels(count, budgetLeft, erpRatios,
                    Mathf.Clamp(cfg.leftoverMaxErpLevel, 0, 10), cfg.levelBaseCp, out List<float> costs);
                float spentOnLevels = 0f;
                for (int i = 0; i < count; i++)
                {
                    Pawn p = spawned[i];
                    if (p == null || p.Dead)
                        continue;
                    int lv = levels[i];
                    float cost = costs[i];
                    bool erpOk = lv >= 1 && cfg.leftoverUseErpEnhancement && !HasErpPowerup(p) && TryApplyErp(p, lv);
                    if (erpOk)
                    {
                        spentOnLevels += cost;
                        ErpEnhanced++;
                        if (lv >= 0 && lv < ErpLevelHits.Length) ErpLevelHits[lv]++;
                    }
                    else if (cost > 0f && MazeCompression.AddBudgetPoints(p, cost))
                    {
                        spentOnLevels += cost;
                        MmtCompressionPoints += cost;
                        MmtCompressed++;
                    }
                }
                budgetLeft = Mathf.Max(0f, budgetLeft - spentOnLevels);

                // 求解舍入残差 / 超小怪等级上限的溢出预算：按人头均摊压进 MMT 压缩 hediff，足额花光
                if (budgetLeft > 0.01f)
                {
                    float share = budgetLeft / count;
                    float distributed = 0f;
                    foreach (Pawn p in spawned)
                    {
                        if (MazeCompression.AddBudgetPoints(p, share))
                            distributed += share;
                    }
                    MmtCompressionPoints += distributed;
                    budgetLeft = Mathf.Max(0f, budgetLeft - distributed);
                }
            }

            float totalUsed = leftover - budgetLeft;
            if (totalUsed > 0.5f)
            {
                RoomsTouched++;
                TotalSpent += totalUsed;
            }
        }

        /// <summary>守层 BOSS 的剩余/超出预算转化（Boss 已是精英，走「ERP 压缩精英优先 → 额外 MMT 词缀 → 装备补掷 → Isekai 小升阶」）。
        /// 返回中文明细串用于每层日志核对。</summary>
        public static string SpendForBoss(Pawn boss, MobRankTier layerRank, float budgetLeft)
        {
            if (boss == null || boss.Dead)
                return "Boss 无效未转化";
            if (budgetLeft <= 1f)
                return "本体已占满预算（无剩余可转化）";

            MMT_MazeTierDef cfg = MazeTier.Cfg;
            EnsureErpInitialized();
            float left = budgetLeft;
            float cp = Mathf.Max(20f, DungeonSpawnResolver.CombatPowerOf(boss.kindDef));
            int affixCap = EliteAffixUtil.AffixesOf(boss).Count + Mathf.Max(0, cfg.bossLeftoverMaxExtraAffixes);
            int affixTier = Mathf.Clamp(Mathf.Max(cfg.leftoverMinAffixTierIndex, (int)layerRank), 0, 8);
            float affixCost = Mathf.Max(1f, cfg.leftoverAffixCost);
            float gearCost = Mathf.Max(1f, cfg.leftoverEquipRollCost);
            int gearLimit = Mathf.Max(0, cfg.bossLeftoverEquipRolls);
            int gearRounds = 0, affixes = 0, rankUps = 0, erpLevel = 0;
            bool erpDone = HasErpPowerup(boss);
            int ceilingIdx = Mathf.Clamp(Mathf.Min((int)layerRank + Mathf.Max(0, cfg.bossLeftoverRankHeadroom),
                Mathf.RoundToInt(cfg.maxRankIndex)), 0, 9);

            for (int iter = 0; iter < 64 && left > 1f; iter++)
            {
                // 1) ERP 压缩精英强化优先
                if (!erpDone && cfg.bossLeftoverUseErp && erpApplyMethod != null)
                {
                    int maxL = Mathf.Clamp(cfg.bossLeftoverMaxErpLevel, 1, 10);
                    for (int L = maxL; L >= 1; L--)
                    {
                        float price = ErpLevelCost(L, cp, cfg);
                        if (price > left)
                            continue;
                        if (TryApplyErp(boss, L))
                        {
                            left -= price;
                            erpDone = true;
                            erpLevel = L;
                        }
                        break;
                    }
                    if (erpDone)
                        continue;
                }

                // 2) 额外 MMT 精英词缀（在 Boss 自带词缀基础上叠加，RollAffixes 自动避开互斥组）
                if (EliteAffixUtil.AffixesOf(boss).Count < affixCap && left >= affixCost
                    && TryAddAffix(boss, affixTier))
                {
                    left -= affixCost;
                    affixes++;
                    continue;
                }

                // 3) 装备强化/附魔补掷
                if (gearRounds < gearLimit && MMTSettings.LootRollEnabled && left >= gearCost
                    && HasEnhanceableGear(boss) && TryGearRoll(boss, Mathf.Clamp((int)layerRank, 0, 8)))
                {
                    left -= gearCost;
                    gearRounds++;
                    continue;
                }

                // 4) Isekai 位阶升 1 阶（Boss 已精英，替代普通怪的精英化；headroom=0 时关闭）
                if (cfg.bossLeftoverRankHeadroom > 0)
                {
                    float rCost = Mathf.Max(60f, cp * Mathf.Max(0.05f, cfg.bossLeftoverRankUpCostFactor));
                    if (left >= rCost)
                    {
                        MobRankComponent rc = null;
                        try { rc = boss.GetMobRank(); } catch { }
                        if (rc != null && (int)rc.Rank < ceilingIdx)
                        {
                            MobRankTier next = (MobRankTier)((int)rc.Rank + 1);
                            try { rc.SetRankOverride(next); } catch { }
                            if ((int)rc.Rank >= (int)next)
                            {
                                left -= rCost;
                                rankUps++;
                                continue;
                            }
                        }
                    }
                }

                break; // 本轮四项都买不起或已达上限，退出
            }

            float bossMmtPoints = 0f;
            if (left > 1f && MazeCompression.AddBudgetPoints(boss, left))
            {
                bossMmtPoints = left;
                left = 0f;
            }

            List<string> parts = new List<string>();
            if (erpLevel > 0) parts.Add($"ERP压缩精英 L{erpLevel}");
            if (affixes > 0) parts.Add($"额外词缀 {affixes} 条");
            if (gearRounds > 0) parts.Add($"装备补掷 {gearRounds} 轮");
            if (rankUps > 0) parts.Add($"位阶提升 {rankUps} 段");
            if (bossMmtPoints > 0f) parts.Add($"MMT压缩等级 +{MazeCompression.ToLevel(bossMmtPoints):F1}（{bossMmtPoints:F0} 点）");
            string body = parts.Count > 0 ? string.Join("、", parts) : "无可买项";
            return $"消耗 {budgetLeft - left:F0} 点（{body}），余 {left:F0} 点未用";
        }

        /// <summary>Boss 房本次新生成的非玩家随从本体 CP 合计（计入 Boss 房总预算 B_boss 支出）；
        /// excludeThingIds 传入 PushScope 记录的借用 Combat 房原住民 thingID 集合，避免重复扣费。</summary>
        public static float MinionBodyCost(DungeonRoom bossRoom, Pawn boss, HashSet<int> excludeThingIds = null)
        {
            if (bossRoom?.creatures == null)
                return 0f;
            float sum = 0f;
            for (int i = 0; i < bossRoom.creatures.Count; i++)
            {
                Pawn p = bossRoom.creatures[i];
                if (p == null || p.Dead || p == boss || p.kindDef == null)
                    continue;
                if (excludeThingIds != null && excludeThingIds.Contains(p.thingIDNumber))
                    continue;
                if (p.Faction != null && p.Faction.IsPlayer)
                    continue;
                sum += DungeonSpawnResolver.CombatPowerOf(p.kindDef);
            }
            return sum;
        }

        /// <summary>Boss 房本次新生随从未花选怪配额压缩（design §2.3）：未花选怪配额 Σ max(0, minionCap − 本体CP) 按人头均摊压进随从 MMT 压缩 hediff。
        /// 投入池同时受房间剩余预算 maxPool（B_boss − 本体CP − 新生随从本体CP）封顶并从 B_boss 扣除（appliedPoints 返回实际投入），
        /// 不再在 Boss 预算之外额外叠加账外压缩池；excludeThingIds 排除借用 Combat 房原住民，避免对普通房已压缩怪二次压缩。</summary>
        public static string SpendForBossMinions(DungeonRoom bossRoom, Pawn boss, float bossBudget, float maxPool,
            out float appliedPoints, HashSet<int> excludeThingIds = null)
        {
            appliedPoints = 0f;
            MMT_MazeTierDef cfg = MazeTier.Cfg;
            if (bossRoom?.creatures == null)
                return "Boss 房无随从列表";
            if (maxPool <= 0.01f)
                return "Boss 房本体与随从选怪已占满 B_boss，无剩余预算可压随从";

            List<Pawn> minions = new List<Pawn>();
            for (int i = 0; i < bossRoom.creatures.Count; i++)
            {
                Pawn p = bossRoom.creatures[i];
                if (p == null || p.Dead || p == boss || p.kindDef == null)
                    continue;
                if (excludeThingIds != null && excludeThingIds.Contains(p.thingIDNumber))
                    continue;
                if (p.Faction != null && p.Faction.IsPlayer)
                    continue;
                minions.Add(p);
            }
            if (minions.Count == 0)
                return "无本次新生存活随从可压缩";

            float share = cfg.bossMinionBudgetShare > 0f ? cfg.bossMinionBudgetShare : 0.25f;
            float minionCap = Mathf.Max(1f, bossBudget * share);
            float unspentSum = 0f;
            for (int i = 0; i < minions.Count; i++)
                unspentSum += Mathf.Max(0f, minionCap - DungeonSpawnResolver.CombatPowerOf(minions[i].kindDef));

            float pool = Mathf.Min(unspentSum * Mathf.Max(0f, cfg.bossMinionCompressionBudgetFactor), maxPool);
            if (pool <= 0.01f)
                return $"随从选怪配额（每只上限 {minionCap:F0} 点）已占满，无溢出配额可压缩";

            float remainingPool = pool;
            for (int pass = 0; pass < 4 && remainingPool > 0.01f; pass++)
            {
                float per = remainingPool / minions.Count;
                if (per <= 0.001f)
                    break;
                float addedSum = 0f;
                for (int i = 0; i < minions.Count; i++)
                {
                    if (MazeCompression.AddBudgetPoints(minions[i], per))
                        addedSum += per;
                }
                if (addedSum <= 0.01f)
                    break;
                remainingPool = Mathf.Max(0f, remainingPool - addedSum);
            }

            appliedPoints = pool - remainingPool;
            float avgLevel = MazeCompression.ToLevel(appliedPoints / minions.Count);
            return $"随从压缩 {minions.Count} 只投入 {appliedPoints:F0} 点（人均压缩 L+{avgLevel:F1}，残余 {remainingPool:F0} 点，均计入 B_boss）";
        }

        private static void Shuffle(List<Pawn> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Rand.RangeInclusive(0, i);
                Pawn tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        private static bool HasEnhanceableGear(Pawn p)
        {
            if (p.equipment?.Primary != null && p.equipment.Primary.TryGetComp<CompWeaponEnhancement>() != null)
                return true;
            if (p.apparel?.WornApparel != null)
            {
                List<Apparel> worn = p.apparel.WornApparel;
                for (int i = 0; i < worn.Count; i++)
                    if (worn[i] != null && worn[i].TryGetComp<CompApparelEnhancement>() != null)
                        return true;
            }
            return false;
        }

        private static bool TryGearRoll(Pawn p, int tierIndex)
        {
            bool any = false;
            try
            {
                int levelCap = Mathf.Clamp(2 + tierIndex * 2, 2, 15);
                ThingWithComps w = p.equipment?.Primary;
                if (w != null && w.TryGetComp<CompWeaponEnhancement>() != null)
                {
                    if (LootRoll.UpgradeGearLevelOnly(w, levelCap))
                        any = true;
                }
                List<Apparel> worn = p.apparel?.WornApparel;
                if (worn != null)
                {
                    for (int i = 0; i < worn.Count; i++)
                    {
                        if (worn[i] != null && worn[i].TryGetComp<CompApparelEnhancement>() != null)
                        {
                            if (LootRoll.UpgradeGearLevelOnly(worn[i], levelCap))
                                any = true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[MMT] 迷宫剩余预算装备补掷异常：" + ex.Message, p.thingIDNumber ^ 0x5A31);
            }
            return any;
        }

        private static bool TryAddAffix(Pawn p, int affixTier)
        {
            int before = EliteAffixUtil.AffixesOf(p).Count;
            try
            {
                EliteAffixUtil.RollAffixes(p, affixTier, 1);
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[MMT] 迷宫剩余预算挂词缀异常：" + ex.Message, p.thingIDNumber ^ 0x6B42);
            }
            return EliteAffixUtil.AffixesOf(p).Count > before;
        }

        private static void EnsureErpInitialized()
        {
            if (erpSearched)
                return;
            erpSearched = true;
            erpRatios = (float[])erpDefaultRatios.Clone();

            Type svc = AccessTools.TypeByName("EliteRaidPlus.EliteEnhancementService");
            erpApplyMethod = svc != null
                ? AccessTools.Method(svc, "Apply", new[] { typeof(Pawn), typeof(int) })
                : null;
            erpHediffType = AccessTools.TypeByName("EliteRaidPlus.Hediff_ElitePowerup");
            if (erpApplyMethod == null)
                return;

            // 从 ERP 的 EliteLevel_1..10 Def 读取 strengthValue（压缩倍率），覆盖默认表
            try
            {
                Type defType = AccessTools.TypeByName("EliteRaidPlus.EliteLevelDef");
                if (defType != null)
                {
                    Type dbType = typeof(DefDatabase<>).MakeGenericType(defType);
                    MethodInfo getNamed = AccessTools.Method(dbType, "GetNamedSilentFail");
                    FieldInfo strengthField = AccessTools.Field(defType, "strengthValue");
                    if (getNamed != null && strengthField != null)
                    {
                        for (int L = 1; L <= 10; L++)
                        {
                            object defObj = InvokeGetNamed(getNamed, "EliteLevel_" + L);
                            if (defObj != null)
                            {
                                float v = Convert.ToSingle(strengthField.GetValue(defObj));
                                if (v > 0f)
                                    erpRatios[L] = v;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[MMT] 读取 ERP EliteLevel strengthValue 失败，使用内置默认倍率：" + ex.Message);
            }
        }

        private static object InvokeGetNamed(MethodInfo getNamed, string defName)
        {
            var ps = getNamed.GetParameters();
            object[] args = new object[ps.Length];
            args[0] = defName;
            for (int i = 1; i < ps.Length; i++)
                args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : null;
            return getNamed.Invoke(null, args);
        }

        private static float ErpLevelCost(int level, float cp, MMT_MazeTierDef cfg)
        {
            float ratio = (erpRatios != null && level >= 1 && level < erpRatios.Length)
                ? erpRatios[level] : erpDefaultRatios[level];
            return Mathf.Max(40f, cp * Mathf.Max(1f, ratio - 1f) * Mathf.Max(0.01f, cfg.leftoverErpCostScale));
        }

        private static bool HasErpPowerup(Pawn p)
        {
            if (erpHediffType == null || p.health?.hediffSet == null)
                return false;
            List<Hediff> list = p.health.hediffSet.hediffs;
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && erpHediffType.IsAssignableFrom(list[i].GetType()))
                    return true;
            return false;
        }

        private static bool TryApplyErp(Pawn p, int level)
        {
            try
            {
                object result = erpApplyMethod.Invoke(null, new object[] { p, level });
                return result != null && result.ToString() == "Applied";
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[MMT] 调用 ERP 精英强化异常（迷宫）：" + (ex.InnerException?.Message ?? ex.Message),
                    p.thingIDNumber ^ 0x7C53);
                return false;
            }
        }
    }

    /// <summary>在 PopulateCombatRoom 结束后结算本房实际花掉的点数，把剩余预算用于强化房内已生成怪物。</summary>
    [HarmonyPatch(typeof(GenStep_DungeonPopulation), "PopulateCombatRoom")]
    public static class Patch_Maze_SpendLeftoverBudget
    {
        public static void Prefix(DungeonRoom room, out int __state)
        {
            __state = room?.creatures?.Count ?? 0;
        }

        public static void Postfix(Map map, DungeonRoom room, MobRankTier tier, float budget, int __state)
        {
            if (!MMTMazeBridge.IsMazeMap(map))
                return;
            try
            {
                MazeLeftoverUpgrade.SpendForRoom(map, room, tier, budget, __state);
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[MMT] 迷宫剩余预算转化异常：" + ex, map.GetHashCode() ^ 0x1A2B);
            }
        }
    }
}
