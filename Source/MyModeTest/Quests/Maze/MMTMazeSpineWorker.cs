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
    /// 2. OnFloorCleared 统一发放预算版原版散装堆与原版转盘宝箱（预算 = 袭击点×EDL快照位阶×层数曲线，无上限足额落地），
    ///    普通层/BOSS 层是否发与系数由 lootScopeMode、normalFloorLootFactor、lootBossLayerFactor 控制；
    /// 3. BOSS 层（每 10 层）在上述原版式奖励之外叠加 MMT BOSS 副本（MMT_SitePart_BossLair）同款巢穴奖励包，
    ///    档位地板 III、随层数抬升至 IV/V，附魔模块加成走快照段位。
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

            // 预算版原版清层散装战利品 + 原版转盘宝箱（原 mod 默认堆/箱已被 WithholdsFloorLoot 扣掉）
            MazeBudgetLootGen.SpawnClearLootAndChests(map, ctx.floor, comp);

            if (!MazeTier.IsBossLayer(ctx.floor))
                return;

            // BOSS 层叠加 MMT 巢穴奖励包（保留原逻辑，落点优先 Boss 尸体/巢位附近）
            IntVec3 center = DropCenter(comp, map);

            SitePartDef lair = DefDatabase<SitePartDef>.GetNamedSilentFail(DungeonSiteGen.BossLairPartDefName);
            StockpileRewardExtension ext = lair?.GetModExtension<StockpileRewardExtension>();
            if (ext != null)
            {
                int tier = MazeTier.RewardTier(ctx.floor);
                int snapshotTier = GameComponent_MazeProgress.Current?.snapshotEdlTier ?? 0;
                MMT_MazeTierDef cfg = MazeTier.Cfg;
                int extraStep = cfg.bossLairExtraCopyStepLayers;
                int maxExtra = cfg.bossLairMaxExtraCopies > 0 ? cfg.bossLairMaxExtraCopies : 20;
                int copies = extraStep > 0 ? Mathf.Clamp(ctx.floor / extraStep, 0, maxExtra) : 0;
                float filteredValue = 0f;
                System.Func<ThingDef, bool> itemFilter = cfg.lootRespectTechLevel
                    ? d => MazeLootTechGate.IsAllowed(d)
                    : null;
                for (int c = 0; c <= copies; c++)
                {
                    DungeonRewardGen.SpawnTiered(map, ext, tier, cell =>
                    {
                        IntVec3 r;
                        return CellFinder.TryFindRandomSpawnCellForPawnNear(cell, map, out r, 6) ? r : IntVec3.Invalid;
                    }, center, Mathf.Max(0, snapshotTier), itemFilter, v => filteredValue += v);
                }
                if (filteredValue > 0.5f)
                    MazeBudgetLootGen.SpawnFilteredCompensation(map, filteredValue, center);
                Messages.Message($"迷宫第 {ctx.floor} 层 BOSS 已击败：巢穴战利品已投放（III~V 档，共 {1 + copies} 份）",
                    new LookTargets(center, map), MessageTypeDefOf.PositiveEvent, false);
            }
            else
            {
                Log.Warning("[MMT] 迷宫 BOSS 层未找到 MMT_SitePart_BossLair 奖励扩展，MMT 巢穴包跳过");
            }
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
