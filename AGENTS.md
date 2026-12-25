# AGENTS.md

面向 AI 编码代理的仓库指南：结构、构建方式与开发约定。

## 项目概述

`myModeTest`（MMT）是 RimWorld 1.7 的独立资源生产 Mod，参考 Hardcore SK（HSK）的生产链，**不依赖 HSK 程序集/Def**。内容为多条资源加工链（玻璃、混凝土、木材、金属、石化、电子、电力、陶瓷、农业、矿粉、合金、零件、煤、硫、贵金属、医药、武器、核能、仿生等），每链 = 资源 ThingDef → 配方 RecipeDef → 建筑 ThingDef → 研究 ResearchProjectDef。绝大部分为纯 XML Def；C# 仅承担运行时逻辑（Harmony 补丁、自定义 Comp 等）。

## 关键路径与环境

- 游戏目录：`D:\RimWorld v1.7.4979`（1.7，DLC 全）；可用环境变量 `RIMWORLD_PATH` 或 `-p:RimWorldPath=` 覆盖。开发目录：`D:\project\rw`。
- 只读参考（**不要改动**）：`Hardcore-SK/`（HSK 克隆，资源已授权；`1.6` 子目录为中文翻译参考）；RoM（`D:\steamcmd\steamapps\workshop\content\294100\3823345404`，贴图/音效授权保留，职业系统已整体移除）；Isekai（`...\294100\3657580708`，星座被动树/成长与委托参照，中文翻译 `...\294100\3729464643`）；`GiantCreatureFramework/`（GCF 巨兽框架克隆，MIT，BOSS 指南 `docs/mmt-gcf-boss-guide.md`）。
- 迷宫双硬依赖（目录同样只读勿改）：Isekai RPG Leveling（`...\294100\3657580708`，packageId `JellyCreative.IsekaiLeveling`，编译引用 `Assemblies/IsekaiLeveling.dll`，路径变量 `IsekaiLevelingModPath` / `ISEKAILEVELING_MOD_PATH`）+ Isekai Dungeons Add-on（`...\294100\3813394602`，packageId `Poupun.IsekaiDungeonsAddon`，编译引用 `Assemblies/IsekaiDungeons.dll`，路径变量 `IsekaiDungeonsModPath` / `ISEKAIDUNGEONS_MOD_PATH`）。无限层迷宫直接跑原 mod `MultiFloor` 多层下行原代码 + Harmony 接缝补丁改我方入口/MMT难度/每10层BOSS/历练经验/预算版原版掉落+MMT BOSS巢穴掉落（巢穴包市价默认计入本层清层预算，`bossLairCountsInLootBudget` 控制，设计 `docs/mmt-maze-loot-design.md`）（只作用于 `MMT_IsekaiMazePlan`，原 mod 其它裂隙门/公会任务/百层塔不受影响）。怪物增益口径：MMT 预算/位阶完全主导（迷宫生成作用域内 `BudgetFor` 精确写为 `TargetRoomBudget`、关 `ThreatParity` 与房间事件、`NormalizeRank` 非人形精确 `SetRankOverride`、屏蔽 MMT LootRoll/爆墙炸弹敌怪增益），Isekai 只负责按位阶换算属性倍率；设计 `docs/mmt-maze-design.md`，校验 `tools/validate/maze.py`。
- Mana Odyssey（MO，`D:\SteamLibrary\steamapps\workshop\content\294100\3846855664`）：**硬依赖**（About.xml modDependency + csproj 编译期引用，`MANAODYSSEY_MOD_PATH` 可覆盖）。反射桥保留在 `Patches/ManaOdysseyBridge.cs`（设计 `docs/mmt-mo-magic-panel-design.md`）；Boss 内容经 XPath 追加补丁接线（只插 MMT 自有节点）。MO 官方中文翻译：`D:\steamcmd\steamapps\workshop\content\294100\3848404785`。
- MANA ODYSSEY: MARTIAL ARTS UNLIMITED（IOK，`D:\steamcmd\steamapps\workshop\content\294100\3855918334`，MO 武术扩展）：**硬依赖**（About.xml modDependency `hito.isekaioverkill` + csproj 编译期引用 `Assemblies/IsekaiOverkill.dll`，`ISEKAIOVERKILL_MOD_PATH` 可覆盖）。桥三件套 `Patches/MartialBridge.cs`（探测+练武 XP 钩子+体术突破 API）/`MartialPointsBridge.cs`（洞察并入历练池，镜像 ManaPointsBridge）/`MartialStageGate.cs`（StageCapFor 改接 martialStageCap 凭证门禁）；页签放行改在 `ManaColonistRng.ItabVisiblePostfix`（武术觉醒 hediff `MMT_Talent_G_Martial` 放行），未觉醒武术技能门禁在 `MartialBridge`（`CompGetGizmosExtraPostfix` 未觉醒清空全部 IOK gizmo 含体力条与招式、`PostSpawnSetupPrefix` 跳过玩家派系出生随机送学派招式、`MartialAutoThinkPrefix`/`ReactionTryReactPrefix`/`ReactionAttemptPrefix` 拦截未觉醒战斗自动/反击出招），MO/IOK 槽位分别独立计数（不吃特质 Kind/训练自动涨槽）：MO 槽=0 基础 + MO `extraSlots`（默认 0 槽，全靠「调谐亲和槽」凭证开槽，`ManaOdysseyBridge.MoSlots`，槽满时 `GrantAffinity` 拦截并提示先调谐），武术学派槽=武术觉醒基础 1 + 武术专属 `martialExtraSlots`（存 `CompPawnProgress.martialExtraSlots` 随档序列化，`MartialBridge.SchoolSlots/MartialExtraSlots/SyncSchoolSlots`，武术额外上限 +3 共 4；调谐 1 次 MO + 觉醒 1 亲和即 MO `1/1`、武术 `0/1`）：`ManaOdysseyBridge.MoSlots` + `ManaColonistRng.AffinitySlotsPostfix`/`SyncTraitsKindPostfix`（钉死底层 `attuneKind=mage?1:0` 防 JIT 内联小 getter 跳过 postfix）+ `MartialBridge.BodySlotsPostfix/BodySlotLengthPrefix/EarnSlotResetPostfix`（`slots` 底层字段同步 + 每次 `Earn` 后 `slotTime` 清零）；凭证扩槽分两路：「调谐亲和槽」加 MO `extraSlots`（`ManaRitualKind.Tune`）、「调谐武术槽」（`ManaSlotTune.cs`，需武术觉醒）加 `martialExtraSlots`（`ManaRitualKind.MartialTune`），均走法阵仪式，按三档凭证分级扣减（规则集中在 `Progression/ManaTokenTiers.cs`：初级=`MMT_ClassToken` 原凭证改名「初级凭证」、高级=`MMT_ClassTokenAdvanced`、传奇=`MMT_ClassTokenLegendary`；MO 与武术额外槽第 1/2/3 次扩槽分别用初/高/传奇，魔核与体术突破按当前阶或当前 cap 0~5/6~11/12~16 分别用初/高/传奇；委托凭证概率独立掷点（碎片 50% 给 1~2 个、成品 40% 给 1 张，`GuildQuestRank.AddTokenDrops`）：初级碎片全阶段 F~SSS、初级成品 B 起（F~C 只掉碎片）；高级碎片 B 起、高级成品 S 起；传奇碎片 S 起、传奇成品 SSS 起。三档独立碎片（`MMT_ClassTokenFragment` 初级碎片 / `MMT_ClassTokenAdvancedFragment` 高级碎片 / `MMT_ClassTokenLegendaryFragment` 传奇碎片）各自 3 合 1 在装备强化台合成对应成品（`MMT_CraftClassToken[Advanced/Legendary]`）；任务链仍给初级碎片/成品；Boss 固定掉落全随机化：世界 Boss 空投装备箱 1~2/三档凭证各 0~1/结晶 1~6，远古军械库清剿奖励装备 1~2/初级凭证 0~1/数据核心 1~2，Boss 巢穴库房原固定 `2~2`→`1~2`、`1~1`→`0~1`；校验 `token_tiers`）；武术随 MO 亲和同步解锁无独立节点；凭证用途「体术突破」（炼体升段）在 `Progression/ManaBreakthrough.cs`，与 MO 魔核突破同规格走魔法阵仪式（`ManaRitualKind.MartialBreakthrough`，按 `martialStageCap+1` 校验构件，仪式结束 `DoMartialBreakthrough` 成功才扣对应档位凭证）；武术觉醒不再设独立星座节点（`G_Martial` 已移除）：由 `IsekaiConstellationBridge` 在 `MMT_Patch_IsekaiConstellation.xml` 注入的任一 MO 亲和节点解锁成功时同步发放 `MMT_Talent_G_Martial`（不另收凭证，记 `mmtGrantedMartial`；洗光 MO 特殊节点时回退本桥赠送的武术），旧档残留 `G_Martial` 解锁记录由 `ScrubRemovedMartialNode` 清理。设计 `docs/mmt-martial-compat-design.md`，校验 `tools/validate/martial.py`。
- Ancient urban ruins（AUR，`XMB.AncientUrbanrUins.MO`）：**可选软依赖**（只进 `About.xml` loadAfter，不进 `modDependencies`，纯反射无 DLL 引用，AUR 原逻辑不变）。桥 `Quests/DungeonUrbanRuinsBridge.cs` 把 42 张 `CustomMapDataDef` 转内存扩展蓝图：新增「城市废墟」副本类型（`MMT_SitePart_UrbanRuins`）进深空扫描/公会委托共用池（`requiredModPackageId` + `urbanRuinsBridgeEnabled` 门控），并把试炼场/职业圣殿/远古守卫巢穴的地图默认替换为 AUR 图（只取地形/屋顶/建筑，剥离跨层传送/电梯与 AUR 原生 Lootbox 原位投 MMT 奖励，忽略 AUR faction/pawns；守卫/Boss/奖励/任务判定仍走 `SitePartWorker_MMT_Dungeon`）。设置含总开关、替换其它副本开关、单图禁用列表与框选边长上限 `dungeonBlueprintMaxEdge`（默认 40），支持分页导出可编辑蓝图。设计 `docs/mmt-dungeon-design.md` 末节，校验 `tools/validate/urban_ruins_bridge.py`。
- 生成 AI 贴图前，先让 AI 详述贴图元素再生成，尽量立体符合风格；技能特效不要压缩贴图，保持宽高。

