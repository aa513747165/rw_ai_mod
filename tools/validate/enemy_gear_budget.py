#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""敌方武器/防具预算随袭击点动态缩放静态验证（由 tools/validate_new.py 自动发现）。"""
from __future__ import annotations

import re
from pathlib import Path

from validate_mod import fail, require_files

PATCH_CS = "Source/MyModeTest/Raid/PawnWeaponBudgetPatch.cs"
SETTINGS_CS = "Source/MyModeTest/Core/MMTSettings.cs"
MOD_CS = "Source/MyModeTest/Core/MyModeTestMod.cs"
RAID_SCALING_CS = "Source/MyModeTest/Progression/RaidThreatScaling.cs"


def _read(path: str) -> str:
    return Path(path).read_text(encoding="utf-8")


def validate_enemy_gear_budget() -> None:
    require_files([PATCH_CS, SETTINGS_CS, MOD_CS, RAID_SCALING_CS])

    patch = _read(PATCH_CS)
    for needle in (
        "nameof(PawnWeaponGenerator.TryGenerateWeaponFor)",
        "nameof(PawnApparelGenerator.GenerateStartingApparelFor)",
        "DefaultThreatPointsNow(map)",
        "ResolveEdlPoints()",
        "float stepPoints = Mathf.Max(1f, MMTSettings.EnemyGearBudgetStepPoints);",
        "1f + (points / stepPoints) * MMTSettings.EnemyGearBudgetStepFactor",
        "factor = 1f;",
        "Faction.OfPlayerSilentFail",
        "HostileTo(player)",
        "Rand.PushState()",
        "Rand.PopState()",
        "kindDef.weaponMoney = new FloatRange",
        "kindDef.apparelMoney = new FloatRange",
        "private static void Finalizer",
        "MMTSettings.EnemyGearBudgetScalingEnabled",
    ):
        if needle not in patch:
            fail(f"PawnWeaponBudgetPatch 缺少 {needle}")

    for stale in (
        "Enabled = false",
        "private const bool Enabled",
        "Patch_LootRollRaider",
        "PawnGroupMakerParms",
        "RaidPointsScopes",
    ):
        if stale in patch:
            fail(f"动态装备预算补丁仍残留旧口径：{stale}")

    raid_scaling = _read(RAID_SCALING_CS)
    for needle in (
        "nameof(StorytellerUtility.DefaultThreatPointsNow)",
        "ProgressionProfile.RaidThreatFactor(map)",
    ):
        if needle not in raid_scaling:
            fail(f"RaidThreatScaling 未把 DefaultThreatPointsNow 接至 EDL 位阶系数：缺 {needle}")

    settings = _read(SETTINGS_CS)
    for needle in (
        "public bool enemyGearBudgetScalingEnabled = true;",
        "public float enemyGearBudgetStepPoints = 1000f;",
        "public float enemyGearBudgetStepFactor = 0.1f;",
        "public float enemyGearBudgetMaxFactor = 5f;",
        '"enemyGearBudgetMaxFactor", 5f',
        '"enemyGearBudgetStepPoints", 1000f',
        '"enemyGearBudgetStepFactor", 0.1f',
        '"enemyGearBudgetScalingEnabled"',
        '"enemyGearBudgetStepPoints"',
        '"enemyGearBudgetStepFactor"',
        '"enemyGearBudgetMaxFactor"',
        "enemyGearBudgetScalingEnabled = true;",
        "enemyGearBudgetStepPoints = 1000f;",
        "enemyGearBudgetStepFactor = 0.1f;",
        "enemyGearBudgetMaxFactor = 5f;",
        "EnemyGearBudgetScalingEnabled",
        "EnemyGearBudgetStepPoints",
        "EnemyGearBudgetStepFactor",
        "EnemyGearBudgetMaxFactor",
    ):
        if needle not in settings:
            fail(f"MMTSettings 缺少 {needle}")

    mod = _read(MOD_CS)
    for needle in (
        "ref s.enemyGearBudgetScalingEnabled",
        "s.enemyGearBudgetStepPoints = list.SliderLabeled",
        "s.enemyGearBudgetStepFactor = list.SliderLabeled",
        "s.enemyGearBudgetMaxFactor = list.SliderLabeled",
    ):
        if needle not in mod:
            fail(f"设置面板缺少 {needle}")

    if "平方根" in settings:
        fail("MMTSettings 仍残留过时文案“平方根”")

    for needle in ("PushSuppress", "PopSuppress", "IsSuppressed", "suppressDepth++", "suppressDepth--"):
        if needle not in patch:
            fail(f"EnemyGearBudgetUtil 缺少抑制机制 {needle}")
    if not re.search(r"if\s*\(\s*suppressDepth\s*>\s*0\s*\)\s*suppressDepth--", patch):
        fail("PopSuppress 缺少 suppressDepth > 0 保护递减")
    if patch.count("EnemyGearBudgetUtil.IsSuppressed") < 2:
        fail("两个补丁 Prefix 未都检查 EnemyGearBudgetUtil.IsSuppressed")
    for cls in ("PawnWeaponBudgetPatch", "PawnApparelBudgetPatch"):
        m_cls = re.search(
            r"class\s+" + cls + r"\b.*?private static void Prefix\(.*?\n        \}",
            patch,
            re.S,
        )
        if not m_cls or "EnemyGearBudgetUtil.IsSuppressed" not in m_cls.group(0):
            fail(f"{cls}.Prefix 未检查 IsSuppressed")

    for prop, field in (
        ("EnemyGearBudgetStepPoints", "enemyGearBudgetStepPoints"),
        ("EnemyGearBudgetStepFactor", "enemyGearBudgetStepFactor"),
        ("EnemyGearBudgetMaxFactor", "enemyGearBudgetMaxFactor"),
    ):
        m_get = re.search(
            r"public static float\s+" + prop + r"\s*\{\s*get\s*\{\s*return\s+Instance\s*!=\s*null\s*\?\s*Mathf\.Clamp\(\s*Instance\."
            + field + r"\s*,\s*([0-9.]+)f?\s*,\s*([0-9.]+)f?\s*\)",
            settings,
        )
        m_slider = re.search(
            r"s\." + field + r"\s*,\s*([0-9.]+)f?\s*,\s*([0-9.]+)f?\s*,",
            mod,
        )
        if not m_get:
            fail(f"{prop} getter 未使用 Mathf.Clamp 或无法解析区间")
        if not m_slider:
            fail(f"{field} 设置滑条上下限无法解析")
        get_range = (float(m_get.group(1)), float(m_get.group(2)))
        slider_range = (float(m_slider.group(1)), float(m_slider.group(2)))
        if get_range != slider_range:
            fail(f"{field} getter 钳制区间 {get_range} 与 UI 滑条区间 {slider_range} 不一致")

    print("enemy_gear_budget: OK")


SUITES = {"enemy_gear_budget": validate_enemy_gear_budget}
