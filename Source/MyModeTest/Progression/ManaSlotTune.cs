using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace MyModeTest
{
    // 亲和槽调谐（mmt-mo-magic-panel-design.md §九，需求 5；2026-12-03 改法阵仪式）：
    // 复用职业凭证物品（MMT_ClassToken）。入口：①选中殖民者时指令栏「调谐亲和槽」（背包有凭证即出，
    // Pawn.GetGizmos postfix——1.7 装备栏不绘制物品 gizmo、物品在背包里永远选不中，comp 自身 gizmo
    // 与右键菜单都够不到背包物品）；②凭证在地上时选中殖民者右键。
    // 入口不再即时生效：改派 ManaRitualCircleUtil 仪式作业——小人走到魔法阵中心举行仪式，
    // 时长结束才走 DoTune → MO extraSlots+1（上限 maxExtraSlots，与桥 MaxExtraSlots 双保险）。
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

        internal void DoTune(Pawn selPawn)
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

        /// <summary>右键 FloatMenu：凭证在地上时选中殖民者右键（背包物品不走这里，由下方 Pawn gizmo 补丁覆盖）。</summary>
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
            yield return new FloatMenuOption("调谐亲和槽（前往魔法阵举行仪式，消耗 " + parent.Label + "×1，亲和槽 +1）",
                delegate { ManaRitualCircleUtil.TryStartRitual(selPawn, ManaRitualKind.Tune); });
        }
    }

    /// <summary>
    /// 调谐凭证的小人指令入口：选中玩家殖民者且背包带 MMT_ClassToken 时，在指令栏追加「调谐亲和槽」。
    /// （1.7 装备栏 ITab_Pawn_Gear 不绘制物品 gizmo，Pawn.GetGizmos 原生也不遍历背包，comp 自身
    /// gizmo/右键菜单都够不到背包物品，必须从这里补。）
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class ManaSlotTunePawnGizmoPatch
    {
        private static ThingDef tokenDef;

        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn __instance)
        {
            foreach (Gizmo g in __result)
            {
                yield return g;
            }
            if (!ManaOdysseyBridge.Available || __instance?.Faction == null || !__instance.Faction.IsPlayer
                || __instance.RaceProps == null || !__instance.RaceProps.Humanlike || __instance.inventory == null)
            {
                yield break;
            }
            if (tokenDef == null)
            {
                tokenDef = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_ClassToken");
                if (tokenDef == null)
                {
                    yield break;
                }
            }
            Thing token = __instance.inventory.innerContainer.FirstOrDefault(t => t.def == tokenDef);
            CompManaSlotTune comp = (token as ThingWithComps)?.TryGetComp<CompManaSlotTune>();
            if (comp == null)
            {
                yield break;
            }
            int extra = ManaOdysseyBridge.ExtraSlots(__instance);
            Command_Action cmd = new Command_Action
            {
                defaultLabel = "调谐亲和槽",
                defaultDesc = "前往魔法阵举行调谐仪式：消耗背包中的 " + token.Label + "×1，调和一格额外的魔法亲和槽（当前额外槽位 "
                    + extra + "/" + comp.Props.maxExtraSlots + "）。高阶位魔核的仪式要求魔法阵周围的槽位上安放对应的仪式构件。",
                icon = tokenDef.uiIcon,
                action = delegate { ManaRitualCircleUtil.TryStartRitual(__instance, ManaRitualKind.Tune); },
            };
            if (extra >= comp.Props.maxExtraSlots)
            {
                cmd.Disable("亲和槽调谐已达上限（+" + comp.Props.maxExtraSlots + "）");
            }
            else if (!ManaRitualCircleUtil.CanStartRitual(__instance, ManaRitualKind.Tune, out string circleReason))
            {
                cmd.Disable(circleReason);
            }
            yield return cmd;
        }
    }
}
