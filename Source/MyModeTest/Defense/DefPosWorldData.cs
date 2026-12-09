using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 防御位存档组件（移植自 WorldData）：高级模式开关、最后使用槽位、
    /// 每名小人的防御位 handler、编队列表。自动实例化。
    /// </summary>
    public class WorldComponent_MMTDefense : WorldComponent
    {
        public bool advancedModeEnabled;
        public bool AdvancedModeEnabled
        {
            get { return advancedModeEnabled; }
            set { advancedModeEnabled = value; }
        }

        public int lastAdvancedControlUsed;
        public int LastAdvancedControlUsed
        {
            get { return lastAdvancedControlUsed; }
            set { lastAdvancedControlUsed = value; }
        }

        public List<DefPosSquad> pawnSquads = new List<DefPosSquad>();
        public List<DefPosSquad> PawnSquads
        {
            get { return pawnSquads; }
            set { pawnSquads = value; }
        }

        private Dictionary<Pawn, DefPosHandler> handlers = new Dictionary<Pawn, DefPosHandler>();
        private List<DefPosHandler> tempHandlerSavingList;

        public WorldComponent_MMTDefense(World world) : base(world)
        {
        }

        public DefPosHandler GetOrAddPawnHandler(Pawn pawn)
        {
            DefPosHandler handler = handlers.TryGetValue(pawn);
            if (handler == null)
            {
                handler = new DefPosHandler();
                handler.AssignOwner(pawn);
                handlers.Add(pawn, handler);
            }
            return handler;
        }

        public override void ExposeData()
        {
            LoadSaveMode mode = Scribe.mode;
            Scribe_Values.Look(ref advancedModeEnabled, "advancedModeEnabled");
            Scribe_Values.Look(ref lastAdvancedControlUsed, "lastAdvancedControlUsed");
            if (mode == LoadSaveMode.Saving)
            {
                // 转列表存档，读档时从 handler 反查 pawn 键
                tempHandlerSavingList = HandlerListFromDictionary(handlers);
                DiscardNonSaveWorthySquads();
            }
            Scribe_Collections.Look(ref tempHandlerSavingList, "savedPositions", LookMode.Deep);
            Scribe_Collections.Look(ref pawnSquads, "pawnSquads", LookMode.Deep);
            if (mode == LoadSaveMode.PostLoadInit)
            {
                handlers = HandlerListToDictionary(tempHandlerSavingList);
                tempHandlerSavingList = null;
                if (PawnSquads == null)
                    PawnSquads = new List<DefPosSquad>();
                LastAdvancedControlUsed = UnityEngine.Mathf.Clamp(LastAdvancedControlUsed, 0, DefPosHandler.NumAdvancedPositionButtons - 1);
            }
        }

        internal IEnumerable<DefPosHandler> PositionHandlers
        {
            get { return handlers.Values; }
        }

        internal void OnMapDiscarded(Map map)
        {
            foreach (DefPosHandler handler in handlers.Values)
                handler.OnMapDiscarded(map);
        }

        private static List<DefPosHandler> HandlerListFromDictionary(Dictionary<Pawn, DefPosHandler> dict)
        {
            return dict.Values.Where(v => v.ShouldBeSaved).ToList();
        }

        private static Dictionary<Pawn, DefPosHandler> HandlerListToDictionary(List<DefPosHandler> list)
        {
            return (list ?? Enumerable.Empty<DefPosHandler>())
                .Where(psp => psp?.Owner != null)
                .GroupBy(psp => psp.Owner)
                .ToDictionary(group => group.Key, group => group.First());
        }

        private void DiscardNonSaveWorthySquads()
        {
            pawnSquads.RemoveAll(s => s == null || !s.ShouldBeSaved);
        }
    }
}
