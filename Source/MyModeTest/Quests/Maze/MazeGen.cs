using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace MyModeTest
{
    /// <summary>
    /// 迷宫清层判定（mmt-maze-design.md §4.3）：本层怪物生成完毕后，图上敌对战斗单位
    /// （敌对派系存活未倒地 + 无派系永久狂暴，不含中立动物）归零 → 本层已清。
    /// 判定通过在出口区生成下行传送门；BOSS 层同时在巢位生成巢穴掉落。只跑一次。
    /// </summary>
    public class MapComponent_MazeClearWatch : MapComponent
    {
        /// <summary>本层内容已生成完毕（生成结束置位，防止图刚生成怪未落位误判清层）。</summary>
        public bool populated;

        /// <summary>本层已清（下行门已生成，停止轮询）。</summary>
        public bool cleared;

        /// <summary>本层层数。</summary>
        public int layer = 1;

        /// <summary>是否 BOSS 层。</summary>
        public bool bossLayer;

        /// <summary>本层结算段位快照。</summary>
        public int snapshotTier;

        /// <summary>入口落点（返回门位置，人员进层落点）。</summary>
        public IntVec3 entryCell;

        /// <summary>出口区（下行门/BOSS 巢位）。</summary>
        public IntVec3 exitCell;

        private int ticksToNextCheck;

        public MapComponent_MazeClearWatch(Map map) : base(map)
        {
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref populated, "populated");
            Scribe_Values.Look(ref cleared, "cleared");
            Scribe_Values.Look(ref layer, "layer", 1);
            Scribe_Values.Look(ref bossLayer, "bossLayer");
            Scribe_Values.Look(ref snapshotTier, "snapshotTier");
            Scribe_Values.Look(ref entryCell, "entryCell");
            Scribe_Values.Look(ref exitCell, "exitCell");
        }

        public override void MapComponentTick()
        {
            base.MapComponentTick();
            if (!populated || cleared)
                return;
            if (--ticksToNextCheck > 0)
                return;
            ticksToNextCheck = 250;
            if (MazeGen.AnyHostileAlive(map))
                return;
            cleared = true;
            MazeGen.OnLayerCleared(map, this);
        }
    }

    /// <summary>
    /// 迷宫层生成（mmt-maze-design.md §4）：程序化迷宫布局（递归分割）+ 派系怪物
    /// （普通层 PawnGroupMaker / BOSS 层 BossPool）+ 图内门。全部 def 引用惰性解析静默回退。
    /// </summary>
    public static class MazeGen
    {
        // ==================== 敌对判定 ====================

        /// <summary>图上是否仍有敌对战斗单位（敌对派系存活未倒地，或无派系永久狂暴；不含中立动物）。</summary>
        public static bool AnyHostileAlive(Map map)
        {
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p.Downed)
                    continue;
                if (p.Faction != null && !p.Faction.IsPlayer && p.Faction.HostileTo(Faction.OfPlayer))
                    return true;
                if (p.Faction == null && p.MentalStateDef == MentalStateDefOf.ManhunterPermanent)
                    return true;
            }
            return false;
        }

        // ==================== 主流程 ====================

        /// <summary>生成层内容（只在 watch.populated = false 时调用；重复进入不重复生成）。</summary>
        public static void Populate(Map map, int layer, int snapshotTier)
        {
            MapComponent_MazeClearWatch watch = map.GetComponent<MapComponent_MazeClearWatch>();
            if (watch == null || watch.populated)
                return;
            MMT_MazeTierDef cfg = MazeTier.Cfg;
            bool bossLayer = MazeTier.IsBossLayer(layer);

            // 1. 迷宫布局（递归分割），返回房间列表
            List<CellRect> rooms = CarveMaze(map, cfg);
            IntVec3 entryCell = IntVec3.Invalid;
            IntVec3 exitCell = IntVec3.Invalid;
            PickEntryExit(map, rooms, out entryCell, out exitCell);

            // 2. 威胁与怪物
            Map homeMap = Find.AnyPlayerHomeMap;
            float threatPoints = homeMap != null ? MazeTier.ThreatPoints(homeMap, layer) : 1000f;
            Faction faction = DungeonSiteGen.PickHostFaction(threatPoints * cfg.guardBudgetFraction);
            if (faction == null)
                faction = Faction.OfMechanoids; // 回退链（§8）：敌对派系枚举为空 → 机械族
            Lord lord = null;
            if (bossLayer)
                SpawnBossLayer(map, cfg, faction, exitCell, threatPoints, layer, snapshotTier, ref lord);
            else
                SpawnGuards(map, cfg, faction, rooms, threatPoints, snapshotTier, ref lord);

            // 3. 入口返回门（下行门由清层判定生成）
            SpawnPortalNear(map, MMT_MazeDefOf.MMT_MazePortalReturn, entryCell, 6);

            // 4. 登记清层判定
            watch.layer = layer;
            watch.bossLayer = bossLayer;
            watch.snapshotTier = snapshotTier;
            watch.entryCell = entryCell;
            watch.exitCell = exitCell;
            watch.populated = true;

            Find.LetterStack.ReceiveLetter(
                "迷宫第 " + layer + " 层",
                bossLayer
                    ? "队伍抵达迷宫第 " + layer + " 层——巢穴层。强大的统领者蛰伏在最深处的巢位，击败它以开启下行之路。"
                    : "队伍抵达迷宫第 " + layer + " 层。清空本层全部敌人后，下行传送门将在出口区域出现。",
                bossLayer ? LetterDefOf.ThreatBig : LetterDefOf.NeutralEvent,
                new LookTargets(entryCell, map));
        }

        /// <summary>清层结算：BOSS 层生成巢穴掉落；出口区生成下行传送门。</summary>
        public static void OnLayerCleared(Map map, MapComponent_MazeClearWatch watch)
        {
            if (watch.bossLayer)
                SpawnBossRewards(map, watch);
            SpawnPortalNear(map, MMT_MazeDefOf.MMT_MazePortalDown, watch.exitCell, 6);
            Find.LetterStack.ReceiveLetter(
                "第 " + watch.layer + " 层已清空",
                "本层敌人已被全数清除。下行传送门已在出口区域出现，选中人员后可深入第 " + (watch.layer + 1) + " 层。",
                LetterDefOf.PositiveEvent,
                new LookTargets(watch.exitCell, map));
        }

        // ==================== 迷宫布局（递归分割） ====================

        private class MazeWallContext
        {
            public ThingDef wallDef;
            public ThingDef wallStuff;
            public int minRoomSize;
        }

        /// <summary>切出迷宫结构：先铲平区域内建筑/岩壁，再递归分割砌墙，返回房间列表。</summary>
        private static List<CellRect> CarveMaze(Map map, MMT_MazeTierDef cfg)
        {
            int size = cfg.mazeRegionSize | 1; // 奇数对齐
            size = Mathf.Min(size, Mathf.Min(map.Size.x, map.Size.z) - 20);
            if (size < cfg.minRoomSize * 2 + 1)
                size = Mathf.Min(map.Size.x, map.Size.z) - 10;
            IntVec3 center = map.Center;
            CellRect region = new CellRect(center.x - size / 2, center.z - size / 2, size, size);
            region = region.ClipInsideMap(map);

            // 铲平：区域内既有 edifice（天然岩壁/残迹）全部移除，保证连通性可控
            foreach (IntVec3 cell in region.Cells)
            {
                Building ed = cell.GetEdifice(map);
                if (ed != null)
                    ed.Destroy(DestroyMode.Vanish);
            }

            MazeWallContext ctx = new MazeWallContext
            {
                wallDef = DefDatabase<ThingDef>.GetNamedSilentFail(cfg.wallDefName ?? "Wall") ?? ThingDefOf.Wall,
                minRoomSize = Mathf.Max(7, cfg.minRoomSize),
            };
            if (ctx.wallDef != null && ctx.wallDef.MadeFromStuff)
            {
                ctx.wallStuff = cfg.wallStuffDefName.NullOrEmpty()
                    ? GenStuff.DefaultStuffFor(ctx.wallDef)
                    : DefDatabase<ThingDef>.GetNamedSilentFail(cfg.wallStuffDefName) ?? GenStuff.DefaultStuffFor(ctx.wallDef);
            }

            List<CellRect> rooms = new List<CellRect>();
            DivideRegion(map, region, rooms, ctx, 0);
            if (rooms.Count == 0)
                rooms.Add(region);
            return rooms;
        }

        /// <summary>递归分割：每次在区域内砌一道带 1~2 个门洞的隔墙，两侧各自递归；
        /// 区域小于最小房间尺寸时登记为房间。递归分割保证全局连通。</summary>
        private static void DivideRegion(Map map, CellRect rect, List<CellRect> rooms, MazeWallContext ctx, int depth)
        {
            if (depth > 12 || (rect.Width < ctx.minRoomSize * 2 && rect.Height < ctx.minRoomSize * 2))
            {
                rooms.Add(rect);
                return;
            }
            bool vertical = rect.Width >= ctx.minRoomSize * 2
                && (rect.Width > rect.Height || rect.Height < ctx.minRoomSize * 2 || Rand.Bool);
            if (vertical)
            {
                int min = rect.minX + ctx.minRoomSize;
                int max = rect.maxX - ctx.minRoomSize;
                if (min > max)
                {
                    rooms.Add(rect);
                    return;
                }
                int wallX = Rand.RangeInclusive(min, max);
                BuildWallLine(map, new IntVec3(wallX, 0, rect.minZ), new IntVec3(wallX, 0, rect.maxZ), ctx);
                DivideRegion(map, new CellRect(rect.minX, rect.minZ, wallX - rect.minX, rect.Height), rooms, ctx, depth + 1);
                DivideRegion(map, new CellRect(wallX + 1, rect.minZ, rect.maxX - wallX, rect.Height), rooms, ctx, depth + 1);
            }
            else
            {
                int min = rect.minZ + ctx.minRoomSize;
                int max = rect.maxZ - ctx.minRoomSize;
                if (min > max)
                {
                    rooms.Add(rect);
                    return;
                }
                int wallZ = Rand.RangeInclusive(min, max);
                BuildWallLine(map, new IntVec3(rect.minX, 0, wallZ), new IntVec3(rect.maxX, 0, wallZ), ctx);
                DivideRegion(map, new CellRect(rect.minX, rect.minZ, rect.Width, wallZ - rect.minZ), rooms, ctx, depth + 1);
                DivideRegion(map, new CellRect(rect.minX, wallZ + 1, rect.Width, rect.maxZ - wallZ), rooms, ctx, depth + 1);
            }
        }

        /// <summary>沿 from→to（横或竖直线）砌墙，随机留 1~2 个 2 格宽门洞。</summary>
        private static void BuildWallLine(Map map, IntVec3 from, IntVec3 to, MazeWallContext ctx)
        {
            int length = from.x == to.x ? to.z - from.z + 1 : to.x - from.x + 1;
            // 门洞起点（相对偏移），长墙给两个门洞
            List<int> gaps = new List<int>();
            int gapCount = length > ctx.minRoomSize * 3 ? 2 : 1;
            for (int i = 0; i < gapCount; i++)
            {
                int g = Rand.Range(1, Mathf.Max(2, length - 3));
                gaps.Add(g);
            }
            for (int i = 0; i < length; i++)
            {
                bool inGap = false;
                for (int g = 0; g < gaps.Count; g++)
                {
                    if (i >= gaps[g] && i <= gaps[g] + 1)
                    {
                        inGap = true;
                        break;
                    }
                }
                if (inGap)
                    continue;
                IntVec3 cell = from.x == to.x ? new IntVec3(from.x, 0, from.z + i) : new IntVec3(from.x + i, 0, from.z);
                BuildWall(map, cell, ctx);
            }
        }

        private static void BuildWall(Map map, IntVec3 cell, MazeWallContext ctx)
        {
            if (ctx.wallDef == null || !cell.InBounds(map) || !cell.Standable(map))
                return;
            if (cell.GetEdifice(map) != null)
                return;
            // 墙格内有散落物品时移开失败则跳过（防止 GenSpawn 冲突红字）
            List<Thing> things = cell.GetThingList(map);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i].def.category == ThingCategory.Item)
                    return;
            }
            GenSpawn.Spawn(ThingMaker.MakeThing(ctx.wallDef, ctx.wallStuff), cell, map);
        }

        /// <summary>入口/出口选点：入口 = 最靠南的房间，出口 = 离入口最远的房间（BOSS 巢位同出口区）。</summary>
        private static void PickEntryExit(Map map, List<CellRect> rooms, out IntVec3 entryCell, out IntVec3 exitCell)
        {
            CellRect entryRoom = rooms[0];
            foreach (CellRect r in rooms)
            {
                if (r.CenterCell.z < entryRoom.CenterCell.z)
                    entryRoom = r;
            }
            CellRect exitRoom = entryRoom;
            float best = -1f;
            foreach (CellRect r in rooms)
            {
                float d = r.CenterCell.DistanceToSquared(entryRoom.CenterCell);
                if (d > best)
                {
                    best = d;
                    exitRoom = r;
                }
            }
            entryCell = FreeCellNear(map, entryRoom.CenterCell, Mathf.Max(entryRoom.Width, entryRoom.Height) / 2 + 2);
            exitCell = FreeCellNear(map, exitRoom.CenterCell, Mathf.Max(exitRoom.Width, exitRoom.Height) / 2 + 2);
        }

        private static IntVec3 FreeCellNear(Map map, IntVec3 near, int radius)
        {
            IntVec3 cell;
            if (CellFinder.TryFindRandomSpawnCellForPawnNear(near, map, out cell, Mathf.Max(3, radius)))
                return cell;
            return near;
        }

        // ==================== 怪物生成 ====================

        /// <summary>普通层：宿主派系 PawnGroupMaker 抽组守卫（mod 单位自动在列），
        /// 分撒到各房间（入口房除外），全图一个守区 lord；类人个体按快照段位掷精英词缀。</summary>
        private static void SpawnGuards(Map map, MMT_MazeTierDef cfg, Faction faction, List<CellRect> rooms,
            float threatPoints, int snapshotTier, ref Lord lord)
        {
            if (faction == null)
                return; // 空层：清层判定立即通过，直接出行门
            float guardPoints = threatPoints * cfg.guardBudgetFraction;
            List<Pawn> guards = GenerateGuards(faction, guardPoints, map);
            if (guards.Count == 0)
                return;
            List<CellRect> spawnRooms = rooms.Where(r => r.CenterCell.z > rooms.Min(x => x.CenterCell.z) + 1).ToList();
            if (spawnRooms.Count == 0)
                spawnRooms = rooms;
            for (int i = 0; i < guards.Count; i++)
            {
                CellRect room = spawnRooms[i % spawnRooms.Count];
                IntVec3 cell = FreeCellNear(map, room.CenterCell, Mathf.Max(room.Width, room.Height) / 2 + 2);
                GenSpawn.Spawn(guards[i], cell, map);
                if (lord == null)
                    lord = LordMaker.MakeNewLord(faction,
                        new LordJob_SitePawns(faction, map.Center, Rand.RangeInclusive(2500, 5000)), map);
                lord.AddPawn(guards[i]);
                EliteAffixUtil.ApplyEliteGuard(guards[i], snapshotTier);
            }
        }

        /// <summary>BOSS 层：Boss 池按预算选取（可多只，选怪下限随层抬升）落在出口巢位；
        /// 少量护卫小队分撒沿途房间。预算系数为 0 的段位给最小兜底预算，保证 BOSS 层必有 Boss。</summary>
        private static void SpawnBossLayer(Map map, MMT_MazeTierDef cfg, Faction faction, IntVec3 chamber,
            float threatPoints, int layer, int snapshotTier, ref Lord lord)
        {
            MMT_ProgressionTierDef tierDef = ProgressionProfile.TierByIndex(Mathf.Clamp(snapshotTier, 0, 8));
            float budgetFactor = tierDef.bossBudgetFactor > 0f ? tierDef.bossBudgetFactor : 0.3f;
            float budget = threatPoints * cfg.bossBudgetFraction * budgetFactor;
            List<PawnKindDef> kinds = BossPool.PickBosses(budget, cfg.bossCountRange,
                cfg.bossPawnKindDefNames, MazeTier.MinCombatPower(snapshotTier, layer));
            Dictionary<Faction, Lord> nestLords = new Dictionary<Faction, Lord>();
            for (int i = 0; i < kinds.Count; i++)
                SpawnOneMazeBoss(map, kinds[i], faction, lord, nestLords, chamber, snapshotTier);

            // 护卫小队（30% 预算）分撒沿途房间
            if (faction != null)
            {
                List<Pawn> escorts = GenerateGuards(faction, threatPoints * 0.3f, map);
                for (int i = 0; i < escorts.Count; i++)
                {
                    IntVec3 cell = FreeCellNear(map, map.Center, map.Size.x / 3);
                    GenSpawn.Spawn(escorts[i], cell, map);
                    if (lord == null)
                        lord = LordMaker.MakeNewLord(faction,
                            new LordJob_SitePawns(faction, map.Center, Rand.RangeInclusive(2500, 5000)), map);
                    lord.AddPawn(escorts[i]);
                    EliteAffixUtil.ApplyEliteGuard(escorts[i], snapshotTier);
                }
            }
        }

        /// <summary>生成单只迷宫 Boss：派系解析、落位、lord 归属（宿主派系→守卫 lord；
        /// 独立派系→守巢 lord 共享；无派系→永久狂暴）、段位缩放与词缀。失败返回 null。</summary>
        private static Pawn SpawnOneMazeBoss(Map map, PawnKindDef kind, Faction siteFaction, Lord guardLord,
            Dictionary<Faction, Lord> nestLords, IntVec3 chamber, int snapshotTier)
        {
            Faction bossFaction = BossPool.ResolveBossFaction(kind, siteFaction);
            if (kind.RaceProps != null && kind.RaceProps.Humanlike && bossFaction == null)
                return null; // 类人 Boss 无宿主派系可挂时跳过（静默）
            Pawn boss = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, bossFaction,
                PawnGenerationContext.NonPlayer, map.Tile, mustBeCapableOfViolence: true));
            if (boss == null)
                return null;
            IntVec3 cell = FreeCellNear(map, chamber, 6);
            GenSpawn.Spawn(boss, cell, map);
            if (bossFaction != null && bossFaction == siteFaction && guardLord != null)
                guardLord.AddPawn(boss);
            else if (bossFaction == null)
                boss.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.ManhunterPermanent);
            else
            {
                Lord nestLord;
                if (!nestLords.TryGetValue(bossFaction, out nestLord))
                {
                    nestLord = LordMaker.MakeNewLord(bossFaction,
                        new LordJob_SitePawns(bossFaction, chamber, Rand.RangeInclusive(2500, 5000)), map);
                    nestLords[bossFaction] = nestLord;
                }
                nestLord.AddPawn(boss);
            }
            EliteAffixUtil.ApplyBossRank(boss, snapshotTier);
            return boss;
        }

        /// <summary>经派系 PawnGroupMaker 抽组（与副本 GenerateGuards 同口径；失败静默返回空表）。</summary>
        private static List<Pawn> GenerateGuards(Faction faction, float points, Map map)
        {
            List<Pawn> pawns = new List<Pawn>();
            if (faction?.def?.pawnGroupMakers == null)
                return pawns;
            PawnGroupKindDef groupKind = PawnGroupKindDefOf.Combat;
            if (!faction.def.pawnGroupMakers.Any(m => m.kindDef == groupKind))
                groupKind = PawnGroupKindDefOf.Settlement;
            if (!faction.def.pawnGroupMakers.Any(m => m.kindDef == groupKind))
                return pawns;
            PawnGroupMakerParms parms = new PawnGroupMakerParms
            {
                groupKind = groupKind,
                tile = map.Tile,
                faction = faction,
                inhabitants = true,
                generateFightersOnly = true,
                seed = Rand.Int,
            };
            parms.points = Mathf.Max(points, faction.def.MinPointsToGeneratePawnGroup(groupKind, parms));
            foreach (Pawn p in PawnGroupMakerUtility.GeneratePawns(parms, false))
            {
                if (p != null)
                    pawns.Add(p);
            }
            return pawns;
        }

        // ==================== 奖励与门 ====================

        /// <summary>BOSS 层巢穴掉落：复用 MMT_SitePart_BossLair 同款奖励池与档位地板，
        /// 档位随层抬升（mmt-maze-design.md §5.2）。</summary>
        private static void SpawnBossRewards(Map map, MapComponent_MazeClearWatch watch)
        {
            SitePartDef lair = DefDatabase<SitePartDef>.GetNamedSilentFail(DungeonSiteGen.BossLairPartDefName);
            StockpileRewardExtension ext = lair?.GetModExtension<StockpileRewardExtension>();
            if (ext == null)
                return;
            int tier = MazeTier.RewardTier(watch.layer);
            DungeonRewardGen.SpawnTiered(map, ext, tier, c =>
            {
                IntVec3 r;
                return CellFinder.TryFindRandomSpawnCellForPawnNear(c, map, out r, 6) ? r : IntVec3.Invalid;
            }, watch.exitCell, watch.snapshotTier);
        }

        /// <summary>在指定格附近找空位生成图内传送门。</summary>
        private static void SpawnPortalNear(Map map, ThingDef portalDef, IntVec3 near, int radius)
        {
            if (portalDef == null)
                return;
            IntVec3 cell = FreeCellNear(map, near, radius);
            GenSpawn.Spawn(ThingMaker.MakeThing(portalDef), cell, map);
        }
    }
}
