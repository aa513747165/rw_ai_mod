using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace MyModeTest
{
    public class CompProperties_MazePortalReturn : CompProperties
    {
        public CompProperties_MazePortalReturn()
        {
            compClass = typeof(CompMazePortalReturn);
        }
    }

    /// <summary>
    /// 返回传送门（mmt-maze-design.md §6.3）：迷宫图内入口区常驻。
    /// gizmo「返回基地」把选中的己方人员传送回基地任一座迷宫传送门旁；
    /// 图内人员走空后旧图由 MMT_MazeSite 自检回收。
    /// </summary>
    public class CompMazePortalReturn : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;

            Command_Action ret = new Command_Action();
            ret.defaultLabel = "返回基地";
            ret.defaultDesc = "把选中的己方人员（连携带物）传送回基地任一座迷宫传送门旁。未选中的人员留在迷宫内。";
            ret.icon = parent.def.uiIcon;
            Building home = FindHomePortal();
            if (home == null)
            {
                ret.Disable("基地没有可用的迷宫传送门");
            }
            else
            {
                List<Pawn> pawns = SelectedPawns();
                if (pawns.Count == 0)
                    ret.Disable("请先选中要返回的己方人员");
                else
                    ret.action = delegate { ReturnHome(home, pawns); };
            }
            yield return ret;
        }

        /// <summary>当前选中的本图存活己方人员（含倒地，倒地人员也可被抬回）。</summary>
        private List<Pawn> SelectedPawns()
        {
            List<Pawn> result = new List<Pawn>();
            List<Pawn> selected = Find.Selector.SelectedPawns;
            for (int i = 0; i < selected.Count; i++)
            {
                Pawn p = selected[i];
                if (p != null && p.Spawned && p.Map == parent.Map
                    && p.Faction == Faction.OfPlayer && !p.Dead)
                    result.Add(p);
            }
            return result;
        }

        /// <summary>找基地任一座已生成的迷宫传送门。</summary>
        private Building FindHomePortal()
        {
            foreach (Map m in Find.Maps)
            {
                if (!m.IsPlayerHome)
                    continue;
                Building b = m.listerBuildings.AllBuildingsColonistOfDef(MMT_MazeDefOf.MMT_MazePortal).FirstOrDefault();
                if (b != null)
                    return b;
            }
            return null;
        }

        private void ReturnHome(Building home, List<Pawn> pawns)
        {
            TeleportFx.Play(parent.Position, parent.Map);
            IntVec3 landing = home.InteractionCell.IsValid ? home.InteractionCell : home.Position;
            TeleportPadUtility.TeleportPawnsTo(pawns, home.Map, landing);
            Messages.Message(pawns.Count + " 名人员已返回基地",
                new LookTargets(landing, home.Map), MessageTypeDefOf.PositiveEvent, false);
            CameraJumper.TryJump(landing, home.Map);
            // 人走后触发一次旧图清理（无存活己方人员 → 销图，世界对象保留）
            MMT_MazeSite site = parent.Map?.Parent as MMT_MazeSite;
            site?.CheckRemoveMapNow();
        }
    }
}
