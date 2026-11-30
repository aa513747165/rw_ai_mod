using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace MyModeTest
{
    // 亲和槽调谐（mmt-mo-magic-panel-design.md §九，需求 5）：
    // 复用职业凭证物品（MMT_ClassToken）：右键菜单优先（选中殖民者右键凭证），gizmo 兜底（凭证在背包时）。
    // 消耗背包凭证 ×1 → MO extraSlots+1（上限 maxExtraSlots，与桥 MaxExtraSlots 双保险）。
    // MO 未安装（桥缺席）时全部静默，不产生任何选项。

    /// <summary>亲和槽调谐 comp 参数。</summary>
    public class CompProperties_ManaSlotTune : CompProperties
    {
        /// <summary>额外亲和槽上限（桥侧 ManaOdysseyBridge.MaxExtraSlots 双保险）。</summary>
        public int maxExtraSlots = 3;

        public CompProperties_ManaSlotTune()
        {
            compClass = typeof(CompManaSlotTune);
        }
    }

    public class CompManaSlotTune : ThingComp
    {
        public new CompProperties_ManaSlotTune Props => (CompProperties_ManaSlotTune)props;

        /// <summary>凭证对 selPawn 可用：桥可用 + 玩家殖民者 + 未达上限。</summary>
        private bool CanTune(Pawn selPawn, out string reason)
        {
            reason = null;
            if (!ManaOdysseyBridge.Available)
            {
                return false;
            }
            if (selPawn?.Faction == null || !selPawn.Faction.IsPlayer || !selPawn.RaceProps.Humanlike)
            {
                return false;
            }
            if (ManaOdysseyBridge.ExtraSlots(selPawn) >= Props.maxExtraSlots)
            {
                reason = "亲和槽调谐已达上限（+" + Props.maxExtraSlots + "）";
                return false;
            }
            return true;
        }

        /// <summary>消耗 selPawn 背包中的本类凭证 ×1（先计数后消耗，失败不扣）。</summary>
        private bool ConsumeToken(Pawn selPawn)
        {
            if (selPawn.inventory == null)
            {
                return false;
            }
            foreach (Thing t in selPawn.inventory.innerContainer)
            {
                if (t.def == parent.def && t.stackCount > 0)
                {
                    t.SplitOff(1).Destroy();
                    return true;
                }
            }
            return false;
        }

        private void DoTune(Pawn selPawn)
        {
            // 先确认背包有凭证（失败不扣），调谐成功后再消耗
            if (selPawn.inventory == null || !selPawn.inventory.innerContainer.Contains(parent.def))
            {
                Messages.Message("需要随身携带 " + parent.Label, selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (!ManaOdysseyBridge.AddSlot(selPawn, out string fail))
            {
                Messages.Message("亲和槽调谐失败：" + fail, selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            ConsumeToken(selPawn);
        }

        /// <summary>右键 FloatMenu 优先（选中殖民者右键凭证）。</summary>
        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            if (!CanTune(selPawn, out string reason))
            {
                if (reason != null)
                {
                    yield return new FloatMenuOption("调谐亲和槽（" + reason + "）", null);
                }
                yield break;
            }
            if (selPawn.inventory == null || !selPawn.inventory.innerContainer.Contains(parent.def))
            {
                yield return new FloatMenuOption("调谐亲和槽（需要随身携带 " + parent.Label + "）", null);
                yield break;
            }
            yield return new FloatMenuOption("调谐亲和槽（消耗 " + parent.Label + "×1，亲和槽 +1）", delegate { DoTune(selPawn); });
        }

        /// <summary>Gizmo 兜底：凭证在殖民者背包中时显示（物品被选中）。</summary>
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (!ManaOdysseyBridge.Available)
            {
                yield break;
            }
            Pawn holder = parent.ParentHolder is Pawn_InventoryTracker tracker ? tracker.pawn : null;
            if (holder == null || !CanTune(holder, out string reason))
            {
                yield break;
            }
            Command_Action cmd = new Command_Action
            {
                defaultLabel = "调谐亲和槽",
                defaultDesc = "消耗本凭证，为 " + holder.LabelShort + " 调和一格额外的魔法亲和槽（当前额外槽位 "
                    + ManaOdysseyBridge.ExtraSlots(holder) + "/" + Props.maxExtraSlots + "）。",
                icon = parent.def.uiIcon,
                action = delegate { DoTune(holder); },
            };
            if (reason != null)
            {
                cmd.Disable(reason);
            }
            yield return cmd;
        }
    }
}
