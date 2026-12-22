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
    /// 迷宫普通战斗房「剩余预算转化」：PopulateCombatRoom 因 30 只上限或余额买不起下一只而提前退出时，
    /// 把没用完的 budgetLeft 按预算价格转为本房已生成怪物的强化，不再整笔丢弃：
    /// 1. 副本同款装备强化/附魔补掷（MMT LootRoll.RollForTier 只升不降模式）；
    /// 2. 副本 Boss 同款 MMT 精英词缀（EliteAffixUtil.RollAffixes，非人形也可挂，迷宫图已屏蔽词缀掉落）；
    /// 3. 装了 Elite Raid Plus（3598139446）时走其压缩精英强化入口 EliteEnhancementService.Apply
    ///    （自带等级特化 hediff + 装备精炼/体型/再生等强化，且内部会按 ERP 用户种族/派系黑白名单自检）；
    /// 4. Isekai 怪物精英化（MobRankComponent.SetEliteOverride(true)，附精英命名与精英属性倍率）。
    /// 全部软反射调用 ERP，未安装 ERP 时自动跳过该项。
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

        public static void ResetFloorStats()
        {
            RoomsTouched = 0;
            TotalSpent = 0f;
            GearRolls = 0;
            AffixesAdded = 0;
            ErpEnhanced = 0;
            IsekaiElitified = 0;
        }

        public static string DescribeFloorStats()
        {
            if (RoomsTouched == 0)
                return null;
            return $"剩余预算转化：{RoomsTouched} 个房间投入 {TotalSpent:F0} 点 → 装备补掷 {GearRolls} 次、MMT词缀 {AffixesAdded} 条、"
                + $"ERP精英强化 {ErpEnhanced} 只、Isekai精英化 {IsekaiElitified} 只";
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

                    // 3) ERP 精英压缩强化（从能买得起的最高等级往下试；ERP 内部自检黑白名单/重复挂）
                    bool erpDone = false;
                    if (erpApplyMethod != null && cfg.leftoverUseErpEnhancement && !HasErpPowerup(p))
                    {
                        int maxL = Mathf.Clamp(cfg.leftoverMaxErpLevel, 1, 10);
                        for (int L = maxL; L >= 1; L--)
                        {
                            float price = ErpLevelCost(L, cp, cfg);
                            if (price > budgetLeft || price > myAllow)
                                continue;
                            if (TryApplyErp(p, L))
                            {
                                budgetLeft -= price;
                                invested[p] = mySpent + price;
                                ErpEnhanced++;
                                erpDone = true;
                            }
                            break; // 失败说明该个体被 ERP 自身规则拒绝，换其它强化手段
                        }
                    }
                    if (erpDone)
                        continue;

                    // 4) Isekai 怪物精英化（普通怪转精英；已是精英不重复收）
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

            List<string> parts = new List<string>();
            if (erpLevel > 0) parts.Add($"ERP压缩精英 L{erpLevel}");
            if (affixes > 0) parts.Add($"额外词缀 {affixes} 条");
            if (gearRounds > 0) parts.Add($"装备补掷 {gearRounds} 轮");
            if (rankUps > 0) parts.Add($"位阶提升 {rankUps} 段");
            string body = parts.Count > 0 ? string.Join("、", parts) : "无可买项";
            return $"消耗 {budgetLeft - left:F0} 点（{body}），余 {left:F0} 点未用";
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
                ThingWithComps w = p.equipment?.Primary;
                if (w != null && w.TryGetComp<CompWeaponEnhancement>() != null)
                {
                    LootRoll.RollForTier(w, tierIndex, true);
                    any = true;
                }
                List<Apparel> worn = p.apparel?.WornApparel;
                if (worn != null)
                {
                    for (int i = 0; i < worn.Count; i++)
                    {
                        if (worn[i] != null && worn[i].TryGetComp<CompApparelEnhancement>() != null)
                        {
                            LootRoll.RollForTier(worn[i], tierIndex, true);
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
