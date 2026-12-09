using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    /// <summary>杂项热键（移植自 MiscHotkeyHandler）：全选殖民者 / 全员归位 / 全体解散。</summary>
    public class DefPosMiscHotkeys
    {
        public void OnGUI()
        {
            if (Current.ProgramState != ProgramState.Playing || Event.current.type != EventType.KeyDown || Event.current.keyCode == KeyCode.None)
                return;
            if (DefPosDefOf.MMT_DefPosSelectAll.JustPressed)
            {
                SelectAllColonists();
                Event.current.Use();
            }
            if (DefPosDefOf.MMT_DefPosSendAll.JustPressed)
            {
                SendAllColonistsToDefensivePosition();
                Event.current.Use();
            }
            if (DefPosDefOf.MMT_DefPosUndraftAll.JustPressed)
            {
                UndraftAllColonists();
                Event.current.Use();
            }
        }

        /// <summary>全选当前图殖民者（绕过选择数量上限）。</summary>
        private void SelectAllColonists()
        {
            Find.Selector.ClearSelection();
            foreach (Pawn pawn in GetColonistsOnVisibleMap())
            {
                Find.Selector.SelectedObjects.Add(pawn);
                SelectionDrawer.Notify_Selected(pawn);
            }
            Messages.Message("MMT_DefPos_msg_selectedAll".Translate(), MessageTypeDefOf.SilentInput);
        }

        /// <summary>当前图全体殖民者按快捷键模式归位（未设位者跳过并提示）。</summary>
        private void SendAllColonistsToDefensivePosition()
        {
            int hits = 0;
            int activatedSlot = 0;
            foreach (Pawn pawn in GetColonistsOnVisibleMap())
            {
                if (!pawn.IsColonistPlayerControlled || pawn.Downed)
                    continue;
                DefPosHandler handler = MMTDefPos.GetHandlerForPawn(pawn);
                (bool success, int slot) = handler.TrySendPawnToPositionByHotkey();
                if (success)
                    hits++;
                activatedSlot = slot + 1;
            }
            if (hits > 0)
                Messages.Message("MMT_DefPos_msg_sentAllSlot".Translate(hits, activatedSlot), MessageTypeDefOf.SilentInput);
            else
                Messages.Message("MMT_DefPos_msg_nopositionAllSlot".Translate(activatedSlot), MessageTypeDefOf.RejectInput);
        }

        /// <summary>全体解散（全地图）。</summary>
        private void UndraftAllColonists()
        {
            int hits = 0;
            foreach (Pawn pawn in GetColonistsOnAllMaps())
            {
                if (pawn.drafter != null && pawn.drafter.Drafted)
                {
                    pawn.drafter.Drafted = false;
                    hits++;
                }
            }
            if (hits > 0)
            {
                Messages.Message("MMT_DefPos_msg_undraftedAll".Translate(hits), MessageTypeDefOf.SilentInput);
                SoundDefOf.DraftOff.PlayOneShotOnCamera();
            }
            else
            {
                Messages.Message("MMT_DefPos_msg_nooneDrafted".Translate(), MessageTypeDefOf.RejectInput);
            }
        }

        private IEnumerable<Pawn> GetColonistsOnVisibleMap()
        {
            return GetColonistsOnMaps(Find.CurrentMap);
        }

        private IEnumerable<Pawn> GetColonistsOnAllMaps()
        {
            return GetColonistsOnMaps(Current.Game.Maps.ToArray());
        }

        // 先复制到新列表：操作过程中地图 pawn 列表可能变化（小人被抱起等）
        private IEnumerable<Pawn> GetColonistsOnMaps(params Map[] maps)
        {
            List<Pawn> result = new List<Pawn>();
            Faction playerFaction = Faction.OfPlayer;
            foreach (Map map in maps)
            {
                if (map == null)
                    continue;
                foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
                {
                    if (pawn.Faction != playerFaction || !pawn.IsColonist)
                        continue;
                    result.Add(pawn);
                }
            }
            return result;
        }
    }

    /// <summary>
    /// 交互播报聚合（移植自 ScheduledReportManager）：多选小人点按钮时，
    /// 每个小人各报一次，下一帧合并为一条 Message 发出。
    /// </summary>
    public class DefPosReportManager
    {
        public enum ReportType
        {
            SavedPosition,
            SentToSavedPosition,
            ClearedPosition
        }

        private class ScheduledReport
        {
            public ReportType reportType;
            public int numPawnsSavedPosition;
            public int numPawnsHadTargetPosition;
            public int numPawnsHadNoTargetPosition;
            public int controlIndex;
            public string noTargetPositionNames;
        }

        private ScheduledReport report;

        public void Update()
        {
            if (report == null)
                return;
            if (report.reportType == ReportType.SavedPosition)
            {
                if (MMTDefPos.AdvancedModeEnabled)
                    Messages.Message(string.Format("MMT_DefPos_msg_advancedSet".Translate(), report.controlIndex + 1, report.numPawnsSavedPosition), MessageTypeDefOf.TaskCompletion);
                else
                    Messages.Message(string.Format("MMT_DefPos_msg_basicSet".Translate(), report.numPawnsSavedPosition), MessageTypeDefOf.TaskCompletion);
            }
            else if (report.reportType == ReportType.SentToSavedPosition)
            {
                if (report.numPawnsHadNoTargetPosition > 0)
                {
                    if (report.numPawnsHadTargetPosition == 0)
                    {
                        // 全部小人都没有保存位置
                        Messages.Message("MMT_DefPos_msg_noposition".Translate(), MessageTypeDefOf.RejectInput);
                    }
                    else
                    {
                        // 部分小人没有保存位置
                        Messages.Message(string.Format("MMT_DefPos_msg_noposition_partial".Translate(), report.noTargetPositionNames), MessageTypeDefOf.SilentInput);
                    }
                }
            }
            else if (report.reportType == ReportType.ClearedPosition)
            {
                if (report.numPawnsHadTargetPosition == 0)
                {
                    Messages.Message("MMT_DefPos_msg_clearFailed".Translate(), MessageTypeDefOf.RejectInput);
                }
                else
                {
                    if (MMTDefPos.AdvancedModeEnabled)
                        Messages.Message("MMT_DefPos_msg_advancedCleared".Translate(report.controlIndex + 1, report.numPawnsHadTargetPosition), MessageTypeDefOf.TaskCompletion);
                    else
                        Messages.Message("MMT_DefPos_msg_basicCleared".Translate(report.numPawnsHadTargetPosition), MessageTypeDefOf.TaskCompletion);
                }
            }
            report = null;
        }

        public void ReportPawnInteraction(ReportType type, Pawn pawn, bool success, int usedControlIndex)
        {
            if (report == null)
                report = new ScheduledReport { reportType = type };
            switch (type)
            {
                case ReportType.SavedPosition:
                    report.numPawnsSavedPosition++;
                    break;
                case ReportType.SentToSavedPosition:
                    if (success)
                    {
                        report.numPawnsHadTargetPosition++;
                    }
                    else
                    {
                        report.numPawnsHadNoTargetPosition++;
                        string pawnName = pawn.Name.ToStringShort;
                        if (report.noTargetPositionNames == null)
                            report.noTargetPositionNames += pawnName;
                        else
                            report.noTargetPositionNames += ", " + pawnName;
                    }
                    break;
                case ReportType.ClearedPosition:
                    if (success)
                        report.numPawnsHadTargetPosition++;
                    break;
            }
            report.controlIndex = usedControlIndex;
        }
    }
}
