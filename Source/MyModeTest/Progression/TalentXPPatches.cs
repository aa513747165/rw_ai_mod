using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MyModeTest
{
    // 历练 XP 五源制的补丁侧来源（mmt-progression-difficulty-design.md §6.2，2026-12-03 收紧）：
    // 保留——击杀加成（本文件）/冥想 8（本文件）/灵能施法（本文件）；任务（GuildQuest）、
    // 历练书（PawnProgress 摄入效果）、MO 施法（ManaPointsBridge）在各自文件；
    // 已移除——工作/品质/社交/贸易/招募/捕获/熵/集中钩子（杜绝种田练级被动收益）。
    // 全部 postfix、仅玩家派系、走 CompPawnProgress.AddXp（内部统一乘 MMTSettings.XpMultiplier）；
    // 高频来源（灵能施法/冥想）按 pawn 做 2500 tick 间隔冷却。

    /// <summary>XP 冷却与击杀加成表的共享工具。</summary>
    public static class TalentXpUtil
    {
        private static readonly Dictionary<string, int> cooldowns = new Dictionary<string, int>();

        /// <summary>冷却检查：key 首次或距上次超过 interval tick 返回 true 并刷新。</summary>
        public static bool PassCooldown(string key, int interval)
        {
            int now = Find.TickManager?.TicksGame ?? 0;
            if (cooldowns.TryGetValue(key, out int last) && now - last < interval)
            {
                return false;
            }
            if (cooldowns.Count > 4000)
            {
                cooldowns.Clear();
            }
            cooldowns[key] = now;
            return true;
        }

        /// <summary>击杀加成：按 combatPower 分档（简化定级，仅供 XP 与任务选怪用）。</summary>
        public static float KillBonusXp(Pawn victim)
        {
            float cp = victim?.kindDef?.combatPower ?? 0f;
            if (cp < 35f) return 2f;
            if (cp < 55f) return 5f;
            if (cp < 80f) return 8f;
            if (cp < 110f) return 15f;
            if (cp < 150f) return 25f;
            if (cp < 220f) return 40f;
            if (cp < 300f) return 65f;
            if (cp < 600f) return 100f;
            return 160f;
        }
    }

    /// <summary>击杀加成 XP（五源制·击杀）：按目标 combatPower 分档（叠加在基础击杀 XP 上）。</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_TalentKillBonusXp
    {
        public static void Postfix(Pawn __instance, DamageInfo? dinfo)
        {
            if (!MMTSettings.PawnProgressEnabled || dinfo == null)
            {
                return;
            }
            // 迷宫图击杀加成同样乘迷宫层级经验倍率（非迷宫图倍率为 1）
            CompPawnProgress.Get(dinfo.Value.Instigator as Pawn)?.AddXp(
                TalentXpUtil.KillBonusXp(__instance) * MMTMazeBridge.MazeXpFactor(__instance?.Corpse?.MapHeld ?? __instance?.MapHeld));
        }
    }

    /// <summary>灵能/技能施放 XP（五源制·施法）：基础 5 + 熵耗 ×1，钳 3-50；同 pawn 2500 tick 冷却。</summary>
    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), typeof(LocalTargetInfo), typeof(LocalTargetInfo))]
    public static class Patch_TalentAbilityXp
    {
        public static void Postfix(Ability __instance)
        {
            if (!MMTSettings.PawnProgressEnabled || __instance?.pawn == null || !TalentXpUtil.PassCooldown(__instance.pawn.thingIDNumber + ":ability", 2500))
            {
                return;
            }
            // 1.5+ 技能消耗走 StatDef（与 MMT 技能 XML 的 Ability_EntropyGain 字段一致）
            float entropy = __instance.def != null ? __instance.def.GetStatValueAbstract(StatDefOf.Ability_EntropyGain) : 0f;
            float amount = Mathf.Clamp(5f + entropy, 3f, 50f);
            CompPawnProgress.Get(__instance.pawn)?.AddXp(amount);
        }
    }

    /// <summary>冥想 XP（五源制·冥想）：每 2500 tick 8（Royalty 缺席时跳过；与 MO 桥冥想路径共用冷却键）。</summary>
    [HarmonyPatch]
    public static class Patch_TalentMeditationXp
    {
        public static bool Prepare()
        {
            return AccessTools.Method(typeof(Pawn_PsychicEntropyTracker), "GainPsyfocus") != null;
        }

        public static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Pawn_PsychicEntropyTracker), "GainPsyfocus");
        }

        public static void Postfix(Pawn ___pawn)
        {
            if (!MMTSettings.PawnProgressEnabled || !TalentXpUtil.PassCooldown(___pawn?.thingIDNumber + ":meditate", 2500))
            {
                return;
            }
            CompPawnProgress.Get(___pawn)?.AddXp(8f);
        }
    }
}
