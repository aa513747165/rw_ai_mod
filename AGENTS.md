# AGENTS.md

面向 AI 编码代理的仓库指南：结构、构建方式与开发约定。

## 项目概述

`myModeTest`（MMT）是 RimWorld 1.7 的独立资源生产 Mod，参考 Hardcore SK（HSK）的生产链，**不依赖 HSK 程序集/Def**。内容为多条资源加工链（玻璃、混凝土、木材、金属、石化、电子、电力、陶瓷、农业、矿粉、合金、零件、煤、硫、贵金属、医药、武器、核能、仿生等），每链 = 资源 ThingDef → 配方 RecipeDef → 建筑 ThingDef（手工+电动，部分自动版）→ 研究 ResearchProjectDef。绝大部分为纯 XML Def；C# 仅承担运行时逻辑（Harmony 补丁、自定义 Comp 等）。

## 关键路径与环境

- 游戏目录：`D:\RimWorld v1.7.4979`（1.7，DLC 全，可用 DLC 依赖）；也可用环境变量 `RIMWORLD_PATH` 或 `-p:RimWorldPath=` 覆盖。
- 开发目录：`D:\project\rw`（仓库根）。
- 只读参考（**不要改动**）：`Hardcore-SK/`（HSK 克隆，分支 `1.7-super-unstable`，资源已获授权；`1.6` 子目录为中文翻译参考）；RoM（`D:\steamcmd\steamapps\workshop\content\294100\3823345404`，贴图/音效资源已授权保留使用，原职业系统复刻已整体移除）；Isekai（`...\294100\3657580708`，天赋树参照+UI 贴图，已授权，不复制代码 `...\294100\3729464643`为中文翻译）。Mana Odyssey（MO，`D:\SteamLibrary\steamapps\workshop\content\294100\3846855664`，已获授权）：2026-12-11 起转为**硬依赖**（About.xml modDependency `JellyCreative.AManaOdyssey` + csproj 编译期引用 `Assemblies/AManaOdyssey.dll`，可用环境变量 `MANAODYSSEY_MOD_PATH` 覆盖路径）。魔法面板侧保留原反射桥（`Patches/ManaOdysseyBridge.cs`，设计 `docs/mmt-mo-magic-panel-design.md`）；Boss 内容经 XPath 追加补丁接线（只插 MMT 自有节点/comp、不改 MO 现有节点）。MO 官方中文翻译 mod：`D:\steamcmd\steamapps\workshop\content\294100\3848404785`（DefInjected 法术/被动名+Keyed 路径/阶位/亲和名，法术目录导出等需中文时引用）。
- 只读参考（**不要改动**）：`GiantCreatureFramework/`（GCF 巨兽框架克隆，MIT，GitHub sanguodxj-byte/GiantCreatureFramework；多部件骨骼/断肢/多阶段 BOSS 框架，BOSS 制作指南见 `docs/mmt-gcf-boss-guide.md`，范例模板为内置 `GCF_MechScorpion` 全套 Def）。
- 生成 AI 贴图前，先让 AI 详述贴图元素再生成，尽量立体符合风格。
- 技能特效尽量不要压缩贴图，保持贴图宽高

## 目录结构

