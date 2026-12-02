using LudeonTK;
using RimWorld;
using Verse;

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
                // 失败也明示（非法师/已满/顶阶/桥未连接），不再静默
                Messages.Message(pawn.LabelShort + " 魔核经验充满无效（非法师/经验已满/已达顶阶）",
                    pawn, MessageTypeDefOf.RejectInput, false);
            }
        }
    }
}
