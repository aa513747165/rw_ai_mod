using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MyModeTest
{
    // 魔核突破（2026-12-02 需求 4：MO 升阶不再自动，经验满后需使用物品，模式同亲和槽调谐；
    // 2026-12-03 改法阵仪式）：复用亲和调谐凭证（MMT_ClassToken，与 CompManaSlotTune 同物双用途）。
    // 入口与槽调谐一致：①选中殖民者时指令栏「魔核突破」（背包有凭证即出，Pawn.GetGizmos postfix）；
    // ②凭证在地上时选中殖民者右键。条件：玩家殖民者法师 + 未达顶阶 + 当前阶位经验已满
    // （ManaStageGate 门禁下冥想经验会钳在满槽，故「满」是稳定可达状态）。
    // 入口不再即时生效：改派 ManaRitualCircleUtil 仪式作业——小人走到魔法阵中心举行仪式
    // （法阵特效+浮空，时长结束才结算），高阶位还要求法阵槽位构件就位；
    // 结算仍走 DoBreakthrough → ManaOdysseyBridge.TryBreakthrough 升一阶（MO 原生升阶通告）。
    // MO 未安装（桥缺席）时全部静默，不产生任何选项。
    //
    // 2026-12-22 IOK 兼容（mmt-martial-compat-design.md §2.2）：凭证第三用途「体术突破」——
    // 武术觉醒的殖民者淬体进度（IOK Body.Practice）顶到 MMT 阶段上限时，消耗凭证 cap+1
    // （MartialStageGate 已把 IOK 封顶改接到 martialStageCap）。体术突破与魔核突破同规格：走法阵仪式+构件校验，结束扣凭证。

    /// <summary>魔核突破 comp 参数（无字段，挂载标记用）。</summary>
    public class CompProperties_ManaBreakthrough : CompProperties
    {
        public CompProperties_ManaBreakthrough()
        {
            compClass = typeof(CompManaBreakthrough);
        }
    }

    public class CompManaBreakthrough : ThingComp
    {
        /// <summary>凭证对 selPawn 可用：桥与升阶门禁可用 + 玩家殖民者 + 法师 + 未达顶阶 + 经验已满。</summary>
        private bool CanUse(Pawn selPawn, out string reason)
        {
            reason = null;
            if (!ManaOdysseyBridge.Available || !ManaOdysseyBridge.StageGateAvailable)
            {
                return false;
            }
            if (selPawn?.Faction == null || !selPawn.Faction.IsPlayer || !selPawn.RaceProps.Humanlike)
            {
                return false;
            }
            ManaOdysseyBridge.BreakthroughReady(selPawn, out reason);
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

        internal void DoBreakthrough(Pawn selPawn)
        {
            // 先确认背包有凭证（失败不扣），突破成功后再消耗
            if (selPawn.inventory == null || !selPawn.inventory.innerContainer.Contains(parent.def))
            {
                Messages.Message("需要随身携带 " + parent.Label, selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (!ManaOdysseyBridge.TryBreakthrough(selPawn, out string fail))
            {
                Messages.Message("魔核突破失败：" + fail, selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            ConsumeToken(selPawn);
        }

        /// <summary>体术突破结算入口（法阵仪式结束时调用）：先确认背包有凭证（失败不扣），突破成功后再消耗。</summary>
        internal void DoMartialBreakthrough(Pawn selPawn)
        {
            if (selPawn.inventory == null || !selPawn.inventory.innerContainer.Contains(parent.def))
            {
                Messages.Message("需要随身携带 " + parent.Label, selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (!MartialBridge.TryMartialBreakthrough(selPawn, out string fail))
            {
                Messages.Message("体术突破失败：" + fail, selPawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            ConsumeToken(selPawn);
            Messages.Message(selPawn.LabelShortCap + " 体术突破成功，淬体上限提升至 "
                + MartialBridge.MartialStageCap(selPawn) + " 阶。",
                selPawn, MessageTypeDefOf.PositiveEvent, false);
        }

        /// <summary>右键 FloatMenu：凭证在地上时选中殖民者右键（背包物品不走这里，由下方 Pawn gizmo 补丁覆盖）。</summary>
        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            bool basic = selPawn?.Faction != null && selPawn.Faction.IsPlayer && selPawn.RaceProps.Humanlike;
            // —— 魔核突破（法师，走法阵仪式） ——
            if (basic && ManaOdysseyBridge.Available && ManaOdysseyBridge.StageGateAvailable)
            {
                string label = "魔核突破";
                if (!ManaOdysseyBridge.BreakthroughReady(selPawn, out string reason))
                {
                    // 非法师等硬条件不显示（与槽调谐一致），仅经验未满/顶阶类软原因给出置灰提示
                    if (ManaOdysseyBridge.IsMage(selPawn) && reason != null)
                    {
                        yield return new FloatMenuOption(label + "（" + reason + "）", null);
                    }
                }
                else if (selPawn.inventory == null || !selPawn.inventory.innerContainer.Contains(parent.def))
                {
                    yield return new FloatMenuOption(label + "（需要随身携带 " + parent.Label + "）", null);
                }
                else
                {
                    int stage = ManaOdysseyBridge.Stage(selPawn);
                    yield return new FloatMenuOption(label + "（前往魔法阵举行仪式，消耗 " + parent.Label + "×1，魔核 " + stage + "→" + (stage + 1) + " 阶）",
                        delegate { ManaRitualCircleUtil.TryStartRitual(selPawn, ManaRitualKind.Breakthrough); });
                }
            }
            // —— 体术突破（武术觉醒者，走法阵仪式） ——
            if (basic && MartialBridge.Available && MartialBridge.HasMartialAwakening(selPawn))
            {
                string label = "体术突破";
                int cap = MartialBridge.MartialStageCap(selPawn);
                if (cap >= MartialBridge.MaxStage)
                {
                    yield break;
                }
                if (!MartialBridge.PracticeAtCapTop(selPawn))
                {
                    yield return new FloatMenuOption(label + "（淬体进度未达当前阶段上限）", null);
                    yield break;
                }
                if (selPawn.inventory == null || !selPawn.inventory.innerContainer.Contains(parent.def))
                {
                    yield return new FloatMenuOption(label + "（需要随身携带 " + parent.Label + "）", null);
                    yield break;
                }
                if (!ManaRitualCircleUtil.CanStartRitual(selPawn, ManaRitualKind.MartialBreakthrough, out string circleReason))
                {
                    yield return new FloatMenuOption(label + "（" + circleReason + "）", null);
                    yield break;
                }
                yield return new FloatMenuOption(label + "（前往魔法阵举行仪式，消耗 " + parent.Label + "×1，淬体上限 " + cap + "→" + (cap + 1) + " 阶）",
                    delegate { ManaRitualCircleUtil.TryStartRitual(selPawn, ManaRitualKind.MartialBreakthrough); });
            }
        }
    }

    /// <summary>
    /// 突破凭证的小人指令入口：选中玩家殖民者且背包带 MMT_ClassToken 时追加突破指令——
    /// 法师出「魔核突破」（走法阵仪式），武术觉醒者出「体术突破」（同走法阵仪式）。
    /// （1.7 装备栏不绘制物品 gizmo、Pawn.GetGizmos 原生也不遍历背包，同 ManaSlotTune 的补丁模式。）
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class ManaBreakthroughPawnGizmoPatch
    {
        private static ThingDef tokenDef;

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
            if (tokenDef == null)
            {
                tokenDef = DefDatabase<ThingDef>.GetNamedSilentFail("MMT_ClassToken");
                if (tokenDef == null)
                {
                    yield break;
                }
            }
            Thing token = __instance.inventory.innerContainer.FirstOrDefault(t => t.def == tokenDef);
            CompManaBreakthrough comp = (token as ThingWithComps)?.TryGetComp<CompManaBreakthrough>();
            if (comp == null)
            {
                yield break;
            }
            // —— 魔核突破（法师） ——
            if (ManaOdysseyBridge.Available && ManaOdysseyBridge.StageGateAvailable
                && ManaOdysseyBridge.IsMage(__instance))
            {
                int stage = ManaOdysseyBridge.Stage(__instance);
                float through = ManaOdysseyBridge.StageThrough(__instance);
                Command_Action cmd = new Command_Action
                {
                    defaultLabel = "魔核突破",
                    defaultDesc = "前往魔法阵举行突破仪式：消耗背包中的 " + token.Label + "×1，让魔核突破到下一阶位（当前 "
                        + stage + " 阶，本阶经验 " + (int)(through * 100f) + "%）。魔核经验靠冥想积累，满槽后方可突破。高阶位突破还要求魔法阵周围的槽位上安放对应的仪式构件。",
                    icon = tokenDef.uiIcon,
                    action = delegate { ManaRitualCircleUtil.TryStartRitual(__instance, ManaRitualKind.Breakthrough); },
                };
                if (!ManaOdysseyBridge.BreakthroughReady(__instance, out string reason))
                {
                    cmd.Disable(reason ?? "魔核突破不可用");
                }
                else if (!ManaRitualCircleUtil.CanStartRitual(__instance, ManaRitualKind.Breakthrough, out string circleReason))
                {
                    cmd.Disable(circleReason);
                }
                yield return cmd;
            }
            // —— 体术突破（武术觉醒者，走法阵仪式） ——
            if (MartialBridge.Available && MartialBridge.HasMartialAwakening(__instance))
            {
                int cap = MartialBridge.MartialStageCap(__instance);
                if (cap < MartialBridge.MaxStage)
                {
                    Command_Action cmd = new Command_Action
                    {
                        defaultLabel = "体术突破",
                        defaultDesc = "前往魔法阵举行体术突破仪式：消耗背包中的 " + token.Label + "×1，让淬体上限突破到下一阶位（当前上限 "
                            + cap + " 阶）。淬体进度靠武术训练/对练/战斗积累，顶到当前阶段上限后方可突破；高阶位突破与魔核突破一样要求法阵槽位构件就位。",
                        icon = tokenDef.uiIcon,
                        action = delegate { ManaRitualCircleUtil.TryStartRitual(__instance, ManaRitualKind.MartialBreakthrough); },
                    };
                    if (!MartialBridge.PracticeAtCapTop(__instance))
                    {
                        cmd.Disable("淬体进度未达当前阶段上限");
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