- `About/About.xml`：元数据，仅支持 1.7，声明 Harmony 运行时依赖（`brrainz.harmony`，loadAfter）。
- `LoadFolders.xml`：挂 `1.7/`；另以 `IfModActive="sanguo.giantcreatureframework"` 条件挂载 `GCFBoss/`。
- `1.7/Defs/`：全部 XML Def，按 RimWorld 惯例分目录。
- `GCFBoss/`：GCF（Giant Creature Framework，只读参考克隆在 `GiantCreatureFramework/`，packageId `sanguo.giantcreatureframework`，游戏内需玩家另装）软依赖内容包，GCF 缺席时整个文件夹不加载、MMT 零红字；当前内容为两个三阶段巨兽 Boss：「熔核巨像」（`MMT_GiantFireColossus`：6 节点骨架 + `CompProperties_GiantPhaseTransform` 三阶段变形，校验套件 `tools/validate/giantfireboss.py`，制作指南 `docs/mmt-gcf-boss-guide.md`）与「钢铁环垒」（`MMT_GiantFortress`：三层机械要塞，固定站桩（`DefModExtension_MMTImmobile` 位移锁死+击退免疫，`Patches/ImmobilePawn.cs`）、无走/转动画，P1 外环双机枪+长 CD 导弹 → P2 四井同相位导弹齐射 → P3 六门激光 360° 分扇区+主光束+真护盾 Comp（`Quests/BossShield.cs`，反射读 GCF 当前 rigDef 门禁仅 P3 生效），三 rig 根节点统一 `nodeId=hull` 共享变形/死亡动画，校验套件 `tools/validate/giantfortress.py`，设计文档 `docs/mmt-giant-fortress-design.md`、贴图提示词 `docs/mmt-fortress-boss-texture-prompts.md`）。
- `1.7/Patches/`：XPath PatchDef（改原版矿脉/配方/研究/武器等）。
- `1.7/Textures/`、`1.7/Sounds/`：已授权贴图与音效。
- `1.7/Languages/ChineseSimplified/Keyed/`：少量 Keyed 翻译；label/description 大多中文写死在 Def 里。
- `1.7/Assemblies/`：C# 输出目录（dll/pdb 已 gitignore）。
- `Source/MyModeTest/`：C# 工程，源文件按功能分文件夹（`Core/`、`Production/`、`Rpg/`、`Raid/`、`Progression/`、`Quests/`、`SummonBoss/`、`SkillFX/`、`Patches/`，命名空间统一为 `MyModeTest`）；`tools/`：构建与文档脚本；`docs/`：链路文档（多为**生成物**，改 Def 后需重跑脚本）；`docs/temp/`：临时产物，勿在正式文档引用。
- `.superpowers/`：历史任务工作区；`data/`、`后继更新一.txt`：待办记录。

## 构建与测试命令

```bash
dotnet build Source/MyModeTest/MyModeTest.csproj          # 编译 C#（需 .NET 10 SDK）

PYTHONIOENCODING=utf-8 python tools/validate_mod.py all   # 旧链全量校验（主要"测试"手段）
python tools/validate_mod.py <套件>                       # 旧链单套件（名单见文件底部 SUITES）
python tools/validate_new.py all                          # 新链全量（tools/validate/ 包自动发现）
python tools/validate_new.py <链名>                       # 新链单套件
```

文档重生成（改 Def 后按需重跑，产物见各脚本注释）：`build_mmt_chains_compare.js`、`build_resource_chains.js`、`build_research_mindmap.py`、`build_mmt_weapon_chains.py`、`build_mmt_buildings_doc.py`、`build_mmt_weapons_doc.py`、`build_mmt_items_doc.py`（后三者共用 `tools/docgen_common.py`）、`build_mo_spells_doc.py`（MO 法术目录导出 `docs/mo-spells-catalog.md`，数据源+中文翻译取上述两个 workshop 目录，`--check` 幂等校验）。

生成器脚本（产出的 XML/md 均为**生成物**，要改就改映射表/脚本重跑）：
- `build_mmt_weapons_from_hsk.py`：HSK/CE → MMT 武器 Def；人工覆盖在 `tools/data/mmt_weapon_mapping.json`；`--write`/`--check`。
- `build_mmt_bionics_from_hsk.py`：HSK → 仿生链全套 Def+贴图。
- `build_mmt_talent_trees.py`：天赋树（通用历练树=散状星座布局：17 条亲和主题支路自 G_Start 放射，每支路 ≥6 个主题中间节点后接 MO 亲和觉醒叶子）；人工维护点 `tools/data/mmt_talent_tree_mapping.json`；`--check` 幂等校验。（MO 镜像 `MMT_MagicTree_General.xml` 与 moSpells 已于 2026-12-02 随历练亲和树整体移除。）
- `apply_research_layout.py`：一次性研究坐标重排工具。
- `build_mmt_mo_boss_kinds.py`：MO 召唤生物 → MMT_MOBoss 副本 Def（贴图放大一倍+魔物派系标记）；`--check` 幂等校验（moboss 校验套件内嵌调用）。

## 测试策略

无单元测试框架；`tools/validate_mod.py`（旧链专用，**已冻结**）逐字段校验 XML/贴图/数值。**新链校验一律写入 `tools/validate/<链名>.py`**（每链一个小文件），用 `from validate_mod import fail, require_files, parse_xml, ...` 复用 helper，末尾注册 `SUITES = {"<链名>": validate_<链名>}`，由 `validate_new.py` 聚合；仅当涉及旧链交叉校验才可在旧文件追加。

## C# 工程

