using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    [DefOf]
    public static class MMT_MazeDefOf
    {
        /// <summary>迷宫传送门（基地可建造）。</summary>
        public static ThingDef MMT_MazePortal;

        /// <summary>下行传送门（迷宫图内清层后生成，不可建造）。</summary>
        public static ThingDef MMT_MazePortalDown;

        /// <summary>返回传送门（迷宫图内入口常驻，不可建造）。</summary>
        public static ThingDef MMT_MazePortalReturn;

        /// <summary>迷宫世界对象（隐藏地图载体）。</summary>
        public static WorldObjectDef MMT_MazeSite;

        static MMT_MazeDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(MMT_MazeDefOf));
        }
    }

    public class CompProperties_MazePortal : CompProperties
    {
        public CompProperties_MazePortal()
        {
            compClass = typeof(CompMazePortal);
        }
    }

    /// <summary>
    /// 迷宫传送门（mmt-maze-design.md §6.1）：基地可建造建筑。
    /// gizmo：进入迷宫（选中的存活己方殖民者折跃进入当前层）/ 重置迷宫（层数归 1）；
    /// Dev 模式附加跳层工具。层数进度全殖民地共享（GameComponent_MazeProgress）。
    /// </summary>
    public class CompMazePortal : ThingComp
    {
        /// <summary>当前选中的本图存活己方殖民者（未倒地）。</summary>
        private List<Pawn> SelectedPawns()
        {
            List<Pawn> result = new List<Pawn>();
            List<Pawn> selected = Find.Selector.SelectedPawns;
            for (int i = 0; i < selected.Count; i++)
            {
                Pawn p = selected[i];
                if (p != null && p.Spawned && p.Map == parent.Map
                    && p.Faction == Faction.OfPlayer && !p.Dead && !p.Downed)
                    result.Add(p);
            }
            return result;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;
            GameComponent_MazeProgress gc = GameComponent_MazeProgress.Current;

            Command_Action enter = new Command_Action();
            enter.defaultLabel = "进入迷宫";
            enter.defaultDesc = "把当前选中的存活己方殖民者（连携带物）折跃进入地下迷宫当前层。层数越高难度越大：威胁与历练经验随层级递增；每 10 层为 BOSS 层，产出巢穴战利品；其余层只产出历练经验。";
            enter.icon = parent.def.uiIcon;
            if (gc == null)
            {
                enter.Disable("迷宫进度组件未就绪");
            }
            else
            {
                List<Pawn> pawns = SelectedPawns();
                if (pawns.Count == 0)
                    enter.Disable("请先选中要派遣的存活殖民者");
                else
                    enter.action = delegate { EnterMaze(gc, pawns); };
            }
            yield return enter;

            Command_Action reset = new Command_Action();
            reset.defaultLabel = "重置迷宫";
            reset.defaultDesc = "把迷宫层数重置回第 1 层，并清空本次探险的段位快照（下次进入重新取样）。迷宫内有己方人员时不可重置。";
            reset.icon = parent.def.uiIcon;
            if (gc == null)
            {
                reset.Disable("迷宫进度组件未就绪");
            }
            else if (MazeOccupied(gc))
            {
                reset.Disable("迷宫内仍有殖民者，请先让他们返回");
            }
            else
            {
                reset.action = delegate
                {
                    Dialog_MessageBox.CreateConfirmation(
                        "确认重置迷宫？层数将回到第 1 层。",
                        delegate
                        {
                            string reason;
                            if (gc.TryReset(out reason))
                                Messages.Message("迷宫已重置：层数回到第 1 层", parent, MessageTypeDefOf.PositiveEvent, false);
                            else
                                Messages.Message("重置失败：" + reason, parent, MessageTypeDefOf.RejectInput, false);
                        });
                };
            }
            yield return reset;

            if (Prefs.DevMode && gc != null)
            {
                Command_Action devNext = new Command_Action();
                devNext.defaultLabel = "DEV: 层数+1";
                devNext.action = delegate { gc.currentLayer++; };
                yield return devNext;

                Command_Action devBoss = new Command_Action();
                devBoss.defaultLabel = "DEV: 跳到下个BOSS层";
                devBoss.action = delegate
                {
                    int interval = MazeTier.Cfg.bossLayerInterval > 0 ? MazeTier.Cfg.bossLayerInterval : 10;
                    gc.currentLayer = (gc.currentLayer / interval + 1) * interval;
                };
                yield return devBoss;
            }
        }

        private bool MazeOccupied(GameComponent_MazeProgress gc)
        {
            MMT_MazeSite site = gc.Site;
            return site != null && site.HasMap
                && site.Map.mapPawns.AllPawnsSpawned.Any(p => p.Faction == Faction.OfPlayer && !p.Dead);
        }

        /// <summary>进入迷宫：取样段位快照 → 生成/复用迷宫层地图 → 选中人员折跃到入口落点。</summary>
        private void EnterMaze(GameComponent_MazeProgress gc, List<Pawn> pawns)
        {
            Map homeMap = parent.Map;
            if (gc.snapshotTier < 0)
                gc.snapshotTier = ProgressionProfile.TierOf(homeMap).tierIndex;
            TeleportFx.Play(parent.Position, homeMap);
            LongEventHandler.QueueLongEvent(delegate
            {
                MMT_MazeSite site = gc.GetOrCreateSite(homeMap);
                int size = MazeTier.Cfg.mapSize;
                Map map = GetOrGenerateMapUtility.GetOrGenerateMap(site.Tile,
                    new IntVec3(size, 0, size), MMT_MazeDefOf.MMT_MazeSite);
                MapComponent_MazeClearWatch watch = map.GetComponent<MapComponent_MazeClearWatch>();
                if (watch != null && !watch.populated)
                    MazeGen.Populate(map, gc.currentLayer, gc.snapshotTier);
                IntVec3 landing = watch != null && watch.entryCell.IsValid ? watch.entryCell : map.Center;
                TeleportPadUtility.TeleportPawnsTo(pawns, map, landing);
                Messages.Message("已进入迷宫第 " + gc.currentLayer + " 层（"
                    + (MazeTier.IsBossLayer(gc.currentLayer) ? "BOSS 层" : "普通层") + "）",
                    new LookTargets(landing, map), MessageTypeDefOf.PositiveEvent, false);
                CameraJumper.TryJump(landing, map);
            }, "GeneratingMapForNewEncounter", false, null);
        }

        public override string CompInspectStringExtra()
        {
            GameComponent_MazeProgress gc = GameComponent_MazeProgress.Current;
            if (gc == null)
                return null;
            string tierLabel = gc.snapshotTier >= 0
                ? ProgressionProfile.TierByIndex(Mathf.Clamp(gc.snapshotTier, 0, 8)).label
                : "进入时取样";
            return "迷宫层数：" + gc.currentLayer
                + (MazeTier.IsBossLayer(gc.currentLayer) ? "（BOSS 层）" : "")
                + "\n威胁系数 ×" + MazeTier.LayerFactor(gc.currentLayer).ToString("F2")
                + "　经验倍率 ×" + MazeTier.XpFactor(gc.currentLayer).ToString("F2")
                + "\n段位快照：" + tierLabel;
        }
    }
}
