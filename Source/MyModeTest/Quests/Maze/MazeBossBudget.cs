using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using IsekaiDungeons;
using IsekaiLeveling.MobRanking;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 迷宫守层 BOSS 的「剩余份额预算」模式：守卫占 dungeonGuardFraction（默认 0.7），
    /// 余下的 1 − dungeonGuardFraction（默认 0.3）连同 LayerFactor 作为本层守层 BOSS 的预算
    /// （不除以普通战斗房数，固定只出 1 只守层 BOSS）。
    /// - 在 SpawnBoss 内通过 PickBoss Prefix 优先按预算贴合挑选 Boss 种类，随后仍由原 mod SpawnBoss
    ///   负责生成落图、RegisterBoss、层位阶与精英 NormalizeRank、2~4 只随从；
    /// - 本体预算有 bossKindMaxBudget 软顶：超出本体上限的预算与买完后没花完的剩余预算，一起转给这只 Boss
    ///   做压缩精英化强化（MazeLeftoverUpgrade.SpendForBoss）；
    /// - 兜底：预算选不出 Boss 或生成失败（未产生 dc.boss）时，开启 vanillaFallback 纯放行标志并重新调用
    ///   原 mod SpawnBoss 原生逻辑（此时混编、预算与 IC 小怪补位补丁全部让路），确保楼层不空 Boss。
    /// </summary>
    public static class MazeBossBudget
    {
        [ThreadStatic] private static int budgetScopeDepth;
        [ThreadStatic] private static float currentBudget;
        [ThreadStatic] private static HashSet<PawnKindDef> failedInScope;
        [ThreadStatic] private static bool vanillaFallbackFlag;

        public static bool VanillaFallback => vanillaFallbackFlag;

        /// <summary>当前 Boss 预算作用域内的 B_boss（随从按份额换算预算用；作用域外为 0）。</summary>
        public static float CurrentBudget => currentBudget;
        public static bool BossScopeActive
        {
            get
            {
                return budgetScopeDepth > 0 && !vanillaFallbackFlag && MazeTier.Cfg.bossBudgetEnabled;
            }
        }

        public static void NotifyBossKindFailed(PawnKindDef kind)
        {
            if (kind == null || !BossScopeActive)
                return;
            if (failedInScope == null)
                failedInScope = new HashSet<PawnKindDef>();
            failedInScope.Add(kind);
        }

        /// <summary>在预算 BOSS 作用域内尝试按预算选 Boss（供 Patch_Maze_MixedPickBoss 调用）。</summary>
        public static bool TryPickInScope(MobRankTier rank, out PawnKindDef pick)
        {
            pick = null;
            if (!BossScopeActive)
                return false;
            try
            {
                pick = MazeSpawnPool.PickBossByBudget(rank, currentBudget, failedInScope);
                return pick != null;
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[MMT] 预算挑选迷宫 BOSS 异常，交由原链/回退接管：" + ex.Message, 0x4B55);
                return false;
            }
        }

        /// <summary>本层 Boss 预算 = BaseThreatPoints(home) × 人数占比 × siteFactor × (1 − guardFraction) × LayerFactor(N)，
        /// 最后与 bossBudgetMinPoints 取下限。</summary>
        public static float ComputeBossBudget(Map mazeMap, int layer)
        {
            MMT_MazeTierDef cfg = MazeTier.Cfg;
            Map home = Find.AnyPlayerHomeMap ?? mazeMap;
            float baseThreat = DungeonSiteGen.BaseThreatPoints(home);
            float enterRatio = MazeTier.EnteringRatioForMap(mazeMap, out _, out _);
            float remainderShare = Mathf.Max(0f, 1f - cfg.dungeonGuardFraction);
            float b = Mathf.Max(0f, baseThreat) * enterRatio * Mathf.Max(0f, cfg.dungeonSiteThreatFactor)
                * remainderShare * MazeTier.LayerFactor(layer);
            return Mathf.Max(Mathf.Max(0f, cfg.bossBudgetMinPoints), b);
        }

        internal static void PushScope(float budget, out RunContext ctx, int layer, Pawn prevBoss)
        {
            ctx = new RunContext
            {
                prevBudget = currentBudget,
                prevFailed = failedInScope,
                prevBoss = prevBoss,
                budget = budget,
                layer = layer,
                entered = true
            };
            currentBudget = budget;
            failedInScope = new HashSet<PawnKindDef>();
            budgetScopeDepth++;
        }

        internal static void PopScope(RunContext ctx)
        {
            if (ctx == null || !ctx.entered)
                return;
            ctx.entered = false;
            budgetScopeDepth = Mathf.Max(0, budgetScopeDepth - 1);
            currentBudget = ctx.prevBudget;
            failedInScope = ctx.prevFailed;
        }

        public sealed class RunContext
        {
            public float prevBudget;
            public HashSet<PawnKindDef> prevFailed;
            public Pawn prevBoss;
            public float budget;
            public int layer;
            public bool entered;
        }

        /// <summary>在原 mod 回退期间纯放行原生 SpawnBoss（跳过本预算包装嵌套），返回回退后 comp.boss。</summary>
        public static Pawn RunVanillaFallback(Map map, DungeonMapComponent comp, DungeonRoom bossRoom,
            MobRankTier rank, DungeonKindDef def, PawnKindDef promotionCandidate)
        {
            bool prev = vanillaFallbackFlag;
            vanillaFallbackFlag = true;
            try
            {
                SpawnBossMethod?.Invoke(null, new object[] { map, comp, bossRoom, rank, def, promotionCandidate });
            }
            catch (Exception ex)
            {
                Log.Error("[MMT] 原 mod BOSS 回退生成抛出异常：" + (ex.InnerException?.ToString() ?? ex.ToString()));
            }
            finally
            {
                vanillaFallbackFlag = prev;
            }
            return comp?.boss;
        }

        private static readonly MethodInfo SpawnBossMethod =
            AccessTools.Method(typeof(GenStep_DungeonPopulation), "SpawnBoss");
    }

    /// <summary>包装原 mod SpawnBoss：前缀进入 Boss 预算作用域（仅 MMT 迷宫地图），后缀检查是否成功产出 BOSS，
    /// 失败则用 vanillaFallback 标志重新执行纯原 mod SpawnBoss；成功则将剩余/超出预算转压缩精英强化。
    /// Finalizer 必恢复作用域字段，异常安全。</summary>
    [HarmonyPatch(typeof(GenStep_DungeonPopulation), "SpawnBoss")]
    public static class Patch_Maze_BossBudgetSpawn
    {
        public static void Prefix(Map map, DungeonMapComponent comp, MobRankTier rank, out MazeBossBudget.RunContext __state)
        {
            __state = null;
            if (MazeBossBudget.VanillaFallback || map == null || !MMTMazeBridge.IsMazeMap(map)
                || !MazeTier.Cfg.bossBudgetEnabled)
                return;

            int layer = (map.Parent as MultiFloorMapParent)?.floor ?? MMTMazeBridge.GeneratingMazeLayer;
            float budget = MazeBossBudget.ComputeBossBudget(map, layer);
            MazeBossBudget.PushScope(budget, out __state, layer, comp?.boss);
        }

        public static void Postfix(Map map, DungeonMapComponent comp, DungeonRoom bossRoom, MobRankTier rank,
            DungeonKindDef def, PawnKindDef promotionCandidate, MazeBossBudget.RunContext __state)
        {
            if (__state == null || !__state.entered)
                return;
            try
            {
                Pawn boss = comp?.boss;
                bool spawnedNow = boss != null && !boss.Dead && !ReferenceEquals(boss, __state.prevBoss);
                if (!spawnedNow)
                {
                    Pawn fallbackBoss = MazeBossBudget.RunVanillaFallback(map, comp, bossRoom, rank, def, promotionCandidate);
                    string kindLabel = fallbackBoss?.kindDef?.defName ?? "仍未生成（交原 mod Bossless 规则）";
                    Log.Message($"[MMT] 迷宫第 {__state.layer} 层预算 BOSS 生成失败，已回退原 mod 原生 BOSS 生成逻辑，结果：{kindLabel}。");
                    return;
                }

                // 随从本体 CP 与随从压缩均计入 B_boss：先扣 Boss 本体与随从本体，剩余预算先给随从压缩（封顶内），余下再转化 Boss 本体
                float bossCost = DungeonSpawnResolver.CombatPowerOf(boss.kindDef);
                float minionBodyCost = MazeLeftoverUpgrade.MinionBodyCost(bossRoom, boss);
                float roomLeftover = Mathf.Max(0f, __state.budget - bossCost - minionBodyCost);
                float minionApplied = 0f;
                if (MazeTier.Cfg.bossMinionCompressionEnabled)
                {
                    string minionDetail = MazeLeftoverUpgrade.SpendForBossMinions(bossRoom, boss, __state.budget, roomLeftover, out minionApplied);
                    Log.Message($"[MMT] 迷宫第 {__state.layer} 层 Boss 随从预算压缩（随从本体计 {minionBodyCost:F0} 点）：{minionDetail}。");
                }

                if (MazeTier.Cfg.bossLeftoverUpgradeEnabled)
                {
                    MMT_MazeTierDef cfg = MazeTier.Cfg;
                    float leftover = Mathf.Max(0f, roomLeftover - minionApplied);
                    string detail = MazeLeftoverUpgrade.SpendForBoss(boss, rank, leftover);
                    float share = Mathf.Max(0f, 1f - cfg.dungeonGuardFraction);
                    Log.Message($"[MMT] 迷宫第 {__state.layer} 层预算 BOSS（份额 {share:F2}）预算 {__state.budget:F0} 点，抽中 "
                        + $"{boss.kindDef.defName}（本体计 {bossCost:F0} 点、随从本体计 {minionBodyCost:F0} 点、随从压缩计 {minionApplied:F0} 点），剩余 {leftover:F0} 点转化：{detail}。");
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[MMT] 迷宫 BOSS 预算结算/回退异常：" + ex, map != null ? map.GetHashCode() ^ 0x33C7 : 0x33C7);
            }
        }

        public static void Finalizer(MazeBossBudget.RunContext __state)
        {
            MazeBossBudget.PopScope(__state);
        }
    }
}