单工程 `Source/MyModeTest/MyModeTest.csproj`（net10.0，Nullable/ImplicitUsings disable），输出直落 `1.7/Assemblies/`。经 `RimWorldPath` 引用游戏 `Assembly-CSharp.dll`、`UnityStubs.dll`、`Waylith.dll`（均不复制）。Harmony 用 NuGet `Lib.Harmony 2.3.6`（仅编译期）。**C# 注释与日志用中文。**

源文件一览（按功能分文件夹，命名空间统一 `MyModeTest`；详细设计见对应 docs/ 文档）：

- `Core/`（基础）：`MyModeTestMod.cs`（入口+PatchAll）、`MMTSettings.cs`+`SettingsPatches.cs`（Mod 设置）、`StateBackup.cs`、`EquipmentInterfaces.cs`、`EnhanceCommon.cs`。
- `Production/`（生产建筑/Comp）：`AutoProcessor.cs`（自动处理机）、`AutoFarm.cs`（5x5 自动种植机）、`OreSiftPool.cs`（筛矿随机池）、`ChunkDrill.cs`（手动采石机）、`BionicsComps.cs`（仿生 CONN 效果）、`Rechargeable.cs`+`ChargingStation.cs`（可充能 Comp+充能台）、`BuildingBattery.cs`、`GreenhouseRoof.cs`、`LivestockMachine.cs`、`OrganVat.cs`、`Medical.cs`、`MedicalTurret.cs`、`SieveMesh.cs`、`SlotInstall.cs`、`Wonder.cs`、`EnergyConvergence.cs`。
- `Rpg/`（装备强化/护盾/传送）：`LootRoll.cs`（装备强化/附魔掷点·EDL 位阶制：唯一入口 RollForTier(gear, tierIndex, upgradeOnly)，掷点参数全走位阶表 lootEnhanceChance/lootMaxLevel/lootEnchantChance——强化概率 F 0.1→SSS 0.5、上限 F~B=3/A=6/S=9/SS=9/SSS=12、附魔位阶≥A 才出现；袭击者按 TierOf 位阶、副本奖励按战利品档 ×2+1 映射、ERP 桥 upgradeOnly 只升不降）、`LootValueStat.cs`（StatPart_MMTEnhanceValue：强化/附魔计入 MarketValue，经 `Patches/MMT_Patch_MarketValue.xml` 挂 parts 末尾，每级强化 +lootValuePerLevel、每条附魔 += 模块基础价值×品质乘数×lootValueEnchantFactor，敌我同口径）、`Reforge.cs`（装备品质重铸）、`WeaponEnhance.cs`、`ApparelEnhance.cs`、`ShieldEnhance.cs`、`ShieldPack.cs`（充能护盾腰带）、`ShieldBeltPsychic.cs`、`ShieldTalisman.cs`、`ShieldDeployer.cs`、`ModuleSystem.cs`、`TeleportPad.cs`/`TeleportShuttle.cs`/`TeleportCaravanReturn.cs`/`TeleportTempSite.cs`。
- `Raid/`（袭击/机械体）：`MechControlHub.cs`、`BreachCharge.cs`（袭击者爆墙炸弹）、`EliteBreacher.cs`（精英爆破手，2026-12-10 起注入门槛=位阶≥A 且财富>50 万，走 `EliteSupportUtil.InjectionGateOpen`）、`EliteSupport.cs`（精英支援小队注入器：医疗/盾牌/自爆/增益四类，同门槛+每类封顶2合计≤5，设计 `docs/mmt-elite-support-design.md`）、`EliteSupportAI.cs`（`JobGiver_MMTEliteAbility` 通用施法节点，经 `Patches/MMT_Patch_EliteSupportThinkTree.xml` Prepend 进原版 Humanlike 树，模式/阈值全 XML）、`EliteShield.cs`（`HediffComp_MMTShield` 精英护盾吸收/破碎/回充 + PreApplyDamage 吸收补丁 + `HediffComp_Kamikaze` 死亡半伤补爆）、`EliteSupportFX.cs`（力场墙 comp、`Thing_MMTDetonationTimer` 计时引爆【伤建筑免同派系】、`HediffComp_WarcryAura` 战旗光环）、`EnemyDetectorSwitch.cs`（敌意感应开关：WVC Wait-enemy 式判敌——120 tick 哈希分帧轮询原版攻击目标缓存 attackTargetsCache 的 TargetsHostileToFaction+ThreatDisabled，有活动敌对目标自动通电；校验 `tools/validate/enemydetector.py`）、`TradeOrder.cs`（商队订单）、`TrainingDummy.cs`、`PawnWeaponBudgetPatch.cs`；校验 `tools/validate/elitesupport.py`，贴图提示词 `docs/mmt-elite-support-texture-prompts.md`。
- `Defense/`（防御位，移植自 Defensive Positions（已授权只读参考 `D:\steamcmd\steamapps\workshop\content\294100\3847611223`，去 HugsLib 仅依赖本体+Harmony））：`DefPosManager.cs`（静态枢纽：存档访问/修饰键/延迟动作 + `GameComponent_MMTDefense` 每帧驱动）、`DefPosWorldData.cs`（`WorldComponent_MMTDefense` 存档：高级模式/最后槽位/每小人 handler/编队）、`DefPosPositions.cs`（每图 4 槽位存档基类 + 引力舰甲板槽位 Lift/Land 迁移）、`DefPosHandler.cs`（gizmo 交互：保存/清除/归位/T 键槽位选择/悬停 Mote）、`DefPosGizmo.cs`（基础按钮+高级四格面板，多选合并）、`DefPosJobDriver.cs`（归位作业：征召走位，落点旁炮塔自动接管）、`DefPosSquad.cs`（编队 1-9：Ctrl 编队、数字键选中+兴趣点循环跳转）、`DefPosHotkeys.cs`（全选/全员归位/全体解散 + 播报聚合）、`DefPosPatches.cs`（Harmony：GetGizmos 注入、引力舰起降、`Game.DeinitAndRemoveMap` 清理、一次性解除原版 T 键绑定）、`DefPosResources.cs`（DefOf+贴图 UV）；Def：`JobDefs/MMT_DefPosJobs.xml`、`KeyBindingDefs/MMT_DefPosKeyBindings.xml`、`ThingDefs_Misc/MMT_DefPosMote.xml`、Keyed `MMT_DefPos.xml`、贴图 `Textures/UI/MMT_DefPos*.png`（授权复制）；校验 `tools/validate/defpos.py`。
- `Progression/`（历练/天赋）：`PawnProgress.cs`（XP/等级(1-200，曲线 100+8×n^1.25)/历练池 Comp + 历练天赋 gizmo，觉醒后不再路由/隐藏）、`TalentXPPatches.cs`（五源 XP 钩子：冥想/击杀/任务/施法/历练书，难度设计 §6.2）、`ProgressionProfile.cs`（EDL 难度档案：等级+财富 7:3 加权位阶 F~SSS、10 天移动平均、位阶表 `MMT_ProgressionTiers.xml` 驱动威胁/Boss 预算/委托奖励/敌人装备掷点（lootEnhanceChance/lootMaxLevel/lootEnchantChance），设计 `docs/mmt-progression-difficulty-design.md`）、`RaidThreatScaling.cs`（原版袭击统一缩放：postfix `StorytellerUtility.DefaultThreatPointsNow`（威胁点唯一汇聚口，一切可缩放事件/世界据点全经此）× 位阶 threatFactor（线性 0.5→2.0），开关 raidEdlScalingEnabled；副本基底 BaseThreatPoints 即该入口，位阶缩放随 postfix 自动继承）、`TalentTreeDef.cs`（天赋树数据+亲和觉醒节点逻辑）、`TalentTreeWindow.cs`（TalentTreePanel 组件+窗口薄壳）、`MagicPanelWindow.cs`（历练天赋树窗口）、`ManaSlotTune.cs`（亲和槽调谐 comp，职业凭证复用）、`ManaBreakthrough.cs`（魔核突破 comp，同凭证复用：经验满槽后消耗凭证升阶）、`ManaRitualCircle.cs`（魔法阵仪式：凭证两种用途改在 MMT_ManaCircle 法阵举行仪式——小人自动走至阵心，法阵双环旋转+呼吸发光，小人走原版飞行逻辑悬浮（「仪式升腾」hediff 给 MaxFlightTime stat → pawn.flight.StartFlying/ForceLand，起飞/降落曲线与飞行阴影全走 Pawn_FlightTracker 原生状态机）+粒子，时长结束才结算扣凭证；阶带构件要求走 PlaceWorker_RitualSocket 固定槽位，机制仿 EnergyConvergence 点火充能装置）。ROM 职业体系（PawnClass/ClassAbilityEffects/SummonTurret 与其全部生成物）已于 2026-11-30 整体移除，只保留 RoM 贴图/音效资源，见 `docs/mmt-mo-magic-panel-design.md`。
- `Quests/`（任务/据点）：`GuildQuest.cs`（公会狩猎委托，段位按 EDL 位阶表查表发奖，跨段触发晋升委托）、`DungeonDebugActions.cs`（据点/副本一键生成 Debug 工具：Dev 模式调试菜单「MMT 据点」——据点池与扫描仪同源逐个可选（I~V 档）+全池随机+世界 Boss 跳过门控，另附移除全部 MMT 据点清理动作）、`Exploration.cs`（深空扫描仪+据点，五档段位门控）、`RpgQuestChain.cs`（远古军械库任务链）、`Dungeon.cs`（副本程序化生成，威胁走 EDL 公式+队伍快照防刷）、`BossPool.cs`（Boss 池）、`MonsterFaction.cs`（魔物派系标记+解析）、`BossSummoner.cs`（Dev Boss 召唤器+操控放技能）、`DungeonBlueprint.cs`（玩家副本蓝图）、`EliteAffix.cs`（精英词缀：10 条词缀五型 effectKind + Boss 分级缩放 Hediff，难度设计 §5.2）、`BossShield.cs`（Boss 能量护盾 Comp：护盾值吸收伤害/破碎瘫痪/延迟回充，反射读 GCF 当前 rigDef 做阶段门禁，钢铁环垒 P3 用；PreApplyDamage 前置吸收补丁与装备吸收补丁并存）、`FortressProjectiles.cs`（钢铁环垒自定义弹体：`Projectile_FortressMissile` 导弹出井先垂直上升段再高空巡航爆炸、`Projectile_FortressLaser` 激光绘制为发射口→弹头连续光束，视觉参数全走 DefModExtension XML）、`BossHud.cs`（屏幕顶部 Boss 血条 HUD，最多 5 条；视觉移植自 GCF GiantBossHealthBarHUD 的纯代码绘制方案：装甲框体+刻度凹槽+标题牌匾、滞后血条、进/退场动画、可展开部位树抽屉（原版解剖树通用化，断肢置灰）、点击选中跳镜头；MMT 段位徽章/词缀图标/阶段徽记贴图 `Textures/UI/BossHud/` 懒加载，缺图回退）、`WorldBoss.cs`（世界 Boss 事件：SSS 解锁、P1/P2/P3 阶段化、年度兜底）。
- `SummonBoss/`（召唤兽 Boss，2026-12-11 起改为**硬依赖原作** RimWorld: Summons（packageId patrickschwarzer.summons，已获授权；生物/技能演出/JobDriver 全由原作 DLL 执行，MMT 不再自研移植，自研六件套 XML 与演出 C# 已全部下线））：`SummonBossAI.cs`（敌对 Boss AI 决策层 CompSummonBossAI：CompTickInterval 周期读原作 CompSummoned 的 basicReadyTick/specialReadyTick/natureReadyTick 冷却字段（只读，写回由原作 JobDriver 负责），按内建技能表经 TryTakeOrderedJob/原作静态方法放技能——与原作 gizmo 同路径；终章无 bond 充能，用 finaleDelayTicks+finaleCooldownTicks 自定节奏；MercenaryPrice/SkyFlight/MasterHand 跳过（bond NRE/纯手动/仅对殖民者），Sisters 终章 PolarNight 由 AI 自找姐妹派双 job；技能表同时服务 Dev 操控——`DevSkillList()`+`DevCast/DevCastInteractive()` 无视 AI 节奏直放（Debug 菜单「操控放技能」与 DevMode 选中敌对 Boss 的技能 gizmo 共用，敌对 Boss 不显示技能属原作阵营门禁设计））、`BossEntrance.cs`（登场演出 comp：音效+震屏+尘爆，读档不重播）。接线：`1.7/Patches/MMT_Patch_SummonsBoss.xml` 给原作 11 个 PawnKindDef 挂魔物派系标记（DefModExtension_MMTMonsterFaction → MMT_Monster 派系；副本内挂守巢 lord LordJob_SitePawns 驻守索敌、不主动进攻，仅 Dev 召唤器/袭击场景走 LordJob_AssaultColony 主动进攻）、给 race 挂上述两个 comp；Dev Boss 召唤器白名单（`ThingDefs_Buildings/MMT_Buildings_Dungeon.xml`）用原作 defName（Summons_Varkhan 等）。校验 `tools/validate/summonbosses.py`（依赖声明/补丁覆盖/白名单/技能表与原作 defName 对齐）。注意：敌对 Boss 禁止走 SummonUtility.Spawn/Bind（强制玩家阵营+bond），必须 PawnGenerator 生成+敌对阵营；Faction==null 时原作 IsFoe 全 false 不索敌。MO 召唤生物 Boss（2026-12-11 起硬依赖 Mana Odyssey，与 MO 完全隔离）：`MOSummonBossAI.cs`（敌对 Boss AI 决策层 CompMOSummonBossAI：CompTickInterval 按技能表轮转，**技能=MO 原版法术**直接 new SpellRun（caster=source=Boss 自己）调 Throw()/CastFromSource()——与 MO 召唤物施法同路径，演出/数值由 AManaOdyssey.dll 保证；技能表两条目类型 spell（MO SpellDef）/ability（MMT SkillFX 新增技能，走原版 Ability job）同构混排，追加/修改只改补丁 XML；隔离门禁=仅 MMT_Monster 派系时工作，MO 玩家侧召唤物同 race 但 comp 全程静默；技能表同时服务 Dev 操控——`DevSkillList()`+`DevCast/DevCastInteractive()` 无视 AI 节奏/冷却直放（施放成功写回冷却防 AI 重复放，Debug 菜单「操控放技能」与 DevMode 选中敌对 Boss 的技能 gizmo 共用，DevBossControl 入口含 CompMOSummonBossAI 分支））。Boss 本体=MMT 自建的 58 只 `MMT_MOBoss_*` PawnKindDef 副本（**生成物** `1.7/Defs/PawnKindDefs/MMT_PawnKinds_MOBoss.xml`，`tools/build_mmt_mo_boss_kinds.py` 自 MO Summons_Creatures.xml+MO 官方中文翻译产出：drawSize/阴影放大一倍+魔物派系标记+中文名写死，MO 原版 PawnKindDef 零改动——MO 召唤物保持原尺寸）。接线：`1.7/Patches/MMT_Patch_MOSummonBoss.xml`（① MO_Summon think tree 补 LordDuty 子树——MO 树缺 lord 职责分支，敌对个体会闲置，对 MO 召唤物 no-op；② 7 只顶阶 combatPower900（Leviathan/Greatstag/AtlasTortoise/Qilin/WinterWolf/UmbralBehemoth/BrassColossus）race 挂 Boss AI+登场演出 comp（`onlyMonsterFaction=true` 门禁防 MO 召唤物误触发）），白名单=58 只 MMT_MOBoss_*（`MMT_Buildings_Dungeon.xml`），校验 `tools/validate/moboss.py`（含生成器幂等校验）。注意：敌对 MO Boss 不上 MO_Summoned hediff（不上召唤师绑定），生成即"元素体"死亡消散。
- `Patches/`（杂项补丁）：`FireElemental.cs`（火元素死亡爆燃）、`ImmobilePawn.cs`（`DefModExtension_MMTImmobile` 标记=pawn 真正不动：TicksPerMove 双 getter 补丁顶到 1e6 tick/格锁死寻路位移，SkillKnockback 击退免疫走 `MMTImmobileUtil.IsImmobile`；钢铁环垒用）、`Storm.cs`、`LilyMeme.cs`、`FreeWillMemePatch.cs`、`IngestionOutcomeDoer_RemoveAddictions.cs`、`ResearchScrollPatch.cs`、`ManaOdysseyCompat.cs`（MO 法术可打沙袋假人）、`GcfBossBarSuppression.cs`（GCF 自带顶部 Boss 血条屏蔽：反射补丁 GiantBossHealthBarHUD.ShouldDisplayBossHealthBar 恒 false，GCF 缺席静默，游戏内只显示 MMT BossHud）。Elite Raid Plus 软兼容接入（反射挂点，ERP 缺席静默跳过，开关 eliteRaidPlusBoostEnabled）：`EliteRaidPlusCompat.cs`（postfix ERP `EliteEnhancementService.Apply`——压缩增强成功的敌对 pawn 按 EDL 位阶 + ERP 精英等级/2 抬档（钳 0~SSS），对武器/防具走 `LootRoll.RollForTier(upgradeOnly: true)` 只升不降补掷强化等级+附魔，让 ERP 的溢出转化同时覆盖 MMT 装备数值向增强）。Mana Odyssey 软兼容接入（全部反射+手动挂点，设计文档 `docs/mmt-mo-magic-panel-design.md`；2026-12-11 起 MO 已转硬依赖，缺席分支不再触发，但反射桥实现保留）：`ManaOdysseyBridge.cs`（反射桥总入口+升阶门禁 API）、`ManaColonistRng.cs`（殖民者出生 RNG 屏蔽+MO Mana 页签路由）、`ManaStageGate.cs`（升阶门禁：殖民者魔核经验钳顶，升阶仅凭证突破）、`ManaPointsBridge.cs`（历练池统一：MO 法术点获取清零=仅历练等级给点/显示走池/扣除物化+施法经验订阅）、`ManaBridgeDebug.cs`（MO Debug 工具：觉醒全亲和/发槽/经验充满）。（历练亲和树 MMTGeneral 镜像与 ManaTreeInject/ManaTreeSync 已于 2026-12-02 移除：历练标签觉醒后不再隐藏、恒开 MMT 历练天赋树，MO 图鉴经觉醒后放行的 MO Mana 页签进入。）
- `SkillFX/`（技能特效框架，演示数据源 `1.7/Defs/Misc/MMT_SkillDemoSet.xml`，待补规划见 `docs/mmt-skillfx-backlog.md`）：`AbilityTargeting.cs`（第一步，范围瞄准+演示注入+圈内每 tick 缓存扫描）、`CastBar.cs`（第二步，读条）、`SkillShooting.cs`（单发/浮游齐射）、`SkillBeam.cs`（持续射线+引导）、`SkillStrike.cs`（天降打击）、`SkillGroundFire.cs`（地面火焰）、`SkillAura.cs`（跟随光环）、`SkillBuffFX.cs`（增益/减益图标特效）、`SkillDisplace.cs`（折跃/传送/冲锋/跳跃）、`SkillSummon.cs`（雷球/追踪弹/生物（含非 Animal 种族，支持 count 多只）/炮塔召唤）、`SkillDelayedStrike.cs`（延时陨石，支持坡道光柱皮肤 `pillarRamp*`（演示「测试·圣光审判」）与撞击帧序列皮肤 `impactSideFlat`/`impactBurst*`（落地平铺 sideFlat 爆发序列帧、隐去坠落物，演示「测试·圣光审判II」，素材 3584×256 十四帧图集 MMT_HolyJudgment2_Burst））、`SkillKnockback.cs`（近战击退）、`SkillChainLightning.cs`（连锁闪电）、`SkillBreath.cs`（锥形喷吐）、`SkillHeal.cs`（范围回血）、`SkillWall.cs`（石墙术）、`SkillGroundZone.cs`（持续地面区域，含冰冻定身硬控）、`SkillTrap.cs`（触发式爆炸陷阱）、`SkillNova.cs`（新星环 360° 扩散冲击波，敌伤友疗双效）、`SkillDispel.cs`（驱散/净化，仅移除带时限的状态，友方减益/敌方增益）、`SkillEmberBurst.cs`（余烬爆发，暗红爆裂+火星四溅即时伤害+溅落短余烬，复用地面火焰 SpawnFlame 的余烬形态）、`SkillRiseFX.cs`（屏幕空间升起序列帧：侧视素材走 Mote.DrawGUIOverlay UI 层贴图，绕开竖直 quad 不渲染；画在世界物体之上、不吃光照，迷雾手动判）、`SkillSideFlat.cs`（第二十六步：侧视序列帧整帧平铺水平 quad，旋转锁 0°、贴图上边朝北=屏幕上；吃光照、遮挡按 AltitudeLayer，朝向锁死屏幕北——已游戏内验证可行，设计文档 `docs/mmt-skillfx-sideflat.md`）、`SkillSideRamp.cs`（第二十七步：侧视帧切 N 带沿 Z 坡道分布，锥形收放+摆动+脉冲，原版 Tornado 同款思路——已游戏内验证可行，已作为 `groundSideRampFX` 叠加到「测试·烈焰喷发」、视觉参数全走 XML sideRamp* 字段，设计文档同上）、`SkillWhirlwind.cs`（第二十八步：近战旋风斩，DNF 蓝旋风 7 帧俯视旋涡序列帧整帧平铺脚下水平 quad + 绕竖直轴自转（俯视构图旋转不穿帮，区别于 sideFlat 锁 0°），跟随施法者，峰值帧对周围敌对 pawn 一次性结算切割伤害——待游戏内验证）、`SkillSweepBeam.cs`（第二十九步：扫掠光束，扇形内 -20°→+20° 扫掠、每人只中一次，Isharu 守护射线用）、`AbilityUtil.cs`（技能目标筛选/Hediff 施加共用工具 MMTAbilityUtil）。

