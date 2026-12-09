using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace MyModeTest
{
    /// <summary>防御位 gizmo 交互接口（基础按钮与高级四格面板共用）。</summary>
    public interface IDefPosGizmoHandler
    {
        void OnBasicGizmoAction();
        void OnBasicGizmoHover();
        void OnAdvancedGizmoClick(int controlIndex);
        void OnAdvancedGizmoHover(int controlIndex);
        void OnAdvancedGizmoHotkeyDown();
        IEnumerable<FloatMenuOption> GetGizmoContextMenuOptions(int slotIndex, bool showSlotSuffix);
    }

    /// <summary>
    /// 每名小人的防御位交互处理（移植自 PawnSavedPositionHandler）：
    /// 基础/高级 gizmo 的创建与点击/悬停/快捷键行为、保存/清除/归位。
    /// </summary>
    public class DefPosHandler : DefPosSavedPositions, IDefPosGizmoHandler
    {
        public const int NumAdvancedPositionButtons = NumStoredPositions;
        public const float HotkeyMultiPressTimeout = .5f;
        public const float PositionMoteEmissionInterval = .5f;

        private float lastMultiPressTime;
        private int lastMultiPressSlot;
        private float positionMoteExpireTime;

        /// <summary>T 键归位：按设置的快捷键模式选槽并下令前往。</summary>
        public (bool success, int activatedSlot) TrySendPawnToPositionByHotkey()
        {
            int index = GetHotkeyControlIndex();
            bool success = false;
            if (HasSavedPosition(index))
            {
                DraftToPosition(GetPosition(index));
                success = true;
            }
            return (success, index);
        }

        public Command GetGizmo()
        {
            if (MMTDefPos.AdvancedModeEnabled)
            {
                return new Gizmo_DefPosQuadPanel
                {
                    atlasTexture = DefPosTextures.AdvancedButtonAtlas,
                    iconUVsInactive = DefPosTextures.IconUVsInactive,
                    iconUVsActive = DefPosTextures.IconUVsActive,
                    activeIconMask = GetAdvancedIconActivationMask(),
                    hotKey = DefPosDefOf.MMT_DefPosGizmo,
                    defaultLabel = "MMT_DefPos_advanced_label".Translate(),
                    defaultDesc = "MMT_DefPos_advanced_desc".Translate(),
                    activateSound = SoundDefOf.Tick_Tiny,
                    interactionHandler = this
                };
            }
            bool useActiveIcon = HasSavedPosition(0);
            return new Gizmo_DefPosButton
            {
                defaultLabel = "MMT_DefPos_basic_label".Translate(),
                defaultDesc = "MMT_DefPos_basic_desc".Translate(),
                hotKey = DefPosDefOf.MMT_DefPosGizmo,
                icon = useActiveIcon ? DefPosTextures.BasicButtonActive : DefPosTextures.BasicButton,
                hasHighPriorityIcon = useActiveIcon,
                activateSound = SoundDefOf.Tick_Tiny,
                interactionHandler = this
            };
        }

        /// <summary>把当前位置（征召移动中则取目的地）保存到指定槽位。</summary>
        internal void SetDefensivePosition(int positionIndex)
        {
            IntVec3 targetPos = GetOwnerDestinationOrPosition();
            SetPosition(positionIndex, targetPos);
            MMTDefPos.Reporter.ReportPawnInteraction(DefPosReportManager.ReportType.SavedPosition, Owner, true, positionIndex);
        }

        internal void DiscardSavedPosition(int controlIndex)
        {
            bool hadPosition = HasSavedPosition(controlIndex);
            DiscardPosition(controlIndex);
            MMTDefPos.Reporter.ReportPawnInteraction(DefPosReportManager.ReportType.ClearedPosition, Owner, hadPosition, controlIndex);
        }

        private byte GetAdvancedIconActivationMask()
        {
            int mask = 0;
            for (int i = 0; i < NumAdvancedPositionButtons; i++)
                mask |= (HasSavedPosition(i) ? 1 : 0) << i;
            return (byte)mask;
        }

        private IntVec3 GetOwnerDestinationOrPosition()
        {
            Job curJob = Owner.jobs.curJob;
            return Owner.Drafted && curJob != null && curJob.def == JobDefOf.Goto ? curJob.targetA.Cell : Owner.Position;
        }

        public void OnAdvancedGizmoHotkeyDown()
        {
            int controlToActivate = GetHotkeyControlIndex();
            HandleControlInteraction(controlToActivate);
        }

        public void OnAdvancedGizmoClick(int controlIndex)
        {
            MMTDefPos.LastAdvancedControlUsed = controlIndex;
            HandleControlInteraction(controlIndex);
        }

        private void OnBasicGizmoAction()
        {
            HandleControlInteraction(0);
        }

        public void OnBasicGizmoHover()
        {
            HighlightDefensivePositionLocation(0);
        }

        public void OnAdvancedGizmoHover(int controlIndex)
        {
            HighlightDefensivePositionLocation(controlIndex);
        }

        public IEnumerable<FloatMenuOption> GetGizmoContextMenuOptions(int slotIndex, bool showSlotSuffix)
        {
            string TranslateWithSuffix(string key)
            {
                return key.Translate(showSlotSuffix
                    ? "MMT_DefPos_context_slotSuffix".Translate(slotIndex + 1)
                    : (TaggedString)string.Empty);
            }
            yield return new FloatMenuOption(TranslateWithSuffix("MMT_DefPos_context_assignPosition"), () => SetDefensivePosition(slotIndex));
            if (HasSavedPosition(slotIndex))
                yield return new FloatMenuOption(TranslateWithSuffix("MMT_DefPos_context_clearPosition"), () => DiscardSavedPosition(slotIndex));
            yield return new FloatMenuOption(TranslateWithSuffix("MMT_DefPos_context_toggleAdvanced"), () => MMTDefPos.ScheduleAdvancedModeToggle());
        }

        private int GetHotkeyControlIndex()
        {
            switch (MMTSettings.DefPosHotkeyMode)
            {
                case DefPosHotkeyMode.FirstSlotOnly:
                    return 0;
                case DefPosHotkeyMode.LastUsedSlot:
                    return MMTDefPos.LastAdvancedControlUsed;
                case DefPosHotkeyMode.MultiPress:
                    if (MMTDefPos.AdvancedModeEnabled && Time.unscaledTime - lastMultiPressTime < HotkeyMultiPressTimeout)
                        lastMultiPressSlot = (lastMultiPressSlot + 1) % NumAdvancedPositionButtons;
                    else
                        lastMultiPressSlot = 0;
                    lastMultiPressTime = Time.unscaledTime;
                    return lastMultiPressSlot;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        /// <summary>修饰键分流：Shift=保存槽位（设置可改为排队移动）、Ctrl=清除、Alt=切换高级模式，否则归位。</summary>
        private void HandleControlInteraction(int controlIndex)
        {
            if (MMTDefPos.ShiftIsHeld && MMTSettings.DefPosShiftKeyMode == DefPosShiftKeyMode.AssignSlot)
            {
                SetDefensivePosition(controlIndex);
            }
            else if (MMTDefPos.ControlIsHeld)
            {
                DiscardSavedPosition(controlIndex);
            }
            else if (MMTDefPos.AltIsHeld)
            {
                MMTDefPos.ScheduleAdvancedModeToggle();
            }
            else
            {
                if (HasSavedPosition(controlIndex))
                {
                    DraftToPosition(GetPosition(controlIndex));
                    MMTDefPos.Reporter.ReportPawnInteraction(DefPosReportManager.ReportType.SentToSavedPosition, Owner, true, controlIndex);
                }
                else
                {
                    MMTDefPos.Reporter.ReportPawnInteraction(DefPosReportManager.ReportType.SentToSavedPosition, Owner, false, controlIndex);
                }
            }
        }

        private void DraftToPosition(IntVec3 position)
        {
            Job job = JobMaker.MakeJob(DefPosDefOf.MMT_DraftToPosition, position);
            Owner.jobs.TryTakeOrderedJob(job, JobTag.DraftedOrder);
            MMTDefPos.ScheduleSoundOnCamera(SoundDefOf.DraftOn);
        }

        private void HighlightDefensivePositionLocation(int controlIndex)
        {
            if (positionMoteExpireTime > Time.unscaledTime)
                return;
            if (HasSavedPosition(controlIndex))
            {
                positionMoteExpireTime = Time.unscaledTime + PositionMoteEmissionInterval;
                IntVec3 savedPosition = GetPosition(controlIndex);
                MoteMaker.MakeStaticMote(savedPosition, Owner.Map, DefPosDefOf.MMT_DefPosMote);
            }
        }

        void IDefPosGizmoHandler.OnBasicGizmoAction()
        {
            OnBasicGizmoAction();
        }

        public override string ToString()
        {
            return $"[{nameof(DefPosHandler)} {Owner.ToStringSafe()}]";
        }
    }
}
