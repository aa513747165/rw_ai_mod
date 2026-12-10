using System.Collections.Generic;
using LudeonTK;
using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 召唤兽 Boss 技能 Debug 工具（仅 Dev 模式可见）：一键把已移植的召唤兽 Boss 技能
    /// 授予/移出当前选中的小人，便于在玩家侧实测技能表现（Boss AI 侧走 ThinkTree 自动施放）。
    /// 技能清单按 defName 前缀自动扫描 AbilityDef 库，新批次落地后把前缀加进 SummonPrefixes 即可。
    /// </summary>
    public static class SummonBossDebugActions
    {
        /// <summary>召唤兽 Boss 技能 defName 前缀（每只 Boss 一个，随移植批次追加）。</summary>
        private static readonly string[] SummonPrefixes =
        {
            "MMT_BossVarkhan_",
            "MMT_BossIsharu_",
            "MMT_BossSaryth_",
            "MMT_BossSisters_",
            "MMT_BossEiravel_",
            "MMT_BossOrdrahm_",
            "MMT_BossAeloth_",
            "MMT_BossKaethros_",
            "MMT_BossRaizan_",
            "MMT_BossAzrakh_",
        };

        /// <summary>扫描当前已实装的全部召唤兽 Boss 技能。</summary>
        private static List<AbilityDef> SummonAbilities()
        {
            List<AbilityDef> result = new List<AbilityDef>();
            foreach (AbilityDef def in DefDatabase<AbilityDef>.AllDefs)
            {
                for (int i = 0; i < SummonPrefixes.Length; i++)
                {
                    if (def.defName.StartsWith(SummonPrefixes[i]))
                    {
                        result.Add(def);
                        break;
                    }
                }
            }
            return result;
        }

        /// <summary>当前选中的小人（殖民者）。</summary>
        private static List<Pawn> SelectedColonists()
        {
            List<Pawn> result = new List<Pawn>();
            foreach (Pawn pawn in Find.Selector.SelectedPawns)
            {
                if (pawn != null && pawn.IsColonist && pawn.abilities != null)
                {
                    result.Add(pawn);
                }
            }
            return result;
        }

        [DebugAction("MMT 召唤兽", "授予全部召唤兽技能（选中小人）", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void GrantSummonAbilities()
        {
            List<AbilityDef> abilities = SummonAbilities();
            List<Pawn> pawns = SelectedColonists();
            if (abilities.Count == 0)
            {
                Messages.Message("未扫描到任何召唤兽 Boss 技能", MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (pawns.Count == 0)
            {
                Messages.Message("请先选中至少一名殖民者", MessageTypeDefOf.RejectInput, false);
                return;
            }
            int granted = 0;
            foreach (Pawn pawn in pawns)
            {
                foreach (AbilityDef def in abilities)
                {
                    if (pawn.abilities.GetAbility(def) == null)
                    {
                        pawn.abilities.GainAbility(def);
                        granted++;
                    }
                }
            }
            Messages.Message("已为 " + pawns.Count + " 名小人授予 " + abilities.Count + " 个召唤兽技能"
                + (granted == 0 ? "（均已持有）" : "，新增 " + granted + " 个"),
                MessageTypeDefOf.PositiveEvent, false);
        }

        [DebugAction("MMT 召唤兽", "移除全部召唤兽技能（选中小人）", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void RemoveSummonAbilities()
        {
            List<AbilityDef> abilities = SummonAbilities();
            List<Pawn> pawns = SelectedColonists();
            if (pawns.Count == 0)
            {
                Messages.Message("请先选中至少一名殖民者", MessageTypeDefOf.RejectInput, false);
                return;
            }
            int removed = 0;
            foreach (Pawn pawn in pawns)
            {
                foreach (AbilityDef def in abilities)
                {
                    if (pawn.abilities.GetAbility(def) != null)
                    {
                        pawn.abilities.RemoveAbility(def);
                        removed++;
                    }
                }
            }
            Messages.Message("已移除 " + removed + " 个召唤兽技能", MessageTypeDefOf.PositiveEvent, false);
        }
    }
}
