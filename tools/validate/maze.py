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


SUITES = {"maze": validate_maze}