## 目录结构

- `About/About.xml`：元数据，仅 1.7，声明 Harmony 依赖。`LoadFolders.xml`：挂 `1.7/`，并以 `IfModActive="sanguo.giantcreatureframework"` 条件挂载 `GCFBoss/`（GCF 软依赖内容包，缺席零红字；当前为两个三阶段巨兽 Boss「熔核巨像」「钢铁环垒」，校验 `tools/validate/giantfireboss.py`、`giantfortress.py`）。
- `1.7/Defs/` 全部 XML Def；`1.7/Patches/` XPath 补丁；`1.7/Textures/`、`1.7/Sounds/` 授权资源；`1.7/Languages/` 少量 Keyed（label/description 大多中文写死在 Def 里）；`1.7/Assemblies/` C# 输出（gitignore）。
- `Source/MyModeTest/`：C# 工程（按功能分文件夹，命名空间统一 `MyModeTest`）；`tools/`：构建/文档/生成器脚本；`docs/`：链路文档（多为**生成物**，改 Def 后需重跑脚本，`docs/temp/` 为临时产物勿引用）。
- `.superpowers/`：历史任务工作区；`data/`、`后继更新一.txt`：待办记录。

## 构建与测试命令

```bash
dotnet build Source/MyModeTest/MyModeTest.csproj          # 编译 C#（需 .NET 10 SDK）
PYTHONIOENCODING=utf-8 python tools/validate_mod.py all   # 旧链全量校验（主要"测试"手段）
python tools/validate_new.py all                          # 新链全量（tools/validate/ 包自动发现）
python tools/validate_new.py <链名>                       # 新链单套件
```

