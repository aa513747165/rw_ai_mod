#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""袭击信追加袭击点数桥静态验证（由 tools/validate_new.py 自动发现）。"""
from __future__ import annotations

from pathlib import Path

from validate_mod import fail, require_files

BRIDGE_CS = "Source/MyModeTest/Patches/RaidPointsLetterBridge.cs"
SETTINGS_CS = "Source/MyModeTest/Core/MMTSettings.cs"
MOD_CS = "Source/MyModeTest/Core/MyModeTestMod.cs"


def _read(path: str) -> str:
    return Path(path).read_text(encoding="utf-8")


def validate_raid_points_letter() -> None:
    require_files([BRIDGE_CS, SETTINGS_CS, MOD_CS])

    bridge = _read(BRIDGE_CS)
    for needle in (
        "IncidentWorker.SendIncidentLetter",
        "typeof(IncidentWorker_Raid).IsAssignableFrom",
        "MMTSettings.RaidPointsInLetterEnabled",
        "EliteRaidPlus.ThreatGenerationScope",
        "IncidentBatch",
        "OriginalPoints",
        "AdjustedPoints",
        "Target",
        "Compensation",
        "【袭击点数】",
    ):
        if needle not in bridge:
            fail(f"RaidPointsLetterBridge 缺少 {needle}")
    if "using EliteRaidPlus" in bridge:
        fail("ERP 必须保持软依赖反射，禁止 using EliteRaidPlus 编译期硬引用")

    settings = _read(SETTINGS_CS)
    for needle in (
        "public bool raidPointsInLetterEnabled = true;",
        '"raidPointsInLetterEnabled"',
        "RaidPointsInLetterEnabled",
        "raidPointsInLetterEnabled = true;",
    ):
        if needle not in settings:
            fail(f"MMTSettings 缺少 {needle}")

    mod = _read(MOD_CS)
    if "ref s.raidPointsInLetterEnabled" not in mod:
        fail("设置面板缺少 raidPointsInLetterEnabled 勾选框")

    print("raid_points_letter: OK")


SUITES = {"raid_points_letter": validate_raid_points_letter}
