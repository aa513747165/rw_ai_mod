using System.Collections.Generic;
using IsekaiDungeons;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// MMT 迷宫专属 spine（挂在 MMT_IsekaiMazePlan.spineWorkerClass，设计 docs/mmt-maze-loot-design.md）：
    /// 1. WithholdsFloorLoot 全层拦截原 mod 默认清层战利品堆与默认清层宝箱（避免与预算版重复发）；
    /// 2. BOSS 层（每 10 层）投放 MMT BOSS 副本（MMT_SitePart_BossLair）同款巢穴奖励包，档位地板 III、随层数抬升至 IV/V；
    ///    默认 bossLairCountsInLootBudget=true：巢穴包实际落地市价计入本层清层总预算 V(N)，扣除巢穴包后的剩余预算再配散装战利品，
    ///    科技门禁滤掉的巢穴包条目不再预算外回补（其价值自动留在剩余预算内重配合规实物）；
    /// 3. OnFloorCleared 统一发放预算版原版转盘宝箱，散装预算足额配货（无上限曲线）。
    /// OnFloorCleared 由 DungeonMapComponent.HandleCleared 单次锁存触发，不会重复发奖；
    /// 已通层重访由原 mod suppressPopulation 机制保持空层，不会重刷 Boss 或重刷奖励。
    /// </summary>
    public class MMTMazeSpineWorker : MultiFloorSpineWorker
    {
        public override bool WithholdsFloorLoot(MultiFloorContext ctx)
        {
            return ctx != null && MMTMazeBridge.IsMazePlan(ctx.def);
        }

        public override void OnFloorCleared(MultiFloorContext ctx)
        {
            if (ctx?.map == null || !MMTMazeBridge.IsMazePlan(ctx.def))
                return;

            // 清层全队历练经验（MMT 公式：EDL 基础经验 × (1 + N×0.1)，每名在场己方殖民者全额获得）
            List<Pawn> colonists = ctx.map.mapPawns.FreeColonistsSpawned;
            float xp = MazeTier.ClearXp(ctx.floor);
            for (int i = 0; i < colonists.Count; i++)
                CompPawnProgress.Get(colonists[i])?.AddXp(xp, showMote: true);

            Map map = ctx.map;
            DungeonMapComponent comp = map.GetComponent<DungeonMapComponent>();

            if (!MazeTier.IsBossLayer(ctx.floor))
            {
                // 普通层：预算版原版清层散装战利品 + 原版转盘宝箱（原 mod 默认堆/箱已被 WithholdsFloorLoot 扣掉）
                MazeBudgetLootGen.SpawnClearLootAndChests(map, ctx.floor, comp);
                CollectibleLoot.SpawnMazeFloorBonus(map, ctx.floor, DropCenter(comp, map), false);
                return;
            }

            // BOSS 层：先投 MMT 巢穴奖励包并统计实际落地市价，再从本层总预算扣除（落点优先 Boss 尸体/巢位附近）
            IntVec3 center = DropCenter(comp, map);
            MMT_MazeTierDef cfg = MazeTier.Cfg;
            SitePartDef lair = DefDatabase<SitePartDef>.GetNamedSilentFail(DungeonSiteGen.BossLairPartDefName);
            StockpileRewardExtension ext = lair?.GetModExtension<StockpileRewardExtension>();
            if (ext == null)
            {
                Log.Warning("[MMT] 迷宫 BOSS 层未找到 MMT_SitePart_BossLair 奖励扩展，MMT 巢穴包跳过，仅发预算清层奖励");
                MazeBudgetLootGen.SpawnClearLootAndChests(map, ctx.floor, comp);
                return;
            }

            int tier = MazeTier.RewardTier(ctx.floor);
            int snapshotTier = GameComponent_MazeProgress.Current?.snapshotEdlTier ?? 0;
            int extraStep = cfg.bossLairExtraCopyStepLayers;
            int maxExtra = cfg.bossLairMaxExtraCopies > 0 ? cfg.bossLairMaxExtraCopies : 20;
            int copies = extraStep > 0 ? Mathf.Clamp(ctx.floor / extraStep, 0, maxExtra) : 0;
            float filteredValue = 0f;
            float lairValue = 0f;
            System.Func<ThingDef, bool> itemFilter = cfg.lootRespectTechLevel
                ? d => MazeLootTechGate.IsAllowed(d)
                : null;
            for (int c = 0; c <= copies; c++)
            {
                lairValue += DungeonRewardGen.SpawnTiered(map, ext, tier, cell =>
                {
                    IntVec3 r;
                    return CellFinder.TryFindRandomSpawnCellForPawnNear(cell, map, out r, 6) ? r : IntVec3.Invalid;
                }, center, Mathf.Max(0, snapshotTier), itemFilter, v => filteredValue += v);
            }

            if (cfg.bossLairCountsInLootBudget)
            {
                DungeonKindDef kind = comp?.Kind ?? MazeTier.ResolveKindForFloor(ctx.floor);
                float totalBudget = MazeTier.ClearLootBudget(map, ctx.floor, kind);
                float remainingBudget = Mathf.Max(0f, totalBudget - lairValue);
                MazeBudgetLootGen.SpawnClearLootAndChests(map, ctx.floor, comp, remainingBudget);
                Messages.Message($"迷宫第 {ctx.floor} 层 BOSS 已击败：巢穴战利品已投放（III~V 档，共 {1 + copies} 份，市价约 {lairValue:F0} 银，计入本层总预算 {totalBudget:F0} 银，剩余散装预算 {remainingBudget:F0} 银）",
                    new LookTargets(center, map), MessageTypeDefOf.PositiveEvent, false);
                Log.Message($"[MMT] 迷宫第 {ctx.floor} 层 BOSS 预算结算：总预算 {totalBudget:F0} - 巢穴包落地市价 {lairValue:F0}（另科技过滤 {filteredValue:F0} 已留在余额）= 散装预算 {remainingBudget:F0}");
            }
            else
            {
                if (filteredValue > 0.5f)
                    MazeBudgetLootGen.SpawnFilteredCompensation(map, filteredValue, center);
                MazeBudgetLootGen.SpawnClearLootAndChests(map, ctx.floor, comp);
                Messages.Message($"迷宫第 {ctx.floor} 层 BOSS 已击败：巢穴战利品已额外投放（III~V 档，共 {1 + copies} 份）",
                    new LookTargets(center, map), MessageTypeDefOf.PositiveEvent, false);
            }

            CollectibleLoot.SpawnMazeFloorBonus(map, ctx.floor, center, true);
        }

        private static IntVec3 DropCenter(DungeonMapComponent comp, Map map)
        {
            Pawn boss = comp?.boss;
            if (boss != null)
            {
                if (boss.Corpse != null && boss.Corpse.MapHeld == map && boss.Corpse.PositionHeld.IsValid)
                    return boss.Corpse.PositionHeld;
                if (boss.PositionHeld.IsValid && boss.MapHeld == map)
                    return boss.PositionHeld;
            }
            return TowerFloors.ArrivalCell(map);
        }
    }
}
