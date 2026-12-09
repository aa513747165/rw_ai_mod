using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>编队存档（移植自 PawnSquad）：数字键绑定的小人/建筑集合。</summary>
    public class DefPosSquad : IExposable
    {
        private int squadId;
        public int SquadId
        {
            get { return squadId; }
            set { squadId = value; }
        }

        public List<Thing> members = new List<Thing>();

        public IEnumerable<Thing> ValidMembers
        {
            get { return members.Where(IsEligibleForMembership); }
        }

        public bool ShouldBeSaved
        {
            get { return ValidMembers.Any(); }
        }

        public DefPosSquad()
        {
            EnsureMembersInitialized();
        }

        public void AssignMembers(IEnumerable<Thing> newMembers)
        {
            members = new List<Thing>(newMembers);
        }

        public void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving)
                RemoveInvalidSquadMembers();
            Scribe_Values.Look(ref squadId, "squadId");
            Scribe_Collections.Look(ref members, "members", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                EnsureMembersInitialized();
                RemoveInvalidSquadMembers();
            }
        }

        private static bool IsEligibleForMembership(Thing t)
        {
            return t != null && !t.Destroyed && t.Faction != null && t.Faction.IsPlayer;
        }

        private void EnsureMembersInitialized()
        {
            if (members == null)
                members = new List<Thing>();
        }

        private void RemoveInvalidSquadMembers()
        {
            members.RemoveAll(t => !IsEligibleForMembership(t));
        }
    }

    /// <summary>
    /// 编队热键处理（移植自 PawnSquadHandler）：Ctrl+数字编队/清空，数字键选中并循环跳转。
    /// </summary>
    public class DefPosSquadHandler
    {
        private const string SquadHotkeyNameBase = "MMT_DefPosSquad";
        private const int NumSquadHotkeys = 9;

        private readonly List<KeyValuePair<KeyBindingDef, int>> squadKeys = new List<KeyValuePair<KeyBindingDef, int>>();
        private readonly DefPosSquadSelector squadSelector = new DefPosSquadSelector();

        internal static bool ViewingWorldMap
        {
            get { return WorldRendererUtility.WorldRendered; }
        }

        public DefPosSquadHandler()
        {
            PrepareSquadHotkeys();
        }

        public void OnGUI()
        {
            if (Current.ProgramState != ProgramState.Playing || Event.current.type != EventType.KeyDown)
                return;
            PollSquadHotkeys(Event.current);
        }

        private void PrepareSquadHotkeys()
        {
            for (int i = 1; i < NumSquadHotkeys + 1; i++)
            {
                KeyBindingDef hotkeyDef = DefDatabase<KeyBindingDef>.GetNamedSilentFail(SquadHotkeyNameBase + i);
                if (hotkeyDef == null)
                    continue;
                squadKeys.Add(new KeyValuePair<KeyBindingDef, int>(hotkeyDef, i));
            }
        }

        private void PollSquadHotkeys(Event evt)
        {
            KeyCode pressedKey = evt.keyCode;
            if (pressedKey == KeyCode.None)
                return;
            for (int i = 0; i < squadKeys.Count; i++)
            {
                KeyBindingDef key = squadKeys[i].Key;
                KeyBindingData binding;
                if (KeyPrefs.KeyPrefsData.keyPrefs.TryGetValue(key, out binding)
                    && (pressedKey == binding.keyBindingA || pressedKey == binding.keyBindingB))
                {
                    ProcessSquadCommand(squadKeys[i].Value);
                    evt.Use();
                    return;
                }
            }
        }

        private void ProcessSquadCommand(int squadNumber)
        {
            bool assignMode = MMTDefPos.ControlIsHeld;
            DefPosSquad squad = TryFindSquad(squadNumber);
            if (assignMode)
            {
                // 按住 Ctrl：把当前选择编入该编队（世界地图取选中商队成员）
                List<Thing> newMembers = new List<Thing>();
                if (ViewingWorldMap)
                    newMembers.AddRange(EnumeratePlayerPawnsInSelectedCaravans());
                else
                    newMembers.AddRange(EnumerateSelectedPlayerThingsOnCurrentMap());
                if (newMembers.Count > 0)
                {
                    SortPawnsAndThingsByColonistBarPosition(newMembers);
                    ReassignSquadMembers(squadNumber, newMembers);
                }
                else
                {
                    ClearSquad(squadNumber);
                }
            }
            else
            {
                bool anySelected = squadSelector.TryActivateSquad(squad);
                if (!anySelected)
                    Messages.Message("MMT_DefPos_msg_squadEmpty".Translate(squadNumber), MessageTypeDefOf.RejectInput);
            }
        }

        private DefPosSquad TryFindSquad(int squadNumber)
        {
            List<DefPosSquad> squadsList = MMTDefPos.SquadData;
            if (squadsList == null)
                return null;
            for (int i = 0; i < squadsList.Count; i++)
            {
                if (squadsList[i].SquadId == squadNumber)
                    return squadsList[i];
            }
            return null;
        }

        private static IEnumerable<Pawn> EnumeratePlayerPawnsInSelectedCaravans()
        {
            foreach (WorldObject obj in Find.WorldSelector.SelectedObjects)
            {
                if (obj is Caravan car && car.Faction != null && car.Faction.IsPlayer && car.pawns != null)
                {
                    foreach (Pawn pawn in car.pawns)
                    {
                        if (pawn?.Faction != null && pawn.Faction.IsPlayer)
                            yield return pawn;
                    }
                }
            }
        }

        private static IEnumerable<Thing> EnumerateSelectedPlayerThingsOnCurrentMap()
        {
            foreach (object obj in Find.Selector.SelectedObjects)
            {
                if (obj is Thing thing && thing.Faction != null && thing.Faction.IsPlayer && (thing is Pawn || thing is Building))
                    yield return thing;
            }
        }

        /// <summary>按殖民地条顺序排序（小人优先，建筑排尾）。</summary>
        private static void SortPawnsAndThingsByColonistBarPosition(List<Thing> things)
        {
            Dictionary<Pawn, int> colonistBarIndexes = GetPawnIndexesInColonistBar();
            int GetBarIndexOrFallback(Thing t)
            {
                int idx;
                return t is Pawn p && colonistBarIndexes.TryGetValue(p, out idx) ? idx : 9999;
            }
            things.Sort((a, b) => GetBarIndexOrFallback(a).CompareTo(GetBarIndexOrFallback(b)));
        }

        private static Dictionary<Pawn, int> GetPawnIndexesInColonistBar()
        {
            Dictionary<Pawn, int> colonistBarIndexes = new Dictionary<Pawn, int>();
            int currentBarIndex = 0;
            foreach (var barEntry in Find.ColonistBar.Entries)
            {
                if (barEntry.pawn != null)
                {
                    colonistBarIndexes.Add(barEntry.pawn, currentBarIndex);
                    currentBarIndex++;
                }
            }
            return colonistBarIndexes;
        }

        internal void ReassignSquadMembers(int squadNumber, List<Thing> members)
        {
            DefPosSquad squad = TryFindSquad(squadNumber);
            if (squad == null)
            {
                squad = new DefPosSquad { SquadId = squadNumber };
                MMTDefPos.SquadData.Add(squad);
            }
            squad.AssignMembers(members);
            Messages.Message("MMT_DefPos_msg_squadAssigned".Translate(members.Count, squadNumber), MessageTypeDefOf.TaskCompletion);
        }

        internal void ClearSquad(int squadNumber)
        {
            if (MMTDefPos.SquadData.Remove(TryFindSquad(squadNumber)))
                Messages.Message("MMT_DefPos_msg_squadCleared".Translate(squadNumber), MessageTypeDefOf.TaskCompletion);
        }
    }

    /// <summary>
    /// 编队激活（移植自 PawnSquadSelector）：连续按同一编队键循环跳转
    /// 各地图聚类中心与商队等兴趣点；首次激活只全选不跳镜头。
    /// </summary>
    public class DefPosSquadSelector
    {
        // 同一编队的连按序列超时（秒），超时后视为新的首次激活
        private const float ActivationSequenceExpireTime = 3f;

        private int lastActivatedSquadId;
        private float lastActivationTime;
        // 循环起始地图（世界地图出发为 null）；跨地图跳转时保持兴趣点顺序稳定
        private int? lastStartingMapIndex;
        // 循环起始镜头位置：兴趣点按与镜头距离排序
        private IntVec3 lastStartingMapCameraPosition;
        private int interestPointIndex;

        private static Map CurrentlyViewedMap
        {
            get { return DefPosSquadHandler.ViewingWorldMap ? null : Find.CurrentMap; }
        }

        public bool TryActivateSquad(DefPosSquad squad)
        {
            Thing[] members = squad?.ValidMembers.ToArray();
            if (members != null && members.Length > 0)
            {
                bool isFirstActivationInSequence = CheckForFirstActivation(squad);
                List<GlobalTargetInfo> potentialInterestPoints =
                    EnumerateInterestPoints(members, lastStartingMapCameraPosition).ToList();
                SortInterestPointsByStartingMap(potentialInterestPoints, lastStartingMapIndex);
                // 成员全部未生成且不在任何商队：视为未分配
                if (potentialInterestPoints.Count > 0)
                {
                    GlobalTargetInfo currentInterestPoint = potentialInterestPoints[interestPointIndex % potentialInterestPoints.Count];
                    bool shouldJumpToInterestPoint = currentInterestPoint.IsWorldTarget
                                                     || !isFirstActivationInSequence
                                                     || CurrentlyViewedMap != currentInterestPoint.Map;
                    if (shouldJumpToInterestPoint)
                    {
                        CameraJumper.TryJump(currentInterestPoint);
                        interestPointIndex++;
                    }
                    IEnumerable<Thing> selectableSquadMembers = members;
                    if (!isFirstActivationInSequence)
                    {
                        // 首次激活全选当前图成员；后续激活按设置可只选兴趣点附近成员
                        selectableSquadMembers = FilterSelectableMembersByDistanceIfNeeded(selectableSquadMembers, currentInterestPoint);
                    }
                    TrySelectInterestPointSquadMembers(selectableSquadMembers, currentInterestPoint);
                    return true;
                }
            }
            return false;
        }

        private bool CheckForFirstActivation(DefPosSquad activatedSquad)
        {
            bool isFirstActivation;
            if (lastActivatedSquadId != activatedSquad.SquadId || Time.unscaledTime > lastActivationTime + ActivationSequenceExpireTime)
            {
                lastActivatedSquadId = activatedSquad.SquadId;
                interestPointIndex = 0;
                lastStartingMapIndex = CurrentlyViewedMap?.Index;
                lastStartingMapCameraPosition = Find.CurrentMap?.rememberedCameraPos?.rootPos.ToIntVec3() ?? IntVec3.Zero;
                isFirstActivation = true;
            }
            else
            {
                isFirstActivation = false;
            }
            lastActivationTime = Time.unscaledTime;
            return isFirstActivation;
        }

        /// <summary>兴趣点 = 各地图聚类中心（按镜头距离排序）+ 所在商队。</summary>
        private static IEnumerable<GlobalTargetInfo> EnumerateInterestPoints(IEnumerable<Thing> things, IntVec3 startingPosition)
        {
            float sameClusterDistance = MMTSettings.DefPosSameGroupDistance;
            Caravan[] caravans = EnumerateCaravansWithPawns(things).ToArray();
            IEnumerable<Thing> spawnedThings = things.Where(t => t != null && t.Spawned); // 已生成的成员不属于商队
            IEnumerable<IGrouping<Map, Thing>> spawnedThingsGroupedByMap = spawnedThings.GroupBy(t => t.Map);
            foreach (IGrouping<Map, Thing> group in spawnedThingsGroupedByMap)
            {
                Map map = group.Key;
                IEnumerable<IntVec3> thingPositions = group.Select(t => t.Position);
                IEnumerable<IntVec3> clusterPositions = EnumerateClusteredPositionCenters(thingPositions, sameClusterDistance, startingPosition);
                foreach (IntVec3 clusterCenterPos in clusterPositions)
                    yield return new GlobalTargetInfo(clusterCenterPos, map);
            }
            foreach (Caravan caravan in caravans)
                yield return new GlobalTargetInfo(caravan);
        }

        /// <summary>把位置按相互距离聚类（from 起点就近取种子），返回各簇中心。</summary>
        private static IEnumerable<IntVec3> EnumerateClusteredPositionCenters(
            IEnumerable<IntVec3> positions, float maxClusterMemberDistance, IntVec3 startingPosition)
        {
            List<IntVec3> positionsPool = positions.ToList();
            List<IntVec3> currentCluster = new List<IntVec3>();
            IntVec3 currentClusterBasePosition = startingPosition;
            IntVec3 TakeClosestPositionFromPool(IntVec3 basePos)
            {
                int closestIndex = GetIndexOfClosestPosition(basePos, positionsPool);
                IntVec3 closestPos = positionsPool[closestIndex];
                positionsPool.RemoveAt(closestIndex);
                return closestPos;
            }
            void PrimeCluster()
            {
                IntVec3 clusterBasePosition = TakeClosestPositionFromPool(currentClusterBasePosition);
                currentCluster.Add(clusterBasePosition);
                currentClusterBasePosition = clusterBasePosition;
            }
            bool PositionIsWithinCurrentCluster(IntVec3 pos)
            {
                return currentClusterBasePosition.InHorDistOf(pos, maxClusterMemberDistance);
            }
            while (positionsPool.Count > 0)
            {
                PrimeCluster();
                for (int i = positionsPool.Count - 1; i >= 0; i--)
                {
                    if (PositionIsWithinCurrentCluster(positionsPool[i]))
                    {
                        currentCluster.Add(positionsPool[i]);
                        positionsPool.RemoveAt(i);
                    }
                }
                yield return TryGetAveragePosition(currentCluster);
                currentCluster.Clear();
            }
        }

        private static void SortInterestPointsByStartingMap(List<GlobalTargetInfo> interestPoints, int? startingMapIndex)
        {
            int GetTargetPriority(GlobalTargetInfo t)
            {
                if (startingMapIndex.HasValue)
                    return t.Map != null && t.Map.Index == startingMapIndex ? 1 : 2;
                return t.HasWorldObject ? 1 : 2;
            }
            interestPoints.SortStable((a, b) => GetTargetPriority(a).CompareTo(GetTargetPriority(b)));
        }

        private static IEnumerable<Caravan> EnumerateCaravansWithPawns(IEnumerable<Thing> pawns)
        {
            IEnumerable<Caravan> caravans = Find.WorldObjects.Caravans;
            HashSet<Thing> searchedPawnSet = pawns.ToHashSet();
            foreach (Caravan caravan in caravans)
            {
                if (!caravan.IsPlayerControlled)
                    continue;
                bool containsAnySearchedPawn = false;
                foreach (Pawn pawn in caravan.PawnsListForReading)
                {
                    if (searchedPawnSet.Contains(pawn))
                    {
                        containsAnySearchedPawn = true;
                        break;
                    }
                }
                if (containsAnySearchedPawn)
                    yield return caravan;
            }
        }

        private static IntVec3 TryGetAveragePosition(List<IntVec3> positions)
        {
            if (positions.Count > 0)
            {
                IntVec3 sum = IntVec3.Zero;
                for (int i = 0; i < positions.Count; i++)
                    sum += positions[i];
                return new IntVec3(sum.x / positions.Count, 0, sum.z / positions.Count);
            }
            return IntVec3.Invalid;
        }

        private static int GetIndexOfClosestPosition(IntVec3 basePos, List<IntVec3> positions)
        {
            int closestPosIndex = -1;
            float closestPosDistanceSquared = float.MaxValue;
            for (int i = 0; i < positions.Count; i++)
            {
                float distanceSquared = positions[i].DistanceToSquared(basePos);
                if (distanceSquared < closestPosDistanceSquared)
                {
                    closestPosIndex = i;
                    closestPosDistanceSquared = distanceSquared;
                }
            }
            return closestPosIndex;
        }

        private static IEnumerable<Thing> FilterThingsByMap(IEnumerable<Thing> members, Map currentMap)
        {
            return members.Where(t => t.Map == currentMap);
        }

        private static IEnumerable<Thing> FilterSelectableMembersByDistanceIfNeeded(IEnumerable<Thing> squadMembers, GlobalTargetInfo interestPoint)
        {
            if (MMTSettings.DefPosJumpingSelectsNearby && interestPoint.IsMapTarget)
            {
                float maximumSelectionRadius = MMTSettings.DefPosSameGroupDistance;
                return squadMembers.Where(t => t.Position.DistanceTo(interestPoint.Cell) <= maximumSelectionRadius);
            }
            return squadMembers;
        }

        private static void TrySelectInterestPointSquadMembers(IEnumerable<Thing> squadMembers, GlobalTargetInfo interestPoint)
        {
            bool additiveSelection = MMTDefPos.ShiftIsHeld;
            if (interestPoint.HasWorldObject)
            {
                // 商队：世界地图选择
                Find.WorldSelector.ClearSelection();
                Find.WorldSelector.Select(interestPoint.WorldObject);
            }
            else
            {
                if (!additiveSelection)
                    Find.Selector.ClearSelection();
                Map currentMap = interestPoint.Map;
                if (currentMap != null)
                {
                    IEnumerable<Thing> squadMembersOnCurrentMap = FilterThingsByMap(squadMembers, currentMap);
                    foreach (Thing thing in squadMembersOnCurrentMap)
                        Find.Selector.Select(thing);
                }
            }
        }
    }
}
