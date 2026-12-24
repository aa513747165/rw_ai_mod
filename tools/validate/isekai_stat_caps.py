#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Isekai 属性爆炸防卡顿上限（敌我同规）静态校验，由 tools/validate_new.py 自动发现：

- IsekaiStatCapBridge 存在且覆盖六维 MaxStatCap 下发/全派系周期钳制（不含 IsPlayerPoolPawn 派系过滤，
  保证敌人 NPC 同规）、FinalizeValue 最终属性帽（Priority.Last，覆盖 1.7 在 FinalizeValue 内执行的 StatPart）、HealthScale/非压缩部位生命帽、
  远程射程帽、机械体/驯服生物线性倍率帽、迷宫压缩怪豁免；
- 位阶特质 MarketValue 因子 XPath 补丁覆盖 10 档 Isekai_Rank_* 且目标值均为 1.0；
- MMTSettings 字段、ExposeData、ResetToDefaults、静态属性齐全，MyModeTestMod 设置 UI/WriteSettings/构造应用接线齐全。
"""
from __future__ import annotations

import re

from validate_mod import fail, parse_xml, require_files

BRIDGE_CS = "Source/MyModeTest/Progression/IsekaiStatCapBridge.cs"
LEVEL_BRIDGE_CS = "Source/MyModeTest/Progression/IsekaiLevelBridge.cs"
STAT_BRIDGE_CS = "Source/MyModeTest/Progression/IsekaiStatPointBridge.cs"
SETTINGS_CS = "Source/MyModeTest/Core/MMTSettings.cs"
MOD_CS = "Source/MyModeTest/Core/MyModeTestMod.cs"
PATCH_XML = "1.7/Patches/MMT_Patch_IsekaiStatCaps.xml"

FIELDS = [
    ("isekaiStatCapEnabled", "IsekaiStatCapEnabled"),
    ("isekaiMaxStat", "IsekaiMaxStat"),
    ("isekaiMaxMoveSpeed", "IsekaiMaxMoveSpeed"),
    ("isekaiMaxWorkSpeedGlobal", "IsekaiMaxWorkSpeedGlobal"),
    ("isekaiMaxMiningSpeed", "IsekaiMaxMiningSpeed"),
    ("isekaiMaxHealthScale", "IsekaiMaxHealthScale"),
    ("isekaiMaxBodyPartHealth", "IsekaiMaxBodyPartHealth"),
    ("isekaiMaxPawnMarketValue", "IsekaiMaxPawnMarketValue"),
    ("isekaiMaxRangedRange", "IsekaiMaxRangedRange"),
    ("isekaiMaxMeleeDamageFactor", "IsekaiMaxMeleeDamageFactor"),
    ("isekaiMinIncomingDamageFactor", "IsekaiMinIncomingDamageFactor"),
    ("isekaiMaxNaturalArmor", "IsekaiMaxNaturalArmor"),
]

RANKS = ["F", "E", "D", "C", "B", "A", "S", "SS", "SSS", "Nation"]


def _read(path: str) -> str:
    with open(path, encoding="utf-8") as f:
        return f.read()


def validate_isekai_stat_caps() -> None:
    require_files([BRIDGE_CS, LEVEL_BRIDGE_CS, STAT_BRIDGE_CS, SETTINGS_CS, MOD_CS, PATCH_XML])

    b = _read(BRIDGE_CS)
    for token in ("MaxStatCap", "ClampSixStats", "nameof(StatWorker.FinalizeValue)", "ref float val", "VeryLastPriority",
                  "nameof(StatWorker.GetValue)", "Patch_IsekaiCap_GetValueFinal", "ApplyStatCaps",
                  "StatDefOf.MoveSpeed", "StatDefOf.WorkSpeedGlobal", "StatDefOf.MiningSpeed",
                  "StatDefOf.MarketValue", "StatDefOf.MeleeDamageFactor", "HealthScale", "GetMaxHealth",
                  "AdjustedRange", "MechScalingSystem", "GetMechHealthMultiplier", "GetMechDamageMultiplier",
                  "GetMechArmorOffset", "GetMechRangedMult", "GetCreatureRangedMult",
                  "MobRankComponent", "IsekaiComponent.CompTickRare", "Game.FinalizeInit",
                  "MazeCompression.GetLevel(pawn)", "IsekaiStatCapEnabled",
                  "StatDefOf.IncomingDamageFactor", "StatDefOf.ArmorRating_Sharp", "StatDefOf.ArmorRating_Blunt",
                  "Thing_TakeDamage_Patch", "Patch_IsekaiTakeDamageMeleeCancel", "IsMeleeDamageInfo",
                  "MobRankUtility.GetRankDamageMultiplier"):
        if token not in b:
            fail(f"IsekaiStatCapBridge.cs 缺少要素: {token}")
    m_prio = re.search(r"VeryLastPriority\s*=\s*(-\d+)", b)
    if not m_prio or int(m_prio.group(1)) >= 0:
        fail("VeryLastPriority 应为负整数（晚于其它 Mod 的 Priority.Last=0 执行）")
    if "IsPlayerPoolPawn" in b:
        fail("IsekaiStatCapBridge.cs 不应按 IsPlayerPoolPawn 过滤钳制对象：敌人 NPC 也必须受六维上限约束")

    lb = _read(LEVEL_BRIDGE_CS)
    if "ResetToNewborn(" in lb or "ic.DevAddLevel(" in lb:
        fail("IsekaiLevelBridge.cs 不得再用 ResetToNewborn/DevAddLevel 同步镜像等级")
    if "IsekaiStatCapBridge.ClampSixStats" not in lb:
        fail("IsekaiLevelBridge.cs 等级同步须同步执行六维上限钳制")

    sb = _read(STAT_BRIDGE_CS)
    if "autoDistributeStats = false" not in sb:
        fail("IsekaiStatPointBridge.cs DevAddLevel 守卫须临时关闭 autoDistributeStats 防满 cap 空转")

    ms = _read(SETTINGS_CS)
    for field, prop in FIELDS:
        for needle in (field, f"Scribe_Values.Look(ref {field},", prop):
            if needle not in ms:
                fail(f"MMTSettings.cs 缺少设置项接线: {needle}")

    mc = _read(MOD_CS)
    for token in ("【Isekai 属性上限", "IsekaiStatCapBridge.ApplySettings()", "public override void WriteSettings()",
                  "isekaiMaxStat", "isekaiMaxMeleeDamageFactor", "isekaiMinIncomingDamageFactor", "isekaiMaxNaturalArmor"):
        if token not in mc:
            fail(f"MyModeTestMod.cs 缺少设置 UI/应用接线: {token}")

    root = parse_xml(PATCH_XML)
    ops = root.findall("Operation")
    found = {}
    for op in ops:
        xp = (op.findtext("xpath") or "").strip()
        val = (op.findtext("value/MarketValue") or "").strip()
        for r in RANKS:
            if f'defName="Isekai_Rank_{r}"' in xp:
                found[r] = val
    expected = {r: "1.0" for r in RANKS}
    if found != expected:
        fail(f"{PATCH_XML} 须把 10 档 Isekai_Rank_* 的 MarketValue 因子全部改为 1.0，实际 {found}")

    print("isekai_stat_caps: OK")


SUITES = {"isekai_stat_caps": validate_isekai_stat_caps}
