#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""副本蓝图锚点静态验证：Boss/守卫锚点两件套（CompDungeonAnchor + gizmo 菜单配置入蓝图，
据点盖章时按锚点位生成指定生物）（新链，由 tools/validate_new.py 自动发现）。"""
from __future__ import annotations

from validate_mod import (
    child_text,
    def_map,
    fail,
    parse_xml,
    require_files,
)

ANCHOR_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_DungeonAnchors.xml"
ANCHOR_CS = "Source/MyModeTest/Quests/DungeonAnchors.cs"
DUNGEON_CS = "Source/MyModeTest/Quests/Dungeon.cs"
BLUEPRINT_CS = "Source/MyModeTest/Quests/DungeonBlueprint.cs"
BOSS_TEX = "1.7/Textures/Things/Building/MMT_DungeonBossAnchor.png"
GUARD_TEX = "1.7/Textures/Things/Building/MMT_DungeonGuardAnchor.png"

ANCHORS = {
    "MMT_DungeonBossAnchor": ("Boss", BOSS_TEX),
    "MMT_DungeonGuardAnchor": ("Guard", GUARD_TEX),
}


def validate_dungeonanchors() -> None:
    require_files([ANCHOR_XML, ANCHOR_CS, DUNGEON_CS, BLUEPRINT_CS, BOSS_TEX, GUARD_TEX])

    # ---- 锚点 ThingDef：两件套挂 CompProperties_DungeonAnchor（kind Boss/Guard），贴图路径与实物一致 ----
    buildings = def_map(parse_xml(ANCHOR_XML))
    for def_name, (kind, tex) in ANCHORS.items():
        building = buildings.get(def_name)
        if building is None:
            fail(f"缺少 ThingDef {def_name}")
        comps = building.find("comps")
        anchor_li = None
        if comps is not None:
            for li in comps.findall("li"):
                if li.get("Class") == "MyModeTest.CompProperties_DungeonAnchor":
                    anchor_li = li
                    break
        if anchor_li is None:
            fail(f"{def_name} 缺少 MyModeTest.CompProperties_DungeonAnchor")
        if child_text(anchor_li, "kind") != kind:
            fail(f"{def_name} 锚点 kind 应为 {kind}")
        if not child_text(building, "label"):
            fail(f"{def_name} 缺少 label")
        tex_path = building.find("graphicData/texPath")
        expected_tex = tex.replace("1.7/Textures/", "").replace(".png", "")
        if tex_path is None or tex_path.text != expected_tex:
            fail(f"{def_name} texPath 应为 {expected_tex}")
        if child_text(building, "designationCategory") != "MMT_Production":
            fail(f"{def_name} designationCategory 应为 MMT_Production")

    # ---- 锚点 Comp：gizmo 菜单（Boss 池扫描 / 派系列表）、配置存档 ----
    cs = open(ANCHOR_CS, encoding="utf-8").read()
    for token in ("class CompDungeonAnchor", "enum DungeonAnchorKind",
                  "struct DungeonAnchorPoint", "OpenBossMenu", "OpenFactionMenu",
                  "BossPool.Candidates", "DungeonFactionBlacklisted",
                  "Scribe_Values.Look(ref config"):
        if token not in cs:
            fail(f"DungeonAnchors.cs 缺少 {token}")

    # ---- 蓝图条目：anchorConfig 捕获与缩略图着色 ----
    bp = open(BLUEPRINT_CS, encoding="utf-8").read()
    for token in ("anchorConfig", "CompDungeonAnchor", "CompProperties_DungeonAnchor"):
        if token not in bp:
            fail(f"DungeonBlueprint.cs 缺少 {token}")

    # ---- 据点生成：盖章识别锚点 + 锚点生成接线 ----
    dg = open(DUNGEON_CS, encoding="utf-8").read()
    for token in ("SpawnAnchorBosses", "SpawnAnchorGuards", "ResolveAnchorFaction",
                  "SpawnOneBoss", "GuardAnchorMinPoints",
                  "List<DungeonAnchorPoint> bossAnchors",
                  "List<DungeonAnchorPoint> guardAnchors"):
        if token not in dg:
            fail(f"Dungeon.cs 缺少 {token}")


SUITES = {"dungeonanchors": validate_dungeonanchors}
