using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// MMT 全局设置（设计方案 §1）：产率/研究成本/传送/强化/爆墙调参与事件机制总开关。
    /// 硬性规则：任何 Incident / GameCondition / 任务 / 据点生成类机制落地时必须同步在此挂开关，
    /// 消费端在入口第一行做廉价 bool 短路；正面/中性默认开，恶意事故类默认关。
    /// 新字段一律带默认值，ExposeData 缺省回退，旧存档安全。
    /// </summary>
    public class MMTSettings : ModSettings
    {
        // —— 超凡收藏与圣物（Collectibles/） ——
        /// <summary>超凡收藏体系总开关：控制超凡基因液/超凡植入物稀有掉落（已植入效果不受影响）。</summary>
        public bool collectiblesEnabled = true;
        /// <summary>收藏物掉落概率倍率（0~3，默认 1；只乘收藏物概率，EDL S 门槛不变）。</summary>
        public float collectibleDropChanceFactor = 1f;
        /// <summary>圣物线索解读开启寻宝任务开关（关闭则线索不能使用，不会消耗）。</summary>
        public bool relicQuestsEnabled = true;
        /// <summary>迷宫清层超凡收藏额外掉落是否免预算（默认开，不挤占预算版战利品）。</summary>
        public bool mazeCollectibleFreeOfBudget = true;

        // —— 资源与研究 ——
        /// <summary>资源产率倍率（仅 MMT_ 前缀配方，postfix GenRecipe.MakeRecipeProducts）。</summary>
        public float resourceYieldFactor = 1f;
        /// <summary>研究成本倍率（仅 MMT_ 前缀研究）。</summary>
        public float researchCostFactor = 1f;

        // —— 强化与装备 ——
        /// <summary>强化成功率倍率（护盾强化与新武器强化共用）。</summary>
        public float enhanceSuccessFactor = 1f;
        /// <summary>仅限 MMT/原版装备强化：勾上后武器/护盾强化 comp 不挂到其它 mod 装备。</summary>
        public bool weaponEnhanceVanillaOnly = false;
        /// <summary>仅限 MMT/原版防具强化：勾上后防具强化 comp 对其它 mod 防具不生效。</summary>
        public bool apparelEnhanceVanillaOnly = false;

        // —— 小人物品锁（ItemLock/） ——
        /// <summary>物品锁总开关（关闭后锁定暂不生效，已保存的锁定记录保留）。</summary>
        public bool itemLockEnabled = true;

        /// <summary>是否显示选中玩家小人指令栏的“物品锁”批量按钮。</summary>
        public bool itemLockGizmoEnabled = true;
        /// <summary>合并 Isekai 精炼/符文到 MMT 强化/附魔（默认开；关闭恢复 Isekai 原生精炼窗口，已迁移数据不还原）。</summary>
        public bool mergeIsekaiForgeEnabled = true;

        // —— 随机掉落强化/附魔（RPG 支柱一，mmt-rpg-design.md §1） ——
        /// <summary>敌人装备随机强化/附魔开关：普通袭击者与精英/Boss 装备生成掷点（关闭敌人不再掷点，既有数据保留）。</summary>
        public bool lootRollEnabled = true;
        /// <summary>玩家奖励装备随机强化/附魔开关：副本/探索/迷宫宝箱/Isekai 奖励装备掷点（独立于敌人开关）。</summary>
        public bool playerLootRollEnabled = true;
        /// <summary>普通敌人附魔概率倍率（0-3）：只放大普通敌人的附魔出现概率，不影响精英/Boss 与玩家奖励。</summary>
        public float lootRollChanceFactor = 1f;
        /// <summary>敌人掉落装备价值折扣系数（0-1，默认 0.4）：敌人装备被缴获后强化/附魔增值乘此比例，手工强化/附魔一次后恢复全值。</summary>
        public float enemyGearValueFactor = 0.4f;
        /// <summary>袭击强度位阶缩放：一切袭击威胁点 × EDL 位阶系数（F 0.5 → SSS 2.0，含副本位阶系数）。</summary>
        public bool raidEdlScalingEnabled = true;
        /// <summary>敌方装备预算动态缩放：敌对 NPC 的 weaponMoney/apparelMoney 按线性公式 factor = Clamp(1 + 点数/步长 × 步进, 1, 上限) 放大（只增不减）。默认步长 1000、步进 0.1 下原版威胁点上限经 SSS 缩放后约 20000 点，实际 factor 上限通常约 ×3.0；副本/迷宫/委托等固定 CP 预算场景由调用方 PushSuppress 抑制。</summary>
        public bool enemyGearBudgetScalingEnabled = true;
        /// <summary>装备预算线性间隔点数（每 1 倍该间隔线性累积一档加成，默认 1000，范围 200~10000）。</summary>
        public float enemyGearBudgetStepPoints = 1000f;
        /// <summary>装备预算单位间隔加成（默认 0.1 即每 1000 点比例对应 +10%，连续线性，范围 0.02~0.5）。</summary>
        public float enemyGearBudgetStepFactor = 0.1f;
        /// <summary>装备预算倍率上限（默认 5，范围 1~20，可在设置面板调整；默认点数曲线下通常到不了上限）。</summary>
        public float enemyGearBudgetMaxFactor = 5f;
        /// <summary>强化/附魔计入市场价值：每级强化 +lootValuePerLevel，每条附魔按模块价值加成。</summary>
        public bool lootValueBonusEnabled = true;
        /// <summary>每级强化的市场价值加成（0-0.3，默认 0.04：满级 15 ≈ ×1.6）。</summary>
        public float lootValuePerLevel = 0.04f;
        /// <summary>附魔市场价值系数（0-3，默认 1：每条 += 模块基础价值 × 稀有度×阶级倍率 × 本系数）。</summary>
        public float lootValueEnchantFactor = 1f;
        /// <summary>Elite Raid Plus 联动：ERP 压缩转化的精英 pawn 按精英等级抬位阶对装备做只升不降补掷（强化/附魔）。</summary>
        public bool eliteRaidPlusBoostEnabled = true;
        /// <summary>袭击信末尾追加一行袭击点数（实刷点数；ERP 压缩时附原始/目标/压缩生成与补偿倍率）。</summary>
        public bool raidPointsInLetterEnabled = true;

        // —— 历练（RPG 支柱二，mmt-rpg-design.md §2） ——
        /// <summary>历练总开关：关闭不再获得 XP、gizmo/页签隐藏，既有 Hediff 保留。</summary>
        public bool pawnProgressEnabled = true;
        /// <summary>XP 飘字（性能项，默认关）。</summary>
        public bool xpGainMotes = false;
        /// <summary>品质暴击 perk（MMT_Perk_Masterwork）生效开关。</summary>
        public bool classQualityCritEnabled = true;
        /// <summary>历练 XP 全局倍率（0.1-5）。</summary>
        public float xpMultiplier = 1f;
        /// <summary>公会狩猎委托总开关（天赋树任务系统）。</summary>
        public bool talentQuestsEnabled = true;
        /// <summary>公会委托间隔天数（0.5-5）。</summary>
        public float guildQuestIntervalDays = 1f;
        /// <summary>世界委托直建新副本概率（0-1；无既有据点可挂载时按此概率生成扫描仪同池据点）。</summary>
        public float guildQuestDungeonChance = 0.35f;
        /// <summary>向 GUILD FACTION ADD-ON 公会委托板注入 MMT 委托条目（软依赖，未装该扩展无效果）。</summary>
        public bool guildBoardIntegrationEnabled = true;
        /// <summary>每次公会委托板每日刷新注入的 MMT 委托条数（1-5，默认 3）。</summary>
        public int guildBoardMmtCount = 3;
        /// <summary>统一委托池中 Isekai 狩猎/悬赏委托的抽取权重占比（0-0.8）。</summary>
        public float unifiedIsekaiHuntShare = 0.30f;
        /// <summary>统一委托池中 Isekai 裂隙契约/深层地下城问卷的抽取占比（0-0.6）。</summary>
        public float unifiedDungeonQuestShare = 0.20f;
        /// <summary>非 MMT 迷宫的原 mod 地下城清层/破袭 Boss 经验折算为 MMT 位阶表 xpReward 的倍率。</summary>
        public float nativeDungeonClearXpFactor = 0.5f;

        // —— Isekai 属性上限（防卡顿，敌我同规） ——
        /// <summary>Isekai 属性安全上限总开关（默认开；关闭恢复 Isekai MaxStatCap 并短路全部上限补丁）。</summary>
        public bool isekaiStatCapEnabled = true;
        /// <summary>Isekai 六维单项上限（同步写入 Isekai MaxStatCap，50-2000，默认 500）。</summary>
        public int isekaiMaxStat = 500;
        /// <summary>小人移动速度上限（格/秒，6-40，默认 15）。</summary>
        public float isekaiMaxMoveSpeed = 15f;
        /// <summary>小人全局工作速度上限（倍率，1-10，默认 4）。</summary>
        public float isekaiMaxWorkSpeedGlobal = 4f;
        /// <summary>小人挖矿速度上限（5-40，默认 15）。</summary>
        public float isekaiMaxMiningSpeed = 15f;
        /// <summary>人形 HealthScale 上限（3-50，默认 25）。</summary>
        public float isekaiMaxHealthScale = 25f;
        /// <summary>非迷宫压缩人形单部位最大生命上限（1000-20000，默认 5000）。</summary>
        public float isekaiMaxBodyPartHealth = 5000f;
        /// <summary>人物 MarketValue 上限（10000-200000，默认 50000）。</summary>
        public float isekaiMaxPawnMarketValue = 50000f;
        /// <summary>装备远程武器射程上限（格，30-100，默认 60）。</summary>
        public float isekaiMaxRangedRange = 60f;
        /// <summary>人物近战伤害倍率（MeleeDamageFactor）上限（2-30，默认 10；压缩近战额外加成走 TakeDamage 不经此 Stat）。</summary>
        public float isekaiMaxMeleeDamageFactor = 10f;
        /// <summary>承伤系数（IncomingDamageFactor）合并下限（0.05-0.5，默认 0.2 = 承伤系数链最多减伤 80%）。</summary>
        public float isekaiMinIncomingDamageFactor = 0.2f;
        /// <summary>人物自然护甲属性（ArmorRating_Sharp/Blunt，不含防具单件护甲）合并上限（0.2-2.5，默认 1.0）。</summary>
        public float isekaiMaxNaturalArmor = 1.0f;

        // —— 武器附魔特效（附魔2 借鉴词条；危险类另有单件武器 gizmo 开关） ——
        /// <summary>危险命中特效总开关（爆炸/引雷/毒气/燃烧；与武器 gizmo 两层门控）。</summary>
        public bool weaponHazardEffects = true;
        /// <summary>爆裂词条（命中小爆炸）。</summary>
        public bool enableWeaponExplode = true;
        /// <summary>引雷词条（命中召唤落雷）。</summary>
        public bool enableWeaponStormCall = true;
        /// <summary>毒气词条（命中放毒气/毒性积累）。</summary>
        public bool enableWeaponGas = true;
        /// <summary>压制词条（命中眩晕）。</summary>
        public bool enableWeaponSuppression = true;
        /// <summary>缴械词条（命中打掉目标武器）。</summary>
        public bool enableWeaponDisarm = true;
        /// <summary>剧毒词条（命中毒性积累）。</summary>
        public bool enableWeaponToxic = true;
        /// <summary>必中词条（每发概率必中）。</summary>
        public bool enableWeaponGuaranteedHit = true;
        /// <summary>虫敌词条（对昆虫追加伤害）。</summary>
        public bool enableWeaponInsectBane = true;
        /// <summary>急救词条（命中友军改治疗）。</summary>
        public bool enableWeaponMending = true;
        /// <summary>悟战词条（命中获取武器技能经验）。</summary>
        public bool enableWeaponSkillExp = true;

        // —— 武器附魔特效（附魔3 扩展批次） ——
        /// <summary>威慑词条（命中概率恐慌逃跑）。</summary>
        public bool enableWeaponTerror = true;
        /// <summary>烟幕词条（命中落点放烟雾；危险特效）。</summary>
        public bool enableWeaponSmoke = true;
        /// <summary>屠夫词条（对血肉追加伤害）。</summary>
        public bool enableWeaponFleshBane = true;
        /// <summary>破城词条（对建筑追加伤害）。</summary>
        public bool enableWeaponDemolition = true;
        /// <summary>汲取词条（远程吸血）。</summary>
        public bool enableWeaponRangedLeech = true;
        /// <summary>尸爆词条（击杀时尸体爆炸；危险特效）。</summary>
        public bool enableWeaponCorpseBurst = true;

        // —— 防具附魔特效（危险类另有单件防具 gizmo 开关） ——
        /// <summary>危险受击特效总开关（荆棘/放电/毒雾；与防具 gizmo 两层门控）。</summary>
        public bool apparelHazardEffects = true;
        /// <summary>荆棘词条（受击反弹伤害）。</summary>
        public bool enableApparelThorns = true;
        /// <summary>放电词条（受击概率眩晕攻击者）。</summary>
        public bool enableApparelDischarge = true;
        /// <summary>毒雾词条（受击概率放毒气）。</summary>
        public bool enableApparelToxicCloud = true;

        // —— 传送 ——
        /// <summary>传送台次数上限加成（0-9）。</summary>
        public int teleportBonusCharges = 0;

        // —— 外部兼容 ——
        /// <summary>魔法存储兼容桥总开关（MMT 工作台/自动化设备直连供料回收 + 非 MMT 工作台自动注入节点与直连）。</summary>
        public bool magicStorageBridgeEnabled = true;

        // —— 爆墙炸弹 ——
        /// <summary>爆墙炸弹总开关（关闭=完全不配发不使用）。</summary>
        public bool breachChargeEnabled = true;
        /// <summary>爆墙出现财富门槛（默认 10 万，概率封顶 = 门槛 × 10）。</summary>
        public float breachWealthThreshold = 100000f;
        /// <summary>爆墙概率倍率（0-3，0 = 关闭携带与主动进攻）。</summary>
        public float breachChanceFactor = 1f;

        // —— 事件机制开关 ——
        /// <summary>能量风暴开关。</summary>
        public bool energyStormEnabled = true;
        /// <summary>能量风暴频率倍率。</summary>
        public float energyStormChanceFactor = 1f;
        /// <summary>电磁脉冲日（护盾/充能设备离线事件）。</summary>
        public bool empDayEnabled = true;
        /// <summary>陨石雨（远古合金第二来源）。</summary>
        public bool meteorShowerEnabled = true;
        /// <summary>精英爆破手（位阶 A+ 且财富 50 万+ 专职爆破单位）。</summary>
        public bool eliteBreacherEnabled = true;
        /// <summary>精英支援小队（位阶 A+ 且财富 50 万+：医疗/盾牌/自爆/增益）。</summary>
        public bool eliteSupportEnabled = true;
        /// <summary>黑市中间人（远古合金收购事件）。</summary>
        public bool blackMarketEnabled = true;
        /// <summary>强化材料赏金任务（定居点委托）。</summary>
        public bool materialQuestsEnabled = true;
        /// <summary>贸易商队订单（到访商队随机成员高价收购订单）。</summary>
        public bool tradeOrdersEnabled = true;
        /// <summary>据点生成总开关（扫描仪生成据点及后续据点类型）。</summary>
        public bool explorationSitesEnabled = true;
        /// <summary>奇观超载事故（硬核向，默认关）。</summary>
        public bool wonderOverloadEnabled = false;
        /// <summary>奇观周年庆典。</summary>
        public bool wonderAnniversaryEnabled = true;

        // —— 副本/据点（mmt-dungeon-design.md §5.1；rpg 文档 §4 同表） ——
        /// <summary>任务链开关（rpg 文档 §3.3 入口 Incident 第一行短路；本包实装后生效）。</summary>
        public bool rpgQuestsEnabled = true;
        /// <summary>Boss 巢穴开关（玩家主动触发型，默认开）。</summary>
        public bool bossEncountersEnabled = true;
        /// <summary>副本派系黑名单（defName 逗号分隔，默认空）。</summary>
        public string dungeonFactionBlacklist = "";
        /// <summary>副本炮塔黑名单（defName 逗号分隔，排除个别不平衡的 mod 炮塔）。</summary>
        public string dungeonTurretBlacklist = "";
        /// <summary>档位成本倍率（0.5-3）：整体缩放三档声纳模块/扫描天数成本。</summary>
        public float dungeonTierCostFactor = 1f;
        /// <summary>玩家自建副本蓝图（跨存档全局；恢复默认设置不清除——蓝图是内容不是调参）。</summary>
        public List<DungeonBlueprint> dungeonBlueprints = new List<DungeonBlueprint>();
        /// <summary>城市废墟地图与类型总开关（Ancient urban ruins 软依赖桥；关闭则副本全部回退原布局且不刷城市废墟）。</summary>
        public bool urbanRuinsBridgeEnabled = true;
        /// <summary>同时将试炼场/职业圣殿/远古守卫巢穴的地图替换为城市废墟布局（只使用地图，守卫/奖励/任务逻辑不变）。</summary>
        public bool urbanRuinsReplaceExistingDungeons = true;
        /// <summary>在设置面板被单独禁用的 AUR 布局 defName 列表。</summary>
        public List<string> urbanRuinsDisabledLayouts = new List<string>();
        /// <summary>手动框选保存副本蓝图的边长上限（默认 40，范围 20-250）。</summary>
        public int dungeonBlueprintMaxEdge = 40;

        // —— 统一难度体系（mmt-progression-difficulty-design.md §7.1） ——
        /// <summary>难度权重·等级占比（0.3-1.0；默认 0.5 = 等级 5 : 财富 5，1.0 = 纯等级，0.3 = 等级 3 : 财富 7）。</summary>
        public float difficultyLevelWeight = 0.5f;
        /// <summary>难度系数总倍率（0.5-2）：整体缩放 EDL（委托/副本/Boss 难度）。</summary>
        public float difficultyFactor = 1f;

        // —— 防御位（移植自 Defensive Positions，Defense/ 目录） ——
        /// <summary>T 键归位模式：0=仅首槽，1=最后使用槽，2=连按轮换（默认 2）。</summary>
        public int defPosHotkeyMode = 2;
        /// <summary>Shift 键功能：0=保存到当前槽位（默认），1=将移动命令加入队列。</summary>
        public int defPosShiftKeyMode = 0;
        /// <summary>编队聚类距离（0-1000，默认 30）：连按编队键时判定同组队员的距离。</summary>
        public int defPosSameGroupDistance = 30;
        /// <summary>编队跳转仅选中附近队员（默认 false）。</summary>
        public bool defPosJumpingSelectsNearby = false;
        /// <summary>已解除原版 T 键绑定的一次性标记。</summary>
        public bool defPosVanillaKeyOverridden = false;

        /// <summary>当前生效的设置实例（Mod 构造时注入）。</summary>
        public static MMTSettings Instance
        {
            get { return MyModeTestMod.Settings; }
        }

        // 便捷读取（空安全：补丁可能在设置注入前被触发，回退默认值）
        public static float ResourceYieldFactor
        {
            get { return Instance != null ? Instance.resourceYieldFactor : 1f; }
        }

        public static float ResearchCostFactor
        {
            get { return Instance != null ? Instance.researchCostFactor : 1f; }
        }

        public static int TeleportBonusCharges
        {
            get { return Instance != null ? Instance.teleportBonusCharges : 0; }
        }

        public static bool MagicStorageBridgeEnabled
        {
            get { return Instance == null || Instance.magicStorageBridgeEnabled; }
        }

        public static bool ItemLockEnabled
        {
            get { return Instance == null || Instance.itemLockEnabled; }
        }

        public static bool ItemLockGizmoEnabled
        {
            get { return Instance != null && Instance.itemLockGizmoEnabled; }
        }

        public static bool BreachChargeEnabled
        {
            get { return Instance == null || Instance.breachChargeEnabled; }
        }

        public static bool EliteBreacherEnabled
        {
            get { return Instance == null || Instance.eliteBreacherEnabled; }
        }

        public static bool EliteSupportEnabled
        {
            get { return Instance == null || Instance.eliteSupportEnabled; }
        }

        public static bool EnergyStormEnabled
        {
            get { return Instance == null || Instance.energyStormEnabled; }
        }

        public static float EnergyStormChanceFactor
        {
            get { return Instance != null ? Instance.energyStormChanceFactor : 1f; }
        }

        public static bool ExplorationSitesEnabled
        {
            get { return Instance == null || Instance.explorationSitesEnabled; }
        }

        public static bool WeaponEnhanceVanillaOnly
        {
            get { return Instance != null && Instance.weaponEnhanceVanillaOnly; }
        }

        public static bool WeaponHazardEffects
        {
            get { return Instance == null || Instance.weaponHazardEffects; }
        }

        public static bool EnableWeaponExplode
        {
            get { return Instance == null || Instance.enableWeaponExplode; }
        }

        public static bool EnableWeaponStormCall
        {
            get { return Instance == null || Instance.enableWeaponStormCall; }
        }

        public static bool EnableWeaponGas
        {
            get { return Instance == null || Instance.enableWeaponGas; }
        }

        public static bool EnableWeaponSuppression
        {
            get { return Instance == null || Instance.enableWeaponSuppression; }
        }

        public static bool EnableWeaponDisarm
        {
            get { return Instance == null || Instance.enableWeaponDisarm; }
        }

        public static bool EnableWeaponToxic
        {
            get { return Instance == null || Instance.enableWeaponToxic; }
        }

        public static bool EnableWeaponGuaranteedHit
        {
            get { return Instance == null || Instance.enableWeaponGuaranteedHit; }
        }

        public static bool EnableWeaponInsectBane
        {
            get { return Instance == null || Instance.enableWeaponInsectBane; }
        }

        public static bool EnableWeaponMending
        {
            get { return Instance == null || Instance.enableWeaponMending; }
        }

        public static bool EnableWeaponSkillExp
        {
            get { return Instance == null || Instance.enableWeaponSkillExp; }
        }

        public static bool EnableWeaponTerror
        {
            get { return Instance == null || Instance.enableWeaponTerror; }
        }

        public static bool EnableWeaponSmoke
        {
            get { return Instance == null || Instance.enableWeaponSmoke; }
        }

        public static bool EnableWeaponFleshBane
        {
            get { return Instance == null || Instance.enableWeaponFleshBane; }
        }

        public static bool EnableWeaponDemolition
        {
            get { return Instance == null || Instance.enableWeaponDemolition; }
        }

        public static bool EnableWeaponRangedLeech
        {
            get { return Instance == null || Instance.enableWeaponRangedLeech; }
        }

        public static bool EnableWeaponCorpseBurst
        {
            get { return Instance == null || Instance.enableWeaponCorpseBurst; }
        }

        public static bool ApparelEnhanceVanillaOnly
        {
            get { return Instance != null && Instance.apparelEnhanceVanillaOnly; }
        }

        /// <summary>Isekai 精炼/符文合并总开关（默认开）。</summary>
        public static bool MergeIsekaiForgeEnabled
        {
            get { return Instance == null || Instance.mergeIsekaiForgeEnabled; }
        }

        public static bool LootRollEnabled
        {
            get { return Instance == null || Instance.lootRollEnabled; }
        }

        public static bool PlayerLootRollEnabled
        {
            get { return Instance == null || Instance.playerLootRollEnabled; }
        }

        public static float LootRollChanceFactor
        {
            get { return Instance != null ? Instance.lootRollChanceFactor : 1f; }
        }

        public static float EnemyGearValueFactor
        {
            get { return Instance != null ? Mathf.Clamp(Instance.enemyGearValueFactor, 0f, 1f) : 0.4f; }
        }

        /// <summary>袭击强度位阶缩放开关（默认开；关 = 袭击威胁点不乘位阶系数）。</summary>
        public static bool RaidEdlScalingEnabled
        {
            get { return Instance == null || Instance.raidEdlScalingEnabled; }
        }

        public static bool EnemyGearBudgetScalingEnabled
        {
            get { return Instance == null || Instance.enemyGearBudgetScalingEnabled; }
        }

        public static float EnemyGearBudgetStepPoints
        {
            get { return Instance != null ? Mathf.Clamp(Instance.enemyGearBudgetStepPoints, 200f, 10000f) : 1000f; }
        }

        public static float EnemyGearBudgetStepFactor
        {
            get { return Instance != null ? Mathf.Clamp(Instance.enemyGearBudgetStepFactor, 0.02f, 0.5f) : 0.1f; }
        }

        public static float EnemyGearBudgetMaxFactor
        {
            get { return Instance != null ? Mathf.Clamp(Instance.enemyGearBudgetMaxFactor, 1f, 20f) : 5f; }
        }

        /// <summary>强化/附魔计入市场价值开关（默认开）。</summary>
        public static bool LootValueBonusEnabled
        {
            get { return Instance == null || Instance.lootValueBonusEnabled; }
        }

        /// <summary>每级强化的市场价值加成（0-0.3 钳制，默认 0.08）。</summary>
        public static float LootValuePerLevel
        {
            get { return Instance != null ? Mathf.Clamp(Instance.lootValuePerLevel, 0f, 0.3f) : 0.04f; }
        }

        /// <summary>附魔市场价值系数（0-3 钳制，默认 1）。</summary>
        public static float LootValueEnchantFactor
        {
            get { return Instance != null ? Mathf.Clamp(Instance.lootValueEnchantFactor, 0f, 3f) : 1f; }
        }

        public static bool EliteRaidPlusBoostEnabled
        {
            get { return Instance == null || Instance.eliteRaidPlusBoostEnabled; }
        }

        public static bool RaidPointsInLetterEnabled
        {
            get { return Instance == null || Instance.raidPointsInLetterEnabled; }
        }

        public static bool PawnProgressEnabled
        {
            get { return Instance == null || Instance.pawnProgressEnabled; }
        }

        public static bool ClassQualityCritEnabled
        {
            get { return Instance == null || Instance.classQualityCritEnabled; }
        }

        /// <summary>历练 XP 全局倍率（AddXp 统一乘算口）。</summary>
        public static float XpMultiplier
        {
            get { return Instance != null ? Mathf.Clamp(Instance.xpMultiplier, 0.1f, 5f) : 1f; }
        }

        public static bool TalentQuestsEnabled
        {
            get { return Instance == null || Instance.talentQuestsEnabled; }
        }

        public static float GuildQuestIntervalDays
        {
            get { return Instance != null ? Mathf.Clamp(Instance.guildQuestIntervalDays, 0.5f, 5f) : 1f; }
        }

        public static float GuildQuestDungeonChance
        {
            get { return Instance != null ? Mathf.Clamp01(Instance.guildQuestDungeonChance) : 0.35f; }
        }

        public static bool GuildBoardIntegrationEnabled
        {
            get { return Instance == null || Instance.guildBoardIntegrationEnabled; }
        }

        public static int GuildBoardMmtCount
        {
            get { return Instance != null ? Mathf.Clamp(Instance.guildBoardMmtCount, 1, 5) : 3; }
        }

        public static float UnifiedIsekaiHuntShare
        {
            get { return Instance != null ? Mathf.Clamp(Instance.unifiedIsekaiHuntShare, 0f, 0.8f) : 0.30f; }
        }

        public static float UnifiedDungeonQuestShare
        {
            get { return Instance != null ? Mathf.Clamp(Instance.unifiedDungeonQuestShare, 0f, 0.6f) : 0.20f; }
        }

        public static float NativeDungeonClearXpFactor
        {
            get { return Instance != null ? Mathf.Clamp(Instance.nativeDungeonClearXpFactor, 0f, 3f) : 0.5f; }
        }

        public static bool IsekaiStatCapEnabled
        {
            get { return Instance == null || Instance.isekaiStatCapEnabled; }
        }

        public static int IsekaiMaxStat
        {
            get { return Instance != null ? Mathf.Clamp(Instance.isekaiMaxStat, 50, 2000) : 500; }
        }

        public static float IsekaiMaxMoveSpeed
        {
            get { return Instance != null ? Mathf.Clamp(Instance.isekaiMaxMoveSpeed, 6f, 40f) : 15f; }
        }

        public static float IsekaiMaxWorkSpeedGlobal
        {
            get { return Instance != null ? Mathf.Clamp(Instance.isekaiMaxWorkSpeedGlobal, 1f, 10f) : 4f; }
        }

        public static float IsekaiMaxMiningSpeed
        {
            get { return Instance != null ? Mathf.Clamp(Instance.isekaiMaxMiningSpeed, 5f, 40f) : 15f; }
        }

        public static float IsekaiMaxHealthScale
        {
            get { return Instance != null ? Mathf.Clamp(Instance.isekaiMaxHealthScale, 3f, 50f) : 25f; }
        }

        public static float IsekaiMaxBodyPartHealth
        {
            get { return Instance != null ? Mathf.Clamp(Instance.isekaiMaxBodyPartHealth, 1000f, 20000f) : 5000f; }
        }

        public static float IsekaiMaxPawnMarketValue
        {
            get { return Instance != null ? Mathf.Clamp(Instance.isekaiMaxPawnMarketValue, 10000f, 200000f) : 50000f; }
        }

        public static float IsekaiMaxRangedRange
        {
            get { return Instance != null ? Mathf.Clamp(Instance.isekaiMaxRangedRange, 30f, 100f) : 60f; }
        }

        public static float IsekaiMaxMeleeDamageFactor
        {
            get { return Instance != null ? Mathf.Clamp(Instance.isekaiMaxMeleeDamageFactor, 2f, 30f) : 10f; }
        }

        public static float IsekaiMinIncomingDamageFactor
        {
            get { return Instance != null ? Mathf.Clamp(Instance.isekaiMinIncomingDamageFactor, 0.05f, 0.5f) : 0.2f; }
        }

        public static float IsekaiMaxNaturalArmor
        {
            get { return Instance != null ? Mathf.Clamp(Instance.isekaiMaxNaturalArmor, 0.2f, 2.5f) : 1.0f; }
        }

        public static bool ApparelHazardEffects
        {
            get { return Instance == null || Instance.apparelHazardEffects; }
        }

        public static bool EnableApparelThorns
        {
            get { return Instance == null || Instance.enableApparelThorns; }
        }

        public static bool EnableApparelDischarge
        {
            get { return Instance == null || Instance.enableApparelDischarge; }
        }

        public static bool EnableApparelToxicCloud
        {
            get { return Instance == null || Instance.enableApparelToxicCloud; }
        }

        public static bool TradeOrdersEnabled
        {
            get { return Instance == null || Instance.tradeOrdersEnabled; }
        }

        // —— 副本/据点便捷读取 ——

        public static bool RpgQuestsEnabled
        {
            get { return Instance == null || Instance.rpgQuestsEnabled; }
        }

        public static bool BossEncountersEnabled
        {
            get { return Instance == null || Instance.bossEncountersEnabled; }
        }

        public static float DungeonTierCostFactor
        {
            get { return Instance != null ? Mathf.Clamp(Instance.dungeonTierCostFactor, 0.5f, 3f) : 1f; }
        }

        // —— 统一难度体系便捷读取 ——

        /// <summary>难度权重·等级占比（0.3-1.0 钳制，默认 0.5）。</summary>
        public static float DifficultyLevelWeight
        {
            get { return Instance != null ? Mathf.Clamp(Instance.difficultyLevelWeight, 0.3f, 1f) : 0.5f; }
        }

        /// <summary>难度系数总倍率（0.5-2 钳制，默认 1）。</summary>
        public static float DifficultyFactor
        {
            get { return Instance != null ? Mathf.Clamp(Instance.difficultyFactor, 0.5f, 2f) : 1f; }
        }

        // —— 防御位便捷读取 ——

        /// <summary>T 键归位模式（非法值回退连按轮换）。</summary>
        public static DefPosHotkeyMode DefPosHotkeyMode
        {
            get
            {
                int v = Instance != null ? Instance.defPosHotkeyMode : 2;
                if (v < 0 || v > 2)
                    v = 2;
                return (DefPosHotkeyMode)v;
            }
        }

        /// <summary>Shift 键功能（非法值回退保存槽位）。</summary>
        public static DefPosShiftKeyMode DefPosShiftKeyMode
        {
            get
            {
                int v = Instance != null ? Instance.defPosShiftKeyMode : 0;
                if (v < 0 || v > 1)
                    v = 0;
                return (DefPosShiftKeyMode)v;
            }
        }

        /// <summary>编队聚类距离（0-1000 钳制，默认 30）。</summary>
        public static float DefPosSameGroupDistance
        {
            get { return Instance != null ? Mathf.Clamp(Instance.defPosSameGroupDistance, 0, 1000) : 30f; }
        }

        /// <summary>编队跳转仅选中附近队员。</summary>
        public static bool DefPosJumpingSelectsNearby
        {
            get { return Instance != null && Instance.defPosJumpingSelectsNearby; }
        }

        // 黑名单解析缓存：按 raw 字符串变化自动失效重解析（避免每次查询都 Split+建集合）
        private static string factionBlacklistRaw;
        private static HashSet<string> factionBlacklistSet;
        private static string turretBlacklistRaw;
        private static HashSet<string> turretBlacklistSet;

        /// <summary>派系是否在副本黑名单内（defName 逗号分隔，大小写不敏感）。</summary>
        public static bool DungeonFactionBlacklisted(string defName)
        {
            if (defName == null)
                return false;
            string raw = Instance != null ? Instance.dungeonFactionBlacklist : null;
            if (raw != factionBlacklistRaw)
            {
                factionBlacklistRaw = raw;
                factionBlacklistSet = ParseDefNameList(raw);
            }
            return factionBlacklistSet.Contains(defName);
        }

        /// <summary>炮塔是否在黑名单内（defName 逗号分隔，大小写不敏感）。</summary>
        public static bool DungeonTurretBlacklisted(string defName)
        {
            if (defName == null)
                return false;
            string raw = Instance != null ? Instance.dungeonTurretBlacklist : null;
            if (raw != turretBlacklistRaw)
            {
                turretBlacklistRaw = raw;
                turretBlacklistSet = ParseDefNameList(raw);
            }
            return turretBlacklistSet.Contains(defName);
        }

        /// <summary>逗号分隔 defName 列表 → 集合（空安全）。</summary>
        private static HashSet<string> ParseDefNameList(string raw)
        {
            HashSet<string> set = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            if (raw.NullOrEmpty())
                return set;
            string[] parts = raw.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                string s = parts[i].Trim();
                if (s.Length > 0)
                    set.Add(s);
            }
            return set;
        }

        /// <summary>强化成功率 × 设置倍率（0-1 截断）；护盾与武器强化共用入口。</summary>
        public static float AdjustEnhanceRate(float baseRate)
        {
            float f = Instance != null ? Instance.enhanceSuccessFactor : 1f;
            return Mathf.Clamp01(baseRate * f);
        }

        /// <summary>一键恢复默认。</summary>
        public void ResetToDefaults()
        {
            collectiblesEnabled = true;
            collectibleDropChanceFactor = 1f;
            relicQuestsEnabled = true;
            mazeCollectibleFreeOfBudget = true;
            resourceYieldFactor = 1f;
            researchCostFactor = 1f;
            enhanceSuccessFactor = 1f;
            weaponEnhanceVanillaOnly = false;
            teleportBonusCharges = 0;
            magicStorageBridgeEnabled = true;
            itemLockEnabled = true;
            itemLockGizmoEnabled = true;
            breachChargeEnabled = true;
            breachWealthThreshold = 100000f;
            breachChanceFactor = 1f;
            energyStormEnabled = true;
            energyStormChanceFactor = 1f;
            empDayEnabled = true;
            meteorShowerEnabled = true;
            eliteBreacherEnabled = true;
            eliteSupportEnabled = true;
            blackMarketEnabled = true;
            materialQuestsEnabled = true;
            tradeOrdersEnabled = true;
            explorationSitesEnabled = true;
            wonderOverloadEnabled = false;
            wonderAnniversaryEnabled = true;
            weaponHazardEffects = true;
            enableWeaponExplode = true;
            enableWeaponStormCall = true;
            enableWeaponGas = true;
            enableWeaponSuppression = true;
            enableWeaponDisarm = true;
            enableWeaponToxic = true;
            enableWeaponGuaranteedHit = true;
            enableWeaponInsectBane = true;
            enableWeaponMending = true;
            enableWeaponSkillExp = true;
            enableWeaponTerror = true;
            enableWeaponSmoke = true;
            enableWeaponFleshBane = true;
            enableWeaponDemolition = true;
            enableWeaponRangedLeech = true;
            enableWeaponCorpseBurst = true;
            apparelEnhanceVanillaOnly = false;
            mergeIsekaiForgeEnabled = true;
            lootRollEnabled = true;
            playerLootRollEnabled = true;
            lootRollChanceFactor = 1f;
            enemyGearValueFactor = 0.4f;
            raidEdlScalingEnabled = true;
            enemyGearBudgetScalingEnabled = true;
            enemyGearBudgetStepPoints = 1000f;
            enemyGearBudgetStepFactor = 0.1f;
            enemyGearBudgetMaxFactor = 5f;
            lootValueBonusEnabled = true;
            lootValuePerLevel = 0.04f;
            lootValueEnchantFactor = 1f;
            eliteRaidPlusBoostEnabled = true;
            raidPointsInLetterEnabled = true;
            pawnProgressEnabled = true;
            xpGainMotes = false;
            classQualityCritEnabled = true;
            xpMultiplier = 1f;
            talentQuestsEnabled = true;
            guildQuestIntervalDays = 1f;
            guildQuestDungeonChance = 0.35f;
            guildBoardIntegrationEnabled = true;
            guildBoardMmtCount = 3;
            unifiedIsekaiHuntShare = 0.30f;
            unifiedDungeonQuestShare = 0.20f;
            nativeDungeonClearXpFactor = 0.5f;
            isekaiStatCapEnabled = true;
            isekaiMaxStat = 500;
            isekaiMaxMoveSpeed = 15f;
            isekaiMaxWorkSpeedGlobal = 4f;
            isekaiMaxMiningSpeed = 15f;
            isekaiMaxHealthScale = 25f;
            isekaiMaxBodyPartHealth = 5000f;
            isekaiMaxPawnMarketValue = 50000f;
            isekaiMaxRangedRange = 60f;
            isekaiMaxMeleeDamageFactor = 10f;
            isekaiMinIncomingDamageFactor = 0.2f;
            isekaiMaxNaturalArmor = 1.0f;
            apparelHazardEffects = true;
            enableApparelThorns = true;
            enableApparelDischarge = true;
            enableApparelToxicCloud = true;
            rpgQuestsEnabled = true;
            bossEncountersEnabled = true;
            urbanRuinsBridgeEnabled = true;
            urbanRuinsReplaceExistingDungeons = true;
            urbanRuinsDisabledLayouts = new List<string>();
            dungeonBlueprintMaxEdge = 40;
            dungeonFactionBlacklist = "";
            dungeonTurretBlacklist = "";
            dungeonTierCostFactor = 1f;
            difficultyLevelWeight = 0.5f;
            difficultyFactor = 1f;
            defPosHotkeyMode = 2;
            defPosShiftKeyMode = 0;
            defPosSameGroupDistance = 30;
            defPosJumpingSelectsNearby = false;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref resourceYieldFactor, "resourceYieldFactor", 1f);
            Scribe_Values.Look(ref researchCostFactor, "researchCostFactor", 1f);
            Scribe_Values.Look(ref collectiblesEnabled, "collectiblesEnabled", true);
            Scribe_Values.Look(ref collectibleDropChanceFactor, "collectibleDropChanceFactor", 1f);
            Scribe_Values.Look(ref relicQuestsEnabled, "relicQuestsEnabled", true);
            Scribe_Values.Look(ref mazeCollectibleFreeOfBudget, "mazeCollectibleFreeOfBudget", true);
            Scribe_Values.Look(ref enhanceSuccessFactor, "enhanceSuccessFactor", 1f);
            Scribe_Values.Look(ref weaponEnhanceVanillaOnly, "weaponEnhanceVanillaOnly", false);
            Scribe_Values.Look(ref teleportBonusCharges, "teleportBonusCharges", 0);
            Scribe_Values.Look(ref magicStorageBridgeEnabled, "magicStorageBridgeEnabled", true);
            Scribe_Values.Look(ref itemLockEnabled, "itemLockEnabled", true);
            Scribe_Values.Look(ref itemLockGizmoEnabled, "itemLockGizmoEnabled", true);
            Scribe_Values.Look(ref breachChargeEnabled, "breachChargeEnabled", true);
            Scribe_Values.Look(ref breachWealthThreshold, "breachWealthThreshold", 100000f);
            Scribe_Values.Look(ref breachChanceFactor, "breachChanceFactor", 1f);
            Scribe_Values.Look(ref energyStormEnabled, "energyStormEnabled", true);
            Scribe_Values.Look(ref energyStormChanceFactor, "energyStormChanceFactor", 1f);
            Scribe_Values.Look(ref empDayEnabled, "empDayEnabled", true);
            Scribe_Values.Look(ref meteorShowerEnabled, "meteorShowerEnabled", true);
            Scribe_Values.Look(ref eliteBreacherEnabled, "eliteBreacherEnabled", true);
            Scribe_Values.Look(ref eliteSupportEnabled, "eliteSupportEnabled", true);
            Scribe_Values.Look(ref blackMarketEnabled, "blackMarketEnabled", true);
            Scribe_Values.Look(ref materialQuestsEnabled, "materialQuestsEnabled", true);
            Scribe_Values.Look(ref tradeOrdersEnabled, "tradeOrdersEnabled", true);
            Scribe_Values.Look(ref explorationSitesEnabled, "explorationSitesEnabled", true);
            Scribe_Values.Look(ref wonderOverloadEnabled, "wonderOverloadEnabled", false);
            Scribe_Values.Look(ref wonderAnniversaryEnabled, "wonderAnniversaryEnabled", true);
            Scribe_Values.Look(ref weaponHazardEffects, "weaponHazardEffects", true);
            Scribe_Values.Look(ref enableWeaponExplode, "enableWeaponExplode", true);
            Scribe_Values.Look(ref enableWeaponStormCall, "enableWeaponStormCall", true);
            Scribe_Values.Look(ref enableWeaponGas, "enableWeaponGas", true);
            Scribe_Values.Look(ref enableWeaponSuppression, "enableWeaponSuppression", true);
            Scribe_Values.Look(ref enableWeaponDisarm, "enableWeaponDisarm", true);
            Scribe_Values.Look(ref enableWeaponToxic, "enableWeaponToxic", true);
            Scribe_Values.Look(ref enableWeaponGuaranteedHit, "enableWeaponGuaranteedHit", true);
            Scribe_Values.Look(ref enableWeaponInsectBane, "enableWeaponInsectBane", true);
            Scribe_Values.Look(ref enableWeaponMending, "enableWeaponMending", true);
            Scribe_Values.Look(ref enableWeaponSkillExp, "enableWeaponSkillExp", true);
            Scribe_Values.Look(ref enableWeaponTerror, "enableWeaponTerror", true);
            Scribe_Values.Look(ref enableWeaponSmoke, "enableWeaponSmoke", true);
            Scribe_Values.Look(ref enableWeaponFleshBane, "enableWeaponFleshBane", true);
            Scribe_Values.Look(ref enableWeaponDemolition, "enableWeaponDemolition", true);
            Scribe_Values.Look(ref enableWeaponRangedLeech, "enableWeaponRangedLeech", true);
            Scribe_Values.Look(ref enableWeaponCorpseBurst, "enableWeaponCorpseBurst", true);
            Scribe_Values.Look(ref apparelEnhanceVanillaOnly, "apparelEnhanceVanillaOnly", false);
            Scribe_Values.Look(ref mergeIsekaiForgeEnabled, "mergeIsekaiForgeEnabled", true);
            Scribe_Values.Look(ref lootRollEnabled, "lootRollEnabled", true);
            Scribe_Values.Look(ref playerLootRollEnabled, "playerLootRollEnabled", true);
            Scribe_Values.Look(ref lootRollChanceFactor, "lootRollChanceFactor", 1f);
            Scribe_Values.Look(ref enemyGearValueFactor, "enemyGearValueFactor", 0.4f);
            Scribe_Values.Look(ref raidEdlScalingEnabled, "raidEdlScalingEnabled", true);
            Scribe_Values.Look(ref enemyGearBudgetScalingEnabled, "enemyGearBudgetScalingEnabled", true);
            Scribe_Values.Look(ref enemyGearBudgetStepPoints, "enemyGearBudgetStepPoints", 1000f);
            Scribe_Values.Look(ref enemyGearBudgetStepFactor, "enemyGearBudgetStepFactor", 0.1f);
            Scribe_Values.Look(ref enemyGearBudgetMaxFactor, "enemyGearBudgetMaxFactor", 5f);
            Scribe_Values.Look(ref lootValueBonusEnabled, "lootValueBonusEnabled", true);
            Scribe_Values.Look(ref lootValuePerLevel, "lootValuePerLevel", 0.04f);
            Scribe_Values.Look(ref lootValueEnchantFactor, "lootValueEnchantFactor", 1f);
            Scribe_Values.Look(ref eliteRaidPlusBoostEnabled, "eliteRaidPlusBoostEnabled", true);
            Scribe_Values.Look(ref raidPointsInLetterEnabled, "raidPointsInLetterEnabled", true);
            Scribe_Values.Look(ref pawnProgressEnabled, "pawnProgressEnabled", true);
            Scribe_Values.Look(ref xpGainMotes, "xpGainMotes", false);
            Scribe_Values.Look(ref classQualityCritEnabled, "classQualityCritEnabled", true);
            Scribe_Values.Look(ref xpMultiplier, "xpMultiplier", 1f);
            Scribe_Values.Look(ref talentQuestsEnabled, "talentQuestsEnabled", true);
            Scribe_Values.Look(ref guildQuestIntervalDays, "guildQuestIntervalDays", 1f);
            Scribe_Values.Look(ref guildQuestDungeonChance, "guildQuestDungeonChance", 0.35f);
            Scribe_Values.Look(ref guildBoardIntegrationEnabled, "guildBoardIntegrationEnabled", true);
            Scribe_Values.Look(ref guildBoardMmtCount, "guildBoardMmtCount", 3);
            Scribe_Values.Look(ref unifiedIsekaiHuntShare, "unifiedIsekaiHuntShare", 0.30f);
            Scribe_Values.Look(ref unifiedDungeonQuestShare, "unifiedDungeonQuestShare", 0.20f);
            Scribe_Values.Look(ref nativeDungeonClearXpFactor, "nativeDungeonClearXpFactor", 0.5f);
            Scribe_Values.Look(ref isekaiStatCapEnabled, "isekaiStatCapEnabled", true);
            Scribe_Values.Look(ref isekaiMaxStat, "isekaiMaxStat", 500);
            Scribe_Values.Look(ref isekaiMaxMoveSpeed, "isekaiMaxMoveSpeed", 15f);
            Scribe_Values.Look(ref isekaiMaxWorkSpeedGlobal, "isekaiMaxWorkSpeedGlobal", 4f);
            Scribe_Values.Look(ref isekaiMaxMiningSpeed, "isekaiMaxMiningSpeed", 15f);
            Scribe_Values.Look(ref isekaiMaxHealthScale, "isekaiMaxHealthScale", 25f);
            Scribe_Values.Look(ref isekaiMaxBodyPartHealth, "isekaiMaxBodyPartHealth", 5000f);
            Scribe_Values.Look(ref isekaiMaxPawnMarketValue, "isekaiMaxPawnMarketValue", 50000f);
            Scribe_Values.Look(ref isekaiMaxRangedRange, "isekaiMaxRangedRange", 60f);
            Scribe_Values.Look(ref isekaiMaxMeleeDamageFactor, "isekaiMaxMeleeDamageFactor", 10f);
            Scribe_Values.Look(ref isekaiMinIncomingDamageFactor, "isekaiMinIncomingDamageFactor", 0.2f);
            Scribe_Values.Look(ref isekaiMaxNaturalArmor, "isekaiMaxNaturalArmor", 1.0f);
            Scribe_Values.Look(ref apparelHazardEffects, "apparelHazardEffects", true);
            Scribe_Values.Look(ref enableApparelThorns, "enableApparelThorns", true);
            Scribe_Values.Look(ref enableApparelDischarge, "enableApparelDischarge", true);
            Scribe_Values.Look(ref enableApparelToxicCloud, "enableApparelToxicCloud", true);
            Scribe_Values.Look(ref rpgQuestsEnabled, "rpgQuestsEnabled", true);
            Scribe_Values.Look(ref bossEncountersEnabled, "bossEncountersEnabled", true);
            Scribe_Values.Look(ref dungeonFactionBlacklist, "dungeonFactionBlacklist", "");
            Scribe_Values.Look(ref dungeonTurretBlacklist, "dungeonTurretBlacklist", "");
            Scribe_Values.Look(ref dungeonTierCostFactor, "dungeonTierCostFactor", 1f);
            Scribe_Values.Look(ref difficultyLevelWeight, "difficultyLevelWeight", 0.5f);
            Scribe_Values.Look(ref difficultyFactor, "difficultyFactor", 1f);
            Scribe_Values.Look(ref defPosHotkeyMode, "defPosHotkeyMode", 2);
            Scribe_Values.Look(ref defPosShiftKeyMode, "defPosShiftKeyMode", 0);
            Scribe_Values.Look(ref defPosSameGroupDistance, "defPosSameGroupDistance", 30);
            Scribe_Values.Look(ref defPosJumpingSelectsNearby, "defPosJumpingSelectsNearby", false);
            Scribe_Values.Look(ref defPosVanillaKeyOverridden, "defPosVanillaKeyOverridden", false);
            Scribe_Collections.Look(ref dungeonBlueprints, "dungeonBlueprints", LookMode.Deep);
            if (dungeonBlueprints == null)
                dungeonBlueprints = new List<DungeonBlueprint>();
            Scribe_Values.Look(ref urbanRuinsBridgeEnabled, "urbanRuinsBridgeEnabled", true);
            Scribe_Values.Look(ref urbanRuinsReplaceExistingDungeons, "urbanRuinsReplaceExistingDungeons", true);
            Scribe_Collections.Look(ref urbanRuinsDisabledLayouts, "urbanRuinsDisabledLayouts", LookMode.Value);
            Scribe_Values.Look(ref dungeonBlueprintMaxEdge, "dungeonBlueprintMaxEdge", 40);
            if (urbanRuinsDisabledLayouts == null)
                urbanRuinsDisabledLayouts = new List<string>();
        }
    }
}
