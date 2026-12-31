using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// myModeTest 的 Mod 入口，确认程序集被 RimWorld 加载并注册 Harmony 补丁。
    /// 附带全局设置面板（设计方案 §1，单页滚动）。
    /// </summary>
    public sealed class MyModeTestMod : Mod
    {
        /// <summary>全局设置实例（构造时注入，MMTSettings.Instance 走这里）。</summary>
        public static MMTSettings Settings { get; private set; }

        // 设置窗口滚动位置（不进存档，会话内保持即可）
        private Vector2 settingsScrollPos = Vector2.zero;

        // 城市废墟布局库当前页码（会话内分页，避免内嵌 ScrollView 抢滚轮）
        private int urbanRuinsLayoutPage;

        public MyModeTestMod(ModContentPack content) : base(content)
        {
            // 流程开始：Mod 构造函数由游戏调用，先取设置（各消费端经 MMTSettings.Instance 读取），再应用全部 Harmony 补丁。
            Settings = GetSettings<MMTSettings>();
            Log.Message("[myModeTest] Mod loaded.");
            Harmony harmony = new Harmony("MyModeTest.Harmony");
            harmony.PatchAll();
            // 迷宫兼容补丁（Isekai Creatures 为软依赖：压制未开房穿墙狂暴、血统蛋掉落与边缘传奇怪乱入/烧全档降临事件）
            MazeCreatureModCompat.TryPatch(harmony);
            // Mana Odyssey 软兼容（未安装时静默跳过）：MO 伤害法术可对沙袋人偶施放
            ManaOdysseyCompat.TryPatch(harmony);
            // Mana Odyssey 反射桥（亲和觉醒/面板路由/历练池的共用基础，未安装 MO 时全部停用）
            ManaOdysseyBridge.TryInit();
            // 殖民者 RNG 屏蔽 + MO 原生面板入口屏蔽（依赖桥探测）
            ManaColonistRng.TryPatch(harmony);
            // MO 升阶门禁：殖民者魔核经验钳在当前阶位顶部，突破需消耗亲和调谐凭证
            ManaStageGate.TryPatch(harmony);
            // 历练池统一（MO 法术点获取清零，殖民者法术点仅历练等级产出）+ 施法经验订阅
            ManaPointsBridge.TryPatch(harmony);
            // MO 锻造台过滤：殖民者锻造自定义法术时，亲和选项与外观图标条只列出已学习的
            ManaForgeFilter.TryPatch(harmony);
            // IOK 武术桥（硬依赖）：练武历练 XP 钩子 + Body 成员句柄探测（洞察桥/体术门禁的前置）
            MartialBridge.TryPatch(harmony);
            // IOK 洞察并入历练池（获取清零/显示走池/扣除物化，与 MO 法术点同池）
            MartialPointsBridge.TryPatch(harmony);
            // IOK 体术阶段门禁：殖民者淬体封顶改走 MMT 凭证突破口径
            MartialStageGate.TryPatch(harmony);
            // GCF 自带 Boss 血条屏蔽（未安装 GCF 时静默跳过）：游戏内只显示 MMT BossHud
            GcfBossBarSuppression.TryPatch(harmony);
            // Elite Raid Plus 软兼容（未安装时静默跳过）：压缩精英按强度补掷 LootRoll 强化/附魔
            EliteRaidPlusCompat.TryPatch(harmony);
            // GUILD FACTION ADD-ON 公会委托板软兼容（未安装时静默跳过）：每日刷新注入 MMT 委托条目供玩家接取
            GuildBoardQuestBridge.TryPatch(harmony);
            // Magic Storage 工作台管道直连软兼容（未安装时静默跳过）：工作台作为网络节点直接从所连仓储取料并回收产物
            MagicStorageWorkbenchBridge.TryPatch(harmony);
            // Magic Storage 宇宙工作台"本工作台过滤"开关记忆（随存档保存，重开/读档不重置）
            MagicStorageFilterPersistCompat.TryPatch(harmony);
            // Nice Inventory Tab 物品锁软兼容（未安装时静默跳过）：装备格/背包格加锁按钮并拦 NIT 自有收包/换装指令
            NiceInventoryTabItemLockCompat.TryPatch(harmony);
            // MotherShip 自动建造能源塔配置红字豁免（研究 techLevel / 幽灵装备 smeltable 走 XML 补丁，未安装时静默跳过）
            NMCAutoBuilderConfigFixCompat.TryPatch(harmony);
            // Waylith 着色器路径叶名兜底冲突修正（防 NMC/Screen.vert.glsl 抢占 NightInvaderArrival/Screen.vert.glsl 解析）
            ShaderLeafCollisionFixCompat.TryPatch(harmony);
            // Isekai 属性安全上限（六维 MaxStatCap 下发与开局钳制）
            IsekaiStatCapBridge.ApplySettings();
        }

        public override string SettingsCategory()
        {
            return "MMT 资源生产";
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            MMTSettings s = Settings;
            if (s == null) return;

            // 单页滚动：内容高度按行数估算（含 Isekai 属性上限与城市废墟布局库分页等分组余量）
            float aurExtraHeight = DungeonUrbanRuinsBridge.IsAurActive ? 680f : 120f;
            float viewHeight = 3950f + s.dungeonBlueprints.Count * 90f + aurExtraHeight;
            Rect viewRect = new Rect(0f, 0f, inRect.width - 20f, viewHeight);
            Widgets.BeginScrollView(inRect, ref settingsScrollPos, viewRect);
            Listing_Standard list = new Listing_Standard();
            list.maxOneColumn = true;
            list.Begin(viewRect);

            // —— 资源与研究 ——
            list.Label("【资源与研究】");
            s.resourceYieldFactor = list.SliderLabeled(
                "资源产率倍率 ×" + s.resourceYieldFactor.ToString("F2") + "（仅 MMT 配方）",
                s.resourceYieldFactor, 0.5f, 3f, 0.6f, "MMT 全部生产配方的产出数量倍率。");
            s.researchCostFactor = list.SliderLabeled(
                "研究成本倍率 ×" + s.researchCostFactor.ToString("F2") + "（仅 MMT 研究）",
                s.researchCostFactor, 0.25f, 2f, 0.6f, "MMT 全部研究项目的点数成本倍率。");
            list.Gap();

            // —— 强化与装备 ——
            list.Label("【强化与装备】");
            s.enhanceSuccessFactor = list.SliderLabeled(
                "强化成功率倍率 ×" + s.enhanceSuccessFactor.ToString("F2"),
                s.enhanceSuccessFactor, 0.5f, 2f, 0.6f, "护盾/武器强化的成功率倍率（0.5-2.0）。");
            list.CheckboxLabeled("仅限 MMT/原版装备强化（其它 mod 武器/护盾不开放强化）", ref s.weaponEnhanceVanillaOnly,
                "勾上后强化 comp 不挂到其它 mod 的武器与护盾装备。");
            list.CheckboxLabeled("仅限 MMT/原版防具强化（其它 mod 防具不开放强化）", ref s.apparelEnhanceVanillaOnly,
                "勾上后防具强化 comp 对其它 mod 的防具不生效。");
            list.CheckboxLabeled("合并 Isekai 精炼/符文到 MMT 强化/附魔（推荐开启）", ref s.mergeIsekaiForgeEnabled,
                "开启后关闭 Isekai 原生锻造精炼与符文镶嵌，效果并入 MMT 强化与双属性附魔（稀有度 F~SSS + 阶级 I~V）；锻炉保留魔核蒸馏产魔力精华。关闭仅恢复 Isekai 窗口，已迁移数据不还原。");
            list.Gap();

            // —— 小人物品锁（ItemLock/） ——
            list.Label("【小人物品锁】（武器/防具/背包物品单件上锁；与原版防具 outfit 锁相互独立）");
            list.CheckboxLabeled("启用小人物品锁（Gear 页签物品行锁图标 + 右键锁定保护）", ref s.itemLockEnabled,
                "锁定后物品不能被手动放下、卸下/脱下、剥夺、顶掉换装、卸货入仓、他人取走或搬运装舱，倒地/武器脱手也不会掉落。"
                + "正常进食、用药、强化、充能不受影响；锁定随存档保存，关闭本开关时锁定暂时失效但记录保留。");
            list.CheckboxLabeled("显示指令栏「物品锁」批量按钮（一键全锁/分类上锁/解锁）", ref s.itemLockGizmoEnabled,
                "在选中的玩家派系小人底部指令栏显示“物品锁”按钮，便于整批上锁或一次解锁该小人的全部物品锁。");
            list.Gap();

            // —— 随机掉落强化/附魔与袭击强度（RPG 支柱一 + 统一难度体系） ——
            list.Label("【袭击强度与敌人装备】（袭击威胁点 × EDL 位阶系数；敌人装备强化/附魔按位阶掷点，位阶越高越好）");
            list.CheckboxLabeled("袭击强度位阶缩放（一切袭击威胁点 × 位阶系数 F 0.5 → SSS 2.0）", ref s.raidEdlScalingEnabled,
                "统一作用于原版袭击/机械群/可缩放事件与副本威胁；关闭后回到纯原版威胁点。");
            list.CheckboxLabeled("敌方装备预算随袭击点提高（武器 + 防具，官方与 Mod 敌对派系通用）", ref s.enemyGearBudgetScalingEnabled,
                "只作用于袭击等未被抑制的敌方生成；MMT 副本/迷宫/委托按各自固定 CP 预算生成装备，已抑制本缩放。"
                + "线性公式 factor = clamp(1 + EDL后袭击点 / 步长点数 × 每档加成, 1, 上限)，默认每 1000 点 +0.1。原版袭击点经 SSS 缩放后常见最高约 20000 点，对应实际倍率通常最高约 ×3.0（再受上限截断），并非必达默认上限 ×5。点数取基地 DefaultThreatPointsNow（含 EDL 威胁倍率），生成后恢复 kindDef。");
            if (s.enemyGearBudgetScalingEnabled)
            {
                s.enemyGearBudgetStepPoints = list.SliderLabeled(
                    "装备预算递增间隔 " + s.enemyGearBudgetStepPoints.ToString("F0") + " 点",
                    s.enemyGearBudgetStepPoints, 200f, 10000f, 0.6f, "每多少 EDL 后袭击点对应一份步长加成，按 点数÷本值 连续线性累积（默认 1000 点）。");
                s.enemyGearBudgetStepFactor = list.SliderLabeled(
                    "装备预算每档加成 +" + s.enemyGearBudgetStepFactor.ToString("P0"),
                    s.enemyGearBudgetStepFactor, 0.02f, 0.5f, 0.6f, "每 1 个步长点数比例加多少倍率（默认 +10% 即 +0.1 倍，如 500 点按线性比例加 +5%；采用加法，不是复利连乘）。");
                s.enemyGearBudgetMaxFactor = list.SliderLabeled(
                    "装备预算倍率上限 ×" + s.enemyGearBudgetMaxFactor.ToString("F1"),
                    s.enemyGearBudgetMaxFactor, 1f, 20f, 0.6f, "武器与防具银币预算的最大放大倍率硬顶（默认 5，可在 1~20 间修改；设为 1 即不放大）。默认步长/步进下未装解限 Mod 时常见最高约 ×3.0，通常达不到本上限。");
            }
            list.CheckboxLabeled("启用敌人装备随机强化/附魔（普通袭击者 + 精英/Boss）", ref s.lootRollEnabled,
                "关闭后敌人装备不再掷点（纯原版白板）；已掷出的装备数据保留。迷宫内始终由迷宫预算主导，不受本开关影响。");
            s.lootRollChanceFactor = list.SliderLabeled(
                "普通敌人附魔概率倍率 ×" + s.lootRollChanceFactor.ToString("F2"),
                s.lootRollChanceFactor, 0f, 3f, 0.6f, "只放大普通袭击者的附魔出现概率，不影响强化等级区间、精英/Boss 与玩家奖励装备。");
            list.CheckboxLabeled("启用玩家奖励装备随机强化/附魔（副本/探索/迷宫宝箱/Isekai 奖励）", ref s.playerLootRollEnabled,
                "独立于敌人装备开关：控制玩家战利品箱、探索扫描与 Isekai 奖励装备的多词条掷点。");
            list.CheckboxLabeled("强化/附魔计入市场价值", ref s.lootValueBonusEnabled,
                "开启后装备的强化等级与附魔词条抬高市场价值；敌人携带装备被缴获后强化/附魔增值按下方系数折算，手工强化或附魔一次即恢复全值。");
            s.lootValuePerLevel = list.SliderLabeled(
                "每级强化价值 +" + s.lootValuePerLevel.ToString("P0"),
                s.lootValuePerLevel, 0f, 0.3f, 0.6f, "市场价值强化增值按 每级加成×等级 计算，默认 4%（满级 15 基础增值 +60%）。");
            s.enemyGearValueFactor = list.SliderLabeled(
                "敌人装备增值折算 ×" + s.enemyGearValueFactor.ToString("F2"),
                s.enemyGearValueFactor, 0f, 1f, 0.6f, "敌人携带的强化/附魔装备被缴获后的增值折扣（默认 0.40），防止靠捡敌方神装刷爆殖民地财富；手工强化或附魔一次后清除折扣。");
            s.lootValueEnchantFactor = list.SliderLabeled(
                "附魔价值系数 ×" + s.lootValueEnchantFactor.ToString("F2"),
                s.lootValueEnchantFactor, 0f, 3f, 0.6f, "每条附魔的市场价值 += 模块基础价值 × 词条稀有度×阶级倍率 × 本系数。");
            list.CheckboxLabeled("Elite Raid Plus 联动（压缩精英按精英等级抬位阶补掷装备强化/附魔）", ref s.eliteRaidPlusBoostEnabled,
                "安装 Elite Raid Plus 后：其压缩转化的精英 pawn 按 ERP 精英等级抬位阶（每 2 级抬 1 档），对武器/防具做只升不降的 LootRoll 补掷；未安装 ERP 时本项无效果。");
            list.CheckboxLabeled("袭击信末尾显示袭击点数", ref s.raidPointsInLetterEnabled,
                "在袭击信正文末尾追加一行：实刷点数（实际投入刷怪生成器的点数，含 MMT EDL 位阶倍率与抵达/策略修正）与人数；若本次经 Elite Raid Plus 压缩，额外显示原始点 → 目标预算 → 压缩生成预算、人数保留率与强度补偿倍率。可与 Visible Raid Points 共存。");
            list.Gap();

            // —— 历练（RPG 支柱二） ——
            list.Label("【历练】（小人历练等级与天赋树）");
            list.CheckboxLabeled("启用历练系统", ref s.pawnProgressEnabled,
                "关闭后不再获得历练 XP、天赋树 gizmo/页签隐藏；既有 Hediff 与已解锁节点保留。");
            list.CheckboxLabeled("XP 飘字（性能项，默认关）", ref s.xpGainMotes,
                "获得历练 XP 时在小人头顶飘字；命中密集时有视觉/分配开销，低配建议保持关闭。");
            list.CheckboxLabeled("品质暴击强化（制作成品 10% 概率品质 +1 档）", ref s.classQualityCritEnabled);
            s.xpMultiplier = list.SliderLabeled(
                "历练 XP 倍率 ×" + s.xpMultiplier.ToString("F2"),
                s.xpMultiplier, 0.1f, 5f, 0.6f, "全源历练经验统一倍率（0.1-5）。");
            list.CheckboxLabeled("统一公会委托池（合并 MMT 与 Isekai 狩猎/悬赏/裂隙副本，奖励含职业凭证/能量结晶）", ref s.talentQuestsEnabled,
                "关闭后不再生成新的公会委托（进行中的不受影响）。开启时原 Isekai 每日狩猎计时器与裂隙契约独立排期关闭，统一由此池按间隔产出。");
            s.guildQuestIntervalDays = list.SliderLabeled(
                "公会委托间隔 " + s.guildQuestIntervalDays.ToString("F1") + " 天",
                s.guildQuestIntervalDays, 0.5f, 5f, 0.6f, "统一委托池两次生成委托之间的间隔天数（0.5-5）。");
            s.unifiedIsekaiHuntShare = list.SliderLabeled(
                "Isekai 狩猎/悬赏占比 " + s.unifiedIsekaiHuntShare.ToString("P0"),
                s.unifiedIsekaiHuntShare, 0f, 0.8f, 0.6f, "统一委托池每期抽到 Isekai 原生狩猎/悬赏任务的概率占比（失败自动回退 MMT 狩猎委托）。");
            s.unifiedDungeonQuestShare = list.SliderLabeled(
                "Isekai 副本契约/问卷占比 " + s.unifiedDungeonQuestShare.ToString("P0"),
                s.unifiedDungeonQuestShare, 0f, 0.6f, 0.6f, "统一委托池每期抽到 Isekai 裂隙契约或深层多层地下城问卷的概率占比（失败自动回退 MMT 狩猎委托）。");
            s.nativeDungeonClearXpFactor = list.SliderLabeled(
                "原生地下城清层历练倍率 ×" + s.nativeDungeonClearXpFactor.ToString("F2"),
                s.nativeDungeonClearXpFactor, 0f, 3f, 0.6f, "原 mod 非 MMT 迷宫的地下城清层/破袭经验，折算为 MMT 位阶表任务 xpReward 的倍率后发给每位在场殖民者。");
            s.guildQuestDungeonChance = list.SliderLabeled(
                "委托直建新副本概率 " + s.guildQuestDungeonChance.ToString("P0"),
                s.guildQuestDungeonChance, 0f, 1f, 0.6f, "世界委托无既有据点可挂载时，按此概率直接生成一处新据点（与深空扫描同池同规则），清剿即完成委托并拿据点战利品。");
            list.CheckboxLabeled("注入 MMT 委托到公会委托板（GUILD FACTION ADD-ON 联动）", ref s.guildBoardIntegrationEnabled,
                "安装 GUILD FACTION ADD-ON - Isekai RPG Leveling 后生效：公会委托板每日刷新时额外列出 MMT 委托（含能量结晶/职业凭证奖励），点击 Accept 接取才正式发单并加公会好感。开启期间 MMT 独立定时委托池暂停自动发新单（进行中委托与晋升委托不受影响）。未安装该扩展时无效果。");
            if (s.guildBoardIntegrationEnabled)
            {
                s.guildBoardMmtCount = (int)list.SliderLabeled(
                    "公会板每次注入 MMT 委托 " + s.guildBoardMmtCount + " 条",
                    s.guildBoardMmtCount, 1f, 5f, 0.6f, "公会委托板每次每日刷新追加的 MMT 委托条数（1-5，默认 3）。");
            }
            // —— 统一难度体系（mmt-progression-difficulty-design.md §7.1） ——
            float levelWeightPct = s.difficultyLevelWeight * 100f;
            s.difficultyLevelWeight = list.SliderLabeled(
                "难度权重 等级 " + levelWeightPct.ToString("F0") + " : 财富 " + (100f - levelWeightPct).ToString("F0"),
                s.difficultyLevelWeight, 0.3f, 1f, 0.6f, "委托/副本/Boss 难度锚的配比：等级占比越高越 RPG 化（默认 0.5=等级5:财富5，0.3=等级3:财富7 … 1.0=纯等级）。");
            s.difficultyFactor = list.SliderLabeled(
                "难度系数 ×" + s.difficultyFactor.ToString("F2"),
                s.difficultyFactor, 0.5f, 2f, 0.6f, "整体缩放 EDL（有效难度等级）：委托段位、副本威胁、Boss 预算全部随动（0.5-2）。");
            list.Gap();

            // —— Isekai 属性上限（防卡顿，敌我 NPC 同规） ——
            list.Label("【Isekai 属性上限（防卡顿，敌我 NPC 同规；MMT 历练等级仍无上限）】");
            bool prevStatCap = s.isekaiStatCapEnabled;
            int prevMaxStat = s.isekaiMaxStat;
            list.CheckboxLabeled("启用 Isekai 属性安全上限（推荐开启）", ref s.isekaiStatCapEnabled,
                "总开关。限制 Isekai 六维与派生属性顶值（玩家与敌对/中立 NPC 同规），防止后期高属性引发寻路跨格、工作 1 tick 重扫与生命/身价膨胀卡顿。关闭后立即恢复 Isekai 原 MaxStatCap 并放开全部上限。带迷宫压缩的怪之压缩生命/压缩近战倍率不受本组限制。");
            if (s.isekaiStatCapEnabled)
            {
                s.isekaiMaxStat = (int)list.SliderLabeled(
                    "六维单项上限 " + s.isekaiMaxStat,
                    s.isekaiMaxStat, 50f, 2000f, 1f, "同步写入 Isekai MaxStatCap（敌我生成/加点同用），并周期向下钳制所有已生成小人与生物六维（默认 500）。已攒的未分配属性点不没收，可继续投未满项。");
                s.isekaiMaxMoveSpeed = list.SliderLabeled(
                    "移速上限 " + s.isekaiMaxMoveSpeed.ToString("F1") + " 格/秒",
                    s.isekaiMaxMoveSpeed, 6f, 40f, 0.5f, "所有小人（含敌方人形怪/动物/机械体）最终移速硬顶（默认 15 ≈ 原版 3 倍，约 0.25 格/tick，避免一秒跨多格寻路抖动；0 移速控制效果不受影响）。");
                s.isekaiMaxWorkSpeedGlobal = list.SliderLabeled(
                    "全局工作速度上限 ×" + s.isekaiMaxWorkSpeedGlobal.ToString("F2"),
                    s.isekaiMaxWorkSpeedGlobal, 1f, 10f, 0.1f, "所有小人最终全局工作速度硬顶（默认 4 倍；截断 Isekai 软帽后仍线性累加的 +0.01×等级 项，避免 1 tick 完成工作后每 tick 重扫岗位）。");
                s.isekaiMaxMiningSpeed = list.SliderLabeled(
                    "挖矿速度上限 " + s.isekaiMaxMiningSpeed.ToString("F1"),
                    s.isekaiMaxMiningSpeed, 5f, 40f, 0.5f, "所有小人最终挖矿速度硬顶（默认 15，对应约 7 tick 一镐；避免每秒碎矿触发矿脉 BFS 与采矿超出伤害结算刷屏）。");
                s.isekaiMaxMeleeDamageFactor = list.SliderLabeled(
                    "近战伤害倍率（MeleeDamageFactor）上限 ×" + s.isekaiMaxMeleeDamageFactor.ToString("F1"),
                    s.isekaiMaxMeleeDamageFactor, 2f, 30f, 0.5f, "人物 MeleeDamageFactor 属性上限（默认 10，含敌方 NPC 位阶与被动倍率；迷宫压缩近战额外加成与 MMT 武器强化走伤害直乘，不经此 Stat）。");
                s.isekaiMinIncomingDamageFactor = list.SliderLabeled(
                    "承伤系数（IncomingDamageFactor）下限 ×" + s.isekaiMinIncomingDamageFactor.ToString("F2"),
                    s.isekaiMinIncomingDamageFactor, 0.05f, 0.5f, 0.05f, "合并 BossRank、词缀（坚韧/不屈）、减伤技能与 Isekai VIT 减伤后的承伤系数下限（默认 0.2 = 该乘算链最多减伤 80%；兼容其它 Mod 经 IncomingDamageFactor 的减伤；护盾/吸收与防具减伤另算）。");
                s.isekaiMaxNaturalArmor = list.SliderLabeled(
                    "自然护甲属性上限（利/钝）" + s.isekaiMaxNaturalArmor.ToString("F2"),
                    s.isekaiMaxNaturalArmor, 0.3f, 2.0f, 0.05f, "人物自身自然护甲属性（ArmorRating_Sharp/Blunt）合并上限，默认 1.0。汇总种族基础值与所有 Mod 的词缀/BossRank/Isekai位阶/ERP/技能等护甲偏移后封顶；只限自然护甲这一层，不削减防具单件护甲值，保证穿甲属性仍有收益。");
                s.isekaiMaxHealthScale = list.SliderLabeled(
                    "人形生命缩放（HealthScale）上限 ×" + s.isekaiMaxHealthScale.ToString("F1"),
                    s.isekaiMaxHealthScale, 3f, 50f, 0.5f, "所有小人形角色（含敌对 NPC）HealthScale 上限（默认 25；VIT 500 基础约 20.8 倍，给星座生命加成留少量余量）。");
                s.isekaiMaxBodyPartHealth = list.SliderLabeled(
                    "人形单部位生命上限 " + s.isekaiMaxBodyPartHealth.ToString("F0"),
                    s.isekaiMaxBodyPartHealth, 1000f, 20000f, 100f, "非迷宫压缩的人形角色单部位最大生命上限（默认 5000；保护 Isekai 部位生命取整不溢出 int）。非人形 Boss 与迷宫压缩怪不受此帽限制。");
                s.isekaiMaxPawnMarketValue = list.SliderLabeled(
                    "人物身价（MarketValue）上限 " + s.isekaiMaxPawnMarketValue.ToString("F0") + " 银",
                    s.isekaiMaxPawnMarketValue, 10000f, 200000f, 1000f, "人物本体市场价值上限（默认 50,000 银，防位阶特质与六维总点乘算造成身价上亿拉高财富统计/交易浮点抖动；不影响装备自身价值）。");
                s.isekaiMaxRangedRange = list.SliderLabeled(
                    "远程武器射程上限 " + s.isekaiMaxRangedRange.ToString("F0") + " 格",
                    s.isekaiMaxRangedRange, 30f, 100f, 1f, "所有装备远程武器最终射程上限（默认 60 格，敌我同规；防止高 DEX 射程数倍放大导致全图索敌视线检查卡顿；近战/技能/天生武器不限）。");
            }
            if (prevStatCap != s.isekaiStatCapEnabled || prevMaxStat != s.isekaiMaxStat)
                IsekaiStatCapBridge.ApplySettings();
            list.Gap();

            // —— 副本/据点（mmt-dungeon-design.md §5.1） ——
            list.Label("【副本/据点】（深空扫描三档选档、宿主派系守卫与程序化据点布局）");
            list.CheckboxLabeled("任务链开关（远古军械库三幕）", ref s.rpgQuestsEnabled,
                "关闭后任务链入口不再触发（进行中的任务不受影响）。");
            list.CheckboxLabeled("Boss 巢穴（远古守卫巢穴）", ref s.bossEncountersEnabled,
                "玩家主动触发型终局挑战，默认开。");
            s.dungeonTierCostFactor = list.SliderLabeled(
                "档位成本倍率 ×" + s.dungeonTierCostFactor.ToString("F2"),
                s.dungeonTierCostFactor, 0.5f, 3f, 0.6f, "整体缩放三档扫描的声纳模块消耗与扫描天数（0.5-3）。");
            list.Label("副本派系黑名单（defName，逗号分隔；列出的派系不会成为据点宿主）：");
            s.dungeonFactionBlacklist = Widgets.TextField(list.GetRect(24f), s.dungeonFactionBlacklist ?? "");
            list.Label("副本炮塔黑名单（defName，逗号分隔；排除个别不平衡的 mod 炮塔）：");
            s.dungeonTurretBlacklist = Widgets.TextField(list.GetRect(24f), s.dungeonTurretBlacklist ?? "");
            list.Gap();

            // —— 副本蓝图管理（缩略图 + 类型开关 + 删除） ——
            list.Label("【副本蓝图】（建筑师菜单「副本蓝图」分类框选保存；勾选启用的据点类型后，该类型据点生成时随机选用已启用蓝图，敌人仍动态生成）");
            List<DungeonBlueprint> blueprints = s.dungeonBlueprints;
            if (blueprints.Count == 0)
            {
                list.Label("（暂无蓝图：游戏中 建筑师 → 副本蓝图 → 保存为副本蓝图 框选保存）");
            }
            List<SitePartDef> siteParts = DungeonBlueprintStore.DungeonSiteParts;
            foreach (DungeonBlueprint bp in blueprints)
            {
                if (bp == null)
                    continue;
                Rect row = list.GetRect(78f);
                GUI.DrawTexture(new Rect(row.x, row.y, 64f, 64f), bp.GetThumbnail(), ScaleMode.ScaleToFit, true);
                Rect info = new Rect(row.x + 70f, row.y, row.width - 70f, 24f);
                Widgets.Label(info, (bp.label.NullOrEmpty() ? bp.name : bp.label)
                    + "（" + bp.width + "×" + bp.height + "，" + bp.entries.Count + " 座建筑）");
                if (Widgets.ButtonText(new Rect(row.xMax - 60f, row.y, 60f, 24f), "删除"))
                    DungeonBlueprintStore.Remove(bp.name);
                // 副本类型开关行
                float tx = row.x + 70f;
                foreach (SitePartDef sp in siteParts)
                {
                    float tw = Mathf.Max(90f, Text.CalcSize(sp.label ?? sp.defName).x + 30f);
                    bool on = bp.EnabledFor(sp.defName);
                    bool before = on;
                    Widgets.CheckboxLabeled(new Rect(tx, row.y + 26f, tw, 24f), sp.label, ref on);
                    if (on != before)
                    {
                        bp.SetEnabled(sp.defName, on);
                        DungeonBlueprintStore.InvalidatePickCache();
                    }
                    tx += tw + 8f;
                }
                // 档位开关行（I~V）
                tx = row.x + 70f;
                Widgets.Label(new Rect(tx, row.y + 52f, 70f, 24f), "启用档位：");
                tx += 70f;
                for (int tier = 1; tier <= 5; tier++)
                {
                    int t = tier;
                    bool on = bp.EnabledAtTier(t);
                    bool before = on;
                    Widgets.CheckboxLabeled(new Rect(tx, row.y + 52f, 60f, 24f), t + " 档", ref on);
                    if (on != before)
                    {
                        bp.SetTierEnabled(t, on);
                        DungeonBlueprintStore.InvalidatePickCache();
                    }
                    tx += 68f;
                }
                list.Gap(6f);
            }
            list.Gap();

            // —— 城市废墟布局库（Ancient urban ruins 可选软依赖，只使用地图） ——
            list.Label("【城市废墟布局库】（Ancient urban ruins 可选软依赖：只取城市废墟地图，AUR 原任务/跨层/市场逻辑不变）");
            if (!DungeonUrbanRuinsBridge.IsAurActive)
            {
                list.Label("未检测到启用的 Ancient urban ruins（可选软依赖）：当前副本维持原布局，扫描与公会委托也不会刷出城市废墟。");
            }
            else
            {
                list.CheckboxLabeled("启用城市废墟地图（含新增「城市废墟」据点类型）", ref s.urbanRuinsBridgeEnabled,
                    "总开关。开启后「城市废墟」进入深空扫描与公会委托共用据点池；关闭则不再生成城市废墟地图，副本回退原布局。");
                list.CheckboxLabeled("同时替换试炼场 / 职业圣殿 / 远古守卫巢穴的地图为该 mod 地图", ref s.urbanRuinsReplaceExistingDungeons,
                    "默认开启：上述三类副本与新增「城市废墟」同池抽取 AUR 布局（玩家已勾选启用的普通蓝图仍参与同池）。关闭后这三类副本只用玩家蓝图或原程序化布局。");
                s.dungeonBlueprintMaxEdge = Mathf.RoundToInt(list.SliderLabeled(
                    "手动框选副本蓝图单边上限 " + s.dungeonBlueprintMaxEdge + " 格",
                    s.dungeonBlueprintMaxEdge, 20f, 200f, 0.6f, "默认 40 格；调大可框选城市废墟整张街区（含自定义 Boss/守卫锚点）保存为蓝图。"));
                List<DungeonBlueprint> aurLayouts = DungeonUrbanRuinsBridge.GetLayouts();
                const int pageSize = 10;
                int pageCount = Mathf.Max(1, Mathf.CeilToInt(aurLayouts.Count / (float)pageSize));
                urbanRuinsLayoutPage = Mathf.Clamp(urbanRuinsLayoutPage, 0, pageCount - 1);
                Rect pageRow = list.GetRect(28f);
                if (Widgets.ButtonText(new Rect(pageRow.x, pageRow.y, 100f, 26f), "上一页") && urbanRuinsLayoutPage > 0)
                    urbanRuinsLayoutPage--;
                if (Widgets.ButtonText(new Rect(pageRow.x + 108f, pageRow.y, 100f, 26f), "下一页")
                    && urbanRuinsLayoutPage < pageCount - 1)
                    urbanRuinsLayoutPage++;
                Widgets.Label(new Rect(pageRow.x + 220f, pageRow.y + 2f, pageRow.width - 220f, 26f),
                    "第 " + (urbanRuinsLayoutPage + 1) + " / " + pageCount + " 页（共 " + aurLayouts.Count
                    + " 张内置布局；单图开关立即生效）");
                int start = urbanRuinsLayoutPage * pageSize;
                int end = Mathf.Min(aurLayouts.Count, start + pageSize);
                for (int i = start; i < end; i++)
                {
                    DungeonBlueprint layoutBp = aurLayouts[i];
                    if (layoutBp == null)
                        continue;
                    Rect row = list.GetRect(28f);
                    string key = layoutBp.sourceLayoutName ?? layoutBp.name;
                    bool on = !s.urbanRuinsDisabledLayouts.Contains(key);
                    bool before = on;
                    Widgets.Checkbox(new Vector2(row.x, row.y + 2f), ref on, 24f);
                    if (on != before)
                    {
                        if (on)
                            s.urbanRuinsDisabledLayouts.Remove(key);
                        else if (!s.urbanRuinsDisabledLayouts.Contains(key))
                            s.urbanRuinsDisabledLayouts.Add(key);
                        DungeonBlueprintStore.InvalidatePickCache();
                    }
                    Widgets.Label(new Rect(row.x + 30f, row.y + 2f, row.width - 210f, 24f),
                        layoutBp.label + "（" + layoutBp.width + "×" + layoutBp.height
                        + "，物件 " + layoutBp.entries.Count + "）");
                    if (Widgets.ButtonText(new Rect(row.xMax - 170f, row.y, 170f, 26f), "导出为可编辑蓝图"))
                    {
                        DungeonBlueprint exported = DungeonBlueprintStore.ExportFromLayout(
                            layoutBp, layoutBp.label + "（城市废墟）", "MMT_SitePart_UrbanRuins");
                        if (exported != null)
                            Messages.Message("已导出蓝图「" + exported.name + "」到上方【副本蓝图】列表（默认勾选「城市废墟」类型，可改勾其它类型）。",
                                MessageTypeDefOf.PositiveEvent, false);
                    }
                }
            }
            list.Gap();

            // —— 武器附魔特效（附魔2 借鉴词条；危险类另有单件武器 gizmo 开关） ——
            list.Label("【武器附魔特效】（关闭后对应词条不生效，模块仍可制作安装）");
            list.CheckboxLabeled("危险命中特效总开关（爆炸/引雷/毒气/燃烧/烟幕/尸爆）", ref s.weaponHazardEffects,
                "总保险丝：关闭后全部危险命中特效不触发（防误伤/引燃基地）；单件武器还可用 gizmo 单独关闭。");
            list.CheckboxLabeled("爆裂（命中小爆炸）", ref s.enableWeaponExplode);
            list.CheckboxLabeled("引雷（命中召唤落雷）", ref s.enableWeaponStormCall);
            list.CheckboxLabeled("毒气（命中放毒气/毒性积累）", ref s.enableWeaponGas);
            list.CheckboxLabeled("压制（命中眩晕）", ref s.enableWeaponSuppression);
            list.CheckboxLabeled("缴械（命中打掉目标武器）", ref s.enableWeaponDisarm);
            list.CheckboxLabeled("剧毒（命中毒性积累）", ref s.enableWeaponToxic);
            list.CheckboxLabeled("必中（每发概率必中）", ref s.enableWeaponGuaranteedHit);
            list.CheckboxLabeled("虫敌（对昆虫追加伤害）", ref s.enableWeaponInsectBane);
            list.CheckboxLabeled("急救（命中友军改治疗）", ref s.enableWeaponMending);
            list.CheckboxLabeled("悟战（命中获取武器技能经验）", ref s.enableWeaponSkillExp);
            // 附魔3 扩展批次
            list.CheckboxLabeled("威慑（命中概率恐慌逃跑）", ref s.enableWeaponTerror);
            list.CheckboxLabeled("烟幕（命中落点放烟雾）", ref s.enableWeaponSmoke);
            list.CheckboxLabeled("屠夫（对血肉追加伤害）", ref s.enableWeaponFleshBane);
            list.CheckboxLabeled("破城（对建筑追加伤害）", ref s.enableWeaponDemolition);
            list.CheckboxLabeled("汲取（远程吸血）", ref s.enableWeaponRangedLeech);
            list.CheckboxLabeled("尸爆（击杀时尸体爆炸）", ref s.enableWeaponCorpseBurst);
            list.Gap();

            // —— 防具附魔特效（危险类另有单件防具 gizmo 开关） ——
            list.Label("【防具附魔特效】（关闭后对应词条不生效，模块仍可制作安装）");
            list.CheckboxLabeled("危险受击特效总开关（荆棘/放电/毒雾）", ref s.apparelHazardEffects,
                "总保险丝：关闭后全部危险受击特效不触发（防误伤友军）；单件防具还可用 gizmo 单独关闭。");
            list.CheckboxLabeled("荆棘（受击反弹伤害）", ref s.enableApparelThorns);
            list.CheckboxLabeled("放电（受击概率眩晕攻击者）", ref s.enableApparelDischarge);
            list.CheckboxLabeled("毒雾（受击概率放毒气）", ref s.enableApparelToxicCloud);
            list.Gap();

            // —— 传送 ——
            list.Label("【传送】");
            s.teleportBonusCharges = Mathf.RoundToInt(list.SliderLabeled(
                "传送次数上限加成 +" + s.teleportBonusCharges,
                s.teleportBonusCharges, 0f, 9f, 0.6f, "传送台可用次数上限额外增加（0-9）。"));
            list.Gap();

            // —— 爆墙炸弹 ——
            list.Label("【爆墙炸弹】");
            list.CheckboxLabeled("启用爆墙炸弹（袭击者财富门槛配发）", ref s.breachChargeEnabled,
                "关闭后袭击者不再携带/使用爆墙炸弹。");
            s.breachWealthThreshold = Mathf.Round(list.SliderLabeled(
                "爆墙出现财富门槛 " + (s.breachWealthThreshold / 10000f).ToString("F0") + " 万",
                s.breachWealthThreshold, 50000f, 500000f, 0.6f, "殖民地财富达到该值后袭击者开始携带爆墙炸弹（5万-50万）。") / 10000f) * 10000f;
            s.breachChanceFactor = list.SliderLabeled(
                "爆墙概率倍率 ×" + s.breachChanceFactor.ToString("F2") + "（0=不出现）",
                s.breachChanceFactor, 0f, 3f, 0.6f, "携带/主动使用概率的倍率（0-3）。");
            list.Gap();

            // —— 事件机制开关 ——
            list.Label("【事件机制开关】（关闭后不触发新事件，进行中的不受影响）");
            list.CheckboxLabeled("能量风暴（财富 20 万+）", ref s.energyStormEnabled,
                "太阳/风能归零 + 未防护电子设备故障点名的天气级威胁。");
            s.energyStormChanceFactor = list.SliderLabeled(
                "能量风暴频率倍率 ×" + s.energyStormChanceFactor.ToString("F2"),
                s.energyStormChanceFactor, 0.5f, 3f, 0.6f, "能量风暴触发频率倍率（0.5-3）。");
            list.CheckboxLabeled("电磁脉冲日（护盾/充能设备离线 12-24h）", ref s.empDayEnabled);
            list.CheckboxLabeled("陨石雨（坑内可挖远古合金）", ref s.meteorShowerEnabled);
            list.CheckboxLabeled("精英爆破手（位阶 A+ 且财富 50 万+ 专职爆破单位）", ref s.eliteBreacherEnabled);
            list.CheckboxLabeled("精英支援小队（位阶 A+ 且财富 50 万+：医疗/盾牌/自爆/增益）", ref s.eliteSupportEnabled,
                "袭击中额外编入专职支援精英：医疗兵群体回血、盾牌兵投射护盾、自爆兵折跃突进、增益兵战吼强化。");
            list.CheckboxLabeled("黑市中间人（高价收购远古合金）", ref s.blackMarketEnabled);
            list.CheckboxLabeled("强化材料赏金任务（定居点委托）", ref s.materialQuestsEnabled);
            list.CheckboxLabeled("贸易商队订单（到访商队随机成员高价收购）", ref s.tradeOrdersEnabled,
                "关闭后商队到访不再提供贸易订单（进行中的订单不受影响）。");
            list.CheckboxLabeled("深空扫描据点生成", ref s.explorationSitesEnabled,
                "关闭后扫描仪不生成新据点（含后续据点类型）。");
            list.CheckboxLabeled("奇观超载事故（硬核向，默认关）", ref s.wonderOverloadEnabled,
                "蓄电超载时小概率爆炸事故。");
            list.CheckboxLabeled("奇观周年庆典（激活纪念日节庆）", ref s.wonderAnniversaryEnabled);
            list.Gap();

            // —— 外部兼容 ——
            list.Label("【外部兼容】");
            list.CheckboxLabeled("魔法存储：兼容桥总开关（MMT 工作台/自动化设备 + 其它 MOD 工作台）", ref s.magicStorageBridgeEnabled,
                "安装 Magic Storage 时生效（默认开）。开启：MMT 工作台与自动化设备接管子后从所连网络供料/补燃料并回收产物入本网络；"
                + "同时自动给其它 MOD/原版的配方工作台（Building_WorkTable + IBillGiver，排除自治台/床/培育舱）注入存储节点并直连本网络（未接管子时仍可用原生生产输出端口）。"
                + "关闭：上述桥接供料、补燃料、产物回收、选料接管与派系同步全部立即停用，回退魔法存储原生行为；已注入非 MMT 工作台的节点组件在重启游戏后移除。");
            list.Gap();

            // —— 防御位（Defense/，移植自 Defensive Positions） ——
            list.Label("【防御位】（征召开关旁的保存/归位按钮：右键保存，Shift=保存槽位、Ctrl=清除、Alt=切换高级模式）");
            DrawDefPosModeRow(list, "T 键归位模式", DefPosModeLabel(s.defPosHotkeyMode, 3), () => s.defPosHotkeyMode = (s.defPosHotkeyMode + 1) % 3);
            DrawDefPosModeRow(list, "Shift 键功能", DefPosModeLabel(s.defPosShiftKeyMode, 2), () => s.defPosShiftKeyMode = (s.defPosShiftKeyMode + 1) % 2);
            s.defPosSameGroupDistance = Mathf.RoundToInt(list.SliderLabeled(
                "编队聚类距离 " + s.defPosSameGroupDistance,
                s.defPosSameGroupDistance, 0f, 1000f, 0.6f, "连按编队键时判定同组队员的距离：0=逐个切换队员，1000=按地图切换。"));
            list.CheckboxLabeled("编队跳转仅选中附近队员（关闭后选中当前地图全部队员）", ref s.defPosJumpingSelectsNearby);
            list.Gap();

            // —— 超凡收藏与圣物（Collectibles/） ——
            list.Label("【超凡收藏与圣物】（不可制造；统一需殖民地 EDL 位阶达到 S 级才开始掉落与解读）");
            list.CheckboxLabeled("启用超凡基因与超凡植入物掉落", ref s.collectiblesEnabled,
                "控制普通/精英/Boss 敌人、副本宝库、迷宫、世界 Boss 与远古军械库的超凡基因液与植入物稀有掉落。已植入的基因/植入物不受影响。");
            s.collectibleDropChanceFactor = list.SliderLabeled(
                "超凡收藏掉落概率倍率 ×" + s.collectibleDropChanceFactor.ToString("F2"),
                s.collectibleDropChanceFactor, 0f, 3f, 0.6f, "放大各渠道收藏物（基因液/植入物）掉落概率，圣物线索与 EDL S 门槛不受本滑条影响。");
            list.CheckboxLabeled("启用圣物线索寻宝任务（关闭后线索不可使用）", ref s.relicQuestsEnabled,
                "开启后使用圣物线索会开启专属寻宝任务：清剿外围封印圣所推进坐标，最终清剿守卫并拾取圣物完成任务。低于 EDL S 或地图生成失败时不消耗线索。");
            list.CheckboxLabeled("迷宫超凡收藏掉落不占清层预算", ref s.mazeCollectibleFreeOfBudget,
                "开启时迷宫第 10 层起清层额外掉落的超凡收藏为预算外稀有惊喜；关闭时改为不额外掉落（保持迷宫预算纯净）。");
            list.Gap();

            if (list.ButtonText("恢复默认设置"))
            {
                s.ResetToDefaults();
                IsekaiStatCapBridge.ApplySettings();
            }

            list.End();
            Widgets.EndScrollView();
        }

        public override void WriteSettings()
        {
            base.WriteSettings();
            IsekaiStatCapBridge.ApplySettings();
        }

        /// <summary>防御位模式行：左侧说明 + 右侧循环切换按钮。</summary>
        private static void DrawDefPosModeRow(Listing_Standard list, string label, string currentValue, System.Action onCycle)
        {
            Rect row = list.GetRect(28f);
            Widgets.Label(new Rect(row.x, row.y, row.width * 0.6f, row.height), label + "：" + currentValue);
            if (Widgets.ButtonText(new Rect(row.xMax - 90f, row.y, 90f, row.height), "切换"))
                onCycle();
        }

        /// <summary>防御位模式枚举值 → 中文名（count 为模式总数）。</summary>
        private static string DefPosModeLabel(int value, int count)
        {
            if (count == 3)
            {
                switch (value)
                {
                    case 0: return "仅首槽";
                    case 1: return "最后使用槽";
                    default: return "连按轮换";
                }
            }
            return value == 0 ? "保存到当前槽位" : "移动命令加入队列";
        }
    }
}
