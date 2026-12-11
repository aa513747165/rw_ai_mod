#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""敌意感应开关静态验证：CompEnemyDetector 为 WVC Wait-enemy 式轮询判敌（攻击目标缓存扫描），
哨戒待机（MechStandby / MMT_Sentinel）已整体移除（新链，由 tools/validate_new.py 自动发现）。"""
from __future__ import annotations

import os

from validate_mod import (
    child_text,
    def_map,
    fail,
    parse_xml,
    require_files,
)

BUILDING_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_EnemySwitch.xml"
CS_FILE = "Source/MyModeTest/Raid/EnemyDetectorSwitch.cs"

# 已移除的哨戒待机产物（不得复活）
REMOVED_FILES = [
    "Source/MyModeTest/Raid/MechStandby.cs",
    "1.7/Patches/MMT_Patch_MechStandby.xml",
    "1.7/Defs/Misc/MMT_MechWorkMode_Sentinel.xml",
    "1.7/Textures/UI/Icons/MMT_WorkModeSentinel.png",
]


def validate_enemydetector() -> None:
    require_files([BUILDING_XML, CS_FILE])

    # ---- 建筑 def：MMT_EnemyDetectorSwitch 挂 CompEnemyDetector ----
    buildings = def_map(parse_xml(BUILDING_XML))
    if "MMT_EnemyDetectorSwitch" not in buildings:
        fail("缺少 ThingDef MMT_EnemyDetectorSwitch")
    building = buildings["MMT_EnemyDetectorSwitch"]
    comps = building.find("comps")
    if comps is None or not any(
        li.get("Class") == "MyModeTest.CompProperties_EnemyDetector" for li in comps.findall("li")
    ):
        fail("MMT_EnemyDetectorSwitch 缺少 MyModeTest.CompProperties_EnemyDetector")
    if not child_text(building, "label"):
        fail("MMT_EnemyDetectorSwitch 缺少 label")

    # ---- C#：WVC Wait-enemy 式轮询判敌 ----
    cs = open(CS_FILE, encoding="utf-8").read()
    for token in ("class CompEnemyDetector", "CompTick",
                  "IsHashIntervalTick(CheckInterval)",
                  "attackTargetsCache", "TargetsHostileToFaction", "ThreatDisabled"):
        if token not in cs:
            fail(f"EnemyDetectorSwitch.cs 缺少 {token}")
    # 判敌必须是攻击目标缓存轮询，不得退回 Lord 事件跟踪器（已随哨戒待机一并移除）
    for banned in ("EnemyRaidTracker", "MechStandbyManager", "HarmonyPatch"):
        if banned in cs:
            fail(f"EnemyDetectorSwitch.cs 不得再出现 {banned}（Lord 事件跟踪器已移除，判敌走 attackTargetsCache 轮询）")

    # ---- 哨戒待机已整体移除：产物文件不得存在，代码不得残留引用 ----
    for path in REMOVED_FILES:
        if os.path.exists(path):
            fail(f"哨戒待机已移除，文件不应存在：{path}")


SUITES = {"enemydetector": validate_enemydetector}
