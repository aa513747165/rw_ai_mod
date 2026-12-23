using System;
using System.Collections.Generic;
using HarmonyLib;
using IsekaiDungeons;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 迷宫 BOSS 房放大（只作用于 MMT 迷宫图）：
    /// 原 mod 的 Boss 角色房与入口/普通战斗房共用 def.roomSizeRange（默认 8~12），
    /// 且 ConfigErrors 要求有顶挖岩房 roomSizeRange.max &lt;= 12 防止岩顶坍塌。
    /// 这里不改 kind.roomSizeRange（不触发原 mod ConfigErrors，也不影响普通房间），
    /// 而是在 DungeonLayoutPlan.Generate 出图后、GenStep_DungeonLayout 挖岩与放门前扩大 Boss 房 rect，
    /// 并在挖岩完成后在房内对称放置天然岩石柱（holdsRoof）支撑薄岩顶。
    /// </summary>
    public static class MazeBossRoomSize
    {
        // 与原 mod DungeonLayoutPlan.EdgeMargin 一致：房间外圈至少留 4 格实心岩壁
        private const int EdgeMargin = 4;
        // 常规房最小岩壁间距 3，拥挤兜底间距 2（同原 mod RoomGap / RelaxedRoomGap）
        private const int RoomGap = 3;
        private const int RelaxedRoomGap = 2;
        // 薄岩顶支撑半径 6.9；方格内相邻支撑点最大间距取 9 时，房内任意格到支撑点距离 <= 9/√2 ≈ 6.36 < 6.9
        private const int MaxSupportPitch = 9;

        [ThreadStatic] internal static bool InMazeLayout;

        /// <summary>
        /// 在原布局周围寻找包含原 rect、面积最大的可放矩形：不越出地图留白、不侵入其它房间岩壁间距、
        /// 不贴到非通往 BOSS 房的走廊上（避免多开雾门或截断走廊）。原 rect 完全包含在内，原有走廊口全部保留。
        /// </summary>
        public static CellRect ComputeExpandedBossRect(DungeonLayoutPlan plan, int mapSize, int targetEdge)
        {
            if (plan?.rooms == null || plan.rooms.Count == 0 || targetEdge <= 0)
                return default;

            int bossIdx = -1;
            for (int i = 0; i < plan.rooms.Count; i++)
            {
                if (plan.rooms[i].role == DungeonRoomRole.Boss)
                {
                    bossIdx = i;
                    break;
                }
            }
            if (bossIdx < 0)
                bossIdx = plan.rooms.Count - 1;

            CellRect orig = plan.rooms[bossIdx].rect;
            int size = Mathf.Max(mapSize, 60);
            CellRect interior = new CellRect(EdgeMargin, EdgeMargin, size - 2 * EdgeMargin, size - 2 * EdgeMargin);
            int maxW = Mathf.Min(targetEdge, interior.Width);
            int maxH = Mathf.Min(targetEdge, interior.Height);
            if (maxW <= orig.Width && maxH <= orig.Height)
                return orig;

            var otherRooms = new List<CellRect>();
            for (int i = 0; i < plan.rooms.Count; i++)
                if (i != bossIdx)
                    otherRooms.Add(plan.rooms[i].rect);

            var nonBossCorridors = new List<CellRect>();
            if (plan.corridors != null)
            {
                for (int i = 0; i < plan.corridors.Count; i++)
                {
                    CellRect leg = plan.corridors[i];
                    // 已经与旧 BOSS 房相交的走廊腿本来就是进 BOSS 房的路，允许外扩合并；其余走廊腿不贴边
                    if (!leg.Overlaps(orig))
                        nonBossCorridors.Add(leg);
                }
            }

            for (int pass = 0; pass < 2; pass++)
            {
                int gap = pass == 0 ? RoomGap : RelaxedRoomGap;
                CellRect best = orig;
                long bestArea = orig.Width * (long)orig.Height;
                int bestCenterShift = int.MaxValue;

                for (int w = orig.Width; w <= maxW; w++)
                {
                    int xMin = Mathf.Max(interior.minX, orig.maxX - w + 1);
                    int xMax = Mathf.Min(interior.maxX - w + 1, orig.minX);
                    for (int x = xMin; x <= xMax; x++)
                    {
                        for (int h = orig.Height; h <= maxH; h++)
                        {
                            int zMin = Mathf.Max(interior.minZ, orig.maxZ - h + 1);
                            int zMax = Mathf.Min(interior.maxZ - h + 1, orig.minZ);
                            for (int z = zMin; z <= zMax; z++)
                            {
                                var candidate = new CellRect(x, z, w, h);
                                if (!IsRoomGapClear(candidate, otherRooms, gap))
                                    continue;
                                CellRect ring = candidate.ExpandedBy(1);
                                bool clipsCorridor = false;
                                for (int c = 0; c < nonBossCorridors.Count; c++)
                                {
                                    if (ring.Overlaps(nonBossCorridors[c]))
                                    {
                                        clipsCorridor = true;
                                        break;
                                    }
                                }
                                if (clipsCorridor)
                                    continue;

                                long area = w * (long)h;
                                int shift = Mathf.Abs(candidate.CenterCell.x - orig.CenterCell.x)
                                            + Mathf.Abs(candidate.CenterCell.z - orig.CenterCell.z);
                                if (area > bestArea || (area == bestArea && shift < bestCenterShift))
                                {
                                    best = candidate;
                                    bestArea = area;
                                    bestCenterShift = shift;
                                }
                            }
                        }
                    }
                }

                if (bestArea > orig.Width * (long)orig.Height)
                    return best;
            }

            return orig;
        }

        private static bool IsRoomGapClear(CellRect candidate, List<CellRect> otherRooms, int gap)
        {
            CellRect grown = candidate.ExpandedBy(gap);
            for (int i = 0; i < otherRooms.Count; i++)
            {
                if (grown.Overlaps(otherRooms[i]))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// 计算沿单轴放置的支撑柱坐标（房内绝对格坐标）：把两侧外墙支撑格（min-1 与 min+size）之间等分为
        /// 不超过 MaxSupportPitch 的若干段，保证任意房间格到最近支撑柱或外墙的欧氏距离 &lt; 6.9 且路径全在有顶格内。
        /// </summary>
        public static List<int> ComputePillarPositions(int min, int size)
        {
            var result = new List<int>();
            if (size <= 0)
                return result;
            int span = size + 1;
            int segments = Mathf.Max(1, Mathf.CeilToInt(span / (float)MaxSupportPitch));
            for (int i = 1; i < segments; i++)
            {
                int pos = Mathf.RoundToInt(min - 1 + span * i / (float)segments);
                pos = Mathf.Clamp(pos, min + 1, min + size - 2);
                if (!result.Contains(pos))
                    result.Add(pos);
            }
            return result;
        }

        /// <summary>
        /// 挖岩与放门完成后给放大的 BOSS 房补天然岩石柱。放在原 Layout(410) 末尾，
        /// 早于入口(420)、装饰(425)、刷怪(430)：装饰与刷怪都走可站立/空格检测，会自动避开柱格。
        /// </summary>
        public static void PlaceBossRoomRoofPillars(Map map)
        {
            if (map == null)
                return;
            DungeonContext.Resolve(map, out DungeonKindDef kind, out _);
            if (kind != null && kind.layoutMode != DungeonLayoutMode.Carve)
                return;

            DungeonMapComponent comp = map.GetComponent<DungeonMapComponent>();
            if (comp?.rooms == null || comp.rooms.Count == 0)
                return;

            DungeonRoom bossRoom = null;
            for (int i = 0; i < comp.rooms.Count; i++)
            {
                if (comp.rooms[i].role == DungeonRoomRole.Boss)
                {
                    bossRoom = comp.rooms[i];
                    break;
                }
            }
            bossRoom ??= comp.rooms[comp.rooms.Count - 1];

            CellRect r = bossRoom.rect;
            if (r.Width <= 12 && r.Height <= 12)
                return;
            List<int> xs = ComputePillarPositions(r.minX, r.Width);
            List<int> zs = ComputePillarPositions(r.minZ, r.Height);
            if (xs.Count == 0 || zs.Count == 0)
                return;

            ThingDef rockDef = ResolveNaturalRockDef(map);
            if (rockDef == null)
                return;
            ThingDef stuff = rockDef.MadeFromStuff ? GenStuff.DefaultStuffFor(rockDef) : null;

            for (int xi = 0; xi < xs.Count; xi++)
            {
                for (int zi = 0; zi < zs.Count; zi++)
                {
                    IntVec3 cell = new IntVec3(xs[xi], 0, zs[zi]);
                    if (!cell.InBounds(map) || cell.GetEdifice(map) != null)
                        continue;
                    Thing pillar = ThingMaker.MakeThing(rockDef, stuff);
                    GenSpawn.Spawn(pillar, cell, map, Rot4.North, WipeMode.Vanish);
                }
            }
        }

        private static ThingDef ResolveNaturalRockDef(Map map)
        {
            List<Thing> all = map.listerThings?.AllThings;
            if (all == null)
                return ThingDefOf.Wall;
            for (int i = 0; i < all.Count; i++)
            {
                ThingDef d = all[i]?.def;
                if (d?.building != null && d.building.isNaturalRock && d.holdsRoof
                    && d.passability == Traversability.Impassable && d.size.x == 1 && d.size.z == 1)
                    return d;
            }
            return ThingDefOf.Wall;
        }
    }

    /// <summary>标记当前正处于 MMT 迷宫的 GenStep_DungeonLayout 内，供纯静态布局方法识别归属。</summary>
    [HarmonyPatch(typeof(GenStep_DungeonLayout), "Generate")]
    public static class Patch_Maze_BossRoomLayoutScope
    {
        public static void Prefix(Map map, out bool __state)
        {
            __state = MazeBossRoomSize.InMazeLayout;
            MazeBossRoomSize.InMazeLayout = MMTMazeBridge.IsMazeMap(map);
        }

        // 12×12 及以下由原生薄岩顶支撑；仅手动调大到 >12 时才需要补岩石柱
        public static void Postfix(Map map)
        {
            if (MMTMazeBridge.IsMazeMap(map) && MazeTier.Cfg.bossRoomSize > 12)
                MazeBossRoomSize.PlaceBossRoomRoofPillars(map);
        }

        public static void Finalizer(bool __state)
        {
            MazeBossRoomSize.InMazeLayout = __state;
        }
    }

    /// <summary>在挖岩前替换 Boss 角色房的 rect；原 GenStep 后续 BuildInsideGrid / CarvePlan / PlaceDoors 全部自动用新尺寸。</summary>
    [HarmonyPatch(typeof(DungeonLayoutPlan), "Generate")]
    public static class Patch_Maze_BossRoomPlanExpand
    {
        public static void Postfix(DungeonLayoutPlan __result, int mapSize, DungeonKindDef def)
        {
            if (!MazeBossRoomSize.InMazeLayout || __result == null)
                return;
            if (def != null && def.layoutMode != DungeonLayoutMode.Carve)
                return;
            int target = MazeTier.Cfg.bossRoomSize;
            if (target <= 8 || __result.rooms == null || __result.rooms.Count == 0)
                return;

            for (int i = 0; i < __result.rooms.Count; i++)
            {
                DungeonRoom room = __result.rooms[i];
                if (room.role != DungeonRoomRole.Boss)
                    continue;
                CellRect expanded = MazeBossRoomSize.ComputeExpandedBossRect(__result, mapSize, target);
                if (expanded.Width > 0 && expanded.Height > 0)
                    room.rect = expanded;
                break;
            }
        }
    }
}
