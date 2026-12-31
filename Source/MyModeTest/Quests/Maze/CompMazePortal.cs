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
        /// <summary>新开局在初始地图随机生成的赠送传送门：不可拆除、不可重新安装（随档持久化）。
        /// 玩家研究后自建的传送门此标记为 false，可正常拆除/重新安装。</summary>
        public bool starterIndestructible;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref starterIndestructible, "starterIndestructible", false);
        }

        /// <summary>当前选择器中与本传送门同图、可立即派遣的己方殖民者（用于预勾选，不作为按钮启用门槛）。</summary>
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

        /// <summary>打开派队勾选窗口（preselectedExtra 用于右键菜单传入的小人额外预勾选）。</summary>
        public void OpenPartyDialog(GameComponent_MazeProgress gc, Pawn preselectedExtra = null)
        {
            if (parent == null || !parent.Spawned || parent.Map == null || gc == null)
                return;
            int layer = gc.currentLayer;
            List<Pawn> initial = SelectedPawns();
            if (preselectedExtra != null && !initial.Contains(preselectedExtra))
                initial.Add(preselectedExtra);
            Map portalMap = parent.Map;
            Find.WindowStack.Add(new Dialog_MazePartySelect(parent, layer, initial,
                delegate(List<Pawn> chosen)
                {
                    if (parent != null && parent.Spawned && parent.Map != null)
                        EnterMaze(gc, chosen);
                    else
                        Messages.Message("进入迷宫失败：迷宫传送门已不存在",
                            MessageTypeDefOf.RejectInput, false);
                }));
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
            enter.defaultDesc = "打开派队窗口勾选要派遣的存活殖民者（预勾选当前已选中的殖民者），直接送进地下迷宫当前层。也可先选中小人右键本传送门进入。迷宫内清层解开守层阶梯深入下一层，入口返回阶梯直接回基地。"
                + MazeTier.DescribeLootRule(layer);
            enter.icon = parent.def.uiIcon;
            if (gc == null || MazeTier.PlanDef == null)
                enter.Disable("迷宫依赖的 Isekai Dungeons 内容未就绪");
            else if (!parent.Spawned || parent.Map == null)
                enter.Disable("传送门尚未建成");
            else
                enter.action = delegate { OpenPartyDialog(gc); };
            yield return enter;

            // 追加投放：直接向当前正在探索（或当前层数）的迷宫层级送人员/物品
            Command_Action supply = new Command_Action();
            int targetLayer = ResolveSupplyTargetLayer(gc, out Map _);
            supply.defaultLabel = "追加投放（第 " + targetLayer + " 层）";
            supply.defaultDesc = "向迷宫第 " + targetLayer + " 层直接追加折跃人员或物资（从基地勾选人员与物品堆，物品支持名称筛选）。"
                + "若该层迷宫地图当前已开启，直接落在入口阶梯旁；若尚未生成该层地图，会先开启该层再投放。适用于给迷宫内队伍送补给或增援。";
            supply.icon = parent.def.uiIcon;
            if (gc == null || MazeTier.PlanDef == null)
                supply.Disable("迷宫依赖的 Isekai Dungeons 内容未就绪");
            else if (!parent.Spawned || parent.Map == null)
                supply.Disable("传送门尚未建成");
            else
                supply.action = delegate
                {
                    int floorNow = ResolveSupplyTargetLayer(gc, out Map _);
                    Find.WindowStack.Add(new Dialog_MazeSupplySend(parent, floorNow,
                        delegate(List<Pawn> ps, List<Thing> ts)
                        {
                            DeliverSupply(gc, ps, ts);
                        }));
                };
            yield return supply;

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
            List<Pawn> valid = new List<Pawn>();
            if (pawns != null)
            {
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p != null && !p.Dead && p.Spawned && !valid.Contains(p))
                        valid.Add(p);
                }
            }
            if (valid.Count == 0)
            {
                Messages.Message("进入迷宫失败：没有可派遣的存活殖民者",
                    parent, MessageTypeDefOf.RejectInput, false);
                return;
            }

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
                Map map = gc.FindLiveFloor(layer);
                if (map == null)
                {
                    // 开层生成预算早于人员落图，显式传入本次勾选进入人数供人数占比系数使用
                    int prevEnter = MMTMazeBridge.PushExplicitEnterCount(valid.Count);
                    try
                    {
                        map = MultiFloorFloors.Open(dungeon, layer);
                    }
                    finally
                    {
                        MMTMazeBridge.PopExplicitEnterCount(prevEnter);
                    }
                }
                if (map == null)
                {
                    Messages.Message("迷宫第 " + layer + " 层地图生成失败（已清理半成品，人员未移动）",
                        parent, MessageTypeDefOf.RejectInput, false);
                    return;
                }
                IntVec3 arrival = TowerFloors.ArrivalCell(map);
                // 传送前停掉旧作业，防止落位后立刻尝试走回原地图的工作目标
                for (int i = 0; i < valid.Count; i++)
                {
                    if (valid[i] != null && !valid[i].Dead)
                        valid[i].jobs?.StopAll();
                }
                TeleportPadUtility.TeleportPawnsTo(valid, map, arrival);
                MultiFloorFloors.NotifyFloorEntered(dungeon, layer, map);

                string tag = MazeTier.IsBossLayer(layer) ? "（BOSS 层）" : "";
                Messages.Message("队伍已抵达迷宫第 " + layer + " 层" + tag,
                    new LookTargets(arrival, map), MessageTypeDefOf.PositiveEvent, false);
                CameraJumper.TryJumpAndSelect(new GlobalTargetInfo(arrival, map));
            }, "GeneratingMapForNewEncounter", false, null);
        }

        /// <summary>确定追加投放目标层级：优先取当前正在开的迷宫层（有人在里面优先），
        /// 否则取进度组件的 currentLayer。liveMap 返回该层已开启的地图（可能为 null）。</summary>
        private int ResolveSupplyTargetLayer(GameComponent_MazeProgress gc, out Map liveMap)
        {
            liveMap = null;
            if (gc == null)
                return 1;
            liveMap = gc.FindLiveFloor(gc.currentLayer);
            if (liveMap != null)
                return gc.currentLayer;

            // currentLayer 未对应活层时，回退到任一已开启的迷宫层（优先有己方人员的层）
            List<Map> live = gc.LiveMazeMaps();
            Map withPeople = null, anyLive = null;
            for (int i = 0; i < live.Count; i++)
            {
                Map m = live[i];
                if (!(m.Parent is MultiFloorMapParent mf))
                    continue;
                if (anyLive == null)
                    anyLive = m;
                if (withPeople == null && m.mapPawns.FreeColonistsSpawned.Count > 0)
                    withPeople = m;
            }
            Map chosen = withPeople ?? anyLive;
            if (chosen != null && chosen.Parent is MultiFloorMapParent chosenMf)
            {
                liveMap = chosen;
                return chosenMf.floor >= 1 ? chosenMf.floor : gc.currentLayer;
            }
            return Mathf.Max(1, gc.currentLayer);
        }

        /// <summary>执行追加投放：把选中的人员与物品折跃到目标层入口附近。
        /// 已开图直接用原图（投递中地图若被销毁则重新生成该层），未开图先调 Open 生成再投放。</summary>
        private void DeliverSupply(GameComponent_MazeProgress gc, List<Pawn> pawns, List<Thing> items)
        {
            if (gc == null || parent == null || !parent.Spawned || parent.Map == null)
            {
                Messages.Message("追加投放失败：迷宫传送门已不存在",
                    MessageTypeDefOf.RejectInput, false);
                return;
            }
            Map homeMap = parent.Map;
            int layer = ResolveSupplyTargetLayer(gc, out Map initialLiveMap);

            // 预先过滤有效载荷（投递在 LongEvent 中执行，执行前再次检查）
            List<Pawn> validP = new List<Pawn>();
            if (pawns != null)
            {
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p != null && !p.Dead && p.Spawned && !validP.Contains(p))
                        validP.Add(p);
                }
            }
            List<Thing> validT = new List<Thing>();
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    Thing t = items[i];
                    if (t != null && t.Spawned && !validT.Contains(t))
                        validT.Add(t);
                }
            }
            if (validP.Count == 0 && validT.Count == 0)
                return;

            if (gc.snapshotEdlTier < 0)
                gc.snapshotEdlTier = ProgressionProfile.TierOf(homeMap).tierIndex;

            LongEventHandler.QueueLongEvent(delegate
            {
                WorldObject_MultiFloorDungeon dungeon = gc.GetOrCreateDungeon(homeMap);
                if (dungeon == null)
                {
                    Messages.Message("追加投放失败：无法创建迷宫世界实例", parent, MessageTypeDefOf.RejectInput, false);
                    return;
                }
                Map map = initialLiveMap != null && Find.Maps.Contains(initialLiveMap)
                    ? initialLiveMap
                    : gc.FindLiveFloor(layer);
                if (map == null)
                {
                    // 尚未生成该层需先开图：把本次追加投放人数作为显式进入人数（纯物资投放人数为 0 时由桥接回退统计在场人数）
                    int prevEnter = MMTMazeBridge.PushExplicitEnterCount(validP.Count);
                    try
                    {
                        map = MultiFloorFloors.Open(dungeon, layer);
                    }
                    finally
                    {
                        MMTMazeBridge.PopExplicitEnterCount(prevEnter);
                    }
                }
                if (map == null)
                {
                    Messages.Message("追加投放失败：迷宫第 " + layer + " 层地图生成失败，物资未移动",
                        parent, MessageTypeDefOf.RejectInput, false);
                    return;
                }

                IntVec3 arrival = TowerFloors.ArrivalCell(map);
                for (int i = 0; i < validP.Count; i++)
                {
                    if (validP[i] != null && !validP[i].Dead)
                        validP[i].jobs?.StopAll();
                }
                if (validP.Count > 0)
                    TeleportPadUtility.TeleportPawnsTo(validP, map, arrival);

                int placedItems = 0;
                for (int i = 0; i < validT.Count; i++)
                {
                    Thing t = validT[i];
                    if (t == null || !t.Spawned)
                        continue;
                    t.DeSpawn(DestroyMode.Vanish);
                    if (GenPlace.TryPlaceThing(t, arrival, map, ThingPlaceMode.Near, out Thing _))
                    {
                        placedItems++;
                        continue;
                    }
                    bool ok = false;
                    foreach (IntVec3 c in GenRadial.RadialCellsAround(arrival, 10f, true))
                    {
                        if (!c.InBounds(map) || !c.Standable(map))
                            continue;
                        if (GenPlace.TryPlaceThing(t, c, map, ThingPlaceMode.Direct, out _))
                        {
                            ok = true;
                            break;
                        }
                    }
                    if (!ok && arrival.InBounds(map))
                        GenSpawn.Spawn(t, arrival, map, Rot4.Random, WipeMode.VanishOrMoveAside);
                    placedItems++;
                }

                if (validP.Count == 0)
                    TeleportFx.Play(arrival, map);
                MultiFloorFloors.NotifyFloorEntered(dungeon, layer, map);

                Messages.Message("已向迷宫第 " + layer + " 层追加投放："
                    + validP.Count + " 名人员、" + placedItems + " 堆物品",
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
                + "\n层级怪物预算系数 ×" + MazeTier.LayerFactor(gc.currentLayer).ToString("F2")
                + "\n历练经验：" + MazeTier.DescribeXpRule(gc.currentLayer) + "（击杀经验同倍率）"
                + "\nEDL 位阶快照：" + tierLabel
                + "\n用法：点「进入迷宫」勾选队员，或选中小人右键传送门；「追加投放」向当前层送增援与物资。";
        }
    }

    /// <summary>选中己方殖民者后右键基地迷宫传送门：直接以当前选中小人打开派队勾选窗口（或预勾选该小人）。</summary>
    [HarmonyLib.HarmonyPatch(typeof(Thing), "GetFloatMenuOptions")]
    public static class Patch_MazePortal_FloatMenu
    {
        public static IEnumerable<FloatMenuOption> Postfix(
            IEnumerable<FloatMenuOption> values, Thing __instance, Pawn selPawn)
        {
            foreach (FloatMenuOption o in values)
                yield return o;

            if (__instance == null || __instance.def != MMT_MazeDefOf.MMT_MazePortal || !__instance.Spawned)
                yield break;
            if (selPawn == null || selPawn.Dead || selPawn.Downed
                || selPawn.Faction != Faction.OfPlayer || selPawn.Map != __instance.Map)
                yield break;
            GameComponent_MazeProgress gc = GameComponent_MazeProgress.Current;
            if (gc == null || MazeTier.PlanDef == null)
                yield break;
            CompMazePortal comp = __instance.TryGetComp<CompMazePortal>();
            if (comp == null)
                yield break;

            int layer = gc.currentLayer;
            string label = "进入地下迷宫（第 " + layer + " 层"
                + (MazeTier.IsBossLayer(layer) ? "·BOSS" : "") + "）";
            yield return new FloatMenuOption(label, delegate { comp.OpenPartyDialog(gc, selPawn); });
        }
    }
}
