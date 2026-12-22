using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MyModeTest
{
    public class CompProperties_MazePortalDown : CompProperties
    {
        public CompProperties_MazePortalDown()
        {
            compClass = typeof(CompMazePortalDown);
        }
    }

    /// <summary>
    /// 下行传送门（mmt-maze-design.md §6.2）：清层判定通过后由 MapComponent_MazeClearWatch
    /// 在出口区生成，天然防跳层。gizmo「深入下一层」把图内**全部存活己方人员**（含倒地）
    /// 迁移到新层地图（避免旧图留人导致同站点双图冲突），旧图随后由自检回收。
    /// </summary>
    public class CompMazePortalDown : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;
            GameComponent_MazeProgress gc = GameComponent_MazeProgress.Current;
            MMT_MazeSite site = parent.Map?.Parent as MMT_MazeSite;

            Command_Action descend = new Command_Action();
            descend.defaultLabel = "深入下一层";
            descend.defaultDesc = "图内全部存活己方人员（含倒地，连携带物）将深入迷宫下一层；当前层的地图与遗留物品将被销毁。";
            descend.icon = parent.def.uiIcon;
            if (gc == null || site == null)
            {
                descend.Disable("不在迷宫地图内");
            }
            else
            {
                int nextLayer = gc.currentLayer + 1;
                descend.defaultLabel = "深入第 " + nextLayer + " 层"
                    + (MazeTier.IsBossLayer(nextLayer) ? "（BOSS 层）" : "");
                descend.action = delegate
                {
                    Dialog_MessageBox.CreateConfirmation(
                        "确认深入第 " + nextLayer + " 层？当前层的地图与遗留物将被销毁。",
                        delegate { Descend(gc, site); });
                };
            }
            yield return descend;
        }

        /// <summary>深入：层数+1 → 全部存活己方人员撤出旧图 → 旧图回收 → 生成新层 → 人员落位入口。</summary>
        private void Descend(GameComponent_MazeProgress gc, MMT_MazeSite site)
        {
            Map oldMap = parent.Map;
            TeleportFx.Play(parent.Position, oldMap);
            List<Pawn> pawns = new List<Pawn>();
            IReadOnlyList<Pawn> spawned = oldMap.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < spawned.Count; i++)
            {
                Pawn p = spawned[i];
                if (p.Faction == Faction.OfPlayer && !p.Dead)
                {
                    p.teleporting = true;
                    p.DeSpawn( DestroyMode.Vanish);
                    pawns.Add(p);
                }
            }
            gc.currentLayer++;
            // 旧图已无存活己方人员，自检销图（世界对象保留作进度载体）
            site.CheckRemoveMapNow();
            LongEventHandler.QueueLongEvent(delegate
            {
                int size = MazeTier.Cfg.mapSize;
                Map map = GetOrGenerateMapUtility.GetOrGenerateMap(site.Tile,
                    new IntVec3(size, 0, size), MMT_MazeDefOf.MMT_MazeSite);
                MapComponent_MazeClearWatch watch = map.GetComponent<MapComponent_MazeClearWatch>();
                if (watch != null && !watch.populated)
                    MazeGen.Populate(map, gc.currentLayer, gc.snapshotTier);
                IntVec3 landing = watch != null && watch.entryCell.IsValid ? watch.entryCell : map.Center;
                TeleportPadUtility.TeleportPawnsTo(pawns, map, landing);
                Messages.Message("已深入迷宫第 " + gc.currentLayer + " 层"
                    + (MazeTier.IsBossLayer(gc.currentLayer) ? "——BOSS 层，小心！" : ""),
                    new LookTargets(landing, map), MessageTypeDefOf.NeutralEvent, false);
                CameraJumper.TryJump(landing, map);
            }, "GeneratingMapForNewEncounter", false, null);
        }
    }
}
