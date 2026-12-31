using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 新开局在初始家园地图随机生成一个迷宫传送门（MMT_MazePortal），且该座不可拆卸/不可重新安装。
    /// 挂点选 GameComponentUtility.StartedNewGame（仅 InitNewGame 末尾调用一次，读档不触发，
    /// 此时初始地图已生成完毕、殖民者已落位、CurrentMap 已指向初始基地）；
    /// 不可拆卸通过 CompMazePortal.starterIndestructible 实例标记随档持久化，只限制开局赠送的这一座，
    /// 玩家研究后自建的迷宫传送门仍可正常拆除与重新安装。
    /// </summary>
    public static class StarterMazePortalUtility
    {
        public const string IndestructibleReason = "初始迷宫传送门不可拆卸、不可重新安装";

        public static bool IsStarterPortal(Thing t)
        {
            if (t == null || t.def != MMT_MazeDefOf.MMT_MazePortal)
                return false;
            CompMazePortal comp = t.TryGetComp<CompMazePortal>();
            return comp != null && comp.starterIndestructible;
        }

        public static void SpawnOnStarterMap()
        {
            Map homeMap = null;
            for (int i = 0; i < Find.Maps.Count; i++)
            {
                Map m = Find.Maps[i];
                if (m != null && m.IsPlayerHome)
                {
                    homeMap = m;
                    break;
                }
            }
            if (homeMap == null || !homeMap.Center.InBounds(homeMap))
                return;

            // 幂等保护：初始图上已有赠送传送门则不再重复生成
            List<Thing> existing = homeMap.listerThings.ThingsOfDef(MMT_MazeDefOf.MMT_MazePortal);
            for (int i = 0; i < existing.Count; i++)
            {
                if (IsStarterPortal(existing[i]))
                    return;
            }

            if (!TryFindSpawnCell(homeMap, out IntVec3 cell))
            {
                Log.Warning("[MMT] 初始地图未找到合适空地放置赠送迷宫传送门，跳过生成");
                return;
            }

            Building portal = (Building)ThingMaker.MakeThing(MMT_MazeDefOf.MMT_MazePortal);
            portal.SetFaction(Faction.OfPlayer);
            CompMazePortal comp = portal.TryGetComp<CompMazePortal>();
            if (comp != null)
                comp.starterIndestructible = true;
            GenSpawn.Spawn(portal, cell, homeMap, Rot4.North, WipeMode.VanishOrMoveAside);

            Messages.Message("基地附近出现了一座迷宫传送门（初始赠送，不可拆卸）：可直接派遣殖民者进入地下迷宫",
                new LookTargets(portal), MessageTypeDefOf.PositiveEvent, false);
        }

        /// <summary>在初始落点附近（半径 8~32 格优先，避开迷雾）随机选 3×3 空地；
        /// 找不到再放宽到全图任意空地兜底。</summary>
        private static bool TryFindSpawnCell(Map map, out IntVec3 result)
        {
            result = IntVec3.Invalid;
            IntVec3 center = MapGenerator.PlayerStartSpot;
            if (!center.IsValid || !center.InBounds(map))
                center = map.Center;

            List<IntVec3> nearCandidates = new List<IntVec3>();
            foreach (IntVec3 c in GenRadial.RadialCellsAround(center, 32f, true))
            {
                if (c.DistanceTo(center) < 8f || !IsValidFootprintCenter(c, map, requireUnfogged: true))
                    continue;
                nearCandidates.Add(c);
            }
            if (nearCandidates.Count > 0)
            {
                result = nearCandidates.RandomElement();
                return true;
            }

            // 近处无空地：全图随机采样兜底（允许迷雾，避免无门可用）
            for (int attempt = 0; attempt < 4000; attempt++)
            {
                IntVec3 c = new IntVec3(Rand.Range(3, map.Size.x - 3), 0, Rand.Range(3, map.Size.z - 3));
                if (IsValidFootprintCenter(c, map, requireUnfogged: false))
                {
                    result = c;
                    return true;
                }
            }
            return false;
        }

        /// <summary>以 center 为中心的 3×3 全部格子：在界内（离地图边缘留边）、可站立、
        /// 无其它建筑/小人占位；requireUnfogged 时还要求不在迷雾中。</summary>
        private static bool IsValidFootprintCenter(IntVec3 center, Map map, bool requireUnfogged)
        {
            if (!center.InBounds(map) || center.x < 2 || center.z < 2
                || center.x >= map.Size.x - 2 || center.z >= map.Size.z - 2)
                return false;
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    IntVec3 c = new IntVec3(center.x + dx, 0, center.z + dz);
                    if (!c.Standable(map) || c.GetFirstBuilding(map) != null || c.GetFirstPawn(map) != null)
                        return false;
                    if (requireUnfogged && c.Fogged(map))
                        return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(GameComponentUtility), nameof(GameComponentUtility.StartedNewGame))]
    public static class Patch_StarterMazePortal_StartedNewGame
    {
        public static void Postfix()
        {
            StarterMazePortalUtility.SpawnOnStarterMap();
        }
    }

    /// <summary>拆除许可：开局赠送的迷宫传送门不可拆除（含 godMode 也拦截，防误拆）。</summary>
    [HarmonyPatch(typeof(Building), nameof(Building.DeconstructibleBy))]
    public static class Patch_StarterMazePortal_DeconstructibleBy
    {
        public static void Postfix(Building __instance, ref AcceptanceReport __result)
        {
            if (StarterMazePortalUtility.IsStarterPortal(__instance))
                __result = new AcceptanceReport(StarterMazePortalUtility.IndestructibleReason);
        }
    }

    [HarmonyPatch(typeof(Designator_Deconstruct), nameof(Designator_Deconstruct.CanDesignateThing))]
    public static class Patch_StarterMazePortal_DeconstructDesignator
    {
        public static void Postfix(Thing t, ref AcceptanceReport __result)
        {
            if (StarterMazePortalUtility.IsStarterPortal(t))
                __result = new AcceptanceReport(StarterMazePortalUtility.IndestructibleReason);
        }
    }

    [HarmonyPatch(typeof(Designator_Uninstall), nameof(Designator_Uninstall.CanDesignateThing))]
    public static class Patch_StarterMazePortal_UninstallDesignator
    {
        public static void Postfix(Thing t, ref AcceptanceReport __result)
        {
            if (StarterMazePortalUtility.IsStarterPortal(t))
                __result = new AcceptanceReport(StarterMazePortalUtility.IndestructibleReason);
        }
    }

    [HarmonyPatch(typeof(WorkGiver_Uninstall), nameof(WorkGiver_Uninstall.HasJobOnThing))]
    public static class Patch_StarterMazePortal_UninstallWorkGiver
    {
        public static void Postfix(Thing t, ref bool __result)
        {
            if (__result && StarterMazePortalUtility.IsStarterPortal(t))
                __result = false;
        }
    }

    [HarmonyPatch(typeof(WorkGiver_Deconstruct), nameof(WorkGiver_Deconstruct.HasJobOnThing))]
    public static class Patch_StarterMazePortal_DeconstructWorkGiver
    {
        public static void Postfix(Thing t, ref bool __result)
        {
            if (__result && StarterMazePortalUtility.IsStarterPortal(t))
                __result = false;
        }
    }

    /// <summary>开局赠送传送门的财富豁免：WealthWatcher 统计建筑财富时读 MarketValueIgnoreHp，
    /// 这里只把该 Stat 的值归零（不计入财富与 EDL 财富锚），不改 MarketValue 本身（面板市价显示不变）。
    /// 只作用于开局赠送的那一座，玩家自建的迷宫传送门照常计入财富。</summary>
    public class StatPart_StarterPortalWealthZero : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            if (StarterMazePortalUtility.IsStarterPortal(req.Thing))
                val = 0f;
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (StarterMazePortalUtility.IsStarterPortal(req.Thing))
                return "初始赠送传送门：不计入财富 → 0";
            return null;
        }
    }

    [StaticConstructorOnStartup]
    public static class StatPart_StarterPortalWealthZeroInstaller
    {
        static StatPart_StarterPortalWealthZeroInstaller()
        {
            StatDef stat = StatDefOf.MarketValueIgnoreHp;
            if (stat == null || stat.parts == null)
                return;
            for (int i = 0; i < stat.parts.Count; i++)
            {
                if (stat.parts[i] is StatPart_StarterPortalWealthZero)
                    return;
            }
            stat.parts.Add(new StatPart_StarterPortalWealthZero());
        }
    }
}
