using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using IsekaiDungeons;
using IsekaiLeveling;
using IsekaiLeveling.MobRanking;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// MMT 迷宫与原 mod（Isekai Dungeons Add-on）的接缝识别工具。
    /// 只对 defName 为 MMT 迷宫专用计划的 MultiFloorDungeonDef 生效；原 mod 自己的
    /// 公会多层地下城、裂隙门与百层塔完全不受影响。
    /// </summary>
    public static class MMTMazeBridge
    {
        public static bool IsMazePlan(MultiFloorDungeonDef plan)
        {
            if (plan == null)
                return false;
            string name = MazeTier.Cfg.mazePlanDefName ?? "MMT_IsekaiMazePlan";
            return plan.defName == name;
        }

        public static bool IsMazeMap(Map map)
        {
            if (!(map?.Parent is MultiFloorMapParent mf))
                return false;
            return IsMazePlan(mf.Plan);
        }

        /// <summary>该地图所在迷宫层的历练经验倍率（非迷宫图返回 1，保证非迷宫行为完全不变）。</summary>
        public static float MazeXpFactor(Map map)
        {
            if (!(map?.Parent is MultiFloorMapParent mf) || !IsMazePlan(mf.Plan))
                return 1f;
            int layer = mf.floor >= 1 ? mf.floor : (GameComponent_MazeProgress.Current?.currentLayer ?? 1);
            return MazeTier.XpFactor(layer);
        }

        /// <summary>进入迷宫时的 EDL 位阶快照（未取样时回退当前殖民地段位）。</summary>
        public static int SnapshotEdlTier()
        {
            GameComponent_MazeProgress gc = GameComponent_MazeProgress.Current;
            if (gc != null && gc.snapshotEdlTier >= 0)
                return gc.snapshotEdlTier;
            Map home = Find.AnyPlayerHomeMap;
            return home != null ? ProgressionProfile.TierOf(home).tierIndex : 0;
        }

        // 迷宫刷怪 GenStep 同步执行作用域：期间所有 ThreatParity / 房间事件 / MMT 掉落式敌怪增益
        // 一律关闭，确保普通层与 BOSS 层都只按 MMT 目标预算与位阶生成。
        [ThreadStatic] private static Map generatingMazeMap;

        public static bool InMazeGeneration => generatingMazeMap != null;

        internal static Map GeneratingMazeMap => generatingMazeMap;

        public static int GeneratingMazeLayer
        {
            get
            {
                int f = (generatingMazeMap?.Parent as MultiFloorMapParent)?.floor ?? 0;
                if (f >= 1)
                    return f;
                return GameComponent_MazeProgress.Current?.currentLayer ?? 1;
            }
        }

        [ThreadStatic] private static Stack<bool> genGearSuppressStack;

        internal static Map PushGenMap(Map map)
        {
            Map prev = generatingMazeMap;
            bool maze = IsMazeMap(map);
            generatingMazeMap = maze ? map : null;
            // 仅 MMT 迷宫固定 CP 预算生成栈抑制「主基地实时武器/防具预算缩放」；非迷宫图原样入栈 false，
            // 与 PopGenMap 在 Finalizer 严格 LIFO 成对调用，不影响原 mod 其它裂隙门/公会任务/百层塔。
            genGearSuppressStack ??= new Stack<bool>();
            genGearSuppressStack.Push(maze);
            if (maze)
                EnemyGearBudgetUtil.PushSuppress();
            return prev;
        }

        internal static void PopGenMap(Map prev)
        {
            bool pushedMaze = genGearSuppressStack != null && genGearSuppressStack.Count > 0 && genGearSuppressStack.Pop();
            if (pushedMaze)
                EnemyGearBudgetUtil.PopSuppress();
            generatingMazeMap = prev;
        }

        // 开层时的进入人数记录：Open 生成地图早于殖民者传送/Retire 落图，不能在新图上现场数人头。
        // 传送门进入/追加投放通过 PushExplicitEnterCount 显式传入本次派队人数；下楼梯等路径回退统计已开迷宫层在场自由殖民者。
        [ThreadStatic] private static int explicitEnterCount;
        [ThreadStatic] internal static int generatingEnterCount;

        internal static int ExplicitEnterCount => explicitEnterCount;
        public static int GeneratingEnterCount => generatingEnterCount;

        internal static int PushExplicitEnterCount(int count)
        {
            int prev = explicitEnterCount;
            explicitEnterCount = count;
            return prev;
        }

        internal static void PopExplicitEnterCount(int prev)
        {
            explicitEnterCount = prev;
        }

        /// <summary>统计当前已开启的该迷宫实例各层地图上的存活自由殖民者人数（下楼梯 Descend 时旧层尚未销毁，正好就是整队人数）。</summary>
        public static int CountLiveMazeColonists(WorldObject_MultiFloorDungeon dungeon)
        {
            int count = 0;
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                Map m = maps[i];
                if (!IsMazeMap(m) || m.mapPawns == null)
                    continue;
                MultiFloorMapParent mf = m.Parent as MultiFloorMapParent;
                if (dungeon != null && mf != null && mf.ownerId != dungeon.ID)
                    continue;
                List<Pawn> free = m.mapPawns.FreeColonists;
                for (int j = 0; j < free.Count; j++)
                {
                    Pawn p = free[j];
                    if (p != null && p.Spawned && !p.Dead)
                        count++;
                }
            }
            return count;
        }

        /// <summary>迷宫内（含生成期 pawn.Map 尚未挂上的瞬间）屏蔽 MMT 额外敌怪增益（装备掷点/爆墙炸弹）。</summary>
        public static bool SuppressEnemyBuffs(Pawn pawn)
        {
            if (pawn == null)
                return false;
            return InMazeGeneration || IsMazeMap(pawn.MapHeld ?? pawn.Map);
        }
    }

    // ==================== 1. 层级映射：主题 kind / 个体段位 / 永不封顶 ====================

    /// <summary>KindForFloor：第 10/20/30… 层给 BOSS 层 kind，其余给普通层 kind（MMT 层级规则）。</summary>
    [HarmonyPatch(typeof(MultiFloorDungeonDef), "KindForFloor")]
    public static class Patch_Maze_KindForFloor
    {
        public static void Postfix(MultiFloorDungeonDef __instance, int floor, ref DungeonKindDef __result)
        {
            if (!MMTMazeBridge.IsMazePlan(__instance))
                return;
            DungeonKindDef kind = MazeTier.ResolveKindForFloor(floor);
            if (kind != null)
                __result = kind;
        }
    }

    /// <summary>RankIndexForFloor：个体怪物 rankIndex = EDL 位阶 + 层数缓慢爬升（原 mod RankForFloor
    /// 内部即调用 RankIndexForFloor，一处补丁同时驱动选怪段位与房间曲线插值）。</summary>
    [HarmonyPatch(typeof(MultiFloorDungeonDef), "RankIndexForFloor")]
    public static class Patch_Maze_RankIndexForFloor
    {
        public static void Postfix(MultiFloorDungeonDef __instance, int floor, ref float __result)
        {
            if (!MMTMazeBridge.IsMazePlan(__instance))
                return;
            __result = MazeTier.RankIndexForLayer(floor, MMTMazeBridge.SnapshotEdlTier());
        }
    }

    /// <summary>IsLastFloor：迷宫永不封顶（楼梯永不显示"到底"封印、不触发原 mod 底层通关闭环）。</summary>
    [HarmonyPatch(typeof(MultiFloorDungeonDef), "IsLastFloor")]
    public static class Patch_Maze_IsLastFloor
    {
        public static void Postfix(MultiFloorDungeonDef __instance, ref bool __result)
        {
            if (MMTMazeBridge.IsMazePlan(__instance))
                __result = false;
        }
    }

    /// <summary>Open 内部对 floor 做 Mathf.Clamp(floor, 1, plan.floorCount)：临时放宽上限支持真正无限层
    /// （原 mod Open 自带 try/catch 事务清理不会抛出，Postfix 必恢复）。</summary>
    [HarmonyPatch(typeof(MultiFloorFloors), "Open")]
    public static class Patch_Maze_OpenUnlimited
    {
        public static void Prefix(WorldObject_MultiFloorDungeon dungeon, int floor, out int __state)
        {
            __state = -1;
            MultiFloorDungeonDef plan = dungeon?.Def;
            if (MMTMazeBridge.IsMazePlan(plan) && floor > plan.floorCount)
            {
                __state = plan.floorCount;
                plan.floorCount = floor;
            }
        }

        public static void Postfix(WorldObject_MultiFloorDungeon dungeon, ref int __state)
        {
            if (__state > 0 && dungeon?.Def != null)
                dungeon.Def.floorCount = __state;
        }
    }

    /// <summary>Open 期间记录本层进入人数（地图生成早于殖民者落图）：优先用调用方显式传入的派队人数，
    /// 否则统计已开迷宫层在场自由殖民者（覆盖下行阶梯 Descend 先 Open 后 Retire 的路径）；Finalizer 保证恢复。</summary>
    [HarmonyPatch(typeof(MultiFloorFloors), nameof(MultiFloorFloors.Open))]
    public static class Patch_Maze_OpenEnterCount
    {
        public static void Prefix(WorldObject_MultiFloorDungeon dungeon, out int __state)
        {
            __state = MMTMazeBridge.generatingEnterCount;
            if (MMTMazeBridge.IsMazePlan(dungeon?.Def))
            {
                int count = MMTMazeBridge.ExplicitEnterCount;
                if (count <= 0)
                    count = MMTMazeBridge.CountLiveMazeColonists(dungeon);
                MMTMazeBridge.generatingEnterCount = count;
            }
        }

        public static void Finalizer(int __state)
        {
            MMTMazeBridge.generatingEnterCount = __state;
        }
    }

    // ==================== 2. 难度与增益口径：MMT 预算/位阶完全主导，Isekai 只做属性倍率换算 ====================

    /// <summary>标记迷宫刷怪 GenStep 的同步生成作用域（支持嵌套恢复，异常时 Finalizer 必清理）。</summary>
    [HarmonyPatch(typeof(GenStep_DungeonPopulation), nameof(GenStep_DungeonPopulation.Generate))]
    public static class Patch_Maze_PopulationScope
    {
        public static void Prefix(Map map, out Map __state)
        {
            __state = MMTMazeBridge.PushGenMap(map);
            // 失败种类黑名单按层地图生成周期清理，避免单层拥挤/偶发失败跨层永久污染 Boss 与随从池
            MazeSpawnPool.ClearFailedSpawnKindsForMap(map);
            MazeLeftoverUpgrade.ResetFloorStats();
            if (MMTMazeBridge.InMazeGeneration)
            {
                MazeSpawnPool.GenIcNormal = MazeSpawnPool.GenOtherNormal = 0;
                MazeSpawnPool.GenIcBoss = MazeSpawnPool.GenOtherBoss = 0;
                MazeSpawnPool.GenMixedActive = false;
            }
        }

        public static void Postfix(Map map)
        {
            if (!MMTMazeBridge.IsMazeMap(map))
                return;
            Log.Message($"[MMT] 迷宫第 {MMTMazeBridge.GeneratingMazeLayer} 层单房预算："
                + MazeTier.DescribeRoomBudget(MMTMazeBridge.GeneratingMazeLayer, MMTMazeBridge.SnapshotEdlTier(), map));
            string leftoverSummary = MazeLeftoverUpgrade.DescribeFloorStats();
            if (leftoverSummary != null)
                Log.Message($"[MMT] 迷宫第 {MMTMazeBridge.GeneratingMazeLayer} 层{leftoverSummary}。");
            if (!MazeSpawnPool.GenMixedActive)
                return;
            int ic = MazeSpawnPool.GenIcNormal;
            int other = MazeSpawnPool.GenOtherNormal;
            int total = ic + other;
            string pct = total > 0 ? $"{ic * 100f / total:F1}%" : "-";
            Log.Message($"[MMT] 迷宫第 {MMTMazeBridge.GeneratingMazeLayer} 层混编完成：小怪抽 IC {ic} 次 / 其它池 {other} 次"
                + $"（IC 占比 {pct}，目标 {MazeSpawnPool.IcShare:P0}）；Boss 抽 IC {MazeSpawnPool.GenIcBoss} 次 / 其它池 {MazeSpawnPool.GenOtherBoss} 次。");
        }

        public static void Finalizer(Map __state)
        {
            MMTMazeBridge.PopGenMap(__state);
        }
    }

    /// <summary>BudgetFor（私有静态，GenStep 内 roomBudgets 唯一来源）直接改写为精确 MMT 目标预算：
    /// 默认走副本袭击点公式（BaseThreatPoints × 进入人数占比 × 据点系数 × 守卫占比 × LayerFactor，均摊到各战斗房），</summary>
    /// 可切回旧公式 roomBaseBudget × LayerFactor × EDL系数；同样不叠原 mod 深度爬坡 f/kind 曲线/全局倍率。</summary>
    [HarmonyPatch(typeof(GenStep_DungeonPopulation), "BudgetFor")]
    public static class Patch_Maze_BudgetFor
    {
        public static void Postfix(ref float __result)
        {
            if (MMTMazeBridge.InMazeGeneration)
                __result = MazeTier.TargetRoomBudgetForMap(MMTMazeBridge.GeneratingMazeLayer,
                    MMTMazeBridge.SnapshotEdlTier(), MMTMazeBridge.GeneratingMazeMap);
        }
    }

    /// <summary>普通战斗房只数上限默认沿用原版：roomCreatureCap 默认 0 = 不覆盖，直接用原 mod MaxCreaturesPerRoom
    /// （默认 30 或用户设置值），溢出预算交给压缩结算；仅当 XML 设 >0 时才在迷宫刷怪作用域内自定义覆盖。</summary>
    [HarmonyPatch(typeof(DungeonTunables), nameof(DungeonTunables.MaxCreaturesPerRoom), MethodType.Getter)]
    public static class Patch_Maze_RoomCreatureCap
    {
        public static void Postfix(ref int __result)
        {
            if (!MMTMazeBridge.InMazeGeneration)
                return;
            int cap = MazeTier.Cfg.roomCreatureCap;
            if (cap > 0)
                __result = cap;
        }
    }

    /// <summary>迷宫生成作用域内关闭 ThreatParity（原 mod 无 Isekai Creatures 时的保底补偿）：
    /// 否则普通层 kind（BreakDungeon 属原 mod 包）会在 MMT 预算上再乘 BudgetFactor 1.2~2.75、
    /// 触发 6 只软上限后的免费精英/超位阶升级，而 BOSS 层 kind（MMT 包名）又不触发，造成两套难度。</summary>
    [HarmonyPatch(typeof(ThreatParity), nameof(ThreatParity.AppliesTo))]
    public static class Patch_Maze_NoThreatParity
    {
        public static bool Prefix(ref bool __result)
        {
            if (MMTMazeBridge.InMazeGeneration)
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    /// <summary>迷宫内不分配也不触发房间事件：部分事件会绕开房间预算额外拉怪并强制 elite，
    /// 关闭后所有战斗房统一走 PopulateCombatRoom 按 MMT 预算结算。</summary>
    [HarmonyPatch(typeof(DungeonRoomEventSelector), nameof(DungeonRoomEventSelector.AssignEvents))]
    public static class Patch_Maze_NoRoomEventAssign
    {
        public static bool Prefix()
        {
            return !MMTMazeBridge.InMazeGeneration;
        }
    }

    [HarmonyPatch(typeof(DungeonRoomEventSelector), nameof(DungeonRoomEventSelector.PopulateRoomEvent))]
    public static class Patch_Maze_NoRoomEventPopulate
    {
        public static bool Prefix(ref bool __result)
        {
            if (MMTMazeBridge.InMazeGeneration)
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    /// <summary>迷宫内非人形怪位阶严格对齐传入的房间 tier（由 MMT 层 rank 经房间深度爬坡推出）：
    /// 改为双向精确 SetRankOverride，去掉原 mod 只升不降、authored 原生位阶保留、±1 个体浮动带来的偏离；
    /// 精英标记也精确按 elite 参数（普通怪清除随机精英，BOSS 层 bossIsElite=true 保留精英）。
    /// 属性倍率本身仍由 Isekai 的 MobRankStatPatches 按 Rank 换算。人形怪走原 mod NormalizeHumanlikeRank，
    /// 其本身已双向收束到位阶等级区间并注册防财富重判，直接放行。</summary>
    [HarmonyPatch(typeof(DungeonSpawnResolver), nameof(DungeonSpawnResolver.NormalizeRank))]
    public static class Patch_Maze_ExactMobRank
    {
        public static bool Prefix(Pawn pawn, MobRankTier tier, bool elite)
        {
            if (pawn == null || !MMTMazeBridge.IsMazeMap(pawn.MapHeld ?? pawn.Map))
                return true;
            if (pawn.RaceProps != null && pawn.RaceProps.Humanlike)
                return true;

            MobRankComponent comp = pawn.GetMobRank();
            if (comp == null)
                return false;
            try
            {
                comp.SetEliteOverride(elite);
                comp.SetRankOverride(tier);
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[MMT] 迷宫怪物位阶精确覆盖失败（" + pawn.LabelShort + "）：" + ex.Message,
                    pawn.thingIDNumber ^ 0x4D5A);
            }
            return false;
        }
    }

    // ==================== 3. 经验奖励改为历练经验 ====================

    /// <summary>IsekaiComponent.GainXP：迷宫图内直接拦截所有 Isekai 角色经验（击杀与清层都不发、不转换），
    /// 避免带入 Isekai 位阶差修正或多路重复结算；迷宫历练经验全部由 MMT 自身公式发放
    /// （击杀走 MMT 击杀钩子 × 线性倍率；清层由 spine 按 EDL 基础经验 × (1 + N×0.1) 发给每名在场殖民者）。
    /// 非迷宫图完全不动（原 mod 角色升级照常）。</summary>
    [HarmonyPatch(typeof(IsekaiComponent), nameof(IsekaiComponent.GainXP))]
    public static class Patch_Maze_BlockIsekaiGainXp
    {
        public static bool Prefix(IsekaiComponent __instance)
        {
            Pawn pawn = __instance?.parent as Pawn;
            Map map = pawn?.MapHeld ?? pawn?.Map;
            return !MMTMazeBridge.IsMazeMap(map);
        }
    }

    // ==================== 4. 掉落渠道开关（主清层奖励由 MMTMazeSpineWorker 发预算版，这里管支线/击杀渠道） ====================

    /// <summary>原 mod 多层 spine 的 WithholdsFloorLoot 已拦截默认清层战利品堆与默认清层宝箱；
    /// 支线藏宝房（PlaceTreasure）、兽栏堆、Isekai 击杀魔核掉落按 MMT_MazeTierDef 独立开关放行，
    /// 其中藏宝房开启时也走 MMT 无上限预算公式而非原版封顶曲线。非 MMT 迷宫图一律放行原逻辑。</summary>
    [HarmonyPatch(typeof(GenStep_DungeonPopulation), "PlaceTreasure")]
    public static class Patch_Maze_NoTreasureRoomLoot
    {
        public static bool Prefix(Map map, DungeonRoom room, MobRankTier rank, DungeonKindDef def)
        {
            if (!MMTMazeBridge.IsMazeMap(map))
                return true;
            if (MazeTier.Cfg.allowTreasureRoomLoot)
                MazeBudgetLootGen.SpawnTreasureRoomLoot(map, room, rank, def);
            return false;
        }
    }

    [HarmonyPatch(typeof(GenStep_DungeonPopulation), "TryPlaceBeastVault")]
    public static class Patch_Maze_NoBeastVaultLoot
    {
        public static bool Prefix(Map map)
        {
            return !MMTMazeBridge.IsMazeMap(map) || MazeTier.Cfg.allowBeastVault;
        }
    }

    [HarmonyPatch(typeof(MobRankRewards), "SpawnManaCoreDrops")]
    public static class Patch_Maze_NoIsekaiManaCoreDrops
    {
        public static bool Prefix(Map map)
        {
            return !MMTMazeBridge.IsMazeMap(map) || MazeTier.Cfg.allowKillManaCoreDrops;
        }
    }

    // ==================== 5. 脱离公会问卷系统：不自动挂任务、不超时清理 ====================

    [HarmonyPatch(typeof(MultiFloorQuest), "Post")]
    public static class Patch_Maze_NoGuildQuestPost
    {
        public static bool Prefix(WorldObject_MultiFloorDungeon d, ref Quest __result)
        {
            if (MMTMazeBridge.IsMazePlan(d?.Def))
            {
                __result = null;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(MultiFloorRun), "PollSurvey")]
    public static class Patch_Maze_NoSurveyLapse
    {
        public static bool Prefix(WorldObject_MultiFloorDungeon d, ref bool __result)
        {
            if (MMTMazeBridge.IsMazePlan(d?.Def))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    // ==================== 6. 迷宫内出口/楼梯的返回与中文文案 ====================

    /// <summary>Building_TowerExit.Leave（Building_MultiFloorExit 共用此私有方法）：
    /// MMT 迷宫层不弹商队重组窗、不在世界格组商队，直接把全队/遗体/掉落物迁回基地传送门旁。</summary>
    [HarmonyPatch(typeof(Building_TowerExit), "Leave")]
    public static class Patch_Maze_ExitReturnHome
    {
        private static IntVec3 arrivalOverrideCell;
        private static Map arrivalOverrideMap;

        public static bool Prefix(Building_TowerExit __instance)
        {
            Map here = __instance?.Map;
            if (!MMTMazeBridge.IsMazeMap(here))
                return true;

            Building portal = FindHomePortal();
            Map home = portal != null ? portal.Map : Find.AnyPlayerHomeMap;
            if (home == null)
                return true; // 基地已全灭等极端情况回退原 mod 商队退出

            IntVec3 landing = portal != null && portal.Map == home
                ? (portal.InteractionCell.IsValid ? portal.InteractionCell : portal.Position)
                : home.Center;
            bool watching = Find.CurrentMap == here;
            arrivalOverrideMap = home;
            arrivalOverrideCell = landing;
            try
            {
                TowerFloors.Retire(here, home); // 原 mod 迁移：全部存活人员 + 己方遗体 + 掉落装备，销旧层
            }
            finally
            {
                arrivalOverrideMap = null;
                arrivalOverrideCell = IntVec3.Invalid;
            }

            Messages.Message("队伍已返回基地", new LookTargets(landing, home), MessageTypeDefOf.PositiveEvent, false);
            if (watching)
                CameraJumper.TryJumpAndSelect(new GlobalTargetInfo(landing, home));
            return false;
        }

        private static Building FindHomePortal()
        {
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                Map m = maps[i];
                if (!m.IsPlayerHome)
                    continue;
                Building b = m.listerBuildings.AllBuildingsColonistOfDef(MMT_MazeDefOf.MMT_MazePortal).FirstOrDefault();
                if (b != null)
                    return b;
            }
            return null;
        }

        internal static void OnArrivalCell(Map map, ref IntVec3 cell)
        {
            if (map != null && map == arrivalOverrideMap && arrivalOverrideCell.IsValid)
                cell = arrivalOverrideCell;
        }
    }

    [HarmonyPatch(typeof(TowerFloors), "ArrivalCell")]
    public static class Patch_Maze_ArrivalCellOverride
    {
        public static void Postfix(Map map, ref IntVec3 __result)
        {
            Patch_Maze_ExitReturnHome.OnArrivalCell(map, ref __result);
        }
    }

    /// <summary>中文清层信：替换原 mod 带 /1023 总数且英文键名的楼层信；奖励说明由 MazeTier.DescribeLootRule 动态生成。</summary>
    [HarmonyPatch(typeof(MultiFloorRun), "Announce")]
    public static class Patch_Maze_ClearLetterChinese
    {
        public static bool Prefix(MultiFloorRun.Clear c, List<Pawn> colonists)
        {
            if (c == null || !MMTMazeBridge.IsMazePlan(c.plan))
                return true;
            Map map = c.ctx?.map;
            try
            {
                DungeonMoods.GainFloorCleared(colonists, c.floor, Mathf.Max(c.plan.floorCount, c.floor + 1));
            }
            catch (Exception)
            {
                // 心情加成失败不影响结算
            }
            int layer = c.floor;
            int clearXp = Mathf.Max(0, Mathf.RoundToInt(MazeTier.ClearXp(layer)));
            bool bossLayer = MazeTier.IsBossLayer(layer);
            string lootInfo = MazeTier.DescribeLootRule(layer);
            if (MazeTier.GrantsClearLoot(layer))
            {
                DungeonMapComponent comp = map?.GetComponent<DungeonMapComponent>();
                DungeonKindDef kind = comp?.Kind ?? MazeTier.ResolveKindForFloor(layer);
                int budget = Mathf.Max(0, Mathf.RoundToInt(MazeTier.ClearLootBudget(map, layer, kind)));
                lootInfo += "\n本层清层物品预算约 " + budget + " 银，战利品堆与宝箱已放在 Boss 房中心（宝箱带回基地右键开启）。"
                    + "\n预算明细：" + MazeTier.DescribeClearLootBudget(map, layer, kind);
            }
            string text = "迷宫第 " + layer + " 层已清理。\n每名在场殖民者获得清层历练经验 "
                + clearXp + " 点（击杀历练经验另计，同乘线性倍率）。\n" + MazeTier.DescribeXpRule(layer) + "\n" + lootInfo
                + "\n\n深层阶梯已解封（选中人员右键阶梯或点阶梯按钮深入下一层）。";
            TargetInfo look = map != null
                ? new TargetInfo(TowerFloors.ArrivalCell(map), map)
                : new TargetInfo();
            Find.LetterStack.ReceiveLetter("迷宫第 " + layer + " 层已清理", text,
                bossLayer || MazeTier.GrantsClearLoot(layer) ? LetterDefOf.PositiveEvent : LetterDefOf.NeutralEvent, look);
            return false;
        }
    }

    [HarmonyPatch(typeof(Building_MultiFloorExit), "GetInspectString")]
    public static class Patch_Maze_ExitInspectChinese
    {
        public static void Postfix(Building_MultiFloorExit __instance, ref string __result)
        {
            Map map = __instance?.Map;
            if (MMTMazeBridge.IsMazeMap(map) && map.Parent is MultiFloorMapParent mf)
                __result = "地下迷宫 · 第 " + mf.floor + " 层\n返回传送（楼梯）将直接回到基地迷宫传送门旁。";
        }
    }

    [HarmonyPatch(typeof(MultiFloorMapParent), "get_Label")]
    public static class Patch_Maze_MapLabelChinese
    {
        public static void Postfix(MultiFloorMapParent __instance, ref string __result)
        {
            if (__instance != null && MMTMazeBridge.IsMazePlan(__instance.Plan))
                __result = "地下迷宫 第 " + __instance.floor + " 层"
                    + (MazeTier.IsBossLayer(__instance.floor) ? "（BOSS）" : "");
        }
    }

    /// <summary>迷宫内下楼阶梯中文标签（gizmo 与右键浮窗都换成中文，保留原 mod 禁用与走过去逻辑）。</summary>
    [HarmonyPatch(typeof(Building_MultiFloorStair), "LabelNoCount", MethodType.Getter)]
    public static class Patch_Maze_StairLabelGetter
    {
        public static void Postfix(Building_MultiFloorStair __instance, ref string __result)
        {
            if (__instance != null && MMTMazeBridge.IsMazeMap(__instance.Map))
                __result = "迷宫下行阶梯";
        }
    }

    [HarmonyPatch(typeof(Building_MultiFloorStair), "GetGizmos")]
    public static class Patch_Maze_StairGizmoChinese
    {
        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Building_MultiFloorStair __instance)
        {
            Map map = __instance?.Map;
            bool maze = MMTMazeBridge.IsMazeMap(map);
            int next = ((map?.Parent as MultiFloorMapParent)?.floor ?? 0) + 1;
            foreach (Gizmo g in __result)
            {
                if (maze && g is Command_Action action)
                {
                    action.defaultLabel = "深入第 " + next + " 层"
                        + (MazeTier.IsBossLayer(next) ? "（BOSS 层）" : "");
                    action.defaultDesc = "清层后解封。触发后图内全部己方人员（含倒地与阵亡遗体及掉落物）迁往迷宫下一层，旧层销毁。";
                }
                yield return g;
            }
        }
    }

    /// <summary>NotifyFloorEntered：走原 mod 下行阶梯或传送门进层时同步 gc.currentLayer，保证回基地再进落在最近到达层。</summary>
    [HarmonyPatch(typeof(MultiFloorFloors), nameof(MultiFloorFloors.NotifyFloorEntered))]
    public static class Patch_Maze_SyncCurrentLayer
    {
        public static void Postfix(WorldObject_MultiFloorDungeon d, int floor)
        {
            if (!MMTMazeBridge.IsMazePlan(d?.Def) || floor < 1)
                return;
            GameComponent_MazeProgress gc = GameComponent_MazeProgress.Current;
            if (gc != null)
                gc.currentLayer = floor;
        }
    }
}
