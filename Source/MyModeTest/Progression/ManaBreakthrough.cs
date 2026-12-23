using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    // 魔核突破 / 体术突破（法阵仪式，三档凭证分级消耗，规则见 ManaTokenTiers）：
    // 当前魔核阶位（体术按当前淬体上限 martialStageCap）0~5 / 6~11 / 12~16 的突破分别消耗
    // 初级（MMT_ClassToken）/ 高级（MMT_ClassTokenAdvanced）/ 传奇（MMT_ClassTokenLegendary）凭证 1 张。
    // 入口：①选中殖民者时指令栏「魔核突破」「体术突破」（缺对应档位凭证时置灰提示所需凭证）；
    // ②凭证在地上时选中殖民者右键（仅当前所需档位可用）。
    // 条件：魔核突破=玩家殖民者法师 + 未达顶阶 + 当前阶位经验已满（ManaStageGate 钳顶）；
    // 体术突破=武术觉醒 + cap<17 + Practice 顶到当前 cap 上限。仪式结束才扣对应凭证。

    /// <summary>魔核/体术突破 comp 参数（三档凭证共用，按当前阶位决定消耗哪档凭证）。</summary>
    public class CompProperties_ManaBreakthrough : CompProperties
    {
        public CompProperties_ManaBreakthrough()
        {
            compClass = typeof(CompManaBreakthrough);
        }
    }

    public class CompManaBreakthrough : ThingComp
    {
        internal void DoBreakthrough(Pawn selPawn, Thing token)
        {
            int grade = ManaTokenTiers.BreakthroughGrade(ManaOdysseyBridge.Stage(selPawn));
            string reqLabel = ManaTokenTiers.LabelForGrade(grade);
            if (token == null || token.def != ManaTokenTiers.DefForGrade(grade)
                || selPawn?.inventory == null || !selPawn.inventory.innerContainer.Contains(token))
            {
                Messages.Message("需要随身携带 " + reqLabel, selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (!ManaOdysseyBridge.TryBreakthrough(selPawn, out string fail))
            {
                Messages.Message("魔核突破失败：" + fail, selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            ManaTokenTiers.ConsumeOne(selPawn, token);
        }

        /// <summary>体术突破结算入口（法阵仪式结束时调用）：扣当前 cap 对应档位凭证，成功后才消耗。</summary>
        internal void DoMartialBreakthrough(Pawn selPawn, Thing token)
        {
            int grade = ManaTokenTiers.BreakthroughGrade(MartialBridge.MartialStageCap(selPawn));
            string reqLabel = ManaTokenTiers.LabelForGrade(grade);
            if (token == null || token.def != ManaTokenTiers.DefForGrade(grade)
                || selPawn?.inventory == null || !selPawn.inventory.innerContainer.Contains(token))
            {
                Messages.Message("需要随身携带 " + reqLabel, selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (!MartialBridge.TryMartialBreakthrough(selPawn, out string fail))
            {
                Messages.Message("体术突破失败：" + fail, selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            ManaTokenTiers.ConsumeOne(selPawn, token);
            Messages.Message(selPawn.LabelShortCap + " 体术突破成功，淬体上限提升至 "
                + MartialBridge.MartialStageCap(selPawn) + " 阶。",
                selPawn, MessageTypeDefOf.PositiveEvent, false);
        }

        /// <summary>右键 FloatMenu：凭证在地上时选中殖民者右键（仅当前阶位所需档位可用）。</summary>
        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            bool basic = selPawn?.Faction != null && selPawn.Faction.IsPlayer && selPawn.RaceProps.Humanlike;
            if (basic && ManaOdysseyBridge.Available && ManaOdysseyBridge.StageGateAvailable)
            {
                int stage = ManaOdysseyBridge.Stage(selPawn);
                int grade = ManaTokenTiers.BreakthroughGrade(stage);
                string reqLabel = ManaTokenTiers.LabelForGrade(grade);
                string label = "魔核突破";
                if (!ManaOdysseyBridge.BreakthroughReady(selPawn, out string reason))
                {
                    if (ManaOdysseyBridge.IsMage(selPawn) && reason != null)
                    {
                        yield return new FloatMenuOption(label + "（" + reason + "）", null);
                    }
                }
                else if (parent.def != ManaTokenTiers.DefForGrade(grade))
                {
                    yield return new FloatMenuOption(label + "（当前 " + stage + " 阶突破需 " + reqLabel + "，非本物品）", null);
                }
                else if (ManaTokenTiers.FindTokenInInventory(selPawn, grade) == null)
                {
                    yield return new FloatMenuOption(label + "（需要随身携带 " + reqLabel + "）", null);
                }
                else
                {
                    yield return new FloatMenuOption(label + "（前往魔法阵举行仪式，消耗 " + reqLabel + "×1，魔核 " + stage + "→" + (stage + 1) + " 阶）",
                        delegate { ManaRitualCircleUtil.TryStartRitual(selPawn, ManaRitualKind.Breakthrough); });
                }
            }

            if (basic && MartialBridge.Available && MartialBridge.HasMartialAwakening(selPawn))
            {
                string label = "体术突破";
                int cap = MartialBridge.MartialStageCap(selPawn);
                if (cap >= MartialBridge.MaxStage)
                {
                    yield break;
                }
                int mGrade = ManaTokenTiers.BreakthroughGrade(cap);
                string mReqLabel = ManaTokenTiers.LabelForGrade(mGrade);
                if (!MartialBridge.PracticeAtCapTop(selPawn))
                {
                    yield return new FloatMenuOption(label + "（淬体进度未达当前阶段上限）", null);
                    yield break;
                }
                if (parent.def != ManaTokenTiers.DefForGrade(mGrade))
                {
                    yield return new FloatMenuOption(label + "（当前上限 " + cap + " 阶突破需 " + mReqLabel + "，非本物品）", null);
                    yield break;
                }
                if (ManaTokenTiers.FindTokenInInventory(selPawn, mGrade) == null)
                {
                    yield return new FloatMenuOption(label + "（需要随身携带 " + mReqLabel + "）", null);
                    yield break;
                }
                if (!ManaRitualCircleUtil.CanStartRitual(selPawn, ManaRitualKind.MartialBreakthrough, out string circleReason))
                {
                    yield return new FloatMenuOption(label + "（" + circleReason + "）", null);
                    yield break;
                }
                yield return new FloatMenuOption(label + "（前往魔法阵举行仪式，消耗 " + mReqLabel + "×1，淬体上限 " + cap + "→" + (cap + 1) + " 阶）",
                    delegate { ManaRitualCircleUtil.TryStartRitual(selPawn, ManaRitualKind.MartialBreakthrough); });
            }
        }
    }

    /// <summary>
    /// 突破指令入口：选中玩家殖民者时按当前阶位/淬体上限显示所需凭证档位（初级/高级/传奇），
    /// 背包缺少对应凭证时置灰并提示所需凭证名。
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class ManaBreakthroughPawnGizmoPatch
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

            if (ManaOdysseyBridge.Available && ManaOdysseyBridge.StageGateAvailable
                && ManaOdysseyBridge.IsMage(__instance))
            {
                int stage = ManaOdysseyBridge.Stage(__instance);
                float through = ManaOdysseyBridge.StageThrough(__instance);
                int grade = ManaTokenTiers.BreakthroughGrade(stage);
                string reqLabel = ManaTokenTiers.LabelForGrade(grade);
                ThingDef tokenDef = ManaTokenTiers.DefForGrade(grade);
                Command_Action cmd = new Command_Action
                {
                    defaultLabel = "魔核突破",
                    defaultDesc = "前往魔法阵举行突破仪式：消耗背包中的 " + reqLabel + "×1，让魔核突破到下一阶位（当前 "
                        + stage + " 阶，本阶经验 " + (int)(through * 100f) + "%；当前阶 0~5 / 6~11 / 12~16 分别消耗初级/高级/传奇凭证）。魔核经验靠冥想积累，满槽后方可突破。高阶位突破还要求魔法阵周围的槽位上安放对应的仪式构件。",
                    icon = tokenDef != null ? tokenDef.uiIcon : null,
                    action = delegate { ManaRitualCircleUtil.TryStartRitual(__instance, ManaRitualKind.Breakthrough); },
                };
                if (!ManaOdysseyBridge.BreakthroughReady(__instance, out string reason))
                {
                    cmd.Disable(reason ?? "魔核突破不可用");
                }
                else if (ManaTokenTiers.FindTokenInInventory(__instance, grade) == null)
                {
                    cmd.Disable("需要随身携带 " + reqLabel + "×1（" + stage + "→" + (stage + 1) + " 阶）");
                }
                else if (!ManaRitualCircleUtil.CanStartRitual(__instance, ManaRitualKind.Breakthrough, out string circleReason))
                {
                    cmd.Disable(circleReason);
                }
                yield return cmd;
            }

            if (MartialBridge.Available && MartialBridge.HasMartialAwakening(__instance))
            {
                int cap = MartialBridge.MartialStageCap(__instance);
                if (cap < MartialBridge.MaxStage)
                {
                    int mGrade = ManaTokenTiers.BreakthroughGrade(cap);
                    string mReqLabel = ManaTokenTiers.LabelForGrade(mGrade);
                    ThingDef mTokenDef = ManaTokenTiers.DefForGrade(mGrade);
                    Command_Action cmd = new Command_Action
                    {
                        defaultLabel = "体术突破",
                        defaultDesc = "前往魔法阵举行体术突破仪式：消耗背包中的 " + mReqLabel + "×1，让淬体上限突破到下一阶位（当前上限 "
                            + cap + " 阶；当前上限 0~5 / 6~11 / 12~16 分别消耗初级/高级/传奇凭证）。淬体进度靠武术训练/对练/战斗积累，顶到当前阶段上限后方可突破；高阶位突破与魔核突破一样要求法阵槽位构件就位。",
                        icon = mTokenDef != null ? mTokenDef.uiIcon : null,
                        action = delegate { ManaRitualCircleUtil.TryStartRitual(__instance, ManaRitualKind.MartialBreakthrough); },
                    };
                    if (!MartialBridge.PracticeAtCapTop(__instance))
                    {
                        cmd.Disable("淬体进度未达当前阶段上限");
                    }
                    else if (ManaTokenTiers.FindTokenInInventory(__instance, mGrade) == null)
                    {
                        cmd.Disable("需要随身携带 " + mReqLabel + "×1（淬体上限 " + cap + "→" + (cap + 1) + " 阶）");
                    }
                    else if (!ManaRitualCircleUtil.CanStartRitual(__instance, ManaRitualKind.MartialBreakthrough, out string circleReason))
                    {
                        cmd.Disable(circleReason);
                    }
                    yield return cmd;
                }
            }
        }
    }
}
