#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""无限层地下迷宫静态验证（docs/mmt-maze-design.md；新链，由 tools/validate_new.py 自动发现）：

- XML：MMT_MazeDungeon.xml 含难度表/研究/三个门/世界对象，难度表参数合法
  （bossLayerInterval>0、stepFactor>1、growthPerLayer>0、档位地板 3、步长>0）；
- 门 comp 接线：三个 ThingDef 各自挂对应 CompProperties；
- C#：Maze 子系统四件套存在且含关键入口（LayerFactor/Populate/清层判定/折跃共用工具）；
- 击杀 XP 层级倍率：PawnProgress.cs 含 MMT_MazeSite 识别；
- 贴图：三个门 texPath 对应 PNG 存在；
- 研究：MMT_Research_MazePortal 挂 MMT_ResearchTab 且前置 MMT_Teleportation 已定义。
"""
from __future__ import annotations

import re

from validate_mod import (
    fail,
    parse_xml,
    require_files,
)

MAZE_XML = "1.7/Defs/Misc/MMT_MazeDungeon.xml"
TIER_CS = "Source/MyModeTest/Quests/Maze/MazeTierDef.cs"
PROGRESS_CS = "Source/MyModeTest/Quests/Maze/MazeProgress.cs"
GEN_CS = "Source/MyModeTest/Quests/Maze/MazeGen.cs"
PORTAL_CS = "Source/MyModeTest/Quests/Maze/CompMazePortal.cs"
DOWN_CS = "Source/MyModeTest/Quests/Maze/CompMazePortalDown.cs"
RETURN_CS = "Source/MyModeTest/Quests/Maze/CompMazePortalReturn.cs"
XP_CS = "Source/MyModeTest/Progression/PawnProgress.cs"
TELEPORT_UTIL_CS = "Source/MyModeTest/Rpg/TeleportCaravanReturn.cs"
TELEPORT_RESEARCH_XML = "1.7/Defs/ResearchProjectDefs/MMT_Research_Teleport.xml"
TEX_DIR = "1.7/Textures/Things/Building/Misc"
TEXTURES = [
    TEX_DIR + "/MMT_MazePortal.png",
    TEX_DIR + "/MMT_MazePortalDown.png",
    TEX_DIR + "/MMT_MazePortalReturn.png",
]


def _text(path: str) -> str:
    return open(path, encoding="utf-8").read()


def _num(xml_text: str, tag: str, default: float = -1.0) -> float:
    m = re.search(r"<%s>([-\d.]+)</%s>" % (tag, tag), xml_text)
    return float(m.group(1)) if m else default


def validate_maze() -> None:
    require_files([MAZE_XML, TIER_CS, PROGRESS_CS, GEN_CS, PORTAL_CS,
                   DOWN_CS, RETURN_CS, XP_CS, TELEPORT_UTIL_CS,
                   TELEPORT_RESEARCH_XML] + TEXTURES)

    # ---- XML：难度表与 def 齐全 ----
    xml = _text(MAZE_XML)
    parse_xml(MAZE_XML)
    for token in ("MMT_MazeTierDef", "MMT_MazeTier_Default",
                  "MMT_Research_MazePortal", "MMT_MazePortal",
                  "MMT_MazePortalDown", "MMT_MazePortalReturn",
                  "MMT_MazeSite", "MyModeTest.MMT_MazeSite"):
        if token not in xml:
            fail(f"MMT_MazeDungeon.xml 缺少 {token}")
    if _num(xml, "bossLayerInterval") <= 0:
        fail("bossLayerInterval 必须 > 0")
    if _num(xml, "stepFactor") <= 1.0:
        fail("stepFactor 必须 > 1（层级越高难度越大）")
    if _num(xml, "growthPerLayer") <= 0:
        fail("growthPerLayer 必须 > 0")
    if int(_num(xml, "rewardTierFloor")) != 3:
        fail("rewardTierFloor 必须为 3（沿用巢穴 III 档地板）")
    if _num(xml, "rewardTierStepLayers") <= 0:
        fail("rewardTierStepLayers 必须 > 0")
    if _num(xml, "mapSize") < 75:
        fail("mapSize 过小（<75）")
    # 门 comp 接线
    for comp in ("MyModeTest.CompProperties_MazePortal",
                 "MyModeTest.CompProperties_MazePortalDown",
                 "MyModeTest.CompProperties_MazePortalReturn"):
        if comp not in xml:
            fail(f"MMT_MazeDungeon.xml 缺少 comp {comp}")

    # ---- C#：难度查表与公式 ----
    tier = _text(TIER_CS)
    for token in ("class MMT_MazeTierDef", "class MazeTier",
                  "LayerFactor", "XpFactor", "ThreatPoints",
                  "RewardTier", "MinCombatPower", "IsBossLayer",
                  "stepFactor", "bossLayerInterval"):
        if token not in tier:
            fail(f"MazeTierDef.cs 缺少 {token}")

    # ---- C#：进度与世界对象 ----
    progress = _text(PROGRESS_CS)
    for token in ("class MMT_MazeSite", "ShouldRemoveMapNow",
                  "class GameComponent_MazeProgress", "currentLayer",
                  "snapshotTier", "GetOrCreateSite", "TryReset"):
        if token not in progress:
            fail(f"MazeProgress.cs 缺少 {token}")

    # ---- C#：生成与清层判定 ----
    gen = _text(GEN_CS)
    for token in ("class MapComponent_MazeClearWatch", "AnyHostileAlive",
                  "Populate", "OnLayerCleared", "DivideRegion",
                  "SpawnBossRewards", "DungeonRewardGen.SpawnTiered",
                  "BossPool.PickBosses", "EliteAffixUtil.ApplyBossRank",
                  "ManhunterPermanent"):
        if token not in gen:
            fail(f"MazeGen.cs 缺少 {token}")

    # ---- C#：三个门 comp ----
    for path, tokens in (
        (PORTAL_CS, ("进入迷宫", "重置迷宫", "EnterMaze", "MMT_MazeDefOf")),
        (DOWN_CS, ("深入", "Descend", "CheckRemoveMapNow")),
        (RETURN_CS, ("返回基地", "ReturnHome", "FindHomePortal")),
    ):
        text = _text(path)
        for token in tokens:
            if token not in text:
                fail(f"{path} 缺少 {token}")

    # ---- C#：击杀 XP 迷宫层级倍率 + 折跃共用工具 ----
    xp = _text(XP_CS)
    if "MMT_MazeSite" not in xp or "MazeTier.XpFactor" not in xp:
        fail("PawnProgress.cs 缺少迷宫层级经验倍率（MMT_MazeSite / MazeTier.XpFactor）")
    util = _text(TELEPORT_UTIL_CS)
    if "TeleportPawnsTo" not in util:
        fail("TeleportCaravanReturn.cs 缺少共用折跃工具 TeleportPawnsTo")

    # ---- 研究前置 ----
    research = _text(TELEPORT_RESEARCH_XML)
    if "MMT_Teleportation" not in research:
        fail("MMT_Research_Teleport.xml 缺少 MMT_Teleportation（迷宫研究前置）")
    if "MMT_ResearchTab" not in xml:
        fail("迷宫研究未挂 MMT_ResearchTab")


SUITES = {"maze": validate_maze}
