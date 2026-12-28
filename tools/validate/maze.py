#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""无限层地下迷宫静态验证（docs/mmt-maze-design.md v2 原 mod 引擎桥接版；新链自动发现）。

架构：MMT 硬依赖 Isekai RPG Leveling（3657580708）与 Isekai Dungeons Add-on（3813394602），
迷宫本体直接跑原 mod 的 MultiFloor 多层下行引擎（Carve 挖岩/门挡雾/房间苏醒/跨层 Retire），
MMT 通过 XML 计划 + spine + Harmony 补丁改 5 点：可建入口、难度基于 MMT、每 10 层 BOSS、
经验转历练、BOSS 掉落用 MMT 巢穴奖励池。
"""
from __future__ import annotations

import re

from validate_mod import (
    fail,
    parse_xml,
    require_files,
)

ABOUT_XML = "About/About.xml"
CSPROJ = "Source/MyModeTest/MyModeTest.csproj"
MAZE_XML = "1.7/Defs/Misc/MMT_MazeDungeon.xml"
TIER_CS = "Source/MyModeTest/Quests/Maze/MazeTierDef.cs"
PROGRESS_CS = "Source/MyModeTest/Quests/Maze/MazeProgress.cs"
PORTAL_CS = "Source/MyModeTest/Quests/Maze/CompMazePortal.cs"
SPINE_CS = "Source/MyModeTest/Quests/Maze/MMTMazeSpineWorker.cs"
BRIDGE_CS = "Source/MyModeTest/Quests/Maze/MazeBridgePatches.cs"
POOL_CS = "Source/MyModeTest/Quests/Maze/MazeSpawnPool.cs"
LEFTOVER_CS = "Source/MyModeTest/Quests/Maze/MazeLeftoverUpgrade.cs"
BOSS_BUDGET_CS = "Source/MyModeTest/Quests/Maze/MazeBossBudget.cs"
BOSS_ROOM_CS = "Source/MyModeTest/Quests/Maze/MazeBossRoomSize.cs"
LOOT_BUDGET_CS = "Source/MyModeTest/Quests/Maze/MazeLootBudget.cs"
MOD_CS = "Source/MyModeTest/Core/MyModeTestMod.cs"
HUD_CS = "Source/MyModeTest/Quests/BossHud.cs"
XP_CS = "Source/MyModeTest/Progression/PawnProgress.cs"
TALENT_XP_CS = "Source/MyModeTest/Progression/TalentXPPatches.cs"
LOOTROLL_CS = "Source/MyModeTest/Rpg/LootRoll.cs"
BREACH_CS = "Source/MyModeTest/Raid/BreachCharge.cs"
TEX = "1.7/Textures/Things/Building/Misc/MMT_MazePortal.png"
REMOVED_CS = [
    "Source/MyModeTest/Quests/Maze/MazeGen.cs",
    "Source/MyModeTest/Quests/Maze/CompMazePortalDown.cs",
    "Source/MyModeTest/Quests/Maze/CompMazePortalReturn.cs",
]


def _text(path: str) -> str:
    return open(path, encoding="utf-8").read()


def _num(xml_text: str, tag: str, default: float = -1.0) -> float:
    m = re.search(r"<%s>([-\d.eE+]+)</%s>" % (tag, tag), xml_text)
    return float(m.group(1)) if m else default


def validate_maze() -> None:
    require_files([ABOUT_XML, CSPROJ, MAZE_XML, TIER_CS, PROGRESS_CS,
                   PORTAL_CS, SPINE_CS, BRIDGE_CS, XP_CS, TALENT_XP_CS, TEX, BOSS_ROOM_CS])
    import os
    for old in REMOVED_CS:
        if os.path.exists(old):
            fail(f"旧自研迷宫文件应已删除（改由原 mod 引擎驱动）: {old}")

    # ---- 硬依赖与编译引用 ----
    about = _text(ABOUT_XML)
    for pkg in ("JellyCreative.IsekaiLeveling", "Poupun.IsekaiDungeonsAddon"):
        if about.count(pkg) < 2:
            fail(f"About.xml 需同时含 {pkg} 的 modDependency 与 loadAfter")
    csproj = _text(CSPROJ)
    for token in ("IsekaiLevelingModPath", "ISEKAILEVELING_MOD_PATH",
                  "IsekaiDungeonsModPath", "ISEKAIDUNGEONS_MOD_PATH",
                  'Reference Include="IsekaiLeveling"', 'Reference Include="IsekaiDungeons"'):
        if token not in csproj:
            fail(f"csproj 缺少 {token}")

    # ---- XML：参数表 / 计划 / BOSS 层 kind / 入口 ----
    xml = _text(MAZE_XML)
    parse_xml(MAZE_XML)
    for token in ("MMT_MazeTierDef", "MMT_MazeTier_Default",
                  "IsekaiDungeons.MultiFloorDungeonDef", "MMT_IsekaiMazePlan",
                  "IsekaiDungeons.DungeonKindDef", "MMT_IsekaiMaze_BossLayer",
                  "MMT_Research_MazePortal", "MMT_MazePortal",
                  "MyModeTest.MMTMazeSpineWorker",
                  "MyModeTest.CompProperties_MazePortal",
                  "IsekaiDungeons_BreakDungeon"):
        if token not in xml:
            fail(f"MMT_MazeDungeon.xml 缺少 {token}")
    if "<MyModeTest.MMT_MazeTierDef>" not in xml or "</MyModeTest.MMT_MazeTierDef>" not in xml:
        fail("自定义 Def 根标签必须写完整命名空间 <MyModeTest.MMT_MazeTierDef>")
    for removed_def in ("MMT_MazePortalDown", "MMT_MazePortalReturn", "MMT_MazeSite"):
        if removed_def in xml:
            fail(f"XML 不应再包含旧自研 Def: {removed_def}")
    if _num(xml, "stepFactor") <= 1.0:
        fail("stepFactor 必须 > 1（层级越高难度越大）")
    if _num(xml, "growthPerLayer") <= 0:
        fail("growthPerLayer 必须 > 0")
    if int(_num(xml, "bossLayerInterval")) != 10:
        fail("bossLayerInterval 默认应为 10（每 10 层 BOSS 层）")
    if _num(xml, "bossRoomSize") != 12:
        fail("bossRoomSize 默认应为 12（BOSS 房目标 12×12）")
    boss_room = _text(BOSS_ROOM_CS)
    for token in ("ComputeExpandedBossRect", "DungeonLayoutPlan", "GenStep_DungeonLayout",
                  "PlaceBossRoomRoofPillars", "IsMazeMap", "bossRoomSize"):
        if token not in boss_room:
            fail(f"MazeBossRoomSize.cs 缺少 BOSS 房放大接缝 {token}")
    if int(_num(xml, "rewardTierFloor")) != 3:
        fail("rewardTierFloor 必须为 3（沿用巢穴 III 档地板）")
    if _num(xml, "selectionWeight") > 0:
        # 计划 selectionWeight 必须为 0（不进公会调查随机池；boss kind 也是 0）
        m = re.search(r"MMT_IsekaiMazePlan.*?<selectionWeight>([\d.]+)</selectionWeight>", xml, re.S)
        if m and float(m.group(1)) != 0:
            fail("MMT_IsekaiMazePlan selectionWeight 必须为 0")

    # ---- C#：难度表与进度 ----
    tier = _text(TIER_CS)
    for token in ("LayerFactor", "XpFactor", "ClearXp", "clearXpBase", "RankIndexForLayer", "RewardTier",
                  "TargetRoomBudget", "ResolveKindForFloor", "IsBossLayer", "PlanDef"):
        if token not in tier:
            fail(f"MazeTierDef.cs 缺少 {token}")
    progress = _text(PROGRESS_CS)
    for token in ("GameComponent_MazeProgress", "GetOrCreateDungeon",
                  "TryReset", "MultiFloorFloors.DungeonById", "mazeDungeonId"):
        if token not in progress:
            fail(f"MazeProgress.cs 缺少 {token}")
    if "MMT_IsekaiMazePlan" not in xml:
        fail("缺少迷宫计划 defName")

    # ---- C#：入口 ----
    portal = _text(PORTAL_CS)
    for token in ("进入迷宫", "重置迷宫", "MultiFloorFloors.Open",
                  "TowerFloors.ArrivalCell", "NotifyFloorEntered", "EnterMaze"):
        if token not in portal:
            fail(f"CompMazePortal.cs 缺少 {token}")

    # ---- C#：spine（扣原默认掉落、统一发预算版原版奖励，BOSS 层巢穴奖励计入清层预算） ----
    spine = _text(SPINE_CS)
    for token in ("MultiFloorSpineWorker", "WithholdsFloorLoot", "OnFloorCleared",
                  "MazeTier.IsBossLayer", "DungeonRewardGen.SpawnTiered",
                  "BossLairPartDefName", "MazeBudgetLootGen.SpawnClearLootAndChests",
                  "bossLairCountsInLootBudget", "remainingBudget", "lairValue"):
        if token not in spine:
            fail(f"MMTMazeSpineWorker.cs 缺少 {token}")
    if "<bossLairCountsInLootBudget>true</bossLairCountsInLootBudget>" not in xml:
        fail("迷宫 BOSS 层巢穴包默认应计入清层预算 bossLairCountsInLootBudget=true")

    # ---- 掉落预算公式与配货生成器（docs/mmt-maze-loot-design.md） ----
    require_files([LOOT_BUDGET_CS])
    loot_budget = _text(LOOT_BUDGET_CS)
    for token in ("WithValueScale", "DungeonLootGenerator.GenerateClearLoot", "PlaceBonusChest",
                  "TreasurePool", "DungeonRelicTables", "extraChestChancesBronze", "extraChestChancesJade",
                  "ChestTierFor", "AddFillerValue"):
        if token not in loot_budget:
            fail(f"MazeLootBudget.cs 缺少预算配货/宝箱接缝 {token}")
    calls = re.findall(r"DungeonLootGenerator\.GenerateClearLoot\s*\(", loot_budget)
    if len(calls) != 1:
        fail(f"清层基础包必须只调用 1 次 DungeonLootGenerator.GenerateClearLoot（防星碎片/卷轴批发），实得 {len(calls)} 处")
    for token in ("ClearLootBudget", "LayerValueFactor", "DescribeLootRule", "allowTreasureRoomLoot"):
        if token not in tier:
            fail(f"MazeTierDef.cs 缺少掉落预算接缝 {token}")
    for tag in ("lootScopeMode", "normalFloorLootFactor", "lootBossLayerFactor", "allowTreasureRoomLoot",
                "allowKillManaCoreDrops", "lootBaseMode", "lootRefRaidPoints", "lootRaidScalePower",
                "lootLayerCurveMode", "lootSingleRollTarget", "lootMaxExtraGearPieces",
                "lootRespectTechLevel", "lootTechCapOverride", "lootAllowCrossModItems",
                "lootRefGearUnitBudget", "lootMaterialBudgetShare", "lootMaxExtraMaterialStacks",
                "lootRefMaterialStackValue", "lootMaxCoreStacks", "lootHighValueMaterialTopN",
                "lootMaxFillerMaterialStacks", "lootFillerHardMaxStacks", "bossLairMaxExtraCopies",
                "bossLairCountsInLootBudget"):
        if f"<{tag}>" not in xml:
            fail(f"MMT_MazeDungeon.xml 缺少掉落参数 <{tag}>")
    if _num(xml, "lootRefRaidPoints") <= 0 or _num(xml, "lootRaidScalePower") <= 0:
        fail("lootRefRaidPoints 与 lootRaidScalePower 必须 > 0")
    if _num(xml, "lootStepFactor") < 1.0 or _num(xml, "lootGrowthPerLayer") < 0:
        fail("掉落层价值曲线 lootStepFactor 需 >=1 且 lootGrowthPerLayer >=0（保证层数增长无上限）")
    if "<lootLayerCurveMode>SameAsThreat</lootLayerCurveMode>" not in xml:
        fail("默认掉落层价值曲线应与怪物同曲线 lootLayerCurveMode=SameAsThreat")
    if "<lootRespectTechLevel>true</lootRespectTechLevel>" not in xml:
        fail("迷宫掉落科技水平门禁默认应开启 lootRespectTechLevel=true")
    if "<lootAllowCrossModItems>true</lootAllowCrossModItems>" not in xml:
        fail("迷宫跨 Mod/MMT 装备材料池默认应开启 lootAllowCrossModItems=true")
    if not (0 <= _num(xml, "lootFillerCoreFraction") <= 0.3) or _num(xml, "lootMaxCoreStacks") <= 0:
        fail("魔核兜底默认份额应 ≤0.3 且魔核堆数软上限 >0（防魔核经验与堆数膨胀）")
    if not (0 < _num(xml, "lootMaxLooseStackValue") <= 50000):
        fail("散置金银默认共享上限应在 (0, 50000] 内，只做零头找零")
    if _num(xml, "lootMaxExtraGearPieces") != 60 or _num(xml, "lootMaxExtraRelicDraws") != 24:
        fail("装备件数/圣物抽取默认软阀应为 60 / 24")

    # ---- 科技门禁与跨 Mod 掉落池（docs/mmt-maze-loot-design.md §4.0） ----
    TECH_GATE_CS = "Source/MyModeTest/Quests/Maze/MazeLootTechGate.cs"
    DUNGEON_CS = "Source/MyModeTest/Quests/Dungeon.cs"
    require_files([TECH_GATE_CS])
    gate_cs = _text(TECH_GATE_CS)
    for token in ("MazeLootTechGate", "MazeLootTechContext", "CurrentTechCap", "BeginContext",
                  "researchPrerequisites", "RecipeDef", "lootItemBlacklist", "MazeLootItemPool",
                  "ResourcesRaw", "Manufactured", "Window_TreasureReel", "TreasurePool.RollEntry",
                  "ConsumeMazeChestId"):
        if token not in gate_cs:
            fail(f"MazeLootTechGate.cs 缺少科技门禁/跨 Mod 池接缝 {token}")
    if "SpawnFilteredCompensation" not in loot_budget or "SpawnFilteredCompensation" not in spine:
        fail("BOSS 巢穴包被科技门禁滤掉的价值未回补（SpawnFilteredCompensation）")
    dungeon_cs = _text(DUNGEON_CS)
    for token in ("itemFilter", "onFilteredValue"):
        if token not in dungeon_cs:
            fail(f"DungeonRewardGen.SpawnTiered 缺少可选过滤参数 {token}")
    if "bossLairMaxExtraCopies" not in spine or "bossLairExtraCopyStepLayers" not in spine:
        fail("MMTMazeSpineWorker.cs 缺少 BOSS 巢穴包随层加投逻辑")
    progress_cs = _text(PROGRESS_CS)
    if "mazeChestIds" not in progress_cs or "ConsumeMazeChestId" not in progress_cs:
        fail("GameComponent_MazeProgress 缺少迷宫宝箱 id 持久化（跨基地开箱科技门禁）")

    # ---- C#：补丁桥（5 处修改 + 防干扰保护 + MMT 预算/位阶主导） ----
    bridge = _text(BRIDGE_CS)
    for token in ("KindForFloor", "RankIndexForFloor", "IsLastFloor",
                  "BudgetFor", "TargetRoomBudget", "InMazeGeneration",
                  "ThreatParity", "AssignEvents", "PopulateRoomEvent",
                  "NormalizeRank", "SetRankOverride", "SetEliteOverride",
                  "Patch_Maze_BlockIsekaiGainXp", "MazeXpFactor",
                  "SpawnManaCoreDrops", "PlaceTreasure",
                  "MultiFloorQuest", "PollSurvey",
                  "Building_TowerExit", "TowerFloors.Retire",
                  "Announce", "IsMazePlan", "IsMazeMap"):
        if token not in bridge:
            fail(f"MazeBridgePatches.cs 缺少补丁接缝 {token}")
    if '"EncounterMultiplierFor"' in bridge:
        fail("预算已改为 BudgetFor 精确覆盖，不应再保留 EncounterMultiplierFor 换算补丁")
    for path in (LOOTROLL_CS, BREACH_CS):
        if "MMTMazeBridge.SuppressEnemyBuffs" not in _text(path):
            fail(f"{path} 未接入迷宫 MMT 额外敌怪增益屏蔽")

    # ---- 经验方案 A：Isekai 经验在迷宫内一律拦截，历练走 MMT 公式 × 层级倍率 ----
    xp = _text(XP_CS)
    if "MMTMazeBridge.MazeXpFactor" not in xp:
        fail("PawnProgress.cs 击杀 XP 未乘迷宫层级经验倍率")
    if "MMT_MazeSite" in xp:
        fail("PawnProgress.cs 仍引用已删除的 MMT_MazeSite")
    txp = _text(TALENT_XP_CS)
    if "MMTMazeBridge.MazeXpFactor" not in txp:
        fail("TalentXPPatches.cs 天赋击杀加成未乘迷宫层级经验倍率")
    if "<clearXpBase>" not in xml or "<xpGrowthPerLayer>" not in xml:
        fail("MMT_MazeDungeon.xml 缺少 clearXpBase / xpGrowthPerLayer")
    if _num(xml, "xpGrowthPerLayer") < 0 or _num(xml, "xpFactorOverride") != 0:
        fail("迷宫经验默认应为线性 xpGrowthPerLayer（1+N×0.1）且 xpFactorOverride=0")
    for token in ("EdlBaseXp", "xpReward", "xpGrowthPerLayer", "DescribeXpRule"):
        if token not in tier:
            fail(f"MazeTierDef.cs 缺少线性经验接缝 {token}")
    if "<bossKindMaxBudget>0</bossKindMaxBudget>" not in xml:
        fail("BOSS 本体选种类默认不应按 CP 封顶（bossKindMaxBudget=0）")
    if "<roomCreatureCap>" not in xml or "<bossMinionBudgetShare>" not in xml:
        fail("MMT_MazeDungeon.xml 缺少 roomCreatureCap / bossMinionBudgetShare")
    for token in ("Patch_Maze_RoomCreatureCap", "MaxCreaturesPerRoom"):
        if token not in bridge:
            fail(f"迷宫普通房只数放开缺少接缝 {token}")

    # ---- 全 mod 混编：B 段起 IC 50% / 其它（含原版机械、异形与 MMT）50% ----
    require_files([POOL_CS, MOD_CS, HUD_CS])
    if "<budgetUseDungeonThreatPoints>true</budgetUseDungeonThreatPoints>" not in xml or "TargetRoomBudgetForMap" not in tier:
        fail("迷宫预算应默认走副本袭击点口径 budgetUseDungeonThreatPoints=true 并由 TargetRoomBudgetForMap 提供")
    if "<budgetScaleByEnteringRatio>true</budgetScaleByEnteringRatio>" not in xml or "EnteringRatioForMap" not in tier or "TotalColonistCount" not in tier:
        fail("副本袭击点预算默认应乘人数占比（budgetScaleByEnteringRatio=true + EnteringRatioForMap/TotalColonistCount）")
    for token in ("GeneratingEnterCount", "Patch_Maze_OpenEnterCount"):
        if token not in bridge:
            fail(f"进入人数占比缺少开层人数记录接缝 {token}")
    for token in ("dungeonSiteThreatFactor", "dungeonGuardFraction", "budgetSpreadAcrossCombatRooms", "BaseThreatPoints"):
        if token not in xml and token not in tier:
            fail(f"副本袭击点预算口径缺少 {token}")
    if _num(xml, "icSpawnShareFromMixTier") != 0.5:
        fail("icSpawnShareFromMixTier 默认应为 0.5（混编层 IC 50% / 其它 50%）")
    if "<mixStartTier>B</mixStartTier>" not in xml:
        fail("MMT_MazeDungeon.xml 缺少 <mixStartTier>B</mixStartTier>")
    for token in ("applyMmtBossRankToOtherBosses", "poolKindBlacklist"):
        if token not in xml:
            fail(f"MMT_MazeDungeon.xml 缺少 {token}")
    pool = _text(POOL_CS)
    for token in ("SpawnProvider_IsekaiCreatures", "TryPickMixedCreature", "PickMixedBoss",
                  "BossPool.AutoScan", "DungeonHostility", "FactionFor", "DefModExtension_MMTMonsterFaction",
                  "DungeonDwellerRegistry", "ApplyBossRank", "IsInAwakeMazeRoom",
                  "MazeCreatureModCompat", "TryEnterManhunter", "OnValkyrieKilled", "Notify_Killed",
                  "DropAffixLoot", "Patch_Maze_MixedTryPickCreature", "Patch_Maze_MixedPickBoss",
                  "Patch_Maze_SpawnFallbackIC", "SpawnCreatureInRoom", "TryPickIcFallback"):
        if token not in pool:
            fail(f"MazeSpawnPool.cs 缺少混编/兼容接缝 {token}")
    if "MazeCreatureModCompat.TryPatch(harmony)" not in _text(MOD_CS):
        fail("MyModeTestMod.cs 未调用 MazeCreatureModCompat.TryPatch(harmony)")
    # 剩余预算转化为怪物装备强化等级补掷（只升等级不附魔）/词缀/ERP 压缩精英/Isekai 精英化
    if "<spendLeftoverBudgetOnUpgrades>true</spendLeftoverBudgetOnUpgrades>" not in xml:
        fail("MMT_MazeDungeon.xml 应默认开启剩余预算转化 spendLeftoverBudgetOnUpgrades=true")
    require_files([LEFTOVER_CS])
    leftover = _text(LEFTOVER_CS)
    for token in ("PopulateCombatRoom", "SpendForRoom", "LootRoll.UpgradeGearLevelOnly", "RollAffixes",
                  "EliteRaidPlus.EliteEnhancementService", "SetEliteOverride(true)", "SpendForBoss"):
        if token not in leftover:
            fail(f"MazeLeftoverUpgrade.cs 缺少剩余预算强化接缝 {token}")
    # BOSS 剩余份额（1-dungeonGuardFraction）预算 + 生成失败回退原 mod SpawnBoss + 剩余预算压缩精英
    if "<bossBudgetEnabled>true</bossBudgetEnabled>" not in xml:
        fail("MMT_MazeDungeon.xml 应默认开启 BOSS 剩余份额预算 bossBudgetEnabled=true")
    require_files([BOSS_BUDGET_CS])
    bossb = _text(BOSS_BUDGET_CS)
    for token in ("ComputeBossBudget", "bossBudgetMinPoints", "RunVanillaFallback", "vanillaFallbackFlag",
                  "Patch_Maze_BossBudgetSpawn", '"SpawnBoss"', "SpendForBoss", "CurrentBudget"):
        if token not in bossb:
            fail(f"MazeBossBudget.cs 缺少 BOSS 预算/回退接缝 {token}")
    if "Patch_Maze_MinionRaidBudget" not in pool:
        fail("MazeSpawnPool.cs 缺少 Boss 随从按袭击点份额预算接缝 Patch_Maze_MinionRaidBudget")
    if _num(xml, "bossMinionBudgetShare") <= 0:
        fail("bossMinionBudgetShare 默认应 > 0（随从按 Boss 袭击点预算份额选怪）")

    # ---- 预算压缩模式（参考 ERP：压人数 + 等级增量求解 + 无上限 MMT 压缩兜底，详见 mmt-maze-design.md §2.4） ----
    COMP_CS = "Source/MyModeTest/Quests/Maze/MazeCompression.cs"
    COMP_HEDIFF_XML = "1.7/Defs/HediffDefs/MMT_Hediffs_MazeCompression.xml"
    COMP_PATCH_XML = "1.7/Patches/MMT_Patch_MazeCompressionStats.xml"
    require_files([COMP_CS, COMP_HEDIFF_XML, COMP_PATCH_XML])
    comp_cs = _text(COMP_CS)
    for token in ("SolveLevels", "AddBudgetPoints", "StatPart_MMTMazeCompression", "MMT_MazeCompression",
                  "Patch_MazeCompression_BodyPartMaxHealth", "GetMaxHealth",
                  "Patch_MazeCompression_ProjectileDamage", "DamageAmount",
                  "Patch_MazeCompression_MeleeDamage", "Thing.TakeDamage"):
        if token not in comp_cs:
            fail(f"MazeCompression.cs 缺少压缩接缝 {token}")
    for token in ("MazeCompression.SolveLevels", "MazeCompression.AddBudgetPoints", "MazeCompression.ToLevel"):
        if token not in leftover:
            fail(f"MazeLeftoverUpgrade.cs 未接入压缩结算 {token}")
    if "SpendForBossMinions" not in leftover or "SpendForBossMinions" not in bossb:
        fail("Boss 随从未花选怪配额压缩 SpendForBossMinions 未实现或未接入 Boss 预算结算")
    if "<bossMinionCompressionEnabled>true</bossMinionCompressionEnabled>" not in xml:
        fail("Boss 随从压缩默认应开启 bossMinionCompressionEnabled=true")
    if "<roomCreatureCap>0</roomCreatureCap>" not in xml:
        fail("普通房怪物只数默认应沿用原版（roomCreatureCap=0，只压缩溢出预算）")
    for tag in ("levelBaseCp", "compressionPointsPerUnit", "compressionHpPerLevel", "compressionDamagePerLevel",
                "compressionRangedDamagePerLevel", "compressionCooldownPerLevel", "compressionArmorPerLevel"):
        if f"<{tag}>" not in xml or _num(xml, tag) <= 0:
            fail(f"MMT_MazeDungeon.xml 压缩参数 <{tag}> 缺失或非正数")
    if not (0 < _num(xml, "compressionCooldownFloor") < 1) or not (0 < _num(xml, "compressionMaxArmor") <= 1):
        fail("compressionCooldownFloor 应在 (0,1) 且 compressionMaxArmor 应在 (0,1]")
    comp_h = _text(COMP_HEDIFF_XML)
    if "MMT_MazeCompression" not in comp_h or "Hediff_MMTMazeCompression" not in comp_h or "<maxSeverity>" not in comp_h:
        fail("MMT_Hediffs_MazeCompression.xml 缺少 defName/hediffClass/maxSeverity")
    if _num(comp_h, "maxSeverity") < 1e20:
        fail("MMT_MazeCompression maxSeverity 应 >=1e20（替代旧 1e12 早封顶硬顶）")
    for stat_name in ("ArmorRating_Sharp", "ArmorRating_Blunt",
                      "RangedCooldownFactor", "MeleeCooldownFactor"):
        if f'defName="{stat_name}"' not in _text(COMP_PATCH_XML):
            fail(f"压缩 StatPart 补丁未注入 {stat_name}")
    if 'defName="MeleeDamageFactor"' in _text(COMP_PATCH_XML):
        fail("压缩近战伤害不应再注入 MeleeDamageFactor（走 Thing.TakeDamage 末端直乘，避免顶破 10 倍属性帽）")
    if _num(xml, "compressionMaxArmor") > 0.5 or _num(xml, "compressionCooldownFloor") < 0.15:
        fail("压缩护甲加值上限 compressionMaxArmor 应 ≤0.5 且冷却软底 compressionCooldownFloor 应 ≥0.15（防护甲近免伤/攻速失控）")
    for token in ("MinionBodyCost", "roomLeftover", "minionApplied"):
        if token not in bossb:
            fail(f"MazeBossBudget.cs 缺少 Boss 房内预算扣减（随从本体/压缩计入 B_boss）: {token}")
    if "maxPool" not in leftover:
        fail("MazeLeftoverUpgrade.SpendForBossMinions 缺少 maxPool 房间剩余预算封顶参数")
    if 'defName="IncomingDamageFactor"' in _text(COMP_PATCH_XML):
        fail("压缩生命不应再走 IncomingDamageFactor（夹 0.01 会把有效生命封顶在 100 倍），应走 BodyPartDef.GetMaxHealth")
    # 防回归：bool 返回的 TryPickCreature Prefix 跳过原方法时必须写 __result=true，否则原代码收到 false 直接空房退出
    m_mix = re.search(r"class Patch_Maze_MixedTryPickCreature.*?Prefix\(([^)]*)\)\s*\{(.*?)\n        \}",
                      pool, re.S)
    if not m_mix or "ref bool __result" not in m_mix.group(1) or "__result = true;" not in m_mix.group(2):
        fail("Patch_Maze_MixedTryPickCreature Prefix 必须声明 ref bool __result 并在混编命中时赋值 true（否则房间留空）")

    # ---- Boss 预算超支收口 / 随从递减池 / 有界回退 / 落点与借用房修复（A~G） ----
    tol = _num(xml, "bossKindBudgetTolerance", -1.0)
    if not (1.0 <= tol <= 1.25) or "<bossKindBudgetTolerance>1.0</bossKindBudgetTolerance>" not in xml:
        fail("bossKindBudgetTolerance 默认应为 1.0 且在 [1.0, 1.25] 内")
    mshare = _num(xml, "minionTotalShare", -1.0)
    if not (0.0 <= mshare <= 0.8) or "<minionTotalShare>0.5</minionTotalShare>" not in xml:
        fail("minionTotalShare 默认应为 0.5 且在 [0, 0.8] 内")
    for token in ("public float bossKindBudgetTolerance = 1f;", "public float minionTotalShare = 0.5f;",
                  "Mathf.Clamp(Cfg.bossKindBudgetTolerance, 1f, 1.25f)",
                  "Mathf.Clamp(Cfg.minionTotalShare, 0f, 0.8f)",
                  "Mathf.Clamp(cfg.dungeonGuardFraction, 0f, 1f)"):
        if token not in tier:
            fail(f"MazeTierDef.cs 缺少预算容忍/随从总池/guardFraction 夹取配置：{token}")

    for stale in ("kindBudget * 1.2f", "kindBudget * 1.25f", "allowOvershootFallback", "bestOvershoot",
                  "SnapshotEdlTier()) * 2f", "Mathf.Max(20f, MazeBossBudget.CurrentBudget * share)"):
        if stale in pool:
            fail(f"MazeSpawnPool.cs 仍残留超窗/无上限旧口径：{stale}")
    if pool.count("kindBudget * MazeTier.BossKindBudgetTolerance") < 3:
        fail("IC/其它池/回退 Postfix 应统一使用 kindBudget × BossKindBudgetTolerance 窗口上限")

    for token in ("TryPickMinionWithinBudget", "IsMinionWithinCap", "PickCheapestBossWithinBudget",
                  "Patch_Maze_MinionRosterBudget", "MazeBossRosterGuard", "Patch_Maze_RosterPickBossBudget",
                  "MazeBossBudget.ConsumeMinionPool(DungeonSpawnResolver.CombatPowerOf(minionPick))",
                  "budgetLeft = Mathf.Max(1f, MazeBossBudget.EffectiveMinionCap());"):
        if token not in pool:
            fail(f"MazeSpawnPool.cs 缺少随从递减/花名册/预算保底接缝：{token}")
    m_mixed = re.search(r"class Patch_Maze_MixedTryPickCreature.*?class Patch_Maze_MinionRaidBudget", pool, re.S)
    if not m_mixed:
        fail("无法定位 Patch_Maze_MixedTryPickCreature 代码块")
    m_mixed_body = m_mixed.group(0)
    if "if (MazeBossBudget.BossScopeActive)" not in m_mixed_body or "__result = false;" not in m_mixed_body:
        fail("Boss 预算作用域内 TryPickCreature 必须走严格随从预算分支并在买不起时返回 false")
    if "MazeBossBudget.VanillaFallback" in m_mixed_body:
        fail("随从 TryPickCreature 预算分支不得因 VanillaFallback 回退而放行 float.MaxValue")

    m_minion_b = re.search(r"class Patch_Maze_MinionRaidBudget\s*\{(.*?)\n    \}", pool, re.S)
    if not m_minion_b or "!MazeBossBudget.BossScopeActive" not in m_minion_b.group(1) \
            or "VanillaFallback" in m_minion_b.group(1) or "share <= 0f" in m_minion_b.group(1):
        fail("Patch_Maze_MinionRaidBudget 必须在全部 Boss 预算作用域（含回退）内改写 float.MaxValue 且不保留 share<=0 不限预算豁免")

    m_pickboss = re.search(r"class Patch_Maze_MixedPickBoss\s*\{(.*?)\n    \}\n", pool, re.S)
    if not m_pickboss:
        fail("无法定位 Patch_Maze_MixedPickBoss 代码块")
    pb = m_pickboss.group(1)
    scope_idx = pb.find("if (MazeBossBudget.BossScopeActive)")
    mixed_idx = pb.find("MazeSpawnPool.PickMixedBoss(rank)")
    if scope_idx < 0 or mixed_idx < 0 or scope_idx > mixed_idx:
        fail("Patch_Maze_MixedPickBoss 必须先处理 BossScopeActive，禁止预算选不出后继续执行无预算 PickMixedBoss")
    scope_seg = pb[scope_idx:mixed_idx]
    if "TryPickInScope" not in scope_seg or "PickCheapestBossWithinBudget" not in scope_seg or "return false;" not in scope_seg:
        fail("BossScopeActive 内 PickBoss 失败必须回退预算内最便宜 Boss 并 return false 拦截原方法（含 __result=null）")
    if "Postfix" not in pb or "VanillaFallback" not in pb[pb.find("Postfix"):] or "PickCheapestBossWithinBudget" not in pb[pb.find("Postfix"):]:
        fail("有界回退放行原 PickBoss 后必须有 Postfix 复核超窗并改选预算内 Boss")

    # FailedSpawnKinds 每层清理与落点不足不拉黑
    for token in ("ClearFailedSpawnKindsForMap", "FailedSpawnKinds.Clear()"):
        if token not in pool:
            fail(f"MazeSpawnPool.cs 缺少 FailedSpawnKinds 按层清理方法：{token}")
    if "MazeSpawnPool.ClearFailedSpawnKindsForMap(map);" not in bridge:
        fail("Patch_Maze_PopulationScope.Prefix 必须在每层迷宫刷怪前清空 FailedSpawnKinds")

    m_fb = re.search(r"class Patch_Maze_SpawnFallbackIC\s*\{(.*?)\n        private static bool IsModUnspawnable", pool, re.S)
    if not m_fb:
        fail("无法定位 Patch_Maze_SpawnFallbackIC 主体")
    fb = m_fb.group(1)
    for token in ("standableInRoom", "IsModUnspawnable(kind)", "TrySpawnInExpandedRect", "room.rect",
                  "isBossBody", "inBossScope || room.role == DungeonRoomRole.Boss", "TargetRoomBudgetForMap"):
        if token not in fb:
            fail(f"Patch_Maze_SpawnFallbackIC 缺少落点/借用房/预算提示接缝：{token}")
    no_spot_idx = fb.find("if (!standableInRoom && !IsModUnspawnable(kind))")
    mark_idx = fb.find("MazeSpawnPool.MarkFailedSpawnKind(kind);")
    if no_spot_idx < 0 or mark_idx < 0 or no_spot_idx > mark_idx:
        fail("Patch_Maze_SpawnFallbackIC 必须先判落点不足再 MarkFailedSpawnKind，禁止房间拥挤误拉黑 Boss")
    no_spot_seg = fb[no_spot_idx:mark_idx]
    if "NotifyBossKindFailed" in no_spot_seg or "MarkFailedSpawnKind" in no_spot_seg:
        fail("落点不足分支内不得 MarkFailedSpawnKind 或 NotifyBossKindFailed")
    if "VanillaFallback) return;" in fb:
        fail("Patch_Maze_SpawnFallbackIC 不应在回退期整体跳过，否则回退落点失败仍会污染黑名单")

    # MazeBossBudget：随从池递减字段、guard 夹取、开关分支、有界回退、幂等结算与排除集
    for token in ("minionPoolLeft", "minionPoolTotal", "ConsumeMinionPool", "EffectiveMinionCap",
                  "MinionPoolTotalFor", "Mathf.Clamp(cfg.dungeonGuardFraction, 0f, 1f)",
                  "if (!cfg.budgetUseDungeonThreatPoints)", "MazeTier.TargetRoomBudget",
                  "preexistingPawnThingIds", "settled", "SettleBudget", "rawLeftover"):
        if token not in bossb:
            fail(f"MazeBossBudget.cs 缺少新预算口径接缝：{token}")
    m_comp = re.search(r"public static float ComputeBossBudget\(.*?\n        \}", bossb, re.S)
    if not m_comp or "Mathf.Max(0f, 1f - cfg.dungeonGuardFraction)" in m_comp.group(0):
        fail("ComputeBossBudget 的 guardFraction 必须夹取 [0,1] 且余下份额为 1 - 夹取后 guardFraction")
    m_vf = re.search(r"public static Pawn RunVanillaFallback\(.*?\n        \}", bossb, re.S)
    if not m_vf or "PushScope(" not in m_vf.group(0) or "BossScopeActive" not in m_vf.group(0):
        fail("RunVanillaFallback 必须运行在 Boss 预算作用域内（复用或自建 PushScope）")
    m_post = re.search(r"class Patch_Maze_BossBudgetSpawn.*?public static void Postfix\((.*?)\n        \}",
                       bossb, re.S)
    if not m_post or "RunVanillaFallback" not in m_post.group(0) or "SettleBudget(__state, map, rank)" not in m_post.group(0):
        fail("Patch_Maze_BossBudgetSpawn.Postfix 回退后不得直接 return 跳过结算，必须照常 SettleBudget")
    m_fin = re.search(r"public static void Finalizer\(.*?\n        \}", bossb[bossb.find("class Patch_Maze_BossBudgetSpawn"):], re.S)
    if not m_fin or "finally" not in m_fin.group(0) or "PopScope(__state)" not in m_fin.group(0) or "SettleBudget" not in m_fin.group(0):
        fail("Patch_Maze_BossBudgetSpawn.Finalizer 必须补做未结算幂等结算并在 finally 中 PopScope")
    if "MinionBodyCost(ctx.bossRoom, boss, ctx.preexistingPawnThingIds)" not in bossb \
            or "out minionApplied, ctx.preexistingPawnThingIds" not in bossb:
        fail("MazeBossBudget 结算必须把 preexistingPawnThingIds 传给随从本体统计与压缩方法")

    # 借用 Combat 房原住民排除（F）
    if "HashSet<int> excludeThingIds = null" not in leftover \
            or leftover.count("excludeThingIds.Contains(p.thingIDNumber)") < 2:
        fail("MazeLeftoverUpgrade 的 MinionBodyCost 与 SpendForBossMinions 必须支持并执行 excludeThingIds 原住民排除")

    # 固定 CP 预算生成栈抑制主基地武器/防具预算缩放（跨代理契约，仅 MMT 迷宫生效）
    if "EnemyGearBudgetUtil.PushSuppress()" not in bridge or "EnemyGearBudgetUtil.PopSuppress()" not in bridge:
        fail("MazeBridgePatches.cs 迷宫刷怪作用域 PushGenMap/PopGenMap 必须成对调用 EnemyGearBudgetUtil.PushSuppress/PopSuppress")
    m_push = re.search(r"internal static Map PushGenMap\(.*?\n        \}", bridge, re.S)
    m_pop = re.search(r"internal static void PopGenMap\(.*?\n        \}", bridge, re.S)
    if not m_push or "if (maze)" not in m_push.group(0) or not m_pop or "if (pushedMaze)" not in m_pop.group(0):
        fail("PushGenMap/PopGenMap 仅在 IsMazeMap 为真时压入/弹出装备预算抑制（用栈配对，避免影响原 mod 其它地下城）")
    if "RefundMinionPool" not in pool or "RefundMinionPool" not in bossb:
        fail("Boss 随从落点失败补位前应退还选怪阶段已扣的失败 kind 额度（RefundMinionPool）")


SUITES = {"maze": validate_maze}
