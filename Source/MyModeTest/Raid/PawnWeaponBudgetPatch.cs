using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 敌对 NPC 武器与防具预算随 EDL 缩放后的袭击点动态缩放。
    /// 公式：factor = Clamp(1 + (points / stepPoints) * stepFactor, 1.0, maxFactor)，默认步长 1000 点、步进 0.1、配置上限 5，只增不减。
    /// 点数来源统一为基地 DefaultThreatPointsNow（内部已钳原版上限 10000，经 Patch_RaidThreatScaling Postfix 乘实时 EDL threatFactor，
    /// SSS 2.0 时约 20000 点，默认参数实际 factor 常见最高约 ×3.0；未装解除袭击上限 Mod 时通常达不到配置上限 5）。
    /// 作用域抑制：副本/迷宫/公会委托等固定 CP 预算场景由调用方用 PushSuppress/PopSuppress（try/finally）压栈抑制，
    /// IsSuppressed 为真时两个 Prefix 直接跳过，避免守卫实际装备市价远超其 CP 预算。
    /// 原版选枪机制：TryGenerateWeaponFor 只筛 Price &lt;= randomInRange（不卡 weaponMoney.min），且候选枪权重含 Price，
    /// 因此抬预算是按价格线“跳档解锁贵枪”并提高贵枪抽中权重，而非把所有候选枪等比变贵；min 同步抬高只抬随机预算下限与贵枪权重，不会把便宜枪踢出候选池。
    /// 缓存按 Game+Map+tick，Rand.PushState/PopState 隔离随机状态；只在生成栈内临时改写 kindDef 的 weaponMoney/apparelMoney，Finalizer 保证恢复。
    /// </summary>
    public static class EnemyGearBudgetUtil
    {
        private static Game cachedGame;
        private static Map cachedMap;
        private static int cachedTick = -1;
        private static float cachedPoints;

        [ThreadStatic]
        private static int suppressDepth;

        /// <summary>副本/迷宫/委托等按固定 CP 预算生成的场景在生成栈内压栈抑制装备预算缩放，避免低预算怪拿高倍预算装备。</summary>
        public static void PushSuppress()
        {
            suppressDepth++;
        }

        public static void PopSuppress()
        {
            if (suppressDepth > 0)
                suppressDepth--;
        }

        public static bool IsSuppressed => suppressDepth > 0;

        public static float FactorForPoints(float points)
        {
            if (float.IsNaN(points) || float.IsInfinity(points) || points <= 0f)
                return 1f;
            float maxFactor = MMTSettings.EnemyGearBudgetMaxFactor;
            if (maxFactor <= 1f)
                return 1f;
            float stepPoints = Mathf.Max(1f, MMTSettings.EnemyGearBudgetStepPoints);
            float factor = 1f + (points / stepPoints) * MMTSettings.EnemyGearBudgetStepFactor;
            if (factor < 1f)
                factor = 1f;
            if (factor > maxFactor)
                factor = maxFactor;
            return factor;
        }

        public static bool IsHostileEnemy(Pawn pawn)
        {
            Faction faction = pawn?.Faction;
            Faction player = Faction.OfPlayerSilentFail;
            return faction != null && player != null && faction != player && faction.HostileTo(player);
        }

        public static float ResolveEdlPoints()
        {
            return CachedEdlThreatPoints();
        }

        private static float CachedEdlThreatPoints()
        {
            Map map = Find.AnyPlayerHomeMap;
            if (map == null)
                return 0f;
            Game game = Current.Game;
            int tick = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            if (ReferenceEquals(cachedGame, game) && ReferenceEquals(cachedMap, map) && cachedTick == tick)
                return cachedPoints;

            float points;
            Rand.PushState();
            try
            {
                points = StorytellerUtility.DefaultThreatPointsNow(map);
            }
            finally
            {
                Rand.PopState();
            }

            cachedGame = game;
            cachedMap = map;
            cachedTick = tick;
            cachedPoints = float.IsNaN(points) || points < 0f ? 0f : points;
            return cachedPoints;
        }
    }

    [HarmonyPatch(typeof(PawnWeaponGenerator), nameof(PawnWeaponGenerator.TryGenerateWeaponFor))]
    public static class PawnWeaponBudgetPatch
    {
        private struct BudgetState
        {
            public bool changed;
            public PawnKindDef kindDef;
            public FloatRange original;
        }

        private static void Prefix(Pawn pawn, out BudgetState __state)
        {
            __state = default(BudgetState);
            if (!MMTSettings.EnemyGearBudgetScalingEnabled || EnemyGearBudgetUtil.IsSuppressed
                || !EnemyGearBudgetUtil.IsHostileEnemy(pawn))
                return;
            float factor = EnemyGearBudgetUtil.FactorForPoints(EnemyGearBudgetUtil.ResolveEdlPoints());
            if (factor <= 1.0001f)
                return;
            PawnKindDef kindDef = pawn.kindDef;
            if (kindDef == null)
                return;
            FloatRange original = kindDef.weaponMoney;
            kindDef.weaponMoney = new FloatRange(original.min * factor, original.max * factor);
            __state.changed = true;
            __state.kindDef = kindDef;
            __state.original = original;
        }

        private static void Finalizer(BudgetState __state)
        {
            if (__state.changed && __state.kindDef != null)
                __state.kindDef.weaponMoney = __state.original;
        }
    }

    [HarmonyPatch(typeof(PawnApparelGenerator), nameof(PawnApparelGenerator.GenerateStartingApparelFor))]
    public static class PawnApparelBudgetPatch
    {
        private struct BudgetState
        {
            public bool changed;
            public PawnKindDef kindDef;
            public FloatRange original;
        }

        private static void Prefix(Pawn pawn, out BudgetState __state)
        {
            __state = default(BudgetState);
            if (!MMTSettings.EnemyGearBudgetScalingEnabled || EnemyGearBudgetUtil.IsSuppressed
                || !EnemyGearBudgetUtil.IsHostileEnemy(pawn))
                return;
            if (pawn.RaceProps == null || !pawn.RaceProps.ToolUser || !pawn.RaceProps.IsFlesh || pawn.RaceProps.IsAnomalyEntity)
                return;
            float factor = EnemyGearBudgetUtil.FactorForPoints(EnemyGearBudgetUtil.ResolveEdlPoints());
            if (factor <= 1.0001f)
                return;
            PawnKindDef kindDef = pawn.kindDef;
            if (kindDef == null)
                return;
            FloatRange original = kindDef.apparelMoney;
            kindDef.apparelMoney = new FloatRange(original.min * factor, original.max * factor);
            __state.changed = true;
            __state.kindDef = kindDef;
            __state.original = original;
        }

        private static void Finalizer(BudgetState __state)
        {
            if (__state.changed && __state.kindDef != null)
                __state.kindDef.apparelMoney = __state.original;
        }
    }
}
