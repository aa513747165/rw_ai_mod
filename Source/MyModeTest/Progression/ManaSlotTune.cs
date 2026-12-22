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

        /// <summary>武术学派槽调谐可用条件：IOK 可用 + 玩家殖民者 + 已武术觉醒 + 武术独立额外槽未达上限（与 MO 调谐互不影响）。</summary>
        private bool CanMartialTune(Pawn selPawn, out string reason)
        {
            reason = null;
            if (!MartialBridge.Available)
            {
                return false;
            }
            if (selPawn?.Faction == null || !selPawn.Faction.IsPlayer || !selPawn.RaceProps.Humanlike)
            {
                return false;
            }
            if (!MartialBridge.HasMartialAwakening(selPawn))
            {
                reason = "需要已觉醒武术";
                return false;
            }
            if (MartialBridge.MartialExtraSlots(selPawn) >= Props.maxExtraSlots)
            {
                reason = "武术学派槽调谐已达上限（+" + Props.maxExtraSlots + "）";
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

        /// <summary>武术学派槽调谐结算（法阵仪式结束调用）：只加武术专属 martialExtraSlots，不动 MO extraSlots。</summary>
        internal void DoMartialTune(Pawn selPawn)
        {
            if (selPawn?.inventory == null || !selPawn.inventory.innerContainer.Contains(parent.def))
            {
                Messages.Message("需要随身携带 " + parent.Label, selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (!CanMartialTune(selPawn, out string reason))
            {
                Messages.Message("武术槽调谐失败：" + (reason ?? "条件不满足"), selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            int before = MartialBridge.SchoolSlots(selPawn);
            if (!MartialBridge.TryAddSchoolSlot(selPawn, out string fail))
            {
                Messages.Message("武术槽调谐失败：" + fail, selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            ConsumeToken(selPawn);
            Messages.Message(selPawn.LabelShortCap + " 武术学派槽调谐完成（武术槽上限 " + before + "→" + MartialBridge.SchoolSlots(selPawn)
                + "，与 MO 亲和槽分别计数）", selPawn, MessageTypeDefOf.PositiveEvent);
        }

        /// <summary>右键 FloatMenu：凭证在地上时选中殖民者右键（背包物品不走这里，由下方 Pawn gizmo 补丁覆盖）。</summary>
        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            if (CanTune(selPawn, out string reason))
            {
                if (selPawn.inventory == null || !selPawn.inventory.innerContainer.Contains(parent.def))
                {
                    yield return new FloatMenuOption("调谐亲和槽（需要随身携带 " + parent.Label + "）", null);
                }
                else
                {
                    yield return new FloatMenuOption("调谐亲和槽（MO 亲和槽 +1，前往魔法阵举行仪式，消耗 " + parent.Label + "×1）",
                        delegate { ManaRitualCircleUtil.TryStartRitual(selPawn, ManaRitualKind.Tune); });
                }
            }
            else if (reason != null)
            {
                yield return new FloatMenuOption("调谐亲和槽（" + reason + "）", null);
            }
            if (CanMartialTune(selPawn, out string mReason))
            {
                if (selPawn.inventory == null || !selPawn.inventory.innerContainer.Contains(parent.def))
                {
                    yield return new FloatMenuOption("调谐武术槽（需要随身携带 " + parent.Label + "）", null);
                }
                else
                {
                    yield return new FloatMenuOption("调谐武术槽（武术学派槽 +1，前往魔法阵举行仪式，消耗 " + parent.Label + "×1）",
                        delegate { ManaRitualCircleUtil.TryStartRitual(selPawn, ManaRitualKind.MartialTune); });
                }
            }
            else if (mReason != null && MartialBridge.Available
                && selPawn?.Faction != null && selPawn.Faction.IsPlayer
                && MartialBridge.HasMartialAwakening(selPawn))
            {
                yield return new FloatMenuOption("调谐武术槽（" + mReason + "）", null);
            }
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
                defaultDesc = "前往魔法阵举行调谐仪式：消耗背包中的 " + token.Label + "×1，MO 亲和槽 +1（MO 默认 0 亲和槽，全靠调谐开槽，只加 MO 槽；当前 MO 额外槽位 "
                    + extra + "/" + comp.Props.maxExtraSlots + "，与武术学派槽分别计数）。高阶位魔核的仪式要求魔法阵周围的槽位上安放对应的仪式构件。",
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

            // —— 调谐武术槽：独立加 IOK 学派槽（CompPawnProgress.martialExtraSlots），与 MO 亲和槽互不占用 ——
            if (MartialBridge.Available)
            {
                int mExtra = MartialBridge.MartialExtraSlots(__instance);
                Command_Action mCmd = new Command_Action
                {
                    defaultLabel = "调谐武术槽",
                    defaultDesc = "前往魔法阵举行调谐仪式：消耗背包中的 " + token.Label + "×1，武术学派额外槽 +1（只加武术学派槽，与 MO 亲和槽分别计数；当前武术额外槽 "
                        + mExtra + "/" + comp.Props.maxExtraSlots + "，需已觉醒武术）。高阶位魔核的仪式要求魔法阵周围的槽位上安放对应的仪式构件。",
                    icon = tokenDef.uiIcon,
                    action = delegate { ManaRitualCircleUtil.TryStartRitual(__instance, ManaRitualKind.MartialTune); },
                };
                if (!MartialBridge.HasMartialAwakening(__instance))
                {
                    mCmd.Disable("需要先觉醒武术");
                }
                else if (mExtra >= comp.Props.maxExtraSlots)
                {
                    mCmd.Disable("武术学派槽调谐已达上限（+" + comp.Props.maxExtraSlots + "）");
                }
                else if (!ManaRitualCircleUtil.CanStartRitual(__instance, ManaRitualKind.MartialTune, out string mCircleReason))
                {
                    mCmd.Disable(mCircleReason);
                }
                yield return mCmd;
            }
        }
    }
}
