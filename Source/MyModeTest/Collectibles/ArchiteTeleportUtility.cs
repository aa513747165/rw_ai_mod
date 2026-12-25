using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>超凡跨图/本图传送共用工具（处理商队成员、未生成 pawn 与安全落点）。</summary>
    public static class ArchiteTeleportUtility
    {
        public static Map FindHomeMap(Map preferred = null)
        {
            if (preferred != null && preferred.IsPlayerHome)
                return preferred;
            Map anyHome = Find.AnyPlayerHomeMap;
            if (anyHome != null)
                return anyHome;
            return preferred;
        }

        public static IntVec3 LandingCell(Map map, IntVec3 preferred)
        {
            if (map == null)
                return IntVec3.Invalid;
            IntVec3 center = preferred.IsValid && preferred.InBounds(map) ? preferred : map.Center;
            IntVec3 free = CompTeleportPad.FindFreeCellNear(map, center, 12);
            if (free.IsValid)
                return free;
            return CellFinder.TryFindRandomSpawnCellForPawnNear(center, map, out IntVec3 cell, 12) ? cell : center;
        }

        public static void TeleportPawns(IList<Pawn> pawns, Map targetMap, IntVec3 nearCell)
        {
            if (targetMap == null || pawns == null || pawns.Count == 0)
                return;
            List<Pawn> valid = new List<Pawn>();
            foreach (Pawn pawn in pawns)
            {
                if (pawn == null || pawn.Dead || pawn.Destroyed)
                    continue;
                Caravan caravan = pawn.GetCaravan();
                if (caravan != null)
                {
                    caravan.RemovePawn(pawn);
                    if (caravan.PawnsListForReading.Count == 0 && !caravan.Destroyed)
                        caravan.Destroy();
                }
                valid.Add(pawn);
            }
            if (valid.Count == 0)
                return;
            IntVec3 landing = LandingCell(targetMap, nearCell);
            TeleportPadUtility.TeleportPawnsTo(valid, targetMap, landing);
        }

        public static bool TeleportHome(IList<Pawn> pawns, Map preferredHome = null)
        {
            Map home = FindHomeMap(preferredHome);
            if (home == null || pawns == null)
                return false;
            List<Pawn> toMove = new List<Pawn>();
            foreach (Pawn p in pawns)
            {
                if (p != null && !p.Dead && p.Map != home)
                    toMove.Add(p);
            }
            if (toMove.Count == 0)
                return false;
            TeleportPawns(toMove, home, home.Center);
            return true;
        }

        public static List<Pawn> NearbyFriendlies(Pawn user, float radius, int maxCount = 0, bool includeSelf = true)
        {
            List<Pawn> result = new List<Pawn>();
            if (user == null)
                return result;
            if (includeSelf)
                result.Add(user);
            if (user.Map != null && radius > 0f)
            {
                List<Pawn> colonists = user.Map.mapPawns.FreeColonistsSpawned;
                for (int i = 0; i < colonists.Count; i++)
                {
                    Pawn p = colonists[i];
                    if (p == null || p.Dead || p == user)
                        continue;
                    if (p.Position.DistanceTo(user.Position) <= radius)
                        result.Add(p);
                }
            }
            if (maxCount > 0 && result.Count > maxCount)
                result.RemoveRange(maxCount, result.Count - maxCount);
            return result;
        }

        public static void OpenTeammateMenu(Pawn user, string title, Func<Pawn, bool> filter, Action<Pawn> onPick, bool allowSelf = true)
        {
            List<Pawn> candidates = new List<Pawn>();
            HashSet<int> seen = new HashSet<int>();
            foreach (Map map in Find.Maps)
            {
                List<Pawn> pawns = map.mapPawns.AllPawns;
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p == null || p.Dead || p.Faction == null || !p.Faction.IsPlayer || !p.RaceProps.Humanlike)
                        continue;
                    if (!allowSelf && p == user)
                        continue;
                    if (filter != null && !filter(p))
                        continue;
                    if (seen.Add(p.thingIDNumber))
                        candidates.Add(p);
                }
            }
            if (Find.WorldObjects != null)
            {
                foreach (Caravan caravan in Find.WorldObjects.Caravans)
                {
                    if (caravan == null || caravan.Faction != Faction.OfPlayer)
                        continue;
                    List<Pawn> members = caravan.PawnsListForReading;
                    for (int i = 0; i < members.Count; i++)
                    {
                        Pawn p = members[i];
                        if (p == null || p.Dead || (!allowSelf && p == user))
                            continue;
                        if (filter != null && !filter(p))
                            continue;
                        if (seen.Add(p.thingIDNumber))
                            candidates.Add(p);
                    }
                }
            }

            if (candidates.Count == 0)
            {
                Messages.Message("没有符合条件的队友可以传送。", MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            candidates.Sort((a, b) => string.CompareOrdinal(a.LabelShort, b.LabelShort));
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (Pawn p in candidates)
            {
                string where = p.Map != null ? p.Map.Parent.Label : (p.GetCaravan()?.Label ?? "世界地图");
                string line = $"{p.LabelShort}（{where}）";
                Pawn captured = p;
                options.Add(new FloatMenuOption(line, delegate { onPick(captured); }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
    }
}
