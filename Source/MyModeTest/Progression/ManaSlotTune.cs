using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    // 亲和槽/武术槽调谐（法阵仪式）：三档凭证分级消耗（ManaTokenTiers）——
    // MO 额外槽第 1/2/3 次扩槽（当前额外槽 0/1/2）分别消耗初级（MMT_ClassToken）/高级/传奇凭证；
    // 武术额外槽第 1/2/3 次扩槽同样分别消耗初级/高级/传奇（与 MO 槽分别计数）。
    // 入口：①选中殖民者时指令栏「调谐亲和槽」「调谐武术槽」（Pawn.GetGizmos postfix，背包缺对应凭证时置灰提示）；
    // ②凭证在地上时选中殖民者右键。仪式结束走 DoTune/DoMartialTune，成功才扣对应凭证。

    /// <summary>亲和槽调谐 comp 参数（三档凭证共用同一 comp，按当前扩槽序号决定吃哪档凭证）。</summary>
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

        /// <summary>MO 槽调谐结算（法阵仪式结束调用）：消耗当前扩槽序号对应档位（初/高/传奇）的 token。</summary>
        internal void DoTune(Pawn selPawn, Thing token)
        {
            if (!CanTune(selPawn, out string reason))
            {
                if (reason != null)
                    Messages.Message("亲和槽调谐失败：" + reason, selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            int grade = ManaTokenTiers.TuneGrade(ManaOdysseyBridge.ExtraSlots(selPawn));
            if (token == null || token.def != ManaTokenTiers.DefForGrade(grade)
                || selPawn.inventory == null || !selPawn.inventory.innerContainer.Contains(token))
            {
                Messages.Message("需要随身携带 " + ManaTokenTiers.LabelForGrade(grade), selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (!ManaOdysseyBridge.AddSlot(selPawn, out string fail))
            {
                Messages.Message("亲和槽调谐失败：" + fail, selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            ManaTokenTiers.ConsumeOne(selPawn, token);
        }

        /// <summary>武术学派槽调谐结算（法阵仪式结束调用）：只加武术专属 martialExtraSlots，按武术额外槽序号扣对应档位凭证。</summary>
        internal void DoMartialTune(Pawn selPawn, Thing token)
        {
            if (!CanMartialTune(selPawn, out string reason))
            {
                Messages.Message("武术槽调谐失败：" + (reason ?? "条件不满足"), selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            int grade = ManaTokenTiers.TuneGrade(MartialBridge.MartialExtraSlots(selPawn));
            if (token == null || token.def != ManaTokenTiers.DefForGrade(grade)
                || selPawn.inventory == null || !selPawn.inventory.innerContainer.Contains(token))
            {
                Messages.Message("需要随身携带 " + ManaTokenTiers.LabelForGrade(grade), selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            int before = MartialBridge.SchoolSlots(selPawn);
            if (!MartialBridge.TryAddSchoolSlot(selPawn, out string fail))
            {
                Messages.Message("武术槽调谐失败：" + fail, selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            ManaTokenTiers.ConsumeOne(selPawn, token);
            Messages.Message(selPawn.LabelShortCap + " 武术学派槽调谐完成（武术槽上限 " + before + "→" + MartialBridge.SchoolSlots(selPawn)
                + "，与 MO 亲和槽分别计数）", selPawn, MessageTypeDefOf.PositiveEvent);
        }

        /// <summary>右键 FloatMenu：凭证在地上时选中殖民者右键（只有当前调谐所需的档位可选）。</summary>
        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            if (CanTune(selPawn, out string reason))
            {
                int grade = ManaTokenTiers.TuneGrade(ManaOdysseyBridge.ExtraSlots(selPawn));
                string reqLabel = ManaTokenTiers.LabelForGrade(grade);
                if (parent.def != ManaTokenTiers.DefForGrade(grade))
                {
                    yield return new FloatMenuOption("调谐亲和槽（本次第 " + (grade + 1) + " 次扩槽需 " + reqLabel + "，非本物品）", null);
                }
                else if (ManaTokenTiers.FindTokenInInventory(selPawn, grade) == null)
                {
                    yield return new FloatMenuOption("调谐亲和槽（需要随身携带 " + reqLabel + "）", null);
                }
                else
                {
                    yield return new FloatMenuOption("调谐亲和槽（消耗 " + reqLabel + "×1，MO 亲和槽 +1，前往魔法阵举行仪式）",
                        delegate { ManaRitualCircleUtil.TryStartRitual(selPawn, ManaRitualKind.Tune); });
                }
            }
            else if (reason != null)
            {
                yield return new FloatMenuOption("调谐亲和槽（" + reason + "）", null);
            }
            if (CanMartialTune(selPawn, out string mReason))
            {
                int mGrade = ManaTokenTiers.TuneGrade(MartialBridge.MartialExtraSlots(selPawn));
                string mReqLabel = ManaTokenTiers.LabelForGrade(mGrade);
                if (parent.def != ManaTokenTiers.DefForGrade(mGrade))
                {
                    yield return new FloatMenuOption("调谐武术槽（本次第 " + (mGrade + 1) + " 次扩槽需 " + mReqLabel + "，非本物品）", null);
                }
                else if (ManaTokenTiers.FindTokenInInventory(selPawn, mGrade) == null)
                {
                    yield return new FloatMenuOption("调谐武术槽（需要随身携带 " + mReqLabel + "）", null);
                }
                else
                {
                    yield return new FloatMenuOption("调谐武术槽（消耗 " + mReqLabel + "×1，武术学派槽 +1，前往魔法阵举行仪式）",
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
    /// 调谐指令入口：选中玩家殖民者时按当前额外槽序号显示所需凭证（初级/高级/传奇），
    /// 背包缺少对应档位凭证时置灰并写明所需凭证名。
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class ManaSlotTunePawnGizmoPatch
    {
        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn __instance)
        {
            foreach (Gizmo g in __result)
            {
                yield return g;
            }
            if (__instance?.Faction == null || !__instance.Faction.IsPlayer
                || __instance.RaceProps == null || !__instance.RaceProps.Humanlike || __instance.inventory == null)
            {
                yield break;
            }

            if (ManaOdysseyBridge.Available)
            {
                int extra = ManaOdysseyBridge.ExtraSlots(__instance);
                int grade = ManaTokenTiers.TuneGrade(extra);
                ThingDef tokenDef = ManaTokenTiers.DefForGrade(grade);
                string reqLabel = ManaTokenTiers.LabelForGrade(grade);
                Command_Action cmd = new Command_Action
                {
                    defaultLabel = "调谐亲和槽",
                    defaultDesc = "前往魔法阵举行调谐仪式：消耗背包中的 " + reqLabel + "×1，MO 亲和槽 +1（MO 默认 0 亲和槽；第 1/2/3 次扩槽分别用初级/高级/传奇凭证，只加 MO 槽；当前 MO 额外槽位 "
                        + extra + "/" + ManaOdysseyBridge.MaxExtraSlots + "，与武术学派槽分别计数）。高阶位魔核的仪式要求魔法阵周围的槽位上安放对应的仪式构件。",
                    icon = tokenDef != null ? tokenDef.uiIcon : null,
                    action = delegate { ManaRitualCircleUtil.TryStartRitual(__instance, ManaRitualKind.Tune); },
                };
                if (extra >= ManaOdysseyBridge.MaxExtraSlots)
                {
                    cmd.Disable("亲和槽调谐已达上限（+" + ManaOdysseyBridge.MaxExtraSlots + "）");
                }
                else if (ManaTokenTiers.FindTokenInInventory(__instance, grade) == null)
                {
                    cmd.Disable("需要随身携带 " + reqLabel + "×1（第 " + (grade + 1) + " 次扩槽）");
                }
                else if (!ManaRitualCircleUtil.CanStartRitual(__instance, ManaRitualKind.Tune, out string circleReason))
                {
                    cmd.Disable(circleReason);
                }
                yield return cmd;
            }

            if (MartialBridge.Available)
            {
                int mExtra = MartialBridge.MartialExtraSlots(__instance);
                int mGrade = ManaTokenTiers.TuneGrade(mExtra);
                ThingDef mTokenDef = ManaTokenTiers.DefForGrade(mGrade);
                string mReqLabel = ManaTokenTiers.LabelForGrade(mGrade);
                Command_Action mCmd = new Command_Action
                {
                    defaultLabel = "调谐武术槽",
                    defaultDesc = "前往魔法阵举行调谐仪式：消耗背包中的 " + mReqLabel + "×1，武术学派额外槽 +1（第 1/2/3 次扩槽分别用初级/高级/传奇凭证，只加武术学派槽，与 MO 亲和槽分别计数；当前武术额外槽 "
                        + mExtra + "/" + ManaOdysseyBridge.MaxExtraSlots + "，需已觉醒武术）。高阶位魔核的仪式要求魔法阵周围的槽位上安放对应的仪式构件。",
                    icon = mTokenDef != null ? mTokenDef.uiIcon : null,
                    action = delegate { ManaRitualCircleUtil.TryStartRitual(__instance, ManaRitualKind.MartialTune); },
                };
                if (!MartialBridge.HasMartialAwakening(__instance))
                {
                    mCmd.Disable("需要先觉醒武术");
                }
                else if (mExtra >= ManaOdysseyBridge.MaxExtraSlots)
                {
                    mCmd.Disable("武术学派槽调谐已达上限（+" + ManaOdysseyBridge.MaxExtraSlots + "）");
                }
                else if (ManaTokenTiers.FindTokenInInventory(__instance, mGrade) == null)
                {
                    mCmd.Disable("需要随身携带 " + mReqLabel + "×1（第 " + (mGrade + 1) + " 次扩槽）");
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
