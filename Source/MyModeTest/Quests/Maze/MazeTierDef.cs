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

        /// <summary>迷宫 BOSS 房目标边长（正方形边格数，默认 12 即 12×12；原 mod 与普通房同为随机 8~12）。
        /// 对每层 Boss 角色房（普通层守层领主房与每 10 层领主巢穴房）生效；&lt;=8 表示不额外放大（恢复原随机尺寸）。
        /// 放大仅在原 BOSS 房周边空闲岩体内外扩（保留与其它房间的岩壁间距、地图边缘留白与走廊衔接）；
        /// 12 格在原生薄岩顶支撑范围内无需柱子，若手动调大到 &gt;12 格会自动在房内放置天然岩石柱防塌顶。</summary>
        public int bossRoomSize = 12;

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

        /// <summary>清层基础历练经验回退值（仅当快照 EDL 位阶在 MMT_ProgressionTiers 查不到 xpReward 时使用；正常取 EDL 段位 xpReward）。</summary>
        public float clearXpBase = 200f;

        /// <summary>每层线性经验增量（默认 0.1 → XpFactor = 1 + N×0.1，纯线性无上限，不与 LayerFactor 复利）。</summary>
        public float xpGrowthPerLayer = 0.1f;

        /// <summary>经验倍率覆盖（>0 时 xpFactor 强制用本值，忽略 1 + N×xpGrowthPerLayer；默认 0 = 按线性公式）。</summary>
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

        /// <summary>单只怪在剩余预算转化中最多吃掉的点数 = max(100, 基础CP × 本倍数)，防单怪吞掉整房预算；≤0 不限（默认 0）。</summary>
        public float leftoverMaxSpendPerPawnFactor;

        /// <summary>守层 BOSS 是否改用「守卫占比之外的剩余份额」预算计算（份额 = 1 − clamp(dungeonGuardFraction,0,1)，默认 1−0.7=0.3）。
        /// 固定只出 1 只守层 BOSS 本体；预算选种类或生成失败时回退有界预算 SpawnBoss（同样受 Boss 本体窗口与随从池约束）。</summary>
        public bool bossBudgetEnabled = true;

        /// <summary>BOSS 预算下限（点数）：低人数占比/低基地威胁时兜底，防预算为 0 买不起任何 Boss。</summary>
        public float bossBudgetMinPoints = 120f;

        /// <summary>Boss 本体选种类最多动用的预算/CP 贴合上限（默认 0 = 不封顶，完全按 B_boss 袭击点预算选种类）：
        /// &gt;0 时 B_boss 超出本上限的部分以及没花完的部分转为该 Boss 的剩余预算压缩精英强化。</summary>
        public float bossKindMaxBudget;

        /// <summary>Boss 本体选种类的预算窗口容忍倍率（默认 1.0 = 严格不超 kindBudget，运行期夹取到 [1.0, 1.25]）。
        /// IC 侧与「其它」池共用同一窗口上限 acceptCap = kindBudget × bossKindBudgetTolerance，不再默认放行 1.2/1.25 倍超支。</summary>
        public float bossKindBudgetTolerance = 1f;

        /// <summary>普通战斗房只数自定义上限（默认 0 = 不覆盖，沿用原 mod maxCreaturesPerRoom 默认 30 只，溢出预算走压缩；
        /// 设 &gt;0 时才在迷宫刷怪作用域内覆盖 MaxCreaturesPerRoom）。</summary>
        public int roomCreatureCap;

        /// <summary>每多少预算点 = 1 个强度增量单位（用于普通房压缩等级成本 cost=(strengthValue−1)×levelBaseCp 与 Boss 折算基准，默认 150）。</summary>
        public float levelBaseCp = 150f;

        /// <summary>MMT 自有压缩 hediff 每多少预算点数折 1 级压缩等级 L（默认 150，与 levelBaseCp 相等时 L=强度增量）。</summary>
        public float compressionPointsPerUnit = 150f;

        /// <summary>压缩 hediff 每级 L 有效生命加成（默认 1.0 → 有效生命 = 1+L 倍，通过承伤倒数实现）。</summary>
        public float compressionHpPerLevel = 1f;

        /// <summary>压缩 hediff 每级 L 近战伤害加成（默认 0.12 → 近战伤害 ×(1+0.12L)）。</summary>
        public float compressionDamagePerLevel = 0.12f;

        /// <summary>压缩 hediff 每级 L 远程单发伤害加成（默认 0.12，与近战同斜率 → Projectile.DamageAmount ×(1+0.12L)）。</summary>
        public float compressionRangedDamagePerLevel = 0.12f;

        /// <summary>压缩 hediff 每级 L 冷却缩短基数（默认 0.04 → 冷却 ×1/(1+0.04L)）。</summary>
        public float compressionCooldownPerLevel = 0.04f;

        /// <summary>压缩冷却倍率软底（默认 0.2 = 最高 5 倍攻速，避免高压缩下攻速无限放大）。</summary>
        public float compressionCooldownFloor = 0.2f;

        /// <summary>压缩 hediff 每级 L 利/钝护甲加值（默认 0.01）。</summary>
        public float compressionArmorPerLevel = 0.01f;

        /// <summary>压缩自然护甲加值上限（默认 0.4；叠加位阶与 BossRank 护甲偏移后仍保留穿甲收益，避免近免伤）。</summary>
        public float compressionMaxArmor = 0.4f;

        /// <summary>Boss 房随从单只选怪预算占本层 Boss 预算 B_boss 的比例（默认 0.25，替代原 mod 的 float.MaxValue 无限预算；
        /// 在 Boss 预算作用域内始终受本上限与剩余随从预算池双重约束，设 ≤0 时随从额度为 0 不再无限刷怪）。</summary>
        public float bossMinionBudgetShare = 0.25f;

        /// <summary>Boss 随从共享总预算池占本层 Boss 预算 B_boss 的比例（默认 0.5，运行期夹取到 [0, 0.8]）。
        /// 所有随从按实际本体 CP 从池中递减扣减，池耗尽或余额买不起合法候选时停止刷随从，不再每只各自独享 0.25 份额。</summary>
        public float minionTotalShare = 0.5f;

        /// <summary>Boss 随从未花选怪配额是否压入随从 MMT 压缩 hediff（默认 true，随从强度随 B_boss 与 LayerFactor 持续增长）。</summary>
        public bool bossMinionCompressionEnabled = true;

        /// <summary>Boss 随从未花选怪配额投入压缩的比例（默认 1.0 = 全部投入）。</summary>
        public float bossMinionCompressionBudgetFactor = 1f;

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

        // ==================== 掉落预算与渠道开关（详见 docs/mmt-maze-loot-design.md） ====================

        /// <summary>清层原版式奖励发放范围：AllFloors = 普通层与 BOSS 层都发（普通层乘 normalFloorLootFactor）；
        /// BossFloorsOnly = 仅 BOSS 层发，普通层只给历练经验。</summary>
        public string lootScopeMode = "AllFloors";

        /// <summary>普通层清层原版式预算系数（乘在层预算上，默认 0.6）。</summary>
        public float normalFloorLootFactor = 0.6f;

        /// <summary>BOSS 层清层总预算系数（默认 1.0；bossLairCountsInLootBudget=true 时 MMT 巢穴包市价从中扣除）。</summary>
        public float lootBossLayerFactor = 1f;

        /// <summary>true = 迷宫藏宝房生成地面小堆（走预算公式 × TreasureLootFraction）；false = 藏宝房不生成物资。</summary>
        public bool allowTreasureRoomLoot = false;

        /// <summary>true = 放行原 mod 兽栏物资（默认 false）。</summary>
        public bool allowBeastVault = false;

        /// <summary>true = 放行原 mod 击杀魔核掉落 SpawnManaCoreDrops（按怪位阶概率，默认 false）。</summary>
        public bool allowKillManaCoreDrops = false;

        /// <summary>true = 放行精英词缀额外装备掉落 DropAffixLoot（默认 false）。</summary>
        public bool allowAffixLoot = false;

        /// <summary>EDL 预算基数模式：VanillaCurve = 按进本快照 EDL 位阶取本 kind 原版 lootValueByRank 曲线值锚定（第 1 层基准袭击点下 1:1）；
        /// PerRaidPoint = 纯袭击点单价折算 lootRefRaidPoints × lootValuePerRaidPoint × (1 + lootEdlBonusPerTier × 快照EDL位阶)。</summary>
        public string lootBaseMode = "VanillaCurve";

        /// <summary>PerRaidPoint 模式下每点参考有效袭击点折算的银币预算（默认 0.108，2500 × 0.108 = 270 银对齐原版 F 预算）。</summary>
        public float lootValuePerRaidPoint = 0.108f;

        /// <summary>PerRaidPoint 模式下快照 EDL 每高 1 位阶基数的加成比例（默认 0.35，仅 PerRaidPoint 模式生效）。</summary>
        public float lootEdlBonusPerTier = 0.35f;

        /// <summary>参考有效袭击点（BaseThreatPoints × 人数占比），此处袭击点相对倍率 raidScale = 1（默认 2500）。</summary>
        public float lootRefRaidPoints = 2500f;

        /// <summary>袭击点相对倍率幂次：raidScale = (有效袭击点 / lootRefRaidPoints)^lootRaidScalePower。
        /// 默认 1.0 = 与怪物预算一样线性正比袭击点；0.5 = 平方根阻尼。不封上限。</summary>
        public float lootRaidScalePower = 1f;

        /// <summary>掉落有效袭击点是否乘「进入人数 ÷ 殖民总人数」比例（默认 true，独立于怪物 budgetScaleByEnteringRatio）。</summary>
        public bool lootScaleByEnteringRatio = true;

        /// <summary>层数价值曲线模式（均无层数上限）：SameAsThreat（默认）= 与怪物 LayerFactor(N) 完全相同（含 ×1.5 阶跃）；
        /// Independent = (lootBaseFactor + lootGrowthPerLayer×(N-1)) × lootStepFactor^floor((N-1)/BOSS间隔)；PowerOfThreat = LayerFactor(N)^lootLayerExponent。</summary>
        public string lootLayerCurveMode = "SameAsThreat";

        /// <summary>lootLayerCurveMode = PowerOfThreat 时使用的指数（默认 0.5）。</summary>
        public float lootLayerExponent = 0.5f;

        /// <summary>Independent 层价值曲线线性基底（默认 1.0）。</summary>
        public float lootBaseFactor = 1f;

        /// <summary>Independent 层价值曲线每层线性增量（默认 0.1）。</summary>
        public float lootGrowthPerLayer = 0.1f;

        /// <summary>Independent 层价值曲线每跨一个 BOSS 间隔的阶跃乘数（默认 1.15，与怪物 1.5 区分开避免后期失控）。</summary>
        public float lootStepFactor = 1.15f;

        /// <summary>单次清层发放预算下限（银币，仅防 0 不封顶，默认 100）。</summary>
        public float lootMinValue = 100f;

        /// <summary>true 时原版基础包额外乘原 mod 设置的全局/深度战利品倍率 DungeonTunables.LootMultiplierFor(map)（默认 false，预算已由本公式独立决定）。</summary>
        public bool lootRespectOriginalLootMultiplier = false;

        /// <summary>单次调用原版 GenerateClearLoot 的基础包预算上限（默认 40000）。超过此额度的预算改用公开 API 配货补足，
        /// 避免循环调原版生成器导致保底魔核包/星碎片/裂隙卷轴翻倍。</summary>
        public float lootSingleRollTarget = 40000f;

        /// <summary>装备份额期望件数上限软阀（默认 60；设 0 = 放宽到 500 保护件数）。买不完的装备预算自动流入材料/高值材料兜底，价值不丢。</summary>
        public int lootMaxExtraGearPieces = 60;

        /// <summary>装备份额计算期望件数的参考单件预算（默认 50000 银/件；期望件数 = clamp(ceil(gearBudget/本值), 2, lootMaxExtraGearPieces)）。</summary>
        public float lootRefGearUnitBudget = 50000f;

        /// <summary>超额预算圣物抽取次数软阀（默认 24；设 0 = 上限 512 次保护，抽干池或预算花完自停；未花完预算流入装备/材料/兜底）。</summary>
        public int lootMaxExtraRelicDraws = 24;

        /// <summary>超额预算每满多少银币补抽 1 颗 Isekai 符文（默认 50000，按市价从预算扣减；设 0 = 不补）。</summary>
        public float lootBonusRunePerExtraValue = 50000f;

        /// <summary>补抽符文总颗数软阀（默认 24；设 0 = 不限颗数但受安全迭代夹取；只抽科技合规符文）。</summary>
        public int lootMaxRunesPerClear = 24;

        /// <summary>最终兜底预算中分给魔核的份额比例（默认 0.15，控制魔核附带的 MMT 历练经验通胀；未用完份额并入高值材料）。</summary>
        public float lootFillerCoreFraction = 0.15f;

        /// <summary>兜底魔核地面堆数软上限（默认 40 堆；0 = 不限堆数仅受份额预算约束）。</summary>
        public int lootMaxCoreStacks = 40;

        /// <summary>兜底高值材料子池规模：从当前科技合规材料按市价降序取前 N 名（默认 64）。</summary>
        public int lootHighValueMaterialTopN = 64;

        /// <summary>兜底高值材料软目标堆数（默认 150；预算仍多时在硬上限内继续用高值材料吸收）。</summary>
        public int lootMaxFillerMaterialStacks = 150;

        /// <summary>兜底高值材料硬堆数保护上限（默认 400；设 0 放宽为 2000 保护上限；超出后余量转弹性强化装备收尾）。</summary>
        public int lootFillerHardMaxStacks = 400;

        /// <summary>兜底黄金+白银共享的最大价值额度（银币，默认 20000，金银只做零头找零；设 0 = 不限金银额度）。</summary>
        public float lootMaxLooseStackValue = 20000f;

        /// <summary>装备配货后剩余预算中用于材料配货的比例（默认 1.0）。</summary>
        public float lootMaterialBudgetShare = 1f;

        /// <summary>材料配货阶段地面材料堆数软阀（默认 120 堆，触顶后余量自动流入高值材料兜底；设 0 = 不设本软阀）。</summary>
        public int lootMaxExtraMaterialStacks = 120;

        /// <summary>材料配货参考每堆价值（默认 50000 银；目标堆数 = clamp(ceil(matBudget/本值), min(8,软阀), 软阀)）。</summary>
        public float lootRefMaterialStackValue = 50000f;

        /// <summary>科技水平门禁开关（默认 true）：物品 techLevel ≤ 当前科技上限且直接研究前置与可用配方研究已完成。</summary>
        public bool lootRespectTechLevel = true;

        /// <summary>科技上限手动覆盖（TechLevel 名称如 Industrial/Spacer/Ultra；空或 Undefined = 自动取派系基础科技与已完成普通研究最高 techLevel 的最大值）。</summary>
        public string lootTechCapOverride = "";

        /// <summary>迷宫掉落额外物品黑名单（ThingDef defName 列表，即便科技合规也不掉）。</summary>
        public List<string> lootItemBlacklist = new List<string>();

        /// <summary>跨 Mod/MMT 装备与材料池开关（默认 true）：掉落配货池包含其它已装 Mod 与 MMT 自有的合规装备和资源，不受原 Mod lootFromOtherMods 限制。</summary>
        public bool lootAllowCrossModItems = true;

        /// <summary>每多少清层预算额外多跑一轮原版额外宝箱概率表（默认 0 = 严格保持原版保底箱+额外箱期望个数）。</summary>
        public float lootExtraChestRollsPerValue = 0f;

        /// <summary>BOSS 层 MMT 巢穴包额外加投层数步长（默认 25：每满 K 层额外加投 floor(N/K) 份；设 0 = 严格只投 1 份）。</summary>
        public int bossLairExtraCopyStepLayers = 25;

        /// <summary>BOSS 层 MMT 巢穴包额外加投份数上限（默认 10，即最多合计 11 份；设 ≤0 时按 20 保护上限）。</summary>
        public int bossLairMaxExtraCopies = 10;

        /// <summary>true（默认）= BOSS 层仍投 MMT 巢穴包，但其实际落地市价计入本层清层总预算 V(N)，只把扣除后的余额配给散装战利品；false = 巢穴包在预算外额外叠加。</summary>
        public bool bossLairCountsInLootBudget = true;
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

        /// <summary>Boss 本体选种类预算窗口容忍倍率（夹取 [1.0, 1.25]，默认 1.0 不超预算）。</summary>
        public static float BossKindBudgetTolerance => Mathf.Clamp(Cfg.bossKindBudgetTolerance, 1f, 1.25f);

        /// <summary>Boss 随从共享总预算池占比（夹取 [0, 0.8]，默认 0.5）。</summary>
        public static float MinionTotalShare => Mathf.Clamp(Cfg.minionTotalShare, 0f, 0.8f);

        private static readonly string[] RomanTiers = { "I", "II", "III", "IV", "V" };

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

        /// <summary>历练经验倍率（默认线性 1 + N×xpGrowthPerLayer = 1 + 0.1N，无复利无上限；xpFactorOverride>0 时覆盖）。</summary>
        public static float XpFactor(int layer)
        {
            MMT_MazeTierDef cfg = Cfg;
            if (cfg.xpFactorOverride > 0f)
                return cfg.xpFactorOverride;
            int n = Mathf.Max(1, layer);
            return Mathf.Max(0f, 1f + n * Mathf.Max(0f, cfg.xpGrowthPerLayer));
        }

        /// <summary>EDL 基础经验：快照 EDL 位阶对应 MMT_ProgressionTierDef.xpReward（F 200 … SSS 16200），查不到回退 clearXpBase。</summary>
        public static float EdlBaseXp()
        {
            try
            {
                MMT_ProgressionTierDef tier = ProgressionProfile.TierByIndex(SnapshotEdlTierForLoot());
                if (tier != null && tier.xpReward > 0f)
                    return tier.xpReward;
            }
            catch (System.Exception ex)
            {
                Log.WarningOnce("[MMT] 读取迷宫 EDL 基础经验 xpReward 异常，回退 clearXpBase：" + ex.Message, 0x4D58_0001);
            }
            return Mathf.Max(1f, Cfg.clearXpBase);
        }

        /// <summary>清层时发给每名在场己方殖民者的历练经验：EDL 基础经验 × (1 + N×0.1)（不除人数）。</summary>
        public static float ClearXp(int layer)
        {
            return EdlBaseXp() * XpFactor(layer);
        }

        /// <summary>经验公式中文说明（传送门 gizmo 与清层信件共用，便于实机核对）。</summary>
        public static string DescribeXpRule(int layer)
        {
            float baseXp = EdlBaseXp();
            float factor = XpFactor(layer);
            return $"EDL基础经验 {baseXp:F0}（快照位阶）× 线性倍率 {factor:F2} = {ClearXp(layer):F0} 历练/人";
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
                * Mathf.Clamp(cfg.dungeonGuardFraction, 0f, 1f)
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
            float guardShare = Mathf.Clamp(cfg.dungeonGuardFraction, 0f, 1f);
            float totalGuard = effectiveBase * Mathf.Max(0f, cfg.dungeonSiteThreatFactor)
                * guardShare * LayerFactor(layer);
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

        // ==================== 掉落预算公式（无层数上限） ====================

        /// <summary>层数价值曲线 Lval(N)：无任何封顶 clamp，随层数单调增长。</summary>
        public static float LayerValueFactor(int layer)
        {
            MMT_MazeTierDef cfg = Cfg;
            int n = Mathf.Max(1, layer);
            string mode = cfg.lootLayerCurveMode ?? "SameAsThreat";
            if (mode == "SameAsThreat")
                return Mathf.Max(0.01f, LayerFactor(n));
            if (mode == "PowerOfThreat")
                return Mathf.Pow(Mathf.Max(0.01f, LayerFactor(n)), Mathf.Max(0.01f, cfg.lootLayerExponent));

            int interval = Mathf.Max(1, cfg.bossLayerInterval);
            int steps = (n - 1) / interval;
            float linear = Mathf.Max(0.01f, cfg.lootBaseFactor + cfg.lootGrowthPerLayer * (n - 1));
            return linear * Mathf.Pow(Mathf.Max(0.01f, cfg.lootStepFactor), steps);
        }

        /// <summary>掉落锚定用的快照 EDL 位阶（0~8；未取样时回退当前殖民地段位）。</summary>
        public static int SnapshotEdlTierForLoot()
        {
            GameComponent_MazeProgress gc = GameComponent_MazeProgress.Current;
            if (gc != null && gc.snapshotEdlTier >= 0)
                return Mathf.Clamp(gc.snapshotEdlTier, 0, 8);
            return Mathf.Clamp(MMTMazeBridge.SnapshotEdlTier(), 0, 8);
        }

        /// <summary>掉落口径的进入人数占比（独立开关 lootScaleByEnteringRatio，生成期优先取 GeneratingEnterCount）。</summary>
        public static float LootEnterRatio(Map mazeMap, out int enterCount, out int totalColonists)
        {
            totalColonists = TotalColonistCount();
            if (!Cfg.lootScaleByEnteringRatio)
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

        /// <summary>本层是否发放预算版原版清层奖励。</summary>
        public static bool GrantsClearLoot(int layer)
        {
            MMT_MazeTierDef cfg = Cfg;
            if (IsBossLayer(layer))
                return cfg.lootBossLayerFactor > 0f;
            if ((cfg.lootScopeMode ?? "AllFloors") == "BossFloorsOnly")
                return false;
            return cfg.normalFloorLootFactor > 0f;
        }

        /// <summary>EDL 预算基数 C(edlTier)：VanillaCurve 读 kind 原版曲线在快照位阶的值；PerRaidPoint 用袭击点单价基数。</summary>
        public static float ClearLootBaseRef(DungeonKindDef kind)
        {
            MMT_MazeTierDef cfg = Cfg;
            int edlTier = SnapshotEdlTierForLoot();
            if ((cfg.lootBaseMode ?? "VanillaCurve") == "PerRaidPoint")
            {
                return Mathf.Max(1f, cfg.lootRefRaidPoints) * Mathf.Max(0f, cfg.lootValuePerRaidPoint)
                    * Mathf.Max(0f, 1f + cfg.lootEdlBonusPerTier * edlTier);
            }
            if (kind?.lootValueByRank != null)
                return Mathf.Max(1f, kind.lootValueByRank.Evaluate(edlTier));
            return 270f * Mathf.Pow(2f, edlTier);
        }

        /// <summary>不含层类型系数的裸层预算 V_base(N) = C(edlTier) × raidScale × Lval(N)（藏宝房小堆也以此为基数）。</summary>
        public static float ClearLootBaseValue(Map mazeMap, int layer, DungeonKindDef kind)
        {
            MMT_MazeTierDef cfg = Cfg;
            float baseRef = ClearLootBaseRef(kind);
            Map home = Find.AnyPlayerHomeMap ?? mazeMap;
            float baseThreat = home != null ? Mathf.Max(0f, DungeonSiteGen.BaseThreatPoints(home)) : Mathf.Max(1f, cfg.lootRefRaidPoints);
            float enterRatio = LootEnterRatio(mazeMap, out _, out _);
            float effectivePts = baseThreat * enterRatio;
            float raidScale = cfg.lootRaidScalePower <= 0f
                ? 1f
                : (float)System.Math.Pow(effectivePts / Mathf.Max(1f, cfg.lootRefRaidPoints), cfg.lootRaidScalePower);
            return baseRef * raidScale * LayerValueFactor(layer);
        }

        /// <summary>清层总预算 V(N)（含普通层/BOSS 层系数，无上限；不发放时返回 0）。</summary>
        public static float ClearLootBudget(Map mazeMap, int layer, DungeonKindDef kind)
        {
            if (!GrantsClearLoot(layer))
                return 0f;
            MMT_MazeTierDef cfg = Cfg;
            float floorFactor = IsBossLayer(layer) ? cfg.lootBossLayerFactor : cfg.normalFloorLootFactor;
            float v = ClearLootBaseValue(mazeMap, layer, kind) * floorFactor;
            return Mathf.Max(Mathf.Max(0f, cfg.lootMinValue), v);
        }

        /// <summary>预算分解中文说明（清层日志与清层信件共用，保证实机可核对每个乘数）。</summary>
        public static string DescribeClearLootBudget(Map mazeMap, int layer, DungeonKindDef kind)
        {
            MMT_MazeTierDef cfg = Cfg;
            int edlTier = SnapshotEdlTierForLoot();
            float baseRef = ClearLootBaseRef(kind);
            Map home = Find.AnyPlayerHomeMap ?? mazeMap;
            float baseThreat = home != null ? Mathf.Max(0f, DungeonSiteGen.BaseThreatPoints(home)) : 0f;
            float enterRatio = LootEnterRatio(mazeMap, out int enterCount, out int totalColonists);
            float effectivePts = baseThreat * enterRatio;
            float raidScale = cfg.lootRaidScalePower <= 0f
                ? 1f
                : (float)System.Math.Pow(effectivePts / Mathf.Max(1f, cfg.lootRefRaidPoints), cfg.lootRaidScalePower);
            float lval = LayerValueFactor(layer);
            float floorFactor = IsBossLayer(layer) ? cfg.lootBossLayerFactor
                : ((cfg.lootScopeMode ?? "AllFloors") == "BossFloorsOnly" ? 0f : cfg.normalFloorLootFactor);
            float budget = ClearLootBudget(mazeMap, layer, kind);
            string scopeNote = floorFactor <= 0f ? "（本层按配置不发物品）" : "";
            return $"清层预算 {budget:F0} 银 = 基数 {baseRef:F0}（快照EDL位阶 {edlTier}）× 袭击倍率 {raidScale:F2}"
                + $"（有效袭击点 {effectivePts:F0} = BaseThreat {baseThreat:F0} × 人数 {enterCount}/{totalColonists}={enterRatio:F2}，参考点 {cfg.lootRefRaidPoints:F0}）"
                + $" × 层曲线 {lval:F2} × 层型系数 {floorFactor:F2}{scopeNote}";
        }

        /// <summary>奖励规则动态短句（传送门 gizmo 与清层信件共用，避免硬编码过时文案）。</summary>
        public static string DescribeLootRule(int layer)
        {
            MMT_MazeTierDef cfg = Cfg;
            bool boss = IsBossLayer(layer);
            string roman = RomanTiers[Mathf.Clamp(RewardTier(layer), 1, 5) - 1];
            string clearPart = GrantsClearLoot(layer)
                ? (boss
                    ? $"原版式战利品堆与宝箱（预算系数 {cfg.lootBossLayerFactor:F2}）"
                    : $"原版式战利品堆与宝箱（预算系数 {cfg.normalFloorLootFactor:F2}）")
                : "纯历练经验（无清层物品）";
            string extra = "";
            if (cfg.allowTreasureRoomLoot)
                extra += "藏宝房有战利品小堆；";
            if (cfg.allowKillManaCoreDrops)
                extra += "击杀怪物概率掉落魔核；";
            string techNote = cfg.lootRespectTechLevel ? "（战利品科技水平不超当前科技，含跨 Mod/MMT 装备与材料）" : "";
            if (boss)
            {
                int maxExtra = cfg.bossLairMaxExtraCopies > 0 ? cfg.bossLairMaxExtraCopies : 20;
                int extraCopies = cfg.bossLairExtraCopyStepLayers > 0
                    ? Mathf.Clamp(layer / cfg.bossLairExtraCopyStepLayers, 0, maxExtra) : 0;
                string lairPart = extraCopies > 0 ? $"MMT 巢穴战利品（{roman} 档，共 {1 + extraCopies} 份）" : $"MMT 巢穴战利品（{roman} 档）";
                if (cfg.bossLairCountsInLootBudget)
                {
                    string remainPart = GrantsClearLoot(layer)
                        ? "扣除巢穴包实际市价后的预算余额配散装战利品（余额为 0 则只放原版宝箱），另有原版转盘宝箱"
                        : "本层散装预算系数为 0，仅掉巢穴包与原版转盘宝箱";
                    return $"本层为 BOSS 层：掉落{lairPart}（计入本层清层总预算，预算系数 {cfg.lootBossLayerFactor:F2}），{remainPart}{techNote}。{extra}清层预算与怪物同曲线随层数无上限增长。";
                }
                return $"本层为 BOSS 层：掉落{clearPart}，并额外叠加{lairPart}{techNote}。{extra}清层预算与怪物同曲线随层数无上限增长。";
            }
            return $"本层为普通层：{clearPart}{techNote}。{extra}清层预算与怪物同曲线随层数无上限增长。";
        }
    }
}