文档重生成（按需）：`build_mmt_chains_compare.js`、`build_resource_chains.js`、`build_research_mindmap.py`、`build_mmt_weapon_chains.py`、`build_mmt_buildings_doc.py`、`build_mmt_weapons_doc.py`、`build_mmt_items_doc.py`、`build_mo_spells_doc.py`（MO 法术目录，`--check` 幂等）。

生成器脚本（产物 XML/md 均为**生成物**，要改就改映射表/脚本重跑，均支持 `--check` 幂等校验）：
- `build_mmt_weapons_from_hsk.py`：HSK/CE → 武器 Def（覆盖表 `tools/data/mmt_weapon_mapping.json`）。
- `build_mmt_bionics_from_hsk.py`：HSK → 仿生链全套 Def+贴图。
- `build_mmt_talent_trees.py`：Isekai 星座特殊节点注入补丁 `1.7/Patches/MMT_Patch_IsekaiConstellation.xml`（17 个 MO 亲和 + 武术觉醒挂原生分支末端；维护点 `tools/data/mmt_talent_tree_mapping.json` 的 `constellation` 段）。旧 `MMT_Talents_General.xml` 通用历练树已移除，旧被动 Hediff 表 `MMT_Hediffs_Talents.xml` 仅为存档兼容保留不再生成。
- `build_mmt_mo_boss_kinds.py`：MO 召唤生物 → 58 只 MMT_MOBoss 克隆 kind+race（顶阶 7 只带 AI 技能表+登场演出）。
- `build_mmt_summon_bosses.py`：RimWorld: Summons 11 只 Boss → 克隆 kind+race。
- `build_mmt_traps.py`：陷阱 12 种 × 4 科技阶 → 48 个建筑 ThingDef，建筑菜单用原版 `designatorDropdown` 按 12 种陷阱各合并为一个下拉组选 TA~TD。
- `apply_research_layout.py`：一次性研究坐标重排。
- `build_mmt_collectibles.py`：超凡收藏体系生成器（12 个 XML 支持 `--check` 字节级幂等；82 张 PNG 终稿已导入，生成器只在缺失时补占位图绝不覆盖已有 PNG，`--check` 校验 PNG 存在且为有效 PNG；提示词文档已存在则不覆盖）。

