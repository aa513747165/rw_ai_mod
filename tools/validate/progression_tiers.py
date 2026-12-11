#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""统一难度位阶表校验（mmt-progression-difficulty-design.md §2.4/§6.4/§7.5）。

校验点：
- 位阶 XML 字段完备（tierIndex/minEDL/区间/系数/奖励/词缀参数），tierIndex 0~8 连续；
- EDL 区间连续无空洞（minEDL 严格递增），覆盖 0 起点；
- combatPower 区间与 BossPool.AutoScanMinCombatPower（150）衔接（A 段下限 = 150）；
- 词缀门槛与词缀 XML 的 minTierIndex 衔接（A=5 起出现词缀）；
- 经验曲线常量与 PawnProgress.cs 一致（MaxLevel=200，公式 100+8×n^1.25）；
- 设置项（difficultyLevelWeight/difficultyFactor）在 MMTSettings.cs 四处齐全；
- ProgressionProfile.cs 关键实现接线齐全。
"""
from __future__ import annotations

import re
from pathlib import Path

from validate_mod import assert_equal, child_text, def_map, fail, parse_xml, require_files

TIERS_XML = "1.7/Defs/Misc/MMT_ProgressionTiers.xml"
PROFILE_CS = "Source/MyModeTest/Progression/ProgressionProfile.cs"
PROGRESS_CS = "Source/MyModeTest/Progression/PawnProgress.cs"
SETTINGS_CS = "Source/MyModeTest/Core/MMTSettings.cs"
BOSSPOOL_CS = "Source/MyModeTest/Quests/BossPool.cs"

EXPECTED_RANKS = ["F", "E", "D", "C", "B", "A", "S", "SS", "SSS"]
# (minEDL, threatFactor, bossBudget, xpReward) —— threatFactor 线性 0.5（F）→ 2.0（SSS）
EXPECTED_TABLE = [
    (0, 0.5, 0.0, 200),
    (4, 0.69, 0.3, 800),
    (11, 0.88, 0.6, 1800),
    (21, 1.06, 0.9, 3200),
    (34, 1.25, 1.2, 5000),
    (51, 1.44, 1.5, 7200),
    (72, 1.63, 1.8, 9800),
    (98, 1.81, 2.2, 12800),
    (127, 2.0, 2.6, 16200),
]

# (lootEnhanceChance, lootMaxLevel, lootEnchantChance) —— 敌人装备掷点参数（mmt-progression-difficulty-design.md §4.4）
EXPECTED_LOOT = [
    (0.10, 3, 0.0),
    (0.15, 3, 0.0),
    (0.20, 3, 0.0),
    (0.25, 3, 0.0),
    (0.30, 3, 0.0),
    (0.35, 6, 0.35),
    (0.40, 9, 0.40),
    (0.45, 9, 0.45),
    (0.50, 12, 0.50),
]


def _read(path: str) -> str:
    return Path(path).read_text(encoding="utf-8")


def _float(text: str) -> float:
    return float(text.strip())


def validate_progression_tiers() -> None:
    require_files([TIERS_XML, PROFILE_CS, PROGRESS_CS, SETTINGS_CS, BOSSPOOL_CS])

    defs = def_map(parse_xml(TIERS_XML))
    if len(defs) != 9:
        fail(f"位阶表应有 9 条，实有 {len(defs)} 条")

    prev_edl = -1.0
    prev_index = -1
    for i, rank in enumerate(EXPECTED_RANKS):
        node = defs.get(f"MMT_Tier_{rank}")
        if node is None:
            fail(f"缺少位阶 MMT_Tier_{rank}")
            continue
        exp_edl, exp_threat, exp_boss, exp_xp = EXPECTED_TABLE[i]
        assert_equal(child_text(node, "tierIndex"), str(i), f"{rank} tierIndex")
        if _float(child_text(node, "minEDL")) != exp_edl:
            fail(f"{rank} minEDL: 期望 {exp_edl}，实际 {child_text(node, 'minEDL')}")
        if _float(child_text(node, "threatFactor")) != exp_threat:
            fail(f"{rank} threatFactor: 期望 {exp_threat}，实际 {child_text(node, 'threatFactor')}")
        if _float(child_text(node, "bossBudgetFactor")) != exp_boss:
            fail(f"{rank} bossBudgetFactor: 期望 {exp_boss}，实际 {child_text(node, 'bossBudgetFactor')}")
        assert_equal(child_text(node, "xpReward"), str(exp_xp), f"{rank} xpReward")
        # EDL 区间连续无空洞：minEDL 严格递增
        edl = _float(child_text(node, "minEDL"))
        if edl <= prev_edl:
            fail(f"minEDL 必须严格递增：{rank}({edl}) 不大于上一档({prev_edl})")
        prev_edl = edl
        # tierIndex 连续
        index = int(child_text(node, "tierIndex"))
        if index != prev_index + 1:
            fail(f"tierIndex 必须 0~8 连续：{rank} 为 {index}")
        prev_index = index
        # combatPower 区间
        cp = child_text(node, "combatPowerRange")
        m = re.fullmatch(r"(\d+(?:\.\d+)?)~(\d+(?:\.\d+)?)", cp)
        if m is None:
            fail(f"{rank} combatPowerRange 格式应为 min~max：{cp}")
        elif float(m.group(1)) >= float(m.group(2)):
            fail(f"{rank} combatPowerRange 下限应小于上限：{cp}")
        # 词缀参数字段存在
        for field in ("affixChance", "affixCountRange", "eliteGuardChance"):
            if not child_text(node, field):
                fail(f"{rank} 缺少 {field}")
        # 敌人装备掷点三字段
        exp_enh, exp_maxlv, exp_ench = EXPECTED_LOOT[i]
        if _float(child_text(node, "lootEnhanceChance")) != exp_enh:
            fail(f"{rank} lootEnhanceChance: 期望 {exp_enh}，实际 {child_text(node, 'lootEnhanceChance')}")
        assert_equal(child_text(node, "lootMaxLevel"), str(exp_maxlv), f"{rank} lootMaxLevel")
        if _float(child_text(node, "lootEnchantChance")) != exp_ench:
            fail(f"{rank} lootEnchantChance: 期望 {exp_ench}，实际 {child_text(node, 'lootEnchantChance')}")
        # 附魔门槛：位阶 < A 恒 0
        if i < 5 and _float(child_text(node, "lootEnchantChance")) != 0.0:
            fail(f"{rank} lootEnchantChance 应为 0（位阶 A 前无附魔）")

    # combatPower 区间与 BossPool.AutoScanMinCombatPower 衔接：A 段下限 = 150
    bosspool = _read(BOSSPOOL_CS)
    m = re.search(r"AutoScanMinCombatPower\s*=\s*(\d+(?:\.\d+)?)f", bosspool)
    if m is None:
        fail("BossPool.cs 缺少 AutoScanMinCombatPower 常量")
    else:
        a_min = child_text(defs["MMT_Tier_A"], "combatPowerRange").split("~")[0]
        assert_equal(a_min, m.group(1), "A 段 combatPower 下限 = BossPool.AutoScanMinCombatPower")

    # 词缀门槛衔接：A 段（tierIndex 5）起词缀概率 > 0
    for rank in ("F", "E", "D", "C", "B"):
        assert_equal(child_text(defs[f"MMT_Tier_{rank}"], "affixChance"), "0", f"{rank} affixChance（A 前无词缀）")

    # 经验曲线常量一致性（§6.4 方案 B：上限 200，100+8×n^1.25）
    progress = _read(PROGRESS_CS)
    if not re.search(r"MaxLevel\s*=\s*200\b", progress):
        fail("PawnProgress.cs MaxLevel 应为 200（方案 B）")
    for token in ("100f", "8f", "1.25", "BuildXpTable", "XpForLevel"):
        if token not in progress:
            fail(f"PawnProgress.cs 缺少曲线常量/方法: {token}")

    # 设置项齐全（字段≥3 处：声明/重置/ExposeData；便捷读取属性≥1 处）
    settings = _read(SETTINGS_CS)
    for token in ("difficultyLevelWeight", "difficultyFactor"):
        if settings.count(token) < 3:
            fail(f"MMTSettings.cs 设置项出现次数不足: {token}")
    for token in ("DifficultyLevelWeight", "DifficultyFactor"):
        if token not in settings:
            fail(f"MMTSettings.cs 缺少便捷读取: {token}")

    # ProgressionProfile 关键实现接线
    profile = _read(PROFILE_CS)
    for token in ("MMT_ProgressionTierDef", "ColonyLevel", "SquadLevel", "WealthLevel", "RawEDL",
                  "GameComponent_Progression", "TierForEDL",
                  "AverageEDL", "SampleNow", "RaidThreatFactor",
                  "lootEnhanceChance", "lootMaxLevel", "lootEnchantChance"):
        if token not in profile:
            fail(f"ProgressionProfile.cs 缺少: {token}")

    print("progression_tiers: OK")


SUITES = {"progression_tiers": validate_progression_tiers}
