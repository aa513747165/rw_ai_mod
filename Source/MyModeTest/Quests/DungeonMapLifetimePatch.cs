using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 副本 Site 存活期间不回收其地图：原版玩家离场后 ShouldRemoveMapNow 返回 true 且 alsoRemoveWorldObject=false 时，
    /// MapParent.CheckRemoveMapNow 只 DeinitAndRemoveMap 而保留 Site（30 天 TimeoutComp 到期才销毁），
    /// 玩家重进会重新 PostMapGenerate 再刷一份守卫/Boss/奖励。
    /// 这里令 __result=false 保住地图；Site 30 天到期 Destroy 时由 MapParent.PostRemove 自动 DeinitAndRemoveMap 正常回收，不会永久泄漏。
    /// </summary>
    [HarmonyPatch(typeof(Site), nameof(Site.ShouldRemoveMapNow))]
    public static class DungeonMapLifetimePatch
    {
        public static void Postfix(Site __instance, ref bool __result, ref bool alsoRemoveWorldObject)
        {
            if (!__result || alsoRemoveWorldObject || __instance == null || __instance.parts == null)
                return;
            for (int i = 0; i < __instance.parts.Count; i++)
            {
                SitePart p = __instance.parts[i];
                if (p?.def == null)
                    continue;
                if (p.def.Worker is SitePartWorker_MMT_Dungeon
                    || p.def.GetModExtension<DungeonLayoutExtension>() != null)
                {
                    __result = false;
                    alsoRemoveWorldObject = false;
                    return;
                }
            }
        }
    }

    /// <summary>
    /// 副本跨地图防重刷账本（随 Game 存档持久化）：记录已生成过守卫/Boss/奖励的 Site.ID。
    /// 即便外部模组/传送逻辑强制重建同一 Site 的地图，也不会重复发放一份内容。
    /// </summary>
    public class GameComponent_DungeonSpawnState : GameComponent
    {
        private List<int> spawnedSiteIds = new List<int>();
        private HashSet<int> spawnedSet;

        public GameComponent_DungeonSpawnState(Game game)
        {
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref spawnedSiteIds, "spawnedSiteIds", LookMode.Value);
            if (spawnedSiteIds == null)
                spawnedSiteIds = new List<int>();
            if (spawnedSet == null || Scribe.mode == LoadSaveMode.PostLoadInit)
                spawnedSet = new HashSet<int>(spawnedSiteIds);
        }

        /// <summary>首次生成返回 true 并登记 site.ID；同一 Site 已登记过返回 false。Game/组件缺失时兜底 true 不阻塞生成。</summary>
        public static bool TryMarkGenerated(Site site)
        {
            if (site == null || Current.Game == null)
                return true;
            GameComponent_DungeonSpawnState comp = Current.Game.GetComponent<GameComponent_DungeonSpawnState>();
            if (comp == null)
                return true;
            if (comp.spawnedSet == null)
                comp.spawnedSet = new HashSet<int>(comp.spawnedSiteIds ?? new List<int>());
            if (!comp.spawnedSet.Add(site.ID))
                return false;
            if (!comp.spawnedSiteIds.Contains(site.ID))
                comp.spawnedSiteIds.Add(site.ID);
            return true;
        }
    }
}
