using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 迷宫世界对象（mmt-maze-design.md §3.1）：隐藏地图载体，世界地图上不可见不可选，
    /// 进出只经迷宫传送门。地图上无存活己方人员时自动销图，但**世界对象保留**作进度载体
    /// （层数进度存 GameComponent_MazeProgress，销图不丢进度）。
    /// </summary>
    public class MMT_MazeSite : MapParent
    {
        /// <summary>自动清理判定：仅销图不销世界对象（世界对象是全殖民地级进度的载体）。</summary>
        public override bool ShouldRemoveMapNow(out bool alsoRemoveWorldObject)
        {
            alsoRemoveWorldObject = false;
            return HasMap && !Map.mapPawns.AllPawnsSpawned.Any(
                p => p.Faction != null && p.Faction.IsPlayer && !p.Dead);
        }

        /// <summary>定时自检（双保险，与 MMT_TeleportTempSite 同模式）。</summary>
        protected override void Tick()
        {
            base.Tick();
            if ((ID + Find.TickManager.TicksGame) % 250 == 0)
                CheckRemoveMapNow();
        }
    }

    /// <summary>
    /// 迷宫进度（mmt-maze-design.md §3.2）：全殖民地共享唯一——层数、段位快照、迷宫站点引用。
    /// 任何迷宫传送门读写同一进度；重置归第 1 层并清空快照（下次进入重新取样）。
    /// 站点世界对象仅在层地图存活期间存在（无图时定期移除，实现世界地图隐藏）。
    /// </summary>
    public class GameComponent_MazeProgress : GameComponent
    {
        public static GameComponent_MazeProgress Current
        {
            get { return Verse.Current.Game?.GetComponent<GameComponent_MazeProgress>(); }
        }

        /// <summary>当前层数（≥1，存档持久化；旧存档无此字段默认 1）。</summary>
        public int currentLayer = 1;

        /// <summary>当次探险段位快照（-1 = 未取样；进入迷宫时取样，重置时清空）。</summary>
        public int snapshotTier = -1;

        /// <summary>迷宫世界对象引用（惰性 get/create）。</summary>
        private MMT_MazeSite mazeSite;

        private int ticksToNextCleanup;

        public GameComponent_MazeProgress(Game game)
        {
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref currentLayer, "currentLayer", 1);
            Scribe_Values.Look(ref snapshotTier, "snapshotTier", -1);
            Scribe_References.Look(ref mazeSite, "mazeSite");
            if (currentLayer < 1)
                currentLayer = 1;
        }

        /// <summary>空壳站点清理：层地图已销毁后站点不再担任载体，移除世界对象（隐藏语义）。</summary>
        public override void GameComponentTick()
        {
            base.GameComponentTick();
            if (--ticksToNextCleanup > 0)
                return;
            ticksToNextCleanup = 2500;
            if (mazeSite != null && (!mazeSite.Spawned || !mazeSite.HasMap))
            {
                if (mazeSite.Spawned)
                    Find.WorldObjects.Remove(mazeSite);
                mazeSite = null;
            }
        }

        /// <summary>迷宫世界对象（只读访问，不创建）。</summary>
        public MMT_MazeSite Site
        {
            get { return mazeSite; }
        }

        /// <summary>取/建迷宫站点：引用失效（被外部移除）时在基地附近找空世界格重建。
        /// 站点在世界地图上隐藏（WorldObjectDef 无图标纹理），仅作地图容器。</summary>
        public MMT_MazeSite GetOrCreateSite(Map homeMap)
        {
            if (mazeSite != null && mazeSite.Spawned)
                return mazeSite;
            mazeSite = (MMT_MazeSite)WorldObjectMaker.MakeWorldObject(MMT_MazeDefOf.MMT_MazeSite);
            PlanetTile tile;
            if (homeMap != null && homeMap.Tile.Valid
                && TileFinder.TryFindNewSiteTile(out tile, homeMap.Tile, 3, 8, true))
                mazeSite.Tile = tile;
            else if (TileFinder.TryFindRandomPlayerTile(out tile, false, null))
                mazeSite.Tile = tile;
            Find.WorldObjects.Add(mazeSite);
            return mazeSite;
        }

        /// <summary>重置迷宫：层数归 1、快照清空。图内有存活己方人员时拒绝（返回 false）。</summary>
        public bool TryReset(out string reason)
        {
            if (mazeSite != null && mazeSite.HasMap
                && mazeSite.Map.mapPawns.AllPawnsSpawned.Any(p => p.Faction != null && p.Faction.IsPlayer && !p.Dead))
            {
                reason = "迷宫内仍有殖民者，请先让他们返回";
                return false;
            }
            if (mazeSite != null && mazeSite.HasMap)
                mazeSite.CheckRemoveMapNow();
            currentLayer = 1;
            snapshotTier = -1;
            reason = null;
            return true;
        }
    }
}