## 测试策略

无单元测试框架；`tools/validate_mod.py`（旧链专用，**已冻结**）逐字段校验 XML/贴图/数值。**新链校验一律写入 `tools/validate/<链名>.py`**（复用 `from validate_mod import fail, require_files, parse_xml, ...`，末尾注册 `SUITES`），由 `validate_new.py` 聚合。

## C# 工程

单工程 `Source/MyModeTest/MyModeTest.csproj`（net10.0，Nullable/ImplicitUsings disable），输出直落 `1.7/Assemblies/`。经 `RimWorldPath` 引用游戏 `Assembly-CSharp.dll`、`UnityStubs.dll`、`Waylith.dll`（不复制）。Harmony 用 NuGet `Lib.Harmony 2.3.6`（仅编译期）。**C# 注释与日志用中文。**

源文件按功能分文件夹（详细设计见对应 docs/ 文档，逐文件说明见 git 历史与 docs）：

- `Core/`：Mod 入口+PatchAll、设置、状态备份、装备接口、强化共用工具。
- `ItemLock/`：小人物品锁（`GameComponent` 按 `Thing` 引用随档保存，与原版防具 `lockedApparel` 独立；Gear 页签物品行锁按钮+批量指令按钮；底层拦 `ThingOwner.TryDrop`/跨 pawn 容器 `TryTransferToContainer`/`Pawn_CarryTracker.TryStartCarry`/`FirstUnloadableThing`/换装顶替/衣架空架与远行队剥夺转移，不拦 `Remove`/`SplitOff` 以免误伤进食用药、强化与充能；总开关 `itemLockEnabled`、批量按钮开关 `itemLockGizmoEnabled`，校验 `item_lock`）。
- `Production/`：生产建筑 Comp（自动处理机、自动农场、筛矿池、充能台、电池、温室、仿生 CONN 等）。
- `Rpg/`：装备强化/附魔掷点（三套分离入口：`LootRoll.RollRaiderGear` 普通敌人 / `RollEliteGear(ForPawn)` 精英与 Boss（`ApplyBossRank`/`ApplyEliteGuard`/精英小队注入）/ `RollPlayerReward` 玩家战利品 Band1~5；另有只升不降不覆盖的 `UpgradeGearOnly`（ERP）、只填空槽的 `FillEmptySlotsPlayer` 和只升强化等级的 `UpgradeGearLevelOnly`（迷宫剩余预算）。配置唯一来源 `MMT_LootRollConfig.xml`/`MMT_LootRollConfigDef`；词条池 100% 由模块 `ModuleExtension` 的 `category/lootGrade/weight/conflictGroup/weaponTypeLimit/enemyPolicy/inPlayerGearLoot/hazard` 元数据驱动，C# 无 defName 池数组；随机写入一律 `IEnchantable.TryAddEnchantDirect` 绝不覆盖）。底层护栏：防具护甲只乘本件相对倍率 `(1+4%L)` 不写 pawn 三防（防双层加甲）、冷却合并单钳 `[0.55,1.35]`、伤害词条和钳 `[-0.4,0.6]`、防具减伤全身汇总 25%+守护 15% 总封顶 35%、痛阈词条上限 +8%/移速取单件最大且总倍率钳 `[0.5,1.3]`、雷暴/压制概率上限 15% 且共享 `MMT_EnchantStunCooldown` 180 tick 同目标控制抗性、缴械固定 3% 且 Boss 免疫。敌人掷点受 `lootRollEnabled` 与 `lootRollChanceFactor`（只乘普通敌人附魔率）管，玩家战利品受独立开关 `playerLootRollEnabled` 管；敌人装备 `ValueDiscounted=true` 其强化/附魔增值乘 `enemyGearValueFactor`（默认 0.4），手工强化/附魔/升阶一次后恢复。强化价值 StatPart、品质重铸、护盾系列、模块系统、传送系列。Isekai 精炼/符文与 MMT 强化/附魔已合并（`IsekaiForgeMerge.cs` 桥 `mergeIsekaiForgeEnabled` 开关：关 Isekai `EnableForgeSystem`、旧档 `Game.FinalizeInit` 幂等迁移、Boss 掉对应 EDL 稀有度模块 `CompEnchantModule` S~SSS 唯一来源（`LootRoll.RollModuleDropForBoss` 按 grade 权重抽 def）、`ForgeItemGenerator` 改道 `RollPlayerReward`；模块 `stackLimit=1`，制造与 `MakeThing` 普通生成固定 F，右键强化台「模块升稀」（`ModuleRarityUpJob.cs`，原地改 `rarityIndex` 不经账单）确定性 F→A，S~SSS 仅 Boss 掉落；词条值=`valuePerItem × (scaleWithRarity ? 稀有度倍率×阶级倍率 : 1)`（代价/开关逐条 `ModuleEffect.scaleWithRarity=false`），阶级 I~V 经 `EnchantUpgradeJob.cs` 升阶吃魔力精华+任意模块狗粮，`EnchantConfig`/`MMT_EnchantConfig` 配表；设计 `docs/mmt-rpg-design.md` §1，校验 `loot_roll`、`forge_merge`）。
- `Raid/`：机械体中枢、爆墙炸弹、精英爆破手、精英支援小队（注入门槛：位阶≥A 且财富>50 万）、精英护盾、敌意感应开关、商队订单、训练假人。
- `Defense/`：防御位系统（移植自 Defensive Positions，去 HugsLib）：槽位/编队/热键/gizmo/Harmony 补丁 + 陷阱框架 `MMTTraps.cs`（`Building_MMTTrapEffect` 按 XML 效果条目结算，T4 自动重装填）。
- `Progression/`：历练 XP/等级（无上限，每级 1 点）与统一历练池 `talentPoints`（MO 法术点/IOK 洞察/Isekai 星座节点共用，星座特殊节点与洗点 MO/IOK 回退桥 `IsekaiConstellationBridge.cs`（洗点洗掉节点时回退 MO 调和亲和/节点授予的法师身份与 IOK 觉醒 hediff/所学学派招式，节点费与 IOK 招式洞察返还进统一池）、等级/位阶/经验镜像桥 `IsekaiLevelBridge.cs`（O(1) 直写 `ic.currentLevel` 跟随 MMT 无上限等级，不走 `ResetToNewborn`/`DevAddLevel` 防洗六维星座与跳级循环）、Isekai 属性安全上限桥 `IsekaiStatCapBridge.cs`（敌我 NPC 同规：六维 `MaxStatCap` 下发+周期向下钳制，`FinalizeValue`+`GetValue(StatRequest,bool)` 双挂 `-1000` 优先级（兼容其它 Mod 的 StatPart 与 GetValue/FinalizeValue Postfix）移速/全局工作/挖矿/近战伤害倍率（全员含迷宫压缩，压缩近战额外加成走 TakeDamage 直乘不占 Stat）/自然护甲利钝合并上限（只限人物自然护甲层不动防具单件）/承伤系数 `IncomingDamageFactor` 合并下限（默认 0.2，最多减伤 80%）/人物身价硬顶（1.7 的 StatPart 在 FinalizeValue 内执行），人形 `HealthScale` 与非迷宫压缩部位生命帽、远程射程帽、机械体/生物线性倍率帽，近战 Isekai `TakeDamage` 位阶二次乘算预除抵消（消除非人形近战平方放大），迷宫压缩怪压缩生命豁免；位阶特质 MarketValue 因子由 `1.7/Patches/MMT_Patch_IsekaiStatCaps.xml` 压为 1.0，校验 `isekai_stat_caps`）、属性点与历练点绑定桥 `IsekaiStatPointBridge.cs`：历练点净增 1:1 发 Isekai 属性点、原生 DevAddLevel 六维点关闭，洗点退款抑制防重发不扣已有属性，重生宝珠洗六维退回点转历练池）、五源 XP 钩子、EDL 难度档案（位阶 F~SSS 驱动威胁/Boss/掷点，500 级锚定 SSS）、袭击威胁缩放、MO 魔法面板（亲和槽调谐、魔核突破、法阵仪式）。
- `Quests/`：公会狩猎委托、据点/副本 Debug 工具、深空扫描仪、任务链、副本生成、Boss 池/词缀/技能池/护盾/单核心门控（`BossKernel.cs`）、Boss 血条 HUD、世界 Boss、钢铁环垒弹体。
- `SummonBoss/`：召唤兽 Boss 全自建克隆体系（只借原作贴图与技能演出，race/PawnKind 全为 MMT 生成物副本）：Summon 系 11 只（`SummonBossAI.cs`）+ MO 系 58 只（`MOSummonBossAI.cs`，技能=MO 原版法术 SpellRun 同路径施放）+ 登场演出 `BossEntrance.cs`。注意：敌对 Boss 禁止走原作 SummonUtility.Spawn/Bind，必须 PawnGenerator 生成+敌对阵营；MO Boss 不上 MO_Summoned hediff。
- `Patches/`：杂项补丁（火元素爆燃、ImmobilePawn 位移锁死、GCF 血条屏蔽、ERP/MO 软兼容反射桥——MO 已转硬依赖但桥保留；IOK 武术桥三件套 MartialBridge/MartialPointsBridge/MartialStageGate；袭击信末尾追加实刷/ERP 压缩预算点数行 `RaidPointsLetterBridge.cs`（反射读 ERP `ThreatGenerationScope.Current.IncidentBatch` 保持软依赖，开关 `raidPointsInLetterEnabled`，校验 `raid_points_letter`）；Magic Storage 魔法存储软兼容桥 `MagicStorageWorkbenchBridge.cs` 配合 `1.7/Patches/MMT_Patch_MagicStorageWorkbench.xml` 的 `MayRequire="mjcg.magicstorage"` 节点补丁，使 MMT 配方工作台可直接接存储管道并从所连网络自动取料/回收产物，也使 MMT 自动化设备（`CompAutoProcessor` 机组、`autoDrill=true` 采石机、自动农场、畜牧机器）挂 `CompStorageNode` 经 `StorageFuelSupply.Deliver` 从本网络补燃料仓并把交互格周边本机产物回收进网（料口/货架格跳过）；另由 `[StaticConstructorOnStartup]`（`MagicStorageExternalBenchNodeInjector`，勿挂 `LoadAllPlayData` Postfix——Mod 构造函数在该方法内部执行，首次运行不会触发）在非 MMT `Building_WorkTable`（`IBillGiver`，排除自治台/床/培育舱与 MS 自身）的 `def.comps` 运行时注入节点，接管子后只从本网络选料（限 `Building_StorageUnit`）并回收 Bill 产物，未接管子回退原生 `MS_ProductionOutputPort` 供料；统一总开关为设置 `magicStorageBridgeEnabled`（同时门控 MMT 工作台/自动化设备与外部工作台的桥接供料、补燃料、产物回收与派系同步，关闭即回退 MS 原生行为）；软依赖不进 modDependencies，校验 `magic_storage_workbench`）。
- `SkillFX/`：技能特效框架（演示数据源 `1.7/Defs/Misc/MMT_SkillDemoSet.xml`）：瞄准/读条/射击/射线/天降/地火/光环/Buff/位移/召唤/延时陨石/击退/连锁闪电/喷吐/治疗/石墙/地面区域/陷阱/新星/驱散/余烬/屏幕空间升起/侧视平铺 sideFlat/坡道 sideRamp/旋风斩/扫掠光束 + 共用工具 `AbilityUtil.cs`。
- `Collectibles/`：超凡收藏体系（不可制造、不可交易，全渠道统一要求殖民地 EDL 位阶 ≥ S 索引 6 才开始掉落/解读线索，单品 `minRank` 6/7 过滤）：20 超凡基因（真 Biotech `GeneDef` + 基因液物品，`MayRequire="Ludeon.RimWorld.Biotech"` 软依赖只进 `loadAfter`，`selectionWeight=0`；基因自带「提取超凡基因液」无损回收并满充能重植，基因液用 `CompTargetable_SinglePawn` + 自定义 `CompTargetEffect` 直植 `AddGene(def,true)` 成功才销毁）+ 20 超凡植入物（继承 `MMT_BodyPartBase` 无 `recipeMaker`，`Hediff_ArchiteImplant : Hediff_Implant`，原版 `SurgeryInstallImplantBase`/`SurgeryRemoveImplantBase` 手术安装与取出归还）+ 20 圣物（普通池 12 / 远古池 8，`CompArchiteCharges` + 背包 `Pawn.GetGizmos` 注入主动按钮，不占用 `UseItem` 寻路 Job）+ 2 圣物线索（开启专属寻宝任务，非最终阶段清剿守卫推进下一处并保留旧据点，最终清剿守卫+持有圣物结算，低于 S/池空/生成失败均不扣线索）。效果三层承载：纯 XML 被动（StatDef 白名单）、无 Psyfocus/Entropy/Hemogen 消耗的冷却型 `AbilityDef`（统一继承 `MMT_ArchiteAbilityBase` 不继承 `PsycastBase`）、共享充能池 + `ArchiteEffectRunner`（25 原语，`Combo`/`RandomPool` 嵌套，成功才扣次数；自动回充/能量结晶材料充能/耗尽即毁三种模式）。免死走 `Pawn.Kill` Prefix `Priority.First`（先于生命备份核心），反伤带 `inReflect` 线程锁；圣所 SitePart `MMT_SitePart_RelicSanctum` 不挂 `MMT_ExplorationSite` 标签避免进随机扫描池；掉落池绝不掉圣物与远古线索防滚雪球。开关与倍率在 `MMTSettings`「超凡收藏与圣物」分组。贴图 `1.7/Textures/Things/Item/MMT/Collectibles/` 已为 128×128 RGBA 低分辨率终稿（final 目录版本原尺寸导入未缩放，左下角生成水印已清除）。设计 `docs/mmt-collectibles-design.md`，生成器 `tools/build_mmt_collectibles.py`，校验 `collectibles`。

