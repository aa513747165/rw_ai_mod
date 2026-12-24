using System;
using System.Collections.Generic;
using IsekaiDungeons;
using IsekaiLeveling.MobRanking;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// MMT 迷宫预算版掉落生成器（设计 docs/mmt-maze-loot-design.md §4）：
    /// 1. 基础包只调 1 次 DungeonLootGenerator.GenerateClearLoot，产出过科技门禁、被滤价值回补剩余预算；
    /// 2. 剩余预算依次补符文/圣物/跨 Mod 与 MMT 装备（按目标价配货 + 强化/附魔浓度压缩）/跨 Mod 与 MMT 材料；
    /// 3. 最终兜底走「魔核份额+堆数软上限 → 高值材料整堆主吸收 → 金银共享小额度零头 → 弹性强化装备收尾 → 安全残余魔核」，
    ///    总价值足额落地、不再铺上千堆白银与海量魔核；
    /// 4. 宝箱按原版概率表用 comp.PlaceBonusChest 发放，并登记迷宫箱 id 供开箱转盘科技门禁使用。
    /// </summary>
    public static class MazeBudgetLootGen
    {
        private const float FillerCutoff = 60f;
        private const int MaxSafetyIterations = 20000;

        private static readonly string[] CoreDefs =
        {
            "Isekai_HugeManaCore", "Isekai_BigManaCore", "Isekai_ManaCore", "Isekai_SmallManaCore"
        };

        private static List<ThingDef>[] runeBuckets;

        /// <summary>发放一层清层的预算版散装堆与转盘宝箱（调用方需保证已拦截原 Mod 默认清层战利品）。
        /// budgetOverride 非空时按指定剩余预算配散装（BOSS 层扣除巢穴包市价后的余额；为 0 时只放原版宝箱不配散装）。</summary>
        public static void SpawnClearLootAndChests(Map map, int layer, DungeonMapComponent comp, float? budgetOverride = null)
        {
            if (map == null || (!budgetOverride.HasValue && !MazeTier.GrantsClearLoot(layer)))
                return;

            MobRankTier rank = comp != null
                ? comp.Rank
                : (MobRankTier)Mathf.Clamp(Mathf.FloorToInt(MazeTier.RankIndexForLayer(layer, MazeTier.SnapshotEdlTierForLoot())), 0, 9);
            DungeonKindDef kind = comp?.Kind ?? MazeTier.ResolveKindForFloor(layer);
            float budget = budgetOverride ?? MazeTier.ClearLootBudget(map, layer, kind);
            IntVec3 center = comp != null && comp.RewardCell.IsValid ? comp.RewardCell : TowerFloors.ArrivalCell(map);

            if (budget > 0f)
            {
                Log.Message(budgetOverride.HasValue
                    ? $"[MMT] 迷宫第 {layer} 层扣除巢穴包后的剩余散装预算 {budget:F0} 银开始配货"
                    : $"[MMT] 迷宫第 {layer} 层清层掉落：{MazeTier.DescribeClearLootBudget(map, layer, kind)}");
                List<Thing> loot = BuildClearLoot(map, rank, kind, budget);
                PlaceLootList(map, loot, center);
            }
            else
            {
                Log.Message($"[MMT] 迷宫第 {layer} 层 BOSS 巢穴包市价已覆盖本层清层预算，本层不再另发预算散装堆。");
            }

            if (comp != null)
                PlaceClearChests(map, comp, rank, Mathf.Max(0f, budget), center);
        }

        /// <summary>构造预算为 V 的清层物品列表（不放置到地图；所有自产物均过当前科技门禁）。</summary>
        public static List<Thing> BuildClearLoot(Map map, MobRankTier rank, DungeonKindDef kind, float budget)
        {
            List<Thing> loot = new List<Thing>();
            if (budget <= 0f)
                return loot;

            MMT_MazeTierDef cfg = MazeTier.Cfg;
            IsekaiDungeonsSettings settings = IsekaiDungeonsSettings.Current;
            if (kind == null)
                kind = MazeTier.ResolveKindForFloor(1);

            int layer = (map?.Parent as MultiFloorMapParent)?.floor ?? 1;
            MazeLootTechContext tech = MazeLootTechGate.BeginContext();
            MazeLootItemPool.PoolSnapshot pool = MazeLootItemPool.BuildSnapshot(tech, cfg.lootAllowCrossModItems);

            // 1. 原版基础包：只调 1 次，过科技门禁后被滤价值回到剩余预算
            float singleCap = Mathf.Max(1f, cfg.lootSingleRollTarget);
            float baseTarget = Mathf.Min(budget, singleCap);
            float denom = CurveValueAtRank(kind, rank);
            float scale = baseTarget / Mathf.Max(1f, denom);
            if (cfg.lootRespectOriginalLootMultiplier && map != null)
                scale *= DungeonTunables.LootMultiplierFor(map);

            List<Thing> basePack = DungeonLootGenerator.WithValueScale(scale,
                () => DungeonLootGenerator.GenerateClearLoot(rank, kind)) ?? new List<Thing>();
            float keptBaseValue = 0f;
            int removedFromBase = 0;
            for (int i = 0; i < basePack.Count; i++)
            {
                Thing t = basePack[i];
                if (t == null)
                    continue;
                if (!tech.IsAllowed(t.def))
                {
                    removedFromBase++;
                    continue;
                }
                loot.Add(t);
                keptBaseValue += ValueOf(t);
            }

            float remaining = Mathf.Max(0f, budget - keptBaseValue);
            if (removedFromBase > 0)
                Log.Message($"[MMT] 迷宫第 {layer} 层清层基础包按科技门禁剔除 {removedFromBase} 件超科技物品，其价值已回补预算重新配货。");

            // 2. 额外符文添头（只抽科技合规符文，按市价从预算扣除）
            float extraValue = Mathf.Max(0f, budget - baseTarget);
            if (cfg.lootBonusRunePerExtraValue > 0f && extraValue > 0f && remaining > FillerCutoff)
            {
                EnsureRuneCache();
                List<ThingDef>[] allowedRunes = new List<ThingDef>[5];
                for (int r = 0; r < 5; r++)
                {
                    allowedRunes[r] = new List<ThingDef>();
                    List<ThingDef> bucket = runeBuckets[r];
                    if (bucket != null)
                        for (int i = 0; i < bucket.Count; i++)
                            if (tech.IsAllowed(bucket[i]))
                                allowedRunes[r].Add(bucket[i]);
                }

                int runeCount = Mathf.FloorToInt(extraValue / cfg.lootBonusRunePerExtraValue);
                if (cfg.lootMaxRunesPerClear > 0)
                    runeCount = Mathf.Min(runeCount, cfg.lootMaxRunesPerClear);
                runeCount = Mathf.Clamp(runeCount, 0, MaxSafetyIterations);
                int maxRuneRank = RuneMaxRankFor(rank);
                for (int i = 0; i < runeCount && remaining > FillerCutoff; i++)
                {
                    List<ThingDef> pickPool = allowedRunes[0];
                    int bestBucketIdx = -1;
                    for (int tryIdx = 0; tryIdx < 12; tryIdx++)
                    {
                        int rIdx = Rand.RangeInclusive(1, maxRuneRank) - 1;
                        if (allowedRunes[rIdx].Count > 0)
                        {
                            bestBucketIdx = rIdx;
                            break;
                        }
                    }
                    if (bestBucketIdx < 0)
                    {
                        for (int rIdx = maxRuneRank - 1; rIdx >= 0; rIdx--)
                            if (allowedRunes[rIdx].Count > 0) { bestBucketIdx = rIdx; break; }
                    }
                    if (bestBucketIdx < 0)
                        break;
                    pickPool = allowedRunes[bestBucketIdx];
                    Thing rune = ThingMaker.MakeThing(pickPool[Rand.Range(0, pickPool.Count)]);
                    rune.stackCount = 1;
                    loot.Add(rune);
                    remaining = Mathf.Max(0f, remaining - ValueOf(rune));
                }
            }

            // 3. 圣物份额（TryPick 按份额预算抽，used 去重；被科技门禁拒的不落地也不扣预算）
            float relicShare = Mathf.Clamp01(settings.relicShare);
            if (relicShare > 0f && remaining > FillerCutoff)
            {
                float relicBudget = remaining * relicShare;
                float spentRelic = 0f;
                int maxDraws = cfg.lootMaxExtraRelicDraws > 0
                    ? Mathf.Min(cfg.lootMaxExtraRelicDraws, MaxSafetyIterations)
                    : 512;
                HashSet<string> used = new HashSet<string>();
                for (int i = 0; i < maxDraws && spentRelic < relicBudget && remaining > FillerCutoff; i++)
                {
                    DungeonRelicTables.RelicEntry entry = DungeonRelicTables.TryPick(relicBudget, used);
                    if (entry == null)
                        break;
                    used.Add(entry.defName);
                    Thing thing = DungeonRelicTables.Make(entry, rank);
                    if (thing == null || !tech.IsAllowed(thing.def))
                        continue;
                    loot.Add(thing);
                    float cost = ValueOf(thing);
                    spentRelic += cost;
                    remaining = Mathf.Max(0f, remaining - cost);
                }
            }

            int chestTier = DungeonMapComponent.ChestTierFor(rank);
            int rollTier = Mathf.Clamp(Mathf.FloorToInt(MazeTier.RankIndexForLayer(layer, MazeTier.SnapshotEdlTierForLoot())), 0, 8);

            // 4. 装备份额：跨 Mod/MMT/转盘装备混抽 + 目标单价贴合 + 强化/附魔浓度压缩，严格不超剩余总预算
            float gearShare = Mathf.Clamp01(settings.gearShare);
            if (gearShare > 0f && remaining > FillerCutoff)
            {
                float gearBudget = remaining * gearShare;
                float gearRemaining = Mathf.Min(gearBudget, remaining);
                int maxPieces = cfg.lootMaxExtraGearPieces > 0 ? cfg.lootMaxExtraGearPieces : 500;
                int minPieces = Mathf.Min(2, maxPieces);
                int desiredPieces = Mathf.Clamp(Mathf.CeilToInt(gearBudget / Mathf.Max(100f, cfg.lootRefGearUnitBudget)), minPieces, maxPieces);
                int gearBought = 0;
                for (int i = 0; i < desiredPieces && gearRemaining > FillerCutoff && remaining > FillerCutoff; i++)
                {
                    float target = gearRemaining / Mathf.Max(1, desiredPieces - i);
                    Thing best = null;
                    float bestCost = 0f;
                    float bestScore = float.MaxValue;
                    for (int s = 0; s < 8; s++)
                    {
                        Thing cand = RollGearCandidate(chestTier, rank, tech, pool, rollTier, target, !cfg.lootAllowCrossModItems || Rand.Chance(0.4f));
                        if (cand == null || !tech.IsAllowed(cand.def))
                            continue;
                        float cost = ValueOf(cand);
                        if (cost <= 0f)
                            continue;
                        float score = Mathf.Abs(cost - target) + (cost > gearRemaining ? 1e9f + cost : 0f);
                        if (score < bestScore)
                        {
                            bestScore = score;
                            best = cand;
                            bestCost = cost;
                        }
                    }

                    if (best == null || (bestCost > remaining || (bestCost > gearRemaining * 1.05f && gearBought > 0)))
                    {
                        best = null;
                        for (int s = 0; s < 32; s++)
                        {
                            Thing cand = RollGearCandidate(chestTier, rank, tech, pool, rollTier, target, !cfg.lootAllowCrossModItems || Rand.Chance(0.4f));
                            if (cand == null || !tech.IsAllowed(cand.def))
                                continue;
                            float cost = ValueOf(cand);
                            if (cost <= 0f || cost > gearRemaining * 1.05f || cost > remaining)
                                continue;
                            best = cand;
                            bestCost = cost;
                            break;
                        }
                    }

                    if (best == null || bestCost > remaining)
                        break;

                    loot.Add(best);
                    gearRemaining = Mathf.Max(0f, gearRemaining - bestCost);
                    remaining = Mathf.Max(0f, remaining - bestCost);
                    gearBought++;
                }
            }

            // 5. 跨 Mod/MMT 材料配货（标准整堆、堆数软阀；触顶余量自动流入高值材料兜底）
            float matBudget = remaining * Mathf.Clamp01(cfg.lootMaterialBudgetShare);
            float matRemaining = Mathf.Min(matBudget, remaining);
            if (matRemaining > FillerCutoff && pool.materials.Count > 0)
            {
                int softStacks = cfg.lootMaxExtraMaterialStacks > 0 ? cfg.lootMaxExtraMaterialStacks : 2000;
                int minStacks = Mathf.Min(8, softStacks);
                int targetStacks = Mathf.Clamp(Mathf.CeilToInt(matBudget / Mathf.Max(100f, cfg.lootRefMaterialStackValue)), minStacks, softStacks);
                int boughtStacks = 0;
                int guard = 0;
                while (boughtStacks < targetStacks && matRemaining > FillerCutoff && guard++ < MaxSafetyIterations)
                {
                    float targetStackVal = matRemaining / Mathf.Max(1, targetStacks - boughtStacks);
                    ThingDef chosen = null;
                    float bestDiff = float.MaxValue;
                    for (int s = 0; s < 8; s++)
                    {
                        ThingDef d = pool.materials[Rand.Range(0, pool.materials.Count)];
                        if (d == null || !tech.IsAllowed(d))
                            continue;
                        float stackVal = Mathf.Max(0.01f, d.BaseMarketValue * d.stackLimit);
                        float diff = Mathf.Abs(stackVal - targetStackVal);
                        if (diff < bestDiff)
                        {
                            bestDiff = diff;
                            chosen = d;
                        }
                    }
                    if (chosen == null)
                        break;

                    float unitPrice = Mathf.Max(0.01f, chosen.BaseMarketValue);
                    int limit = Mathf.Max(1, chosen.stackLimit);
                    int stacksThisRound = Mathf.Max(1, Mathf.FloorToInt(targetStackVal / (unitPrice * limit)));
                    int maxStacksLeft = targetStacks - boughtStacks;
                    int maxUnitsForBudget = Mathf.FloorToInt(matRemaining / unitPrice);
                    int units = Mathf.Min(stacksThisRound * limit, Mathf.Min(maxStacksLeft * limit, maxUnitsForBudget));
                    if (units < 1)
                        break;
                    int added = AddStacks(loot, chosen, units);
                    float spent = units * unitPrice;
                    boughtStacks += Mathf.Max(1, added);
                    matRemaining = Mathf.Max(0f, matRemaining - spent);
                    remaining = Mathf.Max(0f, remaining - spent);
                }
            }

            // 6. 最终兜底（魔核份额+软堆数 → 高值材料主吸收 → 金银共享零头 → 弹性装备收尾）
            if (remaining > FillerCutoff)
                AddFillerValue(loot, remaining, cfg.lootFillerCoreFraction, cfg.lootMaxLooseStackValue, tech, pool);

            return loot;
        }

        /// <summary>被科技门禁过滤掉的 BOSS 巢穴包价值回补：用合规强化装备与高值材料配货到等价价值并落地。</summary>
        public static void SpawnFilteredCompensation(Map map, float value, IntVec3 center)
        {
            if (map == null || value <= FillerCutoff)
                return;
            MazeLootTechContext tech = MazeLootTechGate.BeginContext();
            MazeLootItemPool.PoolSnapshot pool = MazeLootItemPool.BuildSnapshot(tech, true);
            List<Thing> loot = new List<Thing>();
            AddConcentratedGearLoop(loot, ref value, tech, pool, Mathf.Clamp(Mathf.CeilToInt(value / 50000f), 2, 60), 8);
            if (value > FillerCutoff)
                AddFillerValue(loot, value, 0f, MazeTier.Cfg.lootMaxLooseStackValue, tech, pool);
            PlaceLootList(map, loot, center);
        }

        private static Thing RollGearCandidate(int chestTier, MobRankTier rank, MazeLootTechContext tech,
            MazeLootItemPool.PoolSnapshot pool, int rollTier, float target, bool useTreasure)
        {
            ThingWithComps gear = null;
            if (useTreasure || pool.gear.Count == 0)
            {
                TreasurePool.Entry entry = TreasurePool.RollEntry(chestTier);
                if (entry.def == null || !tech.IsAllowed(entry.def))
                    return null;
                Thing t = TreasurePool.MakePrize(entry, chestTier);
                gear = t as ThingWithComps;
            }
            else
            {
                MazeLootItemPool.GearCandidate cand = pool.gear[Rand.Range(0, pool.gear.Count)];
                gear = MazeLootItemPool.MakeGear(cand, tech, MazeLootItemPool.QualityForLayerRank(rank));
            }
            if (gear == null || !tech.IsAllowed(gear.def))
                return null;

            LootRoll.RollPlayerReward(gear, RewardBandForTier(rollTier));
            ApplyGearConcentration(gear, target, rollTier);
            return gear;
        }

        /// <summary>迷宫宝箱 rollTier（EDL 位阶 0~8）→ 玩家奖励 Band 1~5。</summary>
        private static int RewardBandForTier(int rollTier)
        {
            if (rollTier <= 1) return 1;
            if (rollTier <= 3) return 2;
            if (rollTier <= 5) return 3;
            return rollTier == 6 ? 4 : 5;
        }

        private static void ApplyGearConcentration(ThingWithComps gear, float targetValue, int rollTier)
        {
            if (gear == null || targetValue <= 0f || !MMTSettings.PlayerLootRollEnabled)
                return;
            float richThreshold = targetValue * 0.5f;
            if (ValueOf(gear) < richThreshold)
                gear.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Legendary, ArtGenerationContext.Colony);

            for (int i = 0; i < 24 && ValueOf(gear) < targetValue; i++)
            {
                float before = ValueOf(gear);
                bool raised = TryRaiseGearLevel(gear, 1);
                if (!raised)
                {
                    LootRoll.FillEmptySlotsPlayer(gear, RewardBandForTier(Mathf.Max(rollTier, 6)));
                    if (ValueOf(gear) <= before * 1.02f)
                        break;
                }
                else if (ValueOf(gear) < targetValue)
                {
                    LootRoll.FillEmptySlotsPlayer(gear, RewardBandForTier(rollTier));
                }
            }
        }

        private static bool TryRaiseGearLevel(ThingWithComps gear, int step)
        {
            CompWeaponEnhancement wc = gear.TryGetComp<CompWeaponEnhancement>();
            if (wc != null)
            {
                int old = wc.Level;
                wc.SetLevelForLoot(old + Mathf.Max(1, step));
                return wc.Level > old;
            }
            CompApparelEnhancement ac = gear.TryGetComp<CompApparelEnhancement>();
            if (ac != null)
            {
                int old = ac.Level;
                ac.SetLevelForLoot(old + Mathf.Max(1, step));
                return ac.Level > old;
            }
            return false;
        }

        private static void AddConcentratedGearLoop(List<Thing> loot, ref float remaining, MazeLootTechContext tech,
            MazeLootItemPool.PoolSnapshot pool, int maxPieces, int rollTier)
        {
            int guard = 0;
            int failStreak = 0;
            int bought = 0;
            while (remaining > FillerCutoff && bought < maxPieces && guard++ < MaxSafetyIterations)
            {
                float target = Mathf.Min(remaining, Mathf.Max(500f, remaining / Mathf.Max(1, Mathf.Min(4, maxPieces - bought))));
                Thing best = null;
                float bestCost = 0f;
                for (int s = 0; s < 8; s++)
                {
                    Thing cand = RollGearCandidate(4, (MobRankTier)Mathf.Min(8, rollTier), tech, pool, rollTier, target, pool.gear.Count == 0 || Rand.Chance(0.3f));
                    if (cand == null || !tech.IsAllowed(cand.def))
                        continue;
                    float cost = ValueOf(cand);
                    if (cost <= 0f || cost > remaining)
                        continue;
                    best = cand;
                    bestCost = cost;
                    if (cost >= target * 0.8f)
                        break;
                }
                if (best == null)
                {
                    if (++failStreak >= 16)
                        break;
                    continue;
                }
                failStreak = 0;
                loot.Add(best);
                remaining = Mathf.Max(0f, remaining - bestCost);
                bought++;
            }
        }

        /// <summary>按原版概率表放置保底箱 + 额外箱，并登记新落地宝箱 id 供科技门禁开箱使用。</summary>
        public static void PlaceClearChests(Map map, DungeonMapComponent comp, MobRankTier rank, float budget, IntVec3 cell)
        {
            if (comp == null || map == null)
                return;
            if (!cell.IsValid || !cell.InBounds(map))
                cell = comp.RewardCell.IsValid ? comp.RewardCell : map.Center;

            IsekaiDungeonsSettings settings = IsekaiDungeonsSettings.Current;
            int tier = DungeonMapComponent.ChestTierFor(rank);
            int rounds = 1;
            MMT_MazeTierDef cfg = MazeTier.Cfg;
            if (cfg.lootExtraChestRollsPerValue > 0f && budget > 0f)
                rounds += Mathf.Clamp(Mathf.FloorToInt(budget / cfg.lootExtraChestRollsPerValue), 0, 1000);

            comp.PlaceBonusChest(tier, cell);
            RegisterPlacedChestIds(map, cell);
            float[] extras = ExtraChestChancesFor(settings, tier);
            if (extras == null)
                return;
            for (int r = 0; r < rounds; r++)
            {
                for (int i = 0; i < extras.Length; i++)
                {
                    if (Rand.Value < Mathf.Clamp01(extras[i] * settings.extraChestChanceMultiplier))
                        comp.PlaceBonusChest(Mathf.Max(1, tier - (i + 1)), cell);
                }
            }
            RegisterPlacedChestIds(map, cell);
        }

        /// <summary>在落点周围 6 格内找出新落地的迷宫宝箱并写入持久化 id 列表（只扫单格列表，开销极小）。</summary>
        public static void RegisterPlacedChestIds(Map map, IntVec3 center)
        {
            GameComponent_MazeProgress gc = GameComponent_MazeProgress.Current;
            if (map == null || gc == null || !center.IsValid || map.thingGrid == null)
                return;
            int minX = Mathf.Max(0, center.x - 6);
            int maxX = Mathf.Min(map.Size.x - 1, center.x + 6);
            int minZ = Mathf.Max(0, center.z - 6);
            int maxZ = Mathf.Min(map.Size.z - 1, center.z + 6);
            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    List<Thing> list = map.thingGrid.ThingsListAt(new IntVec3(x, 0, z));
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (list[i] is TreasureChest chest)
                            gc.RegisterMazeChestId(chest.thingIDNumber);
                    }
                }
            }
        }

        /// <summary>藏宝房地面小堆（allowTreasureRoomLoot=true 时调用）：预算同样过科技门禁并走新兜底。</summary>
        public static void SpawnTreasureRoomLoot(Map map, DungeonRoom room, MobRankTier rank, DungeonKindDef def)
        {
            if (map == null || room == null)
                return;
            int layer = (map.Parent as MultiFloorMapParent)?.floor ?? 1;
            float budget = MazeTier.ClearLootBaseValue(map, layer, def)
                * DungeonTunables.TreasureLootFraction
                * Mathf.Max(0.1f, room.lootScale);
            if (budget <= 0f)
                return;

            MMT_MazeTierDef cfg = MazeTier.Cfg;
            MazeLootTechContext tech = MazeLootTechGate.BeginContext();
            float origTreasure = CurveValueAtRank(def, rank) * DungeonTunables.TreasureLootFraction;
            float baseRollBudget = Mathf.Min(budget, Mathf.Max(1000f, cfg.lootSingleRollTarget * 0.25f));
            float scale = baseRollBudget / Mathf.Max(1f, origTreasure);
            List<Thing> raw = DungeonLootGenerator.WithValueScale(scale,
                () => DungeonLootGenerator.GenerateTreasureLoot(rank, def)) ?? new List<Thing>();

            List<Thing> loot = new List<Thing>();
            float spentBase = 0f;
            for (int i = 0; i < raw.Count; i++)
            {
                Thing t = raw[i];
                if (t == null || !tech.IsAllowed(t.def))
                    continue;
                loot.Add(t);
                spentBase += ValueOf(t);
            }
            float remaining = Mathf.Max(0f, budget - spentBase);
            if (remaining > FillerCutoff)
                AddFillerValue(loot, remaining, cfg.lootFillerCoreFraction, cfg.lootMaxLooseStackValue);

            IntVec3 center = room.rect.CenterCell;
            for (int i = 0; i < loot.Count; i++)
            {
                Thing thing = loot[i];
                if (thing == null)
                    continue;
                IntVec3 cell = center;
                for (int tries = 0; tries < 20; tries++)
                {
                    IntVec3 candidate = new IntVec3(
                        Rand.RangeInclusive(room.rect.minX, room.rect.maxX),
                        0,
                        Rand.RangeInclusive(room.rect.minZ, room.rect.maxZ));
                    if (candidate.Standable(map) && !candidate.Fogged(map))
                    {
                        cell = candidate;
                        break;
                    }
                }
                if (!GenPlace.TryPlaceThing(thing, cell, map, ThingPlaceMode.Near))
                    GenPlace.TryPlaceThing(thing, center, map, ThingPlaceMode.Near);
            }
        }

        // ==================== 内部配货与堆叠工具 ====================

        private static float[] ExtraChestChancesFor(IsekaiDungeonsSettings s, int tier)
        {
            switch (tier)
            {
                case 1: return s.extraChestChancesBronze;
                case 2: return s.extraChestChancesSilver;
                case 3: return s.extraChestChancesGold;
                default: return s.extraChestChancesJade;
            }
        }

        private static float CurveValueAtRank(DungeonKindDef kind, MobRankTier rank)
        {
            if (kind?.lootValueByRank != null)
                return Mathf.Max(1f, kind.lootValueByRank.Evaluate(Mathf.Clamp((int)rank, 0, 9)));
            return 270f * Mathf.Pow(2f, Mathf.Clamp((int)rank, 0, 9));
        }

        private static float ValueOf(Thing t)
        {
            return t != null ? t.MarketValue * Mathf.Max(1, t.stackCount) : 0f;
        }

        private static int AddFillerValue(List<Thing> loot, float value, float coreFraction, float looseStackCap)
        {
            MazeLootTechContext tech = MazeLootTechGate.BeginContext();
            MazeLootItemPool.PoolSnapshot pool = MazeLootItemPool.BuildSnapshot(tech, MazeTier.Cfg.lootAllowCrossModItems);
            return AddFillerValue(loot, value, coreFraction, looseStackCap, tech, pool);
        }

        /// <summary>兜底主流程：返回剩余未落地价值（正常为 0；仅极端安全迭代耗尽时可能非零，此时已尽量压魔核/白银）。</summary>
        private static int AddFillerValue(List<Thing> loot, float value, float coreFraction, float looseStackCap,
            MazeLootTechContext tech, MazeLootItemPool.PoolSnapshot pool)
        {
            MMT_MazeTierDef cfg = MazeTier.Cfg;
            float remaining = Mathf.Max(0f, value);
            if (remaining <= FillerCutoff)
                return 0;

            // 1) 魔核份额 + 地面堆数软上限（控制魔核 MMT 历练经验与魔核堆数）
            float coreBudget = remaining * Mathf.Clamp01(coreFraction);
            if (coreBudget > FillerCutoff)
            {
                int maxCoreStacks = cfg.lootMaxCoreStacks > 0 ? cfg.lootMaxCoreStacks : int.MaxValue;
                float coreSpent = BuyCores(loot, coreBudget, maxCoreStacks);
                remaining = Mathf.Max(0f, remaining - coreSpent);
            }

            // 2) 高值材料主吸收（整标准堆，软目标 150 堆、硬保护 400 堆；堆数足够承接巨额预算而不铺散银）
            List<ThingDef> highMats = pool.highValueMaterials.Count > 0 ? pool.highValueMaterials : pool.materials;
            if (highMats.Count > 0 && remaining > FillerCutoff)
            {
                int hardStacks = cfg.lootFillerHardMaxStacks > 0 ? cfg.lootFillerHardMaxStacks : 2000;
                int softStacks = cfg.lootMaxFillerMaterialStacks > 0
                    ? Mathf.Min(cfg.lootMaxFillerMaterialStacks, hardStacks)
                    : hardStacks;
                int boughtStacks = 0;
                int guard = 0;
                while (remaining > FillerCutoff && boughtStacks < hardStacks && guard++ < MaxSafetyIterations)
                {
                    int targetTotal = boughtStacks < softStacks ? softStacks : hardStacks;
                    int slotsLeft = Mathf.Max(1, targetTotal - boughtStacks);
                    float targetVal = remaining / slotsLeft;

                    ThingDef chosen = null;
                    float bestDiff = float.MaxValue;
                    for (int s = 0; s < 8; s++)
                    {
                        ThingDef d = highMats[Rand.Range(0, highMats.Count)];
                        if (d == null || !tech.IsAllowed(d))
                            continue;
                        float stackVal = Mathf.Max(0.01f, d.BaseMarketValue * Mathf.Max(1, d.stackLimit));
                        float diff = Mathf.Abs(stackVal - targetVal);
                        if (diff < bestDiff)
                        {
                            bestDiff = diff;
                            chosen = d;
                        }
                    }
                    if (chosen == null)
                        break;

                    float unitPrice = Mathf.Max(0.01f, chosen.BaseMarketValue);
                    int limit = Mathf.Max(1, chosen.stackLimit);
                    int stacksThisRound = Mathf.Max(1, Mathf.FloorToInt(targetVal / (unitPrice * limit)));
                    int maxUnitsBudget = Mathf.FloorToInt(remaining / unitPrice);
                    int units = Mathf.Min(stacksThisRound * limit, Mathf.Min(slotsLeft * limit, maxUnitsBudget));
                    if (units < 1)
                        break;
                    int added = AddStacks(loot, chosen, units);
                    float spent = units * unitPrice;
                    boughtStacks += Mathf.Max(1, added);
                    remaining = Mathf.Max(0f, remaining - spent);
                }
            }

            // 3) 金银只做零头找零（共享 looseStackCap 总额度）
            if (ThingDefOf.Gold != null && ThingDefOf.Gold.BaseMarketValue > 0f && remaining > FillerCutoff)
            {
                float allowedGold = looseStackCap > 0f ? Mathf.Min(remaining, looseStackCap * 0.5f) : remaining;
                float goldSpent = SpendInDef(loot, ThingDefOf.Gold, allowedGold);
                remaining -= goldSpent;
            }
            if (ThingDefOf.Silver != null && ThingDefOf.Silver.BaseMarketValue > 0f && remaining > FillerCutoff)
            {
                float allowedSilver = looseStackCap > 0f ? Mathf.Min(remaining, looseStackCap * 0.5f) : remaining;
                float silverSpent = SpendInDef(loot, ThingDefOf.Silver, allowedSilver);
                remaining -= silverSpent;
            }

            // 4) 极端巨额预算在材料硬堆数买满后仍未花完：弹性浓缩强化装备收尾（严格不超剩余预算）
            if (remaining > FillerCutoff)
            {
                int extraMax = Mathf.Clamp(Mathf.CeilToInt(remaining / 50000f), 8, 2000);
                AddConcentratedGearLoop(loot, ref remaining, tech, pool, extraMax, 8);
            }

            // 5) 最后保险（正常不触发）：仍有大额剩余时压高面额魔核、零头压白银，价值 1 分不丢
            if (remaining > FillerCutoff)
            {
                float coreSpent = BuyCores(loot, remaining, int.MaxValue);
                remaining -= coreSpent;
                if (remaining > FillerCutoff)
                    SpendInDef(loot, ThingDefOf.Silver, remaining);
            }
            return 0;
        }

        private static float BuyCores(List<Thing> loot, float budget, int maxStacks)
        {
            float coreLeft = Mathf.Max(0f, budget);
            float spent = 0f;
            int stacksUsed = 0;
            for (int i = 0; i < CoreDefs.Length; i++)
            {
                if (coreLeft < FillerCutoff || stacksUsed >= maxStacks)
                    break;
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(CoreDefs[i]);
                if (def == null || def.BaseMarketValue <= 0f)
                    continue;
                int limit = Mathf.Max(1, def.stackLimit);
                float unitPrice = def.BaseMarketValue;
                int fullStacksWanted = Mathf.FloorToInt(coreLeft / (unitPrice * limit));
                int fullStacks = Mathf.Min(fullStacksWanted, maxStacks - stacksUsed);
                if (fullStacks > 0)
                {
                    int units = fullStacks * limit;
                    AddStacks(loot, def, units);
                    float s = units * unitPrice;
                    coreLeft -= s;
                    spent += s;
                    stacksUsed += fullStacks;
                }
                if (i == CoreDefs.Length - 1 && coreLeft > FillerCutoff && stacksUsed < maxStacks)
                {
                    int partialUnits = Mathf.Min(limit, Mathf.FloorToInt(coreLeft / unitPrice));
                    if (partialUnits > 0)
                    {
                        AddStacks(loot, def, partialUnits);
                        float s = partialUnits * unitPrice;
                        coreLeft -= s;
                        spent += s;
                    }
                }
            }
            return spent;
        }

        private static float SpendInDef(List<Thing> loot, ThingDef def, float maxValue)
        {
            if (def == null || def.BaseMarketValue <= 0f || maxValue <= 0f)
                return 0f;
            int totalCount = Mathf.FloorToInt(maxValue / def.BaseMarketValue);
            if (totalCount <= 0)
                return 0f;
            AddStacks(loot, def, totalCount);
            return totalCount * def.BaseMarketValue;
        }

        private static int AddStacks(List<Thing> loot, ThingDef def, int totalCount)
        {
            if (def == null || totalCount <= 0)
                return 0;
            int limit = Mathf.Max(1, def.stackLimit);
            int stacks = 0;
            while (totalCount > 0)
            {
                int n = Mathf.Min(limit, totalCount);
                Thing thing = ThingMaker.MakeThing(def);
                thing.stackCount = n;
                loot.Add(thing);
                totalCount -= n;
                stacks++;
            }
            return stacks;
        }

        private static int RuneMaxRankFor(MobRankTier rank)
        {
            switch (rank)
            {
                case MobRankTier.F:
                case MobRankTier.E: return 1;
                case MobRankTier.D:
                case MobRankTier.C: return 2;
                case MobRankTier.B:
                case MobRankTier.A: return 3;
                case MobRankTier.S:
                case MobRankTier.SS: return 4;
                default: return 5;
            }
        }

        private static void EnsureRuneCache()
        {
            if (runeBuckets != null)
                return;
            runeBuckets = new List<ThingDef>[5];
            for (int i = 0; i < 5; i++)
                runeBuckets[i] = new List<ThingDef>();

            List<ThingDef> all = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < all.Count; i++)
            {
                ThingDef d = all[i];
                if (d?.defName == null || !d.defName.StartsWith("Isekai_Rune_"))
                    continue;
                runeBuckets[RuneItemRank(d.defName) - 1].Add(d);
            }
        }

        private static int RuneItemRank(string defName)
        {
            if (defName.EndsWith("_V")) return 5;
            if (defName.EndsWith("_IV")) return 4;
            if (defName.EndsWith("_III")) return 3;
            if (defName.EndsWith("_II")) return 2;
            return 1;
        }

        private static void PlaceLootList(Map map, List<Thing> loot, IntVec3 center)
        {
            if (loot == null || map == null)
                return;
            if (!center.IsValid || !center.InBounds(map))
                center = TowerFloors.ArrivalCell(map);
            IntVec3 fallback = TowerFloors.ArrivalCell(map);
            for (int i = 0; i < loot.Count; i++)
            {
                Thing t = loot[i];
                if (t == null)
                    continue;
                if (GenPlace.TryPlaceThing(t, center, map, ThingPlaceMode.Near, out _))
                    continue;
                if (fallback.IsValid && GenPlace.TryPlaceThing(t, fallback, map, ThingPlaceMode.Near, out _))
                    continue;
                Log.Warning($"[MMT] 迷宫清层战利品附近格不足，改为直接落点放置：{t.LabelCap}");
                if (!GenPlace.TryPlaceThing(t, map.Center, map, ThingPlaceMode.Near, out _))
                    GenPlace.TryPlaceThing(t, center, map, ThingPlaceMode.Direct, out _);
            }
        }
    }
}
