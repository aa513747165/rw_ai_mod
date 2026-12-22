using System.Collections.Generic;
using IsekaiDungeons;
using IsekaiLeveling.MobRanking;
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

        /// <summary>混编起始层段位（默认 B，即第 4 档：0=F,1=E,2=D,3=C,4=B,5=A,6=S,7=SS,8=SSS,9=Nation）。
        /// 层段位低于本值时不拦截原 mod 抽怪/抽 Boss 链；达到本值起普通怪、BOSS 与随从都按 IC/其它双池混编。</summary>
        public MobRankTier mixStartTier = MobRankTier.B;

        /// <summary>混编层 Isekai Creatures 池占比（默认 0.5 = IC 50% / 其它全 mod 50%；IC 不可用时自动全走其它池）。</summary>
        public float icSpawnShareFromMixTier = 0.5f;

        /// <summary>其它池（非 Isekai Creatures）BOSS 是否追加 MMT 副本同款霸主威压/词缀/技能/阶段缩放
        /// （与 MMT 副本 Boss 生成后处理一致；位阶属性倍率仍由 Isekai 按层 tier 提供）。</summary>
        public bool applyMmtBossRankToOtherBosses = true;

        /// <summary>全 mod 候选池通用黑名单（PawnKindDef 或 race defName）：默认剔除夜魇（隐形催眠周期）、
        /// 血肉核（站桩器官）、灵能球（特殊实体机制）、金属恐怖（孢子感染外溢基地），以及自带名单外的其他不想要单位。
        /// 异形常规战斗体（吞噬兽/奇美拉/恐惧巨尸/夜魔/掠视者/血肉兽等）默认保留进池。</summary>
        public List<string> poolKindBlacklist = new List<string>
        {
            "Nociosphere", "FleshmassNucleus", "Revenant", "Metalhorror"
        };

        /// <summary>额外 Boss 白名单（PawnKindDef defName；可填第三方或 MMT 指定 Boss，绕过自动池过滤直接入其它 Boss 池）。</summary>
        public List<string> bossPoolKindNames = new List<string>();

        /// <summary>额外普通怪白名单（PawnKindDef defName；含希望手动加入的普通层怪或特定人形战斗 kind）。</summary>
        public List<string> normalPoolKindNames = new List<string>();

        /// <summary>true = 迷宫单房预算改用副本（DungeonSiteGen）袭击点公式再乘层级系数 LayerFactor(N)：
        /// 总守卫预算 = BaseThreatPoints(homeMap) × (进入人数 ÷ 殖民总人数) × dungeonSiteThreatFactor × dungeonGuardFraction × LayerFactor(N)
        /// （BaseThreatPoints = 原版 DefaultThreatPointsNow，已含财富/人口/threatScale/适应度/定居天数，
        /// 并经 RaidThreatScaling 乘过当前 EDL threatFactor，因此此处不再重复乘 EDL threatFactor）。
        /// false = 沿用旧公式 roomBaseBudget × LayerFactor(N) × 快照EDL位阶threatFactor。</summary>
        public bool budgetUseDungeonThreatPoints = true;

        /// <summary>副本口径下 BaseThreatPoints 是否再乘「进入人数 ÷ 殖民总人数」比例（默认 true，小队人数占全殖民地比例越高预算越足）。</summary>
        public bool budgetScaleByEnteringRatio = true;

        /// <summary>副本据点类型系数（对应副本 GenerateDungeonSite 的 siteThreatFactor：
        /// 扫描池参考：试炼场 1.2、职业圣殿 1.4、机械据点 1.6、Boss 巢穴 2.0；默认 1.0 标准副本基准）。</summary>
        public float dungeonSiteThreatFactor = 1.0f;

        /// <summary>守卫预算占比（对应副本 DungeonSiteGen.GuardBudgetFraction = 0.7）。</summary>
        public float dungeonGuardFraction = 0.7f;

        /// <summary>副本口径下是否把「整层守卫总预算」均摊到本层所有普通战斗房：
        /// true（默认）每房 = 整层守卫总点 ÷ 战斗房数（符合副本一个据点一支守卫队的语义）；
        /// false 每个战斗房都拿整份守卫总点（点数尺度远大于原 150 点/房，极易塞满 30 只上限，慎用）。</summary>
        public bool budgetSpreadAcrossCombatRooms = true;

        /// <summary>剩余预算转化开关：普通战斗房因满 30 只上限或余额买不起下一只而没用完的预算，
        /// 转为对房内已生成怪物的装备强化/附魔、MMT 精英词缀、ERP 精英压缩强化或 Isekai 精英化（不再整笔丢弃）。</summary>
        public bool spendLeftoverBudgetOnUpgrades = true;

        /// <summary>投入转化的剩余预算比例（默认 1.0 = 全部投入）。</summary>
        public float leftoverUpgradeBudgetFraction = 1f;

        /// <summary>每轮给有装备单位做一次武器+防具 LootRoll 只升不降补掷的扣点单价。</summary>
        public float leftoverEquipRollCost = 35f;

        /// <summary>单只怪最多接受的装备补掷轮数（防重复刷出过高强化）。</summary>
        public int leftoverEquipRollsPerPawn = 2;

        /// <summary>每挂 1 条 MMT 精英词缀（副本同款 MMT_EliteAffix）消耗的预算点数。</summary>
        public float leftoverAffixCost = 60f;

        /// <summary>剩余预算转化下单只怪最多叠的 MMT 词缀条数。</summary>
        public int leftoverMaxAffixesPerPawn = 2;

        /// <summary>剩余预算挂词缀时的最低词缀池位阶索引（默认 2=D 段，使低层也能抽到 Tough/Swift 起步词缀）。</summary>
        public int leftoverMinAffixTierIndex = 2;

        /// <summary>装了 Elite Raid Plus（3598139446）时是否用其压缩精英强化（EliteEnhancementService.Apply）消耗剩余预算。</summary>
        public bool leftoverUseErpEnhancement = true;

        /// <summary>迷宫普通怪可获得的最高 ERP 精英等级（默认 6，strengthValue 8 倍；7+ 为 ERP Boss 级 10~40 倍）。</summary>
        public int leftoverMaxErpLevel = 6;

        /// <summary>ERP 精英强化价格 = max(40, 基础CP × (strengthValue - 1) × 本缩放系数)。</summary>
        public float leftoverErpCostScale = 0.5f;

        /// <summary>Isekai 怪物 SetEliteOverride(true) 精英化价格 = max(40, 基础CP × 本系数)。</summary>
        public float leftoverIsekaiEliteCostFactor = 1f;

        /// <summary>单只怪在剩余预算转化中最多吃掉的点数 = max(100, 基础CP × 本倍数)，防单怪吞掉整房预算；≤0 不限。</summary>
        public float leftoverMaxSpendPerPawnFactor = 6f;

        /// <summary>守层 BOSS 是否改用「守卫占比之外的剩余份额」预算计算（份额 = 1 − dungeonGuardFraction，默认 1−0.7=0.3）。
        /// 固定只出 1 只守层 BOSS；预算选种类或生成失败时回退原 mod 原生 SpawnBoss 逻辑。</summary>
        public bool bossBudgetEnabled = true;

        /// <summary>BOSS 预算下限（点数）：低人数占比/低基地威胁时兜底，防预算为 0 买不起任何 Boss。</summary>
        public float bossBudgetMinPoints = 120f;

        /// <summary>Boss 本体选种类最多动用的预算/CP 贴合上限（默认 600）：B_boss 中超出本上限的部分以及没花完的部分，
        /// 全部转为该 Boss 的剩余预算压缩精英强化，防止高层预算买穿 Boss 池顶。设 ≤0 表示不封顶本体预算。</summary>
        public float bossKindMaxBudget = 600f;

        /// <summary>Boss 剩余/超出预算压缩精英转化总开关。</summary>
        public bool bossLeftoverUpgradeEnabled = true;

        /// <summary>在 Boss 自身 ApplyBossRank 已挂词缀之外，剩余预算最多额外给 Boss 叠的 MMT 词缀条数。</summary>
        public int bossLeftoverMaxExtraAffixes = 2;

        /// <summary>Boss 剩余预算最多做的装备 LootRoll 只升不降补掷轮数。</summary>
        public int bossLeftoverEquipRolls = 3;

        /// <summary>Boss 剩余预算是否优先用 ERP 压缩精英强化（EliteEnhancementService.Apply）。</summary>
        public bool bossLeftoverUseErp = true;

        /// <summary>Boss 可获得的最高 ERP 精英等级（默认 7 = ERP Boss 级第一档 strengthValue 10；普通小怪默认上限为 6，可按需调到 8~10）。</summary>
        public int bossLeftoverMaxErpLevel = 7;

        /// <summary>Boss 剩余预算做 Isekai 升 1 阶时允许超出层段位的最大段数（默认 1，0 关闭升阶；Boss 本身已精英所以用升阶代替普通怪精英化）。</summary>
        public int bossLeftoverRankHeadroom = 1;

        /// <summary>Boss 每次 Isekai 升 1 阶的剩余预算价格 = max(60, 基础CP × 本系数)。</summary>
        public float bossLeftoverRankUpCostFactor = 1.5f;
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

        /// <summary>迷宫单战斗房预算主入口（带地图上下文）：开启 budgetUseDungeonThreatPoints 时走副本袭击点公式
        /// BaseThreatPoints(home) × (进入人数/殖民总人数) × siteFactor × guardFraction × LayerFactor(N)（默认按战斗房数均摊）。</summary>
        public static float TargetRoomBudgetForMap(int layer, int edlTierIndex, Map mazeMap)
        {
            MMT_MazeTierDef cfg = Cfg;
            if (!cfg.budgetUseDungeonThreatPoints)
                return TargetRoomBudget(layer, edlTierIndex);

            Map home = Find.AnyPlayerHomeMap ?? mazeMap;
            float baseThreat = DungeonSiteGen.BaseThreatPoints(home);
            float enterRatio = EnteringRatioForMap(mazeMap, out _, out _);
            float total = Mathf.Max(0f, baseThreat) * enterRatio
                * Mathf.Max(0f, cfg.dungeonSiteThreatFactor)
                * Mathf.Max(0f, cfg.dungeonGuardFraction)
                * LayerFactor(layer);
            if (cfg.budgetSpreadAcrossCombatRooms)
                total /= Mathf.Max(1, CombatRoomCount(mazeMap));
            return Mathf.Max(20f, total);
        }

        /// <summary>殖民总人数：全地图自由殖民者数（下限 1）。注意 PawnsFinder.AllMaps_FreeColonists 复用静态缓存列表，只取 Count 不留引用。</summary>
        public static int TotalColonistCount()
        {
            int n = PawnsFinder.AllMaps_FreeColonists?.Count ?? 0;
            return Mathf.Max(1, n);
        }

        /// <summary>进入人数占比 = 进入人数 ÷ 殖民总人数（夹取到 [0,1]；未识别到进入人数时回退按全员 1.0 算，避免 tiny 比例导致空层）。</summary>
        public static float EnteringRatioForMap(Map mazeMap, out int enterCount, out int totalColonists)
        {
            totalColonists = TotalColonistCount();
            if (!Cfg.budgetScaleByEnteringRatio)
            {
                enterCount = totalColonists;
                return 1f;
            }
            enterCount = MMTMazeBridge.GeneratingEnterCount;
            if (enterCount <= 0 && mazeMap != null && mazeMap.mapPawns != null)
                enterCount = mazeMap.mapPawns.FreeColonists.Count;
            if (enterCount <= 0)
            {
                enterCount = totalColonists;
                return 1f;
            }
            return Mathf.Clamp01((float)enterCount / totalColonists);
        }

        /// <summary>本层参与预算分配的普通战斗房数量（DungeonRoomRole.Combat）。</summary>
        public static int CombatRoomCount(Map map)
        {
            DungeonMapComponent dc = map != null ? map.GetComponent<DungeonMapComponent>() : null;
            if (dc?.rooms == null || dc.rooms.Count == 0)
                return 1;
            int count = 0;
            for (int i = 0; i < dc.rooms.Count; i++)
            {
                DungeonRoom room = dc.rooms[i];
                if (room != null && room.role == DungeonRoomRole.Combat)
                    count++;
            }
            return Mathf.Max(1, count);
        }

        /// <summary>预算公式说明串（每层生成后打一次日志便于实机核对点数）。</summary>
        public static string DescribeRoomBudget(int layer, int edlTierIndex, Map mazeMap)
        {
            MMT_MazeTierDef cfg = Cfg;
            float perRoom = TargetRoomBudgetForMap(layer, edlTierIndex, mazeMap);
            if (!cfg.budgetUseDungeonThreatPoints)
            {
                MMT_ProgressionTierDef t = ProgressionProfile.TierByIndex(Mathf.Clamp(edlTierIndex, 0, 8));
                float edlThreat = t != null ? t.threatFactor : 1f;
                return $"旧公式：{cfg.roomBaseBudget:F0} × LayerFactor({LayerFactor(layer):F3}) × 快照EDL系数({edlThreat:F2}) = {perRoom:F1}/房";
            }
            Map home = Find.AnyPlayerHomeMap ?? mazeMap;
            float baseThreat = DungeonSiteGen.BaseThreatPoints(home);
            float enterRatio = EnteringRatioForMap(mazeMap, out int enterCount, out int totalColonists);
            float effectiveBase = Mathf.Max(0f, baseThreat) * enterRatio;
            float totalGuard = effectiveBase * Mathf.Max(0f, cfg.dungeonSiteThreatFactor)
                * Mathf.Max(0f, cfg.dungeonGuardFraction) * LayerFactor(layer);
            int rooms = CombatRoomCount(mazeMap);
            string enterText = cfg.budgetScaleByEnteringRatio
                ? $" × 人数占比({enterCount}/{totalColonists}={enterRatio:F2})"
                : "";
            return cfg.budgetSpreadAcrossCombatRooms
                ? $"副本口径均摊：BaseThreat({baseThreat:F0}){enterText}={effectiveBase:F0} × 据点系数({cfg.dungeonSiteThreatFactor:F2}) × 守卫占比({cfg.dungeonGuardFraction:F2}) × LayerFactor({LayerFactor(layer):F3}) = 整层守卫总点 {totalGuard:F0}，分 {rooms} 个战斗房 → {perRoom:F1}/房"
                : $"副本口径每房全额：BaseThreat({baseThreat:F0}){enterText}={effectiveBase:F0} × {cfg.dungeonSiteThreatFactor:F2} × {cfg.dungeonGuardFraction:F2} × LayerFactor({LayerFactor(layer):F3}) = {perRoom:F1}/房（未按 {rooms} 房均摊）";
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