## 代码与命名约定

- defName 一律 `MMT_` 前缀；Def 文件名 `MMT_<类别>_<链名>.xml`；label/description 中文写死。
- 贴图：多状态物品 `名称_a/_b/_c.png` 放同名子目录；建筑带朝向 `_east/_north/_south`，遮罩加 `m`（如 `_eastm.png`）。细则见 `.claude/skills/rw-texture-design/SKILL.md`。
- 贴图工作流：先 Pillow 占位图让 Def/校验通过，同批写 `docs/mmt-<主题>-texture-prompts.md` AI 提示词；终稿覆盖同名占位图并在提示词文档标注已出图。
- MMT↔HSK defName 映射在 `tools/data/mmt_hsk_alias.json`，新增对应物时同步更新。
- SkillFX 视觉参数（尺寸/旋转/缩放/速度/颜色）一律从 Def XML 读取，C# 只留兜底默认值，禁止硬编码；新技能落地前先在 XML 条目注释写"效果设计卡"，用户没说明时主动询问并提供参考。
- 1.7/Waylith 渲染硬约束：**竖直 quad 完全不渲染**（主相机为正交俯视），只有水平 quad 可用。侧视序列帧三条已验证路线：①屏幕空间（`SkillRiseFX.cs`，UI 层、不吃光照）②整帧平躺水平 quad（`SkillSideFlat.cs`）③坡道堆叠（`SkillSideRamp.cs`）。已证伪：水平切片堆叠"真实高度"路线仍塌扁；Harmony 无法恢复竖直渲染。特效也可做成俯视径向构图整帧平铺地面（提示词 `docs/mmt-skillfx-texture-prompts.md` 第十四节）。
- 提交信息用中文 conventional commits（如 `feat: 添加零件链研究与配方`）。整体代码审查只在用户主动要求时执行。

## 安全与注意事项

- `Hardcore-SK/`、RoM、Isekai、GCF 参考均为只读，不要改动。
- `docs/` 多数文档为生成物，手改会被覆盖；要改就改源 Def 或生成脚本。
- 不要读取/提交凭据密钥类文件；仓库无依赖安装步骤（脚本只用标准库）。
- Windows 环境：shell 为 Git Bash，路径用正斜杠；Python 中文乱码时加 `PYTHONIOENCODING=utf-8`。
