using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 防御位存档基类（移植自 PawnSavedPositions）：每名小人按地图保存 4 个槽位；
    /// 引力舰起飞时甲板槽位记为相对引擎偏移随船携带，降落按船旋转恢复。
    /// </summary>
    public abstract class DefPosSavedPositions : IExposable
    {
        public const int NumStoredPositions = 4;

        public Pawn Owner
        {
            get { return owner; }
        }

        public bool ShouldBeSaved
        {
            get { return owner != null && !owner.Destroyed && owner.Faction == Faction.OfPlayer; }
        }

        private Pawn owner;
        private List<ShipSlot> travellingSlots;
        private Dictionary<Map, List<IntVec3>> savedPositions = new Dictionary<Map, List<IntVec3>>();
        private List<MapPositionSet> tempPositionSavingList;

        /// <summary>引力舰起飞：落在甲板地基上的槽位转为随船携带的相对偏移。</summary>
        internal void LiftDeckSlots(Map map, IntVec3 origin, Gravship ship)
        {
            List<IntVec3> positions;
            if (!savedPositions.TryGetValue(map, out positions))
                return;
            for (int slot = 0; slot < positions.Count; slot++)
            {
                if (!positions[slot].IsValid)
                    continue;
                IntVec3 local = positions[slot] - origin;
                if (!ship.Foundations.ContainsKey(local))
                    continue;
                if (travellingSlots == null)
                    travellingSlots = new List<ShipSlot>();
                travellingSlots.Add(new ShipSlot { engineId = ship.Engine.thingIDNumber, slot = slot, offset = local });
                positions[slot] = IntVec3.Invalid;
            }
        }

        /// <summary>引力舰降落：随船槽位按新原点与船旋转恢复（仍在甲板地基上才恢复）。</summary>
        internal void LandDeckSlots(Map map, IntVec3 origin, Gravship ship)
        {
            if (travellingSlots == null)
                return;
            for (int i = travellingSlots.Count - 1; i >= 0; i--)
            {
                ShipSlot entry = travellingSlots[i];
                if (entry == null || entry.engineId != ship.Engine.thingIDNumber)
                    continue;
                IntVec3 local = PrefabUtility.GetAdjustedLocalPosition(entry.offset, ship.Rotation);
                IntVec3 cell = origin + local;
                if (entry.slot >= 0 && entry.slot < NumStoredPositions && cell.InBounds(map) && ship.Foundations.ContainsKey(local))
                {
                    List<IntVec3> positions;
                    if (!savedPositions.TryGetValue(map, out positions))
                        positions = ResetSavedPositionsForMap(map);
                    positions[entry.slot] = cell;
                }
                travellingSlots.RemoveAt(i);
            }
        }

        public class ShipSlot : IExposable
        {
            public int engineId, slot;
            public IntVec3 offset;

            public void ExposeData()
            {
                Scribe_Values.Look(ref engineId, "engineId");
                Scribe_Values.Look(ref slot, "slot");
                Scribe_Values.Look(ref offset, "offset");
            }
        }

        public void ExposeData()
        {
            Scribe_References.Look(ref owner, "owner");
            Scribe_Collections.Look(ref travellingSlots, "travellingDeckSlots", LookMode.Deep);
            LoadSaveMode mode = Scribe.mode;
            if (mode == LoadSaveMode.Saving)
            {
                // 先转列表存档（嵌套列表不能作为字典值直接序列化）
                tempPositionSavingList = MapPositionSet.ListFromDictionary(savedPositions);
            }
            Scribe_Collections.Look(ref tempPositionSavingList, "positions", LookMode.Deep);
            if (mode == LoadSaveMode.PostLoadInit)
            {
                savedPositions = MapPositionSet.ListToDictionary(tempPositionSavingList);
                tempPositionSavingList = null;
            }
        }

        internal void AssignOwner(Pawn newOwner)
        {
            owner = newOwner;
        }

        internal void OnMapDiscarded(Map map)
        {
            savedPositions.Remove(map);
        }

        protected bool HasSavedPosition(int slot)
        {
            return GetPosition(slot).IsValid;
        }

        protected IntVec3 GetPosition(int slot)
        {
            CheckOwnerSpawned();
            List<IntVec3> positions;
            return savedPositions.TryGetValue(owner.Map, out positions)
                ? positions[slot]
                : IntVec3.Invalid;
        }

        protected void SetPosition(int slot, IntVec3 position)
        {
            CheckOwnerSpawned();
            List<IntVec3> positions;
            if (!savedPositions.TryGetValue(owner.Map, out positions))
                positions = ResetSavedPositionsForMap(owner.Map);
            positions[slot] = position;
        }

        protected void DiscardPosition(int slot)
        {
            SetPosition(slot, IntVec3.Invalid);
        }

        private void CheckOwnerSpawned()
        {
            if (!owner.Spawned)
                throw new InvalidOperationException(
                    $"无法在 owner（{owner.ToStringSafe()}）未生成时访问防御位。");
        }

        private List<IntVec3> ResetSavedPositionsForMap(Map map)
        {
            List<IntVec3> positions = new List<IntVec3>(Enumerable.Repeat(IntVec3.Invalid, NumStoredPositions));
            savedPositions[map] = positions;
            return positions;
        }

        /// <summary>存档容器：把「地图 → 槽位列表」字典转成可序列化结构。</summary>
        public class MapPositionSet : IExposable
        {
            public static List<MapPositionSet> ListFromDictionary(Dictionary<Map, List<IntVec3>> dict)
            {
                bool MapIsRegistered(Map map) { return Find.Maps == null || Find.Maps.Contains(map); }

                return new List<MapPositionSet>(dict
                    .Where(kv => MapIsRegistered(kv.Key))
                    .Select(kv => new MapPositionSet { Map = kv.Key, Positions = kv.Value }));
            }

            public static Dictionary<Map, List<IntVec3>> ListToDictionary(List<MapPositionSet> list)
            {
                Dictionary<Map, List<IntVec3>> dict = new Dictionary<Map, List<IntVec3>>();
                if (list == null)
                    return dict;
                foreach (MapPositionSet set in list)
                {
                    if (set?.Map == null || dict.ContainsKey(set.Map))
                        continue;
                    set.NormalizeLoadedList();
                    dict.Add(set.Map, set.Positions);
                }
                return dict;
            }

            private Map map;
            public Map Map
            {
                get { return map; }
                set { map = value; }
            }

            private List<IntVec3> positions;
            public List<IntVec3> Positions
            {
                get { return positions; }
                set { positions = value; }
            }

            public void ExposeData()
            {
                Scribe_References.Look(ref map, "map");
                Scribe_Collections.Look(ref positions, "positions", LookMode.Value);
                if (Scribe.mode == LoadSaveMode.PostLoadInit)
                    NormalizeLoadedList();
            }

            private void NormalizeLoadedList()
            {
                if (positions == null)
                    positions = new List<IntVec3>();
                while (positions.Count > NumStoredPositions)
                    positions.RemoveAt(positions.Count - 1);
                while (positions.Count < NumStoredPositions)
                    positions.Add(IntVec3.Invalid);
            }

            public override string ToString()
            {
                return $"[{map?.Index.ToStringSafe()} {(positions != null ? string.Join(", ", positions) : "null")}]";
            }
        }
    }
}