## 代码与命名约定

- defName 一律 `MMT_` 前缀；Def 文件名 `MMT_<类别>_<链名>.xml`；label/description 中文写死。
- 贴图：多状态物品 `名称_a/_b/_c.png` 放同名子目录，texPath 指向子目录；建筑贴图带朝向（`_east/_north/_south`），遮罩为方向字母+`m`（如 `..._eastm.png`），单图建筑为 `<名>.png`+`<名>_m.png`。设计细则见 `.claude/skills/rw-texture-design/SKILL.md`。
- 贴图工作流：先 Pillow 占位图落盘让 Def/校验通过，同批写 `docs/mmt-<主题>-texture-prompts.md` AI 提示词文档；终稿直接覆盖同名占位图（零改动），并在提示词文档标注已出图。
- MMT↔HSK defName 映射在 `tools/data/mmt_hsk_alias.json`，新增对应物时同步更新。
- SkillFX 视觉参数（尺寸/旋转/缩放/速度/颜色）一律从 Def XML 读取（CompProperties / MMTSkillDemoEntry 加字段透传），C# 只保留兜底默认值，禁止在 C# 里硬编码这些量；新技能落地前先在 XML 条目注释写"效果设计卡"（尺寸格数、是否旋转、缩放区间、参考物），实现逐项对照，数值锚点如陨石直径 ≈ 爆炸半径 × 1.2~1.5，如果用户没有说明应主动询问用户并提供参考。
- 1.7/Waylith 特效渲染硬约束（烈焰喷发四版实验定论，2026-11-27；三条侧视路线 2026-11-28 游戏内验证全部可行）：**竖直 quad（plane10 ±90°）完全不渲染**，只有水平 quad（Quaternion.identity）可用；抬高面片须沿相机前向做 PerspectiveCompensate 且 ShadowCastingMode.Off。**侧视序列帧素材有三条已验证可行的呈现路线**：①屏幕空间（第二十五步 SkillRiseFX.cs：Mote.DrawGUIOverlay 世界坐标投影 + DrawTextureWithTexCoords，代价是画在世界物体之上、不吃光照）；②整帧平躺水平 quad（第二十六步 SkillSideFlat.cs，吃光照、按 AltitudeLayer 遮挡）；③坡道堆叠（第二十七步 SkillSideRamp.cs：侧视帧切 N 带沿 Z 坡道分布的水平 quad，锥形收放+摆动+脉冲拼回直立观感，已叠加到「测试·烈焰喷发」）。**已证伪勿再试**：水平切片堆叠"真实高度"路线（N 碟各采样帧图条带画在真实世界高度）实测仍塌扁。序列帧特效贴图也可做成**俯视径向构图整帧平铺地面**（与原版火焰 Graphic_Flicker 同思路），AI 出图提示词见 docs/mmt-skillfx-texture-prompts.md 第十四节。根因（2026-11-27 逆向 Waylith/UnityStubs/RimWorld.dll 证实，产物 docs/temp/waylith_rev/）：**Play 场景主相机 = 正交 + 旋转 Euler(90,0,0) 正上方俯视**（RimWorld.dll `BuildPlayScene`），竖直 quad 屏幕投影退化为零面积线段、光栅化无片元——不是被剔除；DrawMesh 全链路（MeshDrawSubmission→DrawItemFactory→MeshBatchRenderer）无任何逐 draw 视锥/遮挡剔除（OcclusionQuery/HiZ 仅服务游戏主动注册的盒子），光栅化参数正常，**故 Harmony 补丁无法"恢复"竖直渲染**，做竖直效果只有 billboard（正交俯视下面向相机=又是水平，失去意义）或上述三条绕行路。
- 提交信息用中文 conventional commits（如 `feat: 添加零件链研究与配方`）。
- 整体代码审查只在用户主动要求时执行。

## 安全与注意事项

- `Hardcore-SK/`、RoM、Isekai 参考均为只读，不要改动。
- `docs/` 多数文档为生成物，手改会被覆盖；要改就改源 Def 或生成脚本。
- 不要读取/提交凭据密钥类文件；仓库无依赖安装步骤（脚本只用标准库）。
- Windows 环境：shell 为 Git Bash，路径用正斜杠；Python 中文乱码时加 `PYTHONIOENCODING=utf-8`。
