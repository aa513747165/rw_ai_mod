using System.Collections.Generic;
using IsekaiDungeons;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    [DefOf]
    public static class MMT_MazeDefOf
    {
        /// <summary>迷宫传送门（基地可建造，进入原 mod 多层迷宫 / 重置迷宫）。</summary>
        public static ThingDef MMT_MazePortal;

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
    /// 迷宫传送门（基地可建造）：gizmo「进入迷宫」把选中的存活己方殖民者送进原 mod
    /// 多层迷宫（MultiFloorFloors.Open 开当前层口袋地图并落位入口，迷宫内守层台阶/返回出口
    /// 由补丁改为我方规则）。「重置迷宫」层数归 1 并销毁全部已开迷宫层。Dev 模式含跳层工具。
    /// </summary>
    public class CompMazePortal : ThingComp
    {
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
            int layer = gc?.currentLayer ?? 1;
            enter.defaultLabel = "进入迷宫（第 " + layer + " 层"
                + (MazeTier.IsBossLayer(layer) ? "·BOSS" : "") + "）";
            enter.defaultDesc = "把当前选中的存活己方殖民者直接送进地下迷宫当前层（原 mod 地下迷宫：房间探索、按房拉怪、守层台阶深入下一层、入口楼梯返回）。每 10 层为 BOSS 层掉落 MMT 巢穴战利品，普通层只奖励历练经验。";
            enter.icon = parent.def.uiIcon;
            if (gc == null || MazeTier.PlanDef == null)
            {
                enter.Disable("迷宫依赖的 Isekai Dungeons 内容未就绪");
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
            reset.defaultDesc = "把迷宫重置回第 1 层：销毁全部已打开的迷宫层地图与层记录（迷宫内有存活己方人员时不可重置）。";
            reset.icon = parent.def.uiIcon;
            if (gc == null)
            {
                reset.Disable("迷宫进度组件未就绪");
            }
            else
            {
                reset.action = delegate
                {
                    Dialog_MessageBox.CreateConfirmation(
                        "确认重置迷宫？所有已打开的迷宫层都将销毁，层数回到第 1 层。",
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

        /// <summary>进入：取/建迷宫实例 → 已有活层直接用（回到正在进行的层），否则调原 mod
        /// MultiFloorFloors.Open 事务式生成层地图 → 选中人员落位入口并触发原 mod 进入钩子。</summary>
        private void EnterMaze(GameComponent_MazeProgress gc, List<Pawn> pawns)
        {
            Map homeMap = parent.Map;
            if (gc.snapshotEdlTier < 0)
                gc.snapshotEdlTier = ProgressionProfile.TierOf(homeMap).tierIndex;
            int layer = gc.currentLayer;
            TeleportFx.Play(parent.Position, homeMap);
            LongEventHandler.QueueLongEvent(delegate
            {
                WorldObject_MultiFloorDungeon dungeon = gc.GetOrCreateDungeon(homeMap);
                if (dungeon == null)
                {
                    Messages.Message("进入迷宫失败：无法创建迷宫世界实例", parent, MessageTypeDefOf.RejectInput, false);
                    return;
                }
                Map map = gc.FindLiveFloor(layer) ?? MultiFloorFloors.Open(dungeon, layer);
                if (map == null)
                {
                    Messages.Message("迷宫第 " + layer + " 层地图生成失败（已清理半成品，人员未移动）",
                        parent, MessageTypeDefOf.RejectInput, false);
                    return;
                }
                IntVec3 arrival = TowerFloors.ArrivalCell(map);
                TeleportPadUtility.TeleportPawnsTo(pawns, map, arrival);
                MultiFloorFloors.NotifyFloorEntered(dungeon, layer, map);

                string tag = MazeTier.IsBossLayer(layer) ? "（BOSS 层）" : "";
                Messages.Message("队伍已抵达迷宫第 " + layer + " 层" + tag,
                    new LookTargets(arrival, map), MessageTypeDefOf.PositiveEvent, false);
                CameraJumper.TryJumpAndSelect(new GlobalTargetInfo(arrival, map));
            }, "GeneratingMapForNewEncounter", false, null);
        }

        public override string CompInspectStringExtra()
        {
            GameComponent_MazeProgress gc = GameComponent_MazeProgress.Current;
            if (gc == null)
                return null;
            string tierLabel = gc.snapshotEdlTier >= 0
                ? ProgressionProfile.TierByIndex(Mathf.Clamp(gc.snapshotEdlTier, 0, 8)).label
                : "进入时取样";
            return "迷宫层数：" + gc.currentLayer
                + (MazeTier.IsBossLayer(gc.currentLayer) ? "（BOSS 层）" : "（普通层）")
                + "\n层级难度系数 ×" + MazeTier.LayerFactor(gc.currentLayer).ToString("F2")
                + "　历练经验倍率 ×" + MazeTier.XpFactor(gc.currentLayer).ToString("F2")
                + "\nEDL 位阶快照：" + tierLabel;
        }
    }
}
