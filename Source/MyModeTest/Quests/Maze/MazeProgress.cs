using System.Collections.Generic;
using System.Linq;
using IsekaiDungeons;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 迷宫进度（mmt-maze-design.md）：全殖民地共享——当前层数、EDL 位阶快照、
    /// 原 mod 多层地下城世界对象 ID（通过 MultiFloorFloors.DungeonById 按 ID 解析，
    /// 与多层图通过 ownerId 找所属实例同模式）。
    /// 层地图与怪物布局全由原 mod MultiFloor 引擎持有（口袋地图存于 Find.World.pocketMaps）。
    /// </summary>
    public class GameComponent_MazeProgress : GameComponent
    {
        public static GameComponent_MazeProgress Current
        {
            get { return Verse.Current.Game?.GetComponent<GameComponent_MazeProgress>(); }
        }

        /// <summary>当前层数（≥1，存档持久化）。</summary>
        public int currentLayer = 1;

        /// <summary>当次迷宫的 EDL 历经位阶快照（0~8；-1 = 未取样，进入时取样，重置时清空）。</summary>
        public int snapshotEdlTier = -1;

        /// <summary>迷宫实例世界对象 ID（-1 = 尚未创建）。</summary>
        public int mazeDungeonId = -1;

        /// <summary>MMT 迷宫掉落的转盘宝箱 thingIDNumber 列表（跨存档持久化；用于带回基地开箱时也套科技门禁）。</summary>
        public List<int> mazeChestIds = new List<int>();

        public GameComponent_MazeProgress(Game game)
        {
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref currentLayer, "currentLayer", 1);
            Scribe_Values.Look(ref snapshotEdlTier, "snapshotEdlTier", -1);
            Scribe_Values.Look(ref mazeDungeonId, "mazeDungeonId", -1);
            Scribe_Collections.Look(ref mazeChestIds, "mazeChestIds", LookMode.Value);
            if (mazeChestIds == null)
                mazeChestIds = new List<int>();
            if (currentLayer < 1)
                currentLayer = 1;
        }

        public void RegisterMazeChestId(int thingId)
        {
            if (mazeChestIds == null)
                mazeChestIds = new List<int>();
            if (mazeChestIds.Contains(thingId))
                return;
            if (mazeChestIds.Count >= 2000)
                mazeChestIds.RemoveAt(0);
            mazeChestIds.Add(thingId);
        }

        /// <summary>若该箱子是迷宫掉落箱则消费其标记并返回 true（一只箱只对应一次转盘奖励）。</summary>
        public bool ConsumeMazeChestId(int thingId)
        {
            return mazeChestIds != null && mazeChestIds.Remove(thingId);
        }

        /// <summary>迷宫所属的原 mod 多层地下城世界对象（不在世界中/非 MMT 计划返回 null）。</summary>
        public WorldObject_MultiFloorDungeon MazeDungeon
        {
            get
            {
                if (mazeDungeonId < 0)
                    return null;
                WorldObject_MultiFloorDungeon d = MultiFloorFloors.DungeonById(mazeDungeonId);
                if (d == null || !MMTMazeBridge.IsMazePlan(d.Def))
                    return null;
                return d;
            }
        }

        /// <summary>取/建迷宫实例：直接创建 WorldObject_MultiFloorDungeon（不经过公会问卷任务、
        /// 不发英文问卷信件；防自动挂任务/超时移除由补丁保护）。</summary>
        public WorldObject_MultiFloorDungeon GetOrCreateDungeon(Map homeMap)
        {
            WorldObject_MultiFloorDungeon existing = MazeDungeon;
            if (existing != null)
                return existing;
            MultiFloorDungeonDef plan = MazeTier.PlanDef;
            if (plan == null)
                return null;

            var dungeon = (WorldObject_MultiFloorDungeon)WorldObjectMaker.MakeWorldObject(
                IsekaiDungeonsDefOf.IsekaiDungeons_MultiFloorDungeon);
            dungeon.planDef = plan;
            PlanetTile tile;
            if (homeMap != null && homeMap.Tile.Valid
                && TileFinder.TryFindNewSiteTile(out tile, homeMap.Tile, 2, 8, true))
                dungeon.Tile = tile;
            else if (homeMap != null && homeMap.Tile.Valid)
                dungeon.Tile = homeMap.Tile;
            dungeon.lastActiveTick = Find.TickManager.TicksGame;
            Find.WorldObjects.Add(dungeon);
            mazeDungeonId = dungeon.ID;
            return dungeon;
        }

        /// <summary>当前已开图的所有迷宫层地图（用于重置前人员检查）。</summary>
        public List<Map> LiveMazeMaps()
        {
            List<Map> result = new List<Map>();
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                if (MMTMazeBridge.IsMazeMap(maps[i]))
                    result.Add(maps[i]);
            }
            return result;
        }

        /// <summary>某一层已经打开着的地图（已开图直接返回，不重复生成）。</summary>
        public Map FindLiveFloor(int floor)
        {
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                if (MMTMazeBridge.IsMazeMap(maps[i])
                    && maps[i].Parent is MultiFloorMapParent mf && mf.floor == floor)
                    return maps[i];
            }
            return null;
        }

        /// <summary>重置迷宫：层数归 1、清空 EDL 快照与层记录。迷宫内有存活己方人员时拒绝。
        /// 直接用口袋地图销毁接口清图（无人遗留不产商队、不发无关信件），再移除世界对象。</summary>
        public bool TryReset(out string reason)
        {
            List<Map> live = LiveMazeMaps();
            foreach (Map m in live)
            {
                if (m.mapPawns.AllPawnsSpawned.Any(p => p.Faction != null && p.Faction.IsPlayer && !p.Dead))
                {
                    reason = "迷宫内仍有殖民者，请先让他们返回";
                    return false;
                }
            }
            foreach (Map m in live)
            {
                if (m != null && Find.Maps.Contains(m))
                    PocketMapUtility.DestroyPocketMap(m);
            }
            WorldObject_MultiFloorDungeon dungeon = MazeDungeon;
            if (dungeon != null)
                Find.WorldObjects.Remove(dungeon);
            currentLayer = 1;
            snapshotEdlTier = -1;
            mazeDungeonId = -1;
            reason = null;
            return true;
        }
    }
}
