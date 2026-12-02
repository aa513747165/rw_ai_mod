using System.Collections.Generic;
using System.Text;
using LudeonTK;
using RimWorld;
using Verse;
using Verse.AI;

namespace MyModeTest
{
    /// <summary>MO 联动 Debug 工具（觉醒全部亲和/发放亲和槽/魔核经验充满）。</summary>
    public static class ManaBridgeDebugActions
    {
        [DebugAction("MMT 历练", "MO 觉醒全部基础亲和（选中者）", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void GrantAllAffinities(Pawn pawn)
        {
            if (!ManaOdysseyBridge.Available)
            {
                return;
            }
            foreach (AffinityMeta meta in ManaOdysseyBridge.AllAffinities())
            {
                // 只调和基础亲和（分歧亲和随主亲和觉醒时随机送）
                if (meta.parent != null)
                {
                    continue;
                }
                // 槽位不够先补槽（Debug 不限上限）
                while (ManaOdysseyBridge.AttunedCount(pawn) >= ManaOdysseyBridge.AffinitySlots(pawn))
                {
                    if (!ManaOdysseyBridge.AddSlot(pawn, out _))
                    {
                        break;
                    }
                }
                ManaOdysseyBridge.GrantAffinity(pawn, meta.key, out _);
            }
        }

        [DebugAction("MMT 历练", "MO 亲和槽 +1（选中者）", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void GiveAffinitySlot(Pawn pawn)
        {
            if (ManaOdysseyBridge.Available)
            {
                ManaOdysseyBridge.AddSlot(pawn, out _);
            }
        }

        [DebugAction("MMT 历练", "MO 魔核经验充满（选中者）", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void FillCoreExperience(Pawn pawn)
        {
            // 升阶门禁（ManaStageGate）下：充满当前阶位经验后仍需亲和调谐凭证突破
            if (ManaOdysseyBridge.DevFillStageExperience(pawn))
            {
                Messages.Message(pawn.LabelShort + " 魔核经验已充满当前阶位（需凭证突破升阶）",
                    pawn, MessageTypeDefOf.PositiveEvent, false);
            }
            else
            {
                // 失败也明示（非法师/经验已满/已达顶阶/桥未连接），不再静默
                Messages.Message(pawn.LabelShort + " 魔核经验充满无效（非法师/经验已满/已达顶阶）",
                    pawn, MessageTypeDefOf.RejectInput, false);
            }
        }

        /// <summary>冥想诊断（2026-12-02「改了之后小人不会去冥想」排查）：冥想作业链完全是原版逻辑
        /// （MO 只读 CurJobDef==Meditate，不发作业），逐环输出原版判定结果定位卡在哪一环：
        /// CanMeditateNow（休息/饥饿/健康）→ 可用焦点类型（特性/背景/头衔，冥想点建筑=Minimal 人人可用）
        /// → FindMeditationSpot（图上要有可预订的冥想点/焦点物）→ GetMeditationJob。</summary>
        [DebugAction("MMT 历练", "MO 冥想诊断（选中者）", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void DiagnoseMeditation(Pawn pawn)
        {
            if (pawn == null)
            {
                return;
            }
            var sb = new StringBuilder();
            sb.Append(pawn.LabelShort + "：当前作业=" + (pawn.CurJobDef?.defName ?? "无"));
            sb.Append("；CanMeditateNow=" + MeditationUtility.CanMeditateNow(pawn));
            var usable = new List<string>();
            foreach (MeditationFocusDef f in DefDatabase<MeditationFocusDef>.AllDefs)
            {
                if (MeditationFocusTypeAvailabilityCache.PawnCanUse(pawn, f))
                {
                    usable.Add(f.defName);
                }
            }
            sb.Append("；可用焦点=" + (usable.Count > 0 ? string.Join("/", usable) : "无"));
            MeditationSpotAndFocus spot = MeditationUtility.FindMeditationSpot(pawn);
            sb.Append("；冥想点=" + (spot.IsValid ? spot.spot.Cell.ToString() : "找不到"));
            Job job = MeditationUtility.GetMeditationJob(pawn, false);
            sb.Append("；冥想作业=" + (job != null ? job.def.defName : "给不出"));
            Log.Message("[myModeTest] 冥想诊断 " + sb);
            Messages.Message(sb.ToString(), pawn, MessageTypeDefOf.NeutralEvent, false);
        }
    }
}
