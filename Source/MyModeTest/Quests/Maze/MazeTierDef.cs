using System.Collections.Generic;
using IsekaiDungeons;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 迷宫难度与曲线参数表（mmt-maze-design.md）：迷宫本体由 Isekai Dungeons Add-on
    /// （MultiFloor 多层下行 + Carve 挖岩布局 + 门挡雾 + 房间苏醒）运行，本表只提供
    /// 接缝处的 MMT 难度/经验/主题映射参数。全部 XML 化，缺失回退同值内置默认。
    /// </summary>
    public class MMT_MazeTierDef : Def
    {
        /// <summary>层级难度系数基底（layerFactor = (baseFactor + growth×(N-1)) × stepFactor^floor((N-1)/bossLayerInterval)）。</summary>
        public float baseFactor = 1f;

        /// <summary>每层线性增量。</summary>
        public float growthPerLayer = 0.1f;

        /// <summary>每深入一个 BOSS 间隔的阶跃系数（层级越高难度加速上升）。</summary>
        public float stepFactor = 1.5f;

        /// <summary>BOSS 层间隔（每 interval 层一个 BOSS 层，第 10/20/30… 层）。</summary>
        public int bossLayerInterval = 10;

        /// <summary>普通层候选主题 DungeonKindDef defName 列表（字符串惰性解析，可用性不满足自动跳过；
        /// 空或全部不可用 = 走 fallbackKindDefName 的原 mod 通用按 rank 抽怪池）。</summary>
        public List<string> normalKindNames = new List<string>();

        /// <summary>BOSS 层专用 DungeonKindDef defName。</summary>
        public string bossKindDefName = "MMT_IsekaiMaze_BossLayer";

        /// <summary>兜底 DungeonKindDef defName（默认原 mod 保底通用怪池种类，永不缺怪）。</summary>
        public string fallbackKindDefName = "IsekaiDungeons_BreakDungeon";

        /// <summary>迷宫使用的 MultiFloorDungeonDef defName。</summary>
        public string mazePlanDefName = "MMT_IsekaiMazePlan";

        /// <summary>个体怪物段位随层爬升速度：每 rankLayersPerTier 层 rankIndex +1
        /// （以 EDL 历经位阶为起点；rankIndex 驱动原 mod 怪物位阶选怪与房间曲线插值）。</summary>
        public float rankLayersPerTier = 25f;

        /// <summary>rankIndex 上限（0=F … 8=SSS，9=Nation；超过该上限后难度继续由层级预算系数放大）。</summary>
        public float maxRankIndex = 9f;

        /// <summary>第 1 层单个战斗房间的基础怪物预算（combatPower 点）。迷宫内 BudgetFor 被精确改写为该目标预算，
        /// 不叠原 mod 深度爬坡/支线系数/kind 曲线/全局设置倍率/ThreatParity。每房预算 = roomBaseBudget × LayerFactor(N) × EDL位阶threatFactor。</summary>
        public float roomBaseBudget = 150f;

        /// <summary>清层全员基础历练经验（每名在场己方殖民者全额获得，不除人数；实际 = clearXpBase × xpFactor）。</summary>
        public float clearXpBase = 200f;

        /// <summary>经验倍率覆盖（>0 时 xpFactor 用本值替代 layerFactor；默认 0 = 与威胁曲线同源）。</summary>
        public float xpFactorOverride;

        /// <summary>BOSS 层 MMT 巢穴奖励档位地板（沿用 MMT BossLair III 档地板）。</summary>
        public int rewardTierFloor = 3;

        /// <summary>奖励档位随层抬升步长（每 stepLayers 层 +1 档，封顶 V）。</summary>
        public int rewardTierStepLayers = 20;
    }

    /// <summary>迷宫难度查表与 MMT 曲线映射入口：XML 优先、内置默认兜底。</summary>
    public static class MazeTier
    {
        private const string TierDefName = "MMT_MazeTier_Default";
        private static MMT_MazeTierDef cached;
        private static bool searched;
        private static MMT_MazeTierDef fallback;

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

        /// <summary>迷宫对应的 MultiFloorDungeonDef（来自原 mod 程序集 Def 类型，MMT 的 Def 实例）。</summary>
        public static MultiFloorDungeonDef PlanDef =>
            DefDatabase<MultiFloorDungeonDef>.GetNamedSilentFail(Cfg.mazePlanDefName ?? "MMT_IsekaiMazePlan");

        /// <summary>是否 BOSS 层（每 bossLayerInterval 层一个）。</summary>
        public static bool IsBossLayer(int layer)
        {
            int interval = Mathf.Max(1, Cfg.bossLayerInterval);
            return layer >= interval && layer % interval == 0;
        }

        /// <summary>层级难度系数：每层线性递增，每深入一个 BOSS 间隔整体再乘一次阶跃系数。</summary>
        public static float LayerFactor(int layer)
        {
            MMT_MazeTierDef cfg = Cfg;
            int interval = Mathf.Max(1, cfg.bossLayerInterval);
            int steps = (Mathf.Max(1, layer) - 1) / interval;
            float linear = cfg.baseFactor + cfg.growthPerLayer * (Mathf.Max(1, layer) - 1);
            return linear * Mathf.Pow(cfg.stepFactor, steps);
        }

        /// <summary>历练经验倍率（默认与层级系数同源，XML 可覆盖）。</summary>
        public static float XpFactor(int layer)
        {
            return Cfg.xpFactorOverride > 0f ? Cfg.xpFactorOverride : LayerFactor(layer);
        }

        /// <summary>清层时发给每名在场己方殖民者的历练经验（MMT 公式：clearXpBase × 倍率）。</summary>
        public static float ClearXp(int layer)
        {
            return Mathf.Max(0f, Cfg.clearXpBase) * XpFactor(layer);
        }

        /// <summary>第 N 层目标单房间怪物预算：基础 × 层级系数 × EDL 历经位阶威胁系数。</summary>
        public static float TargetRoomBudget(int layer, int edlTierIndex)
        {
            MMT_ProgressionTierDef tier = ProgressionProfile.TierByIndex(Mathf.Clamp(edlTierIndex, 0, 8));
            float edlThreat = tier != null ? tier.threatFactor : 1f;
            return Mathf.Max(20f, Cfg.roomBaseBudget) * LayerFactor(layer) * edlThreat;
        }

        /// <summary>个体怪物/选怪 rankIndex（连续值，原 mod SimpleCurve 曲线可直接插值）：
        /// EDL 历经位阶 + 层数缓慢爬升，封顶 maxRankIndex。</summary>
        public static float RankIndexForLayer(int layer, int edlTierIndex)
        {
            MMT_MazeTierDef cfg = Cfg;
            float layers = Mathf.Max(1f, cfg.rankLayersPerTier);
            float v = Mathf.Max(0, edlTierIndex) + (Mathf.Max(1, layer) - 1) / layers;
            return Mathf.Clamp(v, 0f, cfg.maxRankIndex);
        }

        /// <summary>BOSS 层 MMT 巢穴奖励档位：III 档地板起，每 stepLayers 层 +1 档，封顶 V。</summary>
        public static int RewardTier(int layer)
        {
            MMT_MazeTierDef cfg = Cfg;
            int step = Mathf.Max(1, cfg.rewardTierStepLayers);
            int tier = cfg.rewardTierFloor + Mathf.Max(0, layer - cfg.bossLayerInterval) / step;
            return Mathf.Clamp(tier, cfg.rewardTierFloor, 5);
        }

        /// <summary>层对应的 DungeonKindDef（按 floor 确定性选择，重访同层不漂移）：
        /// BOSS 层 → bossKindDefName；普通层 → normalKindNames 中可解析且 Available 的列表轮换，
        /// 空或全不可用 → fallbackKindDefName（原 mod 保底通用怪池）。</summary>
        public static DungeonKindDef ResolveKindForFloor(int floor)
        {
            MMT_MazeTierDef cfg = Cfg;
            if (IsBossLayer(floor))
            {
                DungeonKindDef boss = ResolveKind(cfg.bossKindDefName);
                if (boss != null)
                    return boss;
            }
            else if (cfg.normalKindNames != null && cfg.normalKindNames.Count > 0)
            {
                List<DungeonKindDef> candidates = new List<DungeonKindDef>();
                foreach (string name in cfg.normalKindNames)
                {
                    DungeonKindDef kind = ResolveKind(name);
                    if (kind != null && kind.Available)
                        candidates.Add(kind);
                }
                if (candidates.Count > 0)
                {
                    candidates.SortBy(k => k.defName);
                    return candidates[(Mathf.Max(1, floor) - 1) % candidates.Count];
                }
            }
            return FallbackKind;
        }

        private static DungeonKindDef FallbackKind
        {
            get
            {
                return ResolveKind(Cfg.fallbackKindDefName)
                    ?? ResolveKind("IsekaiDungeons_BreakDungeon");
            }
        }

        private static DungeonKindDef ResolveKind(string name)
        {
            if (name.NullOrEmpty())
                return null;
            return DefDatabase<DungeonKindDef>.GetNamedSilentFail(name);
        }
    }
}
