using System.Collections.Generic;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MyModeTest
{
    /// <summary>T 键（归位快捷键）行为模式：仅首槽 / 最后使用槽 / 连按轮换。</summary>
    public enum DefPosHotkeyMode
    {
        FirstSlotOnly = 0,
        LastUsedSlot = 1,
        MultiPress = 2
    }

    /// <summary>Shift 键功能：保存到当前槽位 / 将移动命令加入队列。</summary>
    public enum DefPosShiftKeyMode
    {
        AssignSlot = 0,
        QueueOrder = 1
    }

    /// <summary>
    /// 防御位功能枢纽（移植自 Defensive Positions 的 DefensivePositionsManager，HugsLib ModBase 去除）：
    /// 静态访问存档数据、修饰键状态、延迟动作调度（模式切换/播报/音效）。
    /// 每帧由 GameComponent_MMTDefense.GameComponentOnGUI 驱动。
    /// </summary>
    public static class MMTDefPos
    {
        private static bool modeSwitchScheduled;
        private static SoundDef scheduledSound;

        /// <summary>交互播报聚合（多选小人统一在下一帧发一条 Message）。</summary>
        public static DefPosReportManager Reporter { get; } = new DefPosReportManager();

        internal static DefPosSquadHandler SquadHandler { get; } = new DefPosSquadHandler();
        internal static DefPosMiscHotkeys MiscHotkeys { get; } = new DefPosMiscHotkeys();

        /// <summary>存档组件（主菜单等场景为 null，消费端需空安全）。</summary>
        public static WorldComponent_MMTDefense Data
        {
            get { return Find.World != null ? Find.World.GetComponent<WorldComponent_MMTDefense>() : null; }
        }

        public static bool AdvancedModeEnabled
        {
            get { return Data != null && Data.AdvancedModeEnabled; }
        }

        public static int LastAdvancedControlUsed
        {
            get { return Data != null ? Data.LastAdvancedControlUsed : 0; }
            set { if (Data != null) Data.LastAdvancedControlUsed = value; }
        }

        public static List<DefPosSquad> SquadData
        {
            get { return Data != null ? Data.PawnSquads : null; }
        }

        public static DefPosHandler GetHandlerForPawn(Pawn pawn)
        {
            WorldComponent_MMTDefense data = Data;
            if (data == null)
                throw new System.Exception("无法获取防御位 handler：存档组件未加载");
            return data.GetOrAddPawnHandler(pawn);
        }

        // 修饰键（替代 HugsLibUtility）
        public static bool ShiftIsHeld
        {
            get { return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift); }
        }

        public static bool ControlIsHeld
        {
            get { return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl); }
        }

        public static bool AltIsHeld
        {
            get { return Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt); }
        }

        /// <summary>高级模式切换延迟到下一帧执行（一次事件可能多处触发）。</summary>
        public static void ScheduleAdvancedModeToggle()
        {
            modeSwitchScheduled = true;
        }

        /// <summary>音效延迟到下一帧统一播放（避免多选时叠加爆音）。</summary>
        public static void ScheduleSoundOnCamera(SoundDef sound)
        {
            scheduledSound = sound;
        }

        internal static void ToggleAdvancedMode(bool enable)
        {
            if (Data != null)
                Data.AdvancedModeEnabled = enable;
        }

        internal static void UpdateDeferredActions()
        {
            if (Current.ProgramState != ProgramState.Playing || Data == null)
                return;
            if (modeSwitchScheduled)
            {
                ToggleAdvancedMode(!AdvancedModeEnabled);
                modeSwitchScheduled = false;
            }
            Reporter.Update();
            if (scheduledSound != null)
            {
                scheduledSound.PlayOneShotOnCamera();
                scheduledSound = null;
            }
        }

        internal static void OnGUI()
        {
            SquadHandler.OnGUI();
            MiscHotkeys.OnGUI();
        }
    }

    /// <summary>
    /// 防御位每帧驱动（自动实例化）：替代 HugsLib 的 OnGUI/UpdateDeferred 钩子，
    /// 轮询编队/杂项热键并处理延迟动作。
    /// </summary>
    public class GameComponent_MMTDefense : GameComponent
    {
        public GameComponent_MMTDefense(Game game)
        {
        }

        public override void GameComponentOnGUI()
        {
            if (Current.ProgramState != ProgramState.Playing || MMTDefPos.Data == null)
                return;
            MMTDefPos.UpdateDeferredActions();
            MMTDefPos.OnGUI();
        }
    }
}
