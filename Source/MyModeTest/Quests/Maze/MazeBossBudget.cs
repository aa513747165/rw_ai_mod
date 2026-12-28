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
    /// 迷宫守层 BOSS 的「剩余份额预算」模式：守卫占 dungeonGuardFraction（默认 0.7，夹取 [0,1]），
    /// 余下的 1 − dungeonGuardFraction（默认 0.3）作为本层守层 BOSS 的预算（固定只出 1 只守层 BOSS，不除战斗房数）。
    /// - Boss 本体选种类严守 kindBudget × bossKindBudgetTolerance 窗口（默认 1.0 不超支），选不出或生成失败时进入
    ///   有界预算回退（同样处于 Boss 预算作用域内，Boss 超窗改选预算内、随从 float.MaxValue 改写为剩余池额度）；
    /// - 随从共享 minionPoolTotal = B_boss × minionTotalShare（默认 0.5）预算池，单只上限 B_boss × bossMinionBudgetShare（默认 0.25），
    ///   按选中随从实际 CP 递减扣池，池耗尽或买不起合法候选即跳过剩余随从；
    /// - 结算只把本次新生成的 Boss 与随从计入支出（借用 Combat 房时的原住民已记入 preexistingPawnThingIds 排除）：
    ///   剩余预算先压新生随从再转 Boss 本体强化；超支异常打中文 Warning 并夹 0 不追加转化。
    /// </summary>
    public static class MazeBossBudget
    {
        [ThreadStatic] private static int budgetScopeDepth;
        [ThreadStatic] private static float currentBudget;
        [ThreadStatic] private static HashSet<PawnKindDef> failedInScope;
        [ThreadStatic] private static bool vanillaFallbackFlag;
        [ThreadStatic] private static float minionPoolLeft;
        [ThreadStatic] private static float minionPoolTotal;
        [ThreadStatic] private static DungeonMapComponent currentComp;

        public static bool VanillaFallback => vanillaFallbackFlag;

        /// <summary>当前 Boss 预算作用域内的 B_boss（随从按份额换算预算用；作用域外为 0）。</summary>
        public static float CurrentBudget => currentBudget;
        public static float MinionPoolLeft => minionPoolLeft;
        public static float MinionPoolTotal => minionPoolTotal;

        internal static HashSet<PawnKindDef> FailedInScope => failedInScope;

        /// <summary>Boss 预算作用域（普通预算模式与有界回退均在其中）：Boss 本体与随从都必须受预算约束。</summary>
        public static bool BossScopeActive
        {
            get { return budgetScopeDepth > 0 && MazeTier.Cfg.bossBudgetEnabled; }
        }

        /// <summary>当前作用域内守层 Boss 尚未登记成功（用于花名册 Boss/原抽取结果超窗护栏）。</summary>
        public static bool CurrentBossPending
        {
            get { return BossScopeActive && (currentComp == null || currentComp.boss == null || currentComp.boss.Dead); }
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
                Log.WarningOnce("[MMT] 预算挑选迷宫 BOSS 异常，交由预算内保底/有界回退接管：" + ex.Message, 0x4B55);
                return false;
            }
        }

        /// <summary>随从共享总预算池（B_boss × minionTotalShare，minionTotalShare 已夹 [0,0.8]）。</summary>
        public static float MinionPoolTotalFor(float budget)
        {
            return Mathf.Max(0f, budget) * MazeTier.MinionTotalShare;
        }

        /// <summary>随从单只选怪额度上限：min(剩余随从池, B_boss × bossMinionBudgetShare)，不再写死 20 下限抬高超支。</summary>
        public static float EffectiveMinionCap()
        {
            float share = Mathf.Max(0f, MazeTier.Cfg.bossMinionBudgetShare);
            float requestCap = Mathf.Max(0f, currentBudget * share);
            return Mathf.Min(Mathf.Max(0f, minionPoolLeft), requestCap);
        }

        /// <summary>按选中随从实际本体 CP 扣减共享随从池（只在最终确认返回该随从的选怪入口调用，保证只扣一次）。</summary>
        public static void ConsumeMinionPool(float cost)
        {
            minionPoolLeft = Mathf.Max(0f, minionPoolLeft - Mathf.Max(0f, cost));
        }

        /// <summary>退还已扣但生成失败的随从额度（供补位前退回，随后按补位成功怪实际 CP 重扣，净支出只算落地怪）。</summary>
        public static void RefundMinionPool(float cost)
        {
            minionPoolLeft = Mathf.Min(minionPoolTotal, minionPoolLeft + Mathf.Max(0f, cost));
        }

        /// <summary>本层 Boss 预算：guardFraction 夹 [0,1] 后 Boss 份额 = 1 − guardFraction（与守卫份额严格互补），
        /// 下限 bossBudgetMinPoints。budgetUseDungeonThreatPoints=true 走副本袭击点公式；
        /// false 走旧口径 TargetRoomBudget（已含 LayerFactor × 快照EDL威胁系数）× Boss 份额，不重复乘 LayerFactor。</summary>
        public static float ComputeBossBudget(Map mazeMap, int layer)
        {
            MMT_MazeTierDef cfg = MazeTier.Cfg;
            float guardFraction = Mathf.Clamp(cfg.dungeonGuardFraction, 0f, 1f);
            float remainderShare = 1f - guardFraction;
            float b;
            if (!cfg.budgetUseDungeonThreatPoints)
            {
                b = MazeTier.TargetRoomBudget(layer, MMTMazeBridge.SnapshotEdlTier()) * remainderShare;
            }
            else
            {
                Map home = Find.AnyPlayerHomeMap ?? mazeMap;
                float baseThreat = DungeonSiteGen.BaseThreatPoints(home);
                float enterRatio = MazeTier.EnteringRatioForMap(mazeMap, out _, out _);
                b = Mathf.Max(0f, baseThreat) * enterRatio * Mathf.Max(0f, cfg.dungeonSiteThreatFactor)
                    * remainderShare * MazeTier.LayerFactor(layer);
            }
            return Mathf.Max(Mathf.Max(0f, cfg.bossBudgetMinPoints), b);
        }

        internal static void PushScope(float budget, out RunContext ctx, int layer, Pawn prevBoss,
            DungeonRoom bossRoom = null, DungeonMapComponent comp = null)
        {
            HashSet<int> preexisting = new HashSet<int>();
            if (bossRoom?.creatures != null)
            {
                for (int i = 0; i < bossRoom.creatures.Count; i++)
                {
                    Pawn p = bossRoom.creatures[i];
                    if (p != null)
                        preexisting.Add(p.thingIDNumber);
                }
            }
            if (prevBoss != null)
                preexisting.Add(prevBoss.thingIDNumber);

            ctx = new RunContext
            {
                prevBudget = currentBudget,
                prevFailed = failedInScope,
                prevBoss = prevBoss,
                prevMinionPoolLeft = minionPoolLeft,
                prevMinionPoolTotal = minionPoolTotal,
                prevComp = currentComp,
                budget = budget,
                layer = layer,
                comp = comp,
                bossRoom = bossRoom,
                preexistingPawnThingIds = preexisting,
                entered = true,
                settled = false
            };
            currentBudget = budget;
            failedInScope = new HashSet<PawnKindDef>();
            minionPoolTotal = MinionPoolTotalFor(budget);
            minionPoolLeft = minionPoolTotal;
            currentComp = comp ?? currentComp;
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
            minionPoolLeft = ctx.prevMinionPoolLeft;
            minionPoolTotal = ctx.prevMinionPoolTotal;
            currentComp = ctx.prevComp;
        }

        public sealed class RunContext
        {
            public float prevBudget;
            public HashSet<PawnKindDef> prevFailed;
            public Pawn prevBoss;
            public float prevMinionPoolLeft;
            public float prevMinionPoolTotal;
            public DungeonMapComponent prevComp;
            public float budget;
            public int layer;
            public bool entered;
            public bool settled;
            public DungeonMapComponent comp;
            public DungeonRoom bossRoom;
            public HashSet<int> preexistingPawnThingIds;
        }

        /// <summary>幂等结算 Boss 房预算（Postfix 与 Finalizer 共用，settled 标志防重复结算）：
        /// 只统计本次新生成的 Boss 与随从（排除 preexistingPawnThingIds 原住民），剩余预算先压随从再转 Boss 本体。</summary>
        internal static void SettleBudget(RunContext ctx, Map map, MobRankTier rank)
        {
            if (ctx == null || ctx.settled)
                return;
            ctx.settled = true;
            try
            {
                Pawn boss = ctx.comp?.boss;
                bool spawnedNow = boss != null && !boss.Dead && !ReferenceEquals(boss, ctx.prevBoss);
                if (!spawnedNow)
                {
                    Log.Message($"[MMT] 迷宫第 {ctx.layer} 层 Boss 预算结算：预算 {ctx.budget:F0} 点，本次未产出新 Boss（交原 mod Bossless/清层规则）。");
                    return;
                }

                MMT_MazeTierDef cfg = MazeTier.Cfg;
                float bossCost = DungeonSpawnResolver.CombatPowerOf(boss.kindDef);
                float minionBodyCost = MazeLeftoverUpgrade.MinionBodyCost(ctx.bossRoom, boss, ctx.preexistingPawnThingIds);
                float rawLeftover = ctx.budget - bossCost - minionBodyCost;
                if (rawLeftover < 0f)
                {
                    Log.Warning($"[MMT] 迷宫第 {ctx.layer} 层 Boss 房预算超支：预算 {ctx.budget:F0}，Boss 本体 {bossCost:F0} + 新生随从本体 {minionBodyCost:F0} "
                        + $"= {bossCost + minionBodyCost:F0}，超支 {-rawLeftover:F0} 点（剩余预算按 0 处理，不追加转化）。");
                }
                float roomLeftover = Mathf.Max(0f, rawLeftover);
                float minionApplied = 0f;
                if (cfg.bossMinionCompressionEnabled)
                {
                    string minionDetail = MazeLeftoverUpgrade.SpendForBossMinions(ctx.bossRoom, boss, ctx.budget, roomLeftover,
                        out minionApplied, ctx.preexistingPawnThingIds);
                    Log.Message($"[MMT] 迷宫第 {ctx.layer} 层 Boss 随从预算压缩（新生随从本体计 {minionBodyCost:F0} 点）：{minionDetail}。");
                }

                if (cfg.bossLeftoverUpgradeEnabled)
                {
                    float leftover = Mathf.Max(0f, roomLeftover - minionApplied);
                    string detail = MazeLeftoverUpgrade.SpendForBoss(boss, rank, leftover);
                    float share = 1f - Mathf.Clamp(cfg.dungeonGuardFraction, 0f, 1f);
                    Log.Message($"[MMT] 迷宫第 {ctx.layer} 层预算 BOSS（份额 {share:F2}）预算 {ctx.budget:F0} 点，抽中 "
                        + $"{boss.kindDef.defName}（本体计 {bossCost:F0} 点、新生随从本体计 {minionBodyCost:F0} 点、随从压缩计 {minionApplied:F0} 点），剩余 {leftover:F0} 点转化：{detail}。");
                }
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[MMT] 迷宫 BOSS 预算结算异常：" + ex, map != null ? map.GetHashCode() ^ 0x33C7 : 0x33C7);
            }
        }

        /// <summary>有界预算回退：在 Boss 预算作用域内（外层已有作用域则复用并重置随从池，否则自建 PushScope/PopScope）
        /// 重新调用原 mod SpawnBoss。vanillaFallbackFlag 只让 MixedPickBoss 先放行原 PickBoss（Postfix 仍复核预算窗口），
        /// 不再关闭随从预算改写、混编预算硬过滤或 Rank 缩放，保证回退 Boss 与随从都不突破预算上限。</summary>
        public static Pawn RunVanillaFallback(Map map, DungeonMapComponent comp, DungeonRoom bossRoom,
            MobRankTier rank, DungeonKindDef def, PawnKindDef promotionCandidate)
        {
            int layer = (map?.Parent as MultiFloorMapParent)?.floor ?? MMTMazeBridge.GeneratingMazeLayer;
            float budget = BossScopeActive ? currentBudget : ComputeBossBudget(map, layer);
            bool ownScope = !BossScopeActive;
            RunContext fbCtx = null;
            if (ownScope)
                PushScope(budget, out fbCtx, layer, comp?.boss, bossRoom, comp);

            bool prevVanilla = vanillaFallbackFlag;
            float prevPoolLeft = minionPoolLeft;
            float prevPoolTotal = minionPoolTotal;
            DungeonMapComponent prevComp = currentComp;
            vanillaFallbackFlag = true;
            currentComp = comp;
            minionPoolTotal = MinionPoolTotalFor(currentBudget);
            minionPoolLeft = minionPoolTotal;
            try
            {
                SpawnBossMethod?.Invoke(null, new object[] { map, comp, bossRoom, rank, def, promotionCandidate });
            }
            catch (Exception ex)
            {
                Log.Error("[MMT] 原 mod BOSS 有界回退生成抛出异常：" + (ex.InnerException?.ToString() ?? ex.ToString()));
            }
            finally
            {
                vanillaFallbackFlag = prevVanilla;
                minionPoolLeft = prevPoolLeft;
                minionPoolTotal = prevPoolTotal;
                currentComp = prevComp;
                if (ownScope)
                    PopScope(fbCtx);
            }
            return comp?.boss;
        }

        private static readonly MethodInfo SpawnBossMethod =
            AccessTools.Method(typeof(GenStep_DungeonPopulation), "SpawnBoss");
    }

    /// <summary>包装原 mod SpawnBoss：前缀进入 Boss 预算作用域（仅 MMT 迷宫地图），后缀检查是否成功产出 BOSS，
    /// 失败则用 vanillaFallback 标志在有界预算作用域内重跑原 mod SpawnBoss，随后照常结算剩余预算。
    /// Finalizer 对未结算但已产出新 Boss 的上下文补一次幂等结算，并必恢复作用域字段，异常安全。</summary>
    [HarmonyPatch(typeof(GenStep_DungeonPopulation), "SpawnBoss")]
    public static class Patch_Maze_BossBudgetSpawn
    {
        public static void Prefix(Map map, DungeonMapComponent comp, DungeonRoom bossRoom, MobRankTier rank,
            out MazeBossBudget.RunContext __state)
        {
            __state = null;
            if (MazeBossBudget.VanillaFallback || map == null || !MMTMazeBridge.IsMazeMap(map)
                || !MazeTier.Cfg.bossBudgetEnabled)
                return;

            int layer = (map.Parent as MultiFloorMapParent)?.floor ?? MMTMazeBridge.GeneratingMazeLayer;
            float budget = MazeBossBudget.ComputeBossBudget(map, layer);
            MazeBossBudget.PushScope(budget, out __state, layer, comp?.boss, bossRoom, comp);
        }

        public static void Postfix(Map map, MobRankTier rank, DungeonKindDef def, PawnKindDef promotionCandidate,
            MazeBossBudget.RunContext __state)
        {
            if (__state == null || !__state.entered)
                return;
            try
            {
                Pawn boss = __state.comp?.boss;
                bool spawnedNow = boss != null && !boss.Dead && !ReferenceEquals(boss, __state.prevBoss);
                if (!spawnedNow)
                {
                    Pawn fallbackBoss = MazeBossBudget.RunVanillaFallback(map, __state.comp, __state.bossRoom,
                        rank, def, promotionCandidate);
                    string kindLabel = fallbackBoss?.kindDef?.defName ?? "仍未生成（交原 mod Bossless 规则）";
                    Log.Message($"[MMT] 迷宫第 {__state.layer} 层预算 BOSS 生成失败，已回退有界预算 BOSS 生成逻辑（预算 {__state.budget:F0} 点），结果：{kindLabel}。");
                }
                MazeBossBudget.SettleBudget(__state, map, rank);
            }
            catch (Exception ex)
            {
                __state.settled = true;
                Log.WarningOnce("[MMT] 迷宫 BOSS 预算回退/结算异常：" + ex, map != null ? map.GetHashCode() ^ 0x33C7 : 0x33C7);
            }
        }

        public static void Finalizer(Map map, MobRankTier rank, MazeBossBudget.RunContext __state)
        {
            try
            {
                if (__state != null && !__state.settled && __state.comp != null && __state.comp.boss != null)
                    MazeBossBudget.SettleBudget(__state, map, rank);
            }
            catch (Exception ex)
            {
                Log.WarningOnce("[MMT] 迷宫 BOSS 预算 Finalizer 补结算异常：" + ex.Message, 0x33C9);
            }
            finally
            {
                MazeBossBudget.PopScope(__state);
            }
        }
    }
}
