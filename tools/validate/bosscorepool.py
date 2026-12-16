#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Boss 核心血池静态验证（新链，由 tools/validate_new.py 自动发现）：
非 GCF Boss（召唤兽×11 / MO 召唤生物 / 世界 Boss 熔火元素领主）血条=唯一真实血量，
部位打穿不再致死。校验 comp 定义、三处 XML 挂载点与血量读取统一口径。"""
from __future__ import annotations

from validate_mod import (
    def_map,
    fail,
    parse_xml,
    require_files,
)

CS_FILE = "Source/MyModeTest/Quests/BossCorePool.cs"
RACE_XML = "1.7/Defs/ThingDefs_Races/MMT_Races_FireElemental.xml"
SUMMONS_PATCH = "1.7/Patches/MMT_Patch_SummonsBoss.xml"
MO_PATCH = "1.7/Patches/MMT_Patch_MOSummonBoss.xml"

POOL_COMP = "MyModeTest.CompProperties_MMTBossCorePool"
GATE = "<requireMonsterFaction>true</requireMonsterFaction>"

# 读取点统一走 MMTBossCorePoolUtil.HealthPercent 的文件
UTIL_CALL_SITES = [
    "Source/MyModeTest/Quests/BossHud.cs",
    "Source/MyModeTest/Quests/WorldBoss.cs",
    "Source/MyModeTest/Quests/EliteAffix.cs",
    "Source/MyModeTest/Rpg/WeaponEnhance.cs",
    "Source/MyModeTest/SummonBoss/SummonBossAI.cs",
]


def validate_bosscorepool() -> None:
    require_files([CS_FILE, RACE_XML, SUMMONS_PATCH, MO_PATCH] + UTIL_CALL_SITES)

    # ---- C#：comp + 统一口径工具 + 三个补丁（伤害记账/死亡门控/倒地门控） ----
    cs = open(CS_FILE, encoding="utf-8").read()
    for token in (
        "class CompProperties_MMTBossCorePool",
        "class CompMMTBossCorePool",
        "class MMTBossCorePoolUtil",
        "class MMT_BossCorePoolDamagePatch",
        "class MMT_BossCorePoolShouldBeDeadPatch",
        "class MMT_BossCorePoolShouldBeDownedPatch",
        "HarmonyPriority(Priority.Low)",
        "requireMonsterFaction",
        "poolFactor",
        "FoundationDestroyed",
    ):
        if token not in cs:
            fail(f"BossCorePool.cs 缺少 {token}")

    # ---- 世界 Boss 种族：MMT_FireElementalLord 直挂血池 comp（小怪不得挂） ----
    races = def_map(parse_xml(RACE_XML))
    lord = races.get("MMT_FireElementalLord")
    if lord is None:
        fail("缺少 ThingDef MMT_FireElementalLord")
    comps = lord.find("comps")
    if comps is None or not any(li.get("Class") == POOL_COMP for li in comps.findall("li")):
        fail("MMT_FireElementalLord 缺少核心血池 comp")
    lesser = races.get("MMT_FireElementalLesser")
    if lesser is not None:
        lesser_comps = lesser.find("comps")
        if lesser_comps is not None and any(
            li.get("Class") == POOL_COMP for li in lesser_comps.findall("li")
        ):
            fail("MMT_FireElementalLesser 不得挂核心血池 comp（小怪非 Boss）")

    # ---- 召唤兽补丁：11 只 race 逐一挂血池 comp，且全带魔物派系门禁 ----
    summons_text = open(SUMMONS_PATCH, encoding="utf-8").read()
    if summons_text.count(POOL_COMP) != 11:
        fail(f"{SUMMONS_PATCH} 中核心血池 comp 应为 11 处，实际 {summons_text.count(POOL_COMP)} 处")
    if summons_text.count(GATE) != 11:
        fail(f"{SUMMONS_PATCH} 中 requireMonsterFaction 门禁应为 11 处，实际 {summons_text.count(GATE)} 处")

    # ---- MO 补丁：MO_SummonBase（继承到 58 只）+ 顶阶 7 只（自带 comps 覆盖继承）共 8 处 ----
    mo_text = open(MO_PATCH, encoding="utf-8").read()
    if mo_text.count(POOL_COMP) != 8:
        fail(f"{MO_PATCH} 中核心血池 comp 应为 8 处（MO_SummonBase+顶阶 7），实际 {mo_text.count(POOL_COMP)} 处")
    if mo_text.count(GATE) != 8:
        fail(f"{MO_PATCH} 中 requireMonsterFaction 门禁应为 8 处，实际 {mo_text.count(GATE)} 处")

    # ---- 血量读取统一口径 ----
    for path in UTIL_CALL_SITES:
        if "MMTBossCorePoolUtil.HealthPercent" not in open(path, encoding="utf-8").read():
            fail(f"{path} 未使用 MMTBossCorePoolUtil.HealthPercent 统一血量口径")


SUITES = {"bosscorepool": validate_bosscorepool}
