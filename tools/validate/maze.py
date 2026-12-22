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
    m = re.search(r"<%s>([-\d.]+)</%s>" % (tag, tag), xml_text)
    return float(m.group(1)) if m else default


def validate_maze() -> None:
    require_files([ABOUT_XML, CSPROJ, MAZE_XML, TIER_CS, PROGRESS_CS,
                   PORTAL_CS, SPINE_CS, BRIDGE_CS, XP_CS, TALENT_XP_CS, TEX])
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

    # ---- C#：spine（普通层扣原掉落、BOSS 层发 MMT 巢穴奖励） ----
    spine = _text(SPINE_CS)
    for token in ("MultiFloorSpineWorker", "WithholdsFloorLoot", "OnFloorCleared",
                  "MazeTier.IsBossLayer", "DungeonRewardGen.SpawnTiered",
                  "BossLairPartDefName"):
        if token not in spine:
            fail(f"MMTMazeSpineWorker.cs 缺少 {token}")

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
    if "<clearXpBase>" not in xml:
        fail("MMT_MazeDungeon.xml 缺少 clearXpBase")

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
    # 剩余预算转化为怪物装备补掷/词缀/ERP 压缩精英/Isekai 精英化
    if "<spendLeftoverBudgetOnUpgrades>true</spendLeftoverBudgetOnUpgrades>" not in xml:
        fail("MMT_MazeDungeon.xml 应默认开启剩余预算转化 spendLeftoverBudgetOnUpgrades=true")
    require_files([LEFTOVER_CS])
    leftover = _text(LEFTOVER_CS)
    for token in ("PopulateCombatRoom", "SpendForRoom", "LootRoll.RollForTier", "RollAffixes",
                  "EliteRaidPlus.EliteEnhancementService", "SetEliteOverride(true)", "SpendForBoss"):
        if token not in leftover:
            fail(f"MazeLeftoverUpgrade.cs 缺少剩余预算强化接缝 {token}")
    # BOSS 剩余份额（1-dungeonGuardFraction）预算 + 生成失败回退原 mod SpawnBoss + 剩余预算压缩精英
    if "<bossBudgetEnabled>true</bossBudgetEnabled>" not in xml:
        fail("MMT_MazeDungeon.xml 应默认开启 BOSS 剩余份额预算 bossBudgetEnabled=true")
    require_files([BOSS_BUDGET_CS])
    bossb = _text(BOSS_BUDGET_CS)
    for token in ("ComputeBossBudget", "bossBudgetMinPoints", "RunVanillaFallback", "vanillaFallbackFlag",
                  "Patch_Maze_BossBudgetSpawn", '"SpawnBoss"', "SpendForBoss"):
        if token not in bossb:
            fail(f"MazeBossBudget.cs 缺少 BOSS 预算/回退接缝 {token}")
    # 防回归：bool 返回的 TryPickCreature Prefix 跳过原方法时必须写 __result=true，否则原代码收到 false 直接空房退出
    m_mix = re.search(r"class Patch_Maze_MixedTryPickCreature.*?Prefix\(([^)]*)\)\s*\{(.*?)\n        \}",
                      pool, re.S)
    if not m_mix or "ref bool __result" not in m_mix.group(1) or "__result = true;" not in m_mix.group(2):
        fail("Patch_Maze_MixedTryPickCreature Prefix 必须声明 ref bool __result 并在混编命中时赋值 true（否则房间留空）")


SUITES = {"maze": validate_maze}
