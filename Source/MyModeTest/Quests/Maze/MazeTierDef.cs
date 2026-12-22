using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 迷宫难度表（mmt-maze-design.md §2）：层级系数曲线、BOSS 层间隔/放大、
    /// 选怪战力下限抬升、奖励档位抬升、布局参数，全部 XML 化；C# 只查表。
    /// XML 缺失时由 MazeTier 提供同值内置默认（保证无 XML 也可运行）。
    /// </summary>
    public class MMT_MazeTierDef : Def
    {
        /// <summary>层级系数基底（layerFactor = (baseFactor + growth×(N-1)) × stepFactor^floor((N-1)/interval)）。</summary>
        public float baseFactor = 1f;

        /// <summary>每层线性增量。</summary>
        public float growthPerLayer = 0.1f;

        /// <summary>每深入一个 BOSS 间隔的阶跃系数。</summary>
        public float stepFactor = 1.5f;

        /// <summary>BOSS 层间隔（每 interval 层一个 BOSS 层）。</summary>
        public int bossLayerInterval = 10;

        /// <summary>BOSS 层威胁额外放大。</summary>
        public float bossThreatFactor = 2f;

        /// <summary>普通层守卫预算占比。</summary>
        public float guardBudgetFraction = 0.7f;

        /// <summary>BOSS 层 Boss 预算占威胁点比例。</summary>
        public float bossBudgetFraction = 0.5f;

        /// <summary>BOSS 层 Boss 数量上限区间（实际只数受预算约束）。</summary>
        public IntRange bossCountRange = new IntRange(1, 3);

        /// <summary>经验倍率覆盖（>0 时 xpFactor 用本值替代 layerFactor；默认 0 = 与威胁曲线同源）。</summary>
        public float xpFactorOverride;

        /// <summary>BOSS 层奖励档位地板（沿用巢穴 III 档地板）。</summary>
        public int rewardTierFloor = 3;

        /// <summary>奖励档位随层抬升步长（每 stepLayers 层 +1 档，封顶 V）。</summary>
        public int rewardTierStepLayers = 20;

        /// <summary>BOSS 白名单（惰性解析，缺失静默跳过；默认与 BossLair 同款登记位）。</summary>
        public List<string> bossPawnKindDefNames = new List<string>();

        /// <summary>迷宫地图边长（格，正方形）。</summary>
        public int mapSize = 150;

        /// <summary>迷宫区域边长（格，居中；须为奇数保证递归分割对齐）。</summary>
        public int mazeRegionSize = 111;

        /// <summary>房间最小边长（小于该值不再分割）。</summary>
        public int minRoomSize = 13;

        /// <summary>墙体 defName（默认原版 Wall；惰性解析静默回退）。</summary>
        public string wallDefName = "Wall";

        /// <summary>墙体材质 defName（空 = GenStuff 默认）。</summary>
        public string wallStuffDefName;
    }

    /// <summary>迷宫难度查表入口：XML 优先、内置默认兜底（与 XML 同值），所有公式集中在此。</summary>
    public static class MazeTier
    {
        private const string TierDefName = "MMT_MazeTier_Default";
        private static MMT_MazeTierDef cached;
        private static bool searched;
        private static MMT_MazeTierDef fallback;

        /// <summary>难度表（XML 优先，缺失回退内置默认实例）。</summary>
        public static MMT_MazeTierDef Cfg
        {
            get
            {
                if (!searched)
                {
                    searched = true;
                    cached = DefDatabase<MMT_MazeTierDef>.GetNamedSilentFail(TierDefName);
                }
                return cached ?? (fallback ?? (fallback = new MMT_MazeTierDef()));
            }
        }

        /// <summary>是否 BOSS 层（每 bossLayerInterval 层一个）。</summary>
        public static bool IsBossLayer(int layer)
        {
            int interval = Mathf.Max(1, Cfg.bossLayerInterval);
            return layer >= interval && layer % interval == 0;
        }

        /// <summary>层级系数：每层线性递增，每深入一个 BOSS 间隔整体再乘一次阶跃系数。</summary>
        public static float LayerFactor(int layer)
        {
            MMT_MazeTierDef cfg = Cfg;
            int interval = Mathf.Max(1, cfg.bossLayerInterval);
            int steps = (Mathf.Max(1, layer) - 1) / interval;
            float linear = cfg.baseFactor + cfg.growthPerLayer * (Mathf.Max(1, layer) - 1);
            return linear * Mathf.Pow(cfg.stepFactor, steps);
        }

        /// <summary>经验倍率：默认与威胁曲线同源，XML 可整体覆盖。</summary>
        public static float XpFactor(int layer)
        {
            return Cfg.xpFactorOverride > 0f ? Cfg.xpFactorOverride : LayerFactor(layer);
        }

        /// <summary>层 N 威胁点：原版统一入口（含财富曲线 + EDL 位阶 postfix）× 层级系数 × BOSS 层放大。</summary>
        public static float ThreatPoints(Map homeMap, int layer)
        {
            float tp = DungeonSiteGen.BaseThreatPoints(homeMap) * LayerFactor(layer);
            if (IsBossLayer(layer))
                tp *= Cfg.bossThreatFactor;
            return tp;
        }

        /// <summary>BOSS 层奖励档位：III 档地板起，每 rewardTierStepLayers 层 +1 档，封顶 V。</summary>
        public static int RewardTier(int layer)
        {
            MMT_MazeTierDef cfg = Cfg;
            int step = Mathf.Max(1, cfg.rewardTierStepLayers);
            int tier = cfg.rewardTierFloor + Mathf.Max(0, layer - cfg.bossLayerInterval) / step;
            return Mathf.Clamp(tier, cfg.rewardTierFloor, 5);
        }

        /// <summary>BOSS 选怪战力下限：段位档位值之上，每深入一个 BOSS 间隔上浮一档
        /// （F~D 40 → B~A 110 → S+ 150 的阶梯序列递进）。</summary>
        public static float MinCombatPower(int snapshotTier, int layer)
        {
            float baseLine = BossPool.MinCombatPowerForTier(snapshotTier);
            int interval = Mathf.Max(1, Cfg.bossLayerInterval);
            int steps = (Mathf.Max(1, layer) - 1) / interval;
            float[] ladder = { 40f, 110f, 150f };
            int idx = 0;
            while (idx < ladder.Length - 1 && ladder[idx] < baseLine)
                idx++;
            idx = Mathf.Min(ladder.Length - 1, idx + steps);
            return Mathf.Max(baseLine, ladder[idx]);
        }
    }
}
