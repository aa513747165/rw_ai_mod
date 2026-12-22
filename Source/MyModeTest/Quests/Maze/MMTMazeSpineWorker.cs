using System.Collections.Generic;
using IsekaiDungeons;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// MMT 迷宫专属 spine（挂在 MMT_IsekaiMazePlan.spineWorkerClass）：
    /// 1. WithholdsFloorLoot 全层拦截原 mod 的清层战利品堆与清层宝箱（配合补丁拦宝箱房/魔核掉落）；
    /// 2. 普通层清层不发物品掉落，只按 MMT 公式发全队清层历练经验；
    /// 3. BOSS 层（每 10 层）清层时在层内投放 MMT BOSS 副本（MMT_SitePart_BossLair）同款奖励池，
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

            // 清层全队历练经验（MMT 公式：clearXpBase × 层级经验倍率，每名在场己方殖民者全额获得）
            List<Pawn> colonists = ctx.map.mapPawns.FreeColonistsSpawned;
            float xp = MazeTier.ClearXp(ctx.floor);
            for (int i = 0; i < colonists.Count; i++)
                CompPawnProgress.Get(colonists[i])?.AddXp(xp, showMote: true);

            if (!MazeTier.IsBossLayer(ctx.floor))
                return; // 普通层只奖励历练经验

            Map map = ctx.map;
            DungeonMapComponent comp = map.GetComponent<DungeonMapComponent>();
            IntVec3 center = DropCenter(comp, map);

            SitePartDef lair = DefDatabase<SitePartDef>.GetNamedSilentFail(DungeonSiteGen.BossLairPartDefName);
            StockpileRewardExtension ext = lair?.GetModExtension<StockpileRewardExtension>();
            if (ext != null)
            {
                int tier = MazeTier.RewardTier(ctx.floor);
                int snapshotTier = GameComponent_MazeProgress.Current?.snapshotEdlTier ?? 0;
                DungeonRewardGen.SpawnTiered(map, ext, tier, c =>
                {
                    IntVec3 r;
                    return CellFinder.TryFindRandomSpawnCellForPawnNear(c, map, out r, 6) ? r : IntVec3.Invalid;
                }, center, Mathf.Max(0, snapshotTier));
                Messages.Message("迷宫第 " + ctx.floor + " 层 BOSS 已击败：巢穴战利品已投放（III~V 档）",
                    new LookTargets(center, map), MessageTypeDefOf.PositiveEvent, false);
            }
            else
            {
                Log.Warning("[MMT] 迷宫 BOSS 层未找到 MMT_SitePart_BossLair 奖励扩展，层掉落跳过");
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
