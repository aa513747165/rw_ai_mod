#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Boss 单核心部件身体体系静态验证（由 tools/validate_new.py 自动发现）。

2026-12-17 起非 GCF Boss 统一走单核心部件身体 MMT_Body_BossCore（唯一部件=总血条，
护甲/减伤/治疗走原版原生结算）+ DefModExtension_MMTBossKernel 门控（核心缺毁=唯一死法、不倒地），
核心血池 Comp（CompMMTBossCorePool）整体退役。

校验点：
- 共享身体 BodyDef/BodyPartDef 存在且 tags/groups 齐全；
- BossKernel.cs 门控补丁与标记类存在；
- 核心血池 Comp 在 C#/XML/校验脚本中零残留。
"""
from __future__ import annotations

import glob
import os

from validate_mod import child_text, fail, parse_xml, require_files

BODY_XML = "1.7/Defs/Bodies/MMT_Bodies_BossCore.xml"
KERNEL_CS = "Source/MyModeTest/Quests/BossKernel.cs"

# 核心部件 tags：全部 vital 容量源
EXPECTED_TAGS = [
    "ConsciousnessSource", "BreathingSource", "BloodPumpingSource",
    "BloodFiltrationSource", "MetabolismSource", "MovingLimbCore",
    "ManipulationLimbCore", "EatingSource", "TalkingSource",
    "HearingSource", "SightSource",
]

# 核心记录 groups：全部 Boss 近战 tools 用到的部件组（缺一则该 Boss 近战丢失）
EXPECTED_GROUPS = [
    "FrontLeftLeg", "FrontRightLeg", "FrontLeftPaw", "FrontRightPaw",
    "HeadAttackTool", "Teeth", "LeftHand", "RightHand", "Feet",
]


def _text(path: str) -> str:
    return open(path, encoding="utf-8").read()


def validate_bosskernel() -> None:
    require_files([BODY_XML, KERNEL_CS])

    # ---- 共享身体：BodyPartDef hitPoints/tags + BodyDef 单核心记录 groups ----
    root = parse_xml(BODY_XML)
    part = None
    body = None
    for el in root:
        if el.tag == "BodyPartDef" and child_text(el, "defName") == "MMT_BossCorePart":
            part = el
        if el.tag == "BodyDef" and child_text(el, "defName") == "MMT_Body_BossCore":
            body = el
    if part is None:
        fail("缺少 BodyPartDef MMT_BossCorePart")
    if child_text(part, "hitPoints") != "1000":
        fail("MMT_BossCorePart hitPoints 应为 1000（生成器换算基准）")
    if child_text(part, "permanentInjuryChanceFactor") != "0":
        fail("MMT_BossCorePart 必须 permanentInjuryChanceFactor=0（疤痕会永久削减总血上限）")
    tags = [li.text for li in part.find("tags") or []]
    for t in EXPECTED_TAGS:
        if t not in tags:
            fail(f"MMT_BossCorePart tags 缺少 {t}")
    if body is None:
        fail("缺少 BodyDef MMT_Body_BossCore")
    core = body.find("corePart")
    if core is None or core.find("parts") is not None:
        fail("MMT_Body_BossCore 必须为单核心部件（corePart 无子部件）")
    if child_text(core, "def") != "MMT_BossCorePart":
        fail("MMT_Body_BossCore corePart 应指向 MMT_BossCorePart")
    groups = [li.text for li in core.find("groups") or []]
    for g in EXPECTED_GROUPS:
        if g not in groups:
            fail(f"MMT_Body_BossCore 核心 groups 缺少 {g}（Boss 近战 tools 部件组）")

    # ---- 门控补丁：标记类 + ShouldBeDead/ShouldBeDowned 双门控 ----
    cs = _text(KERNEL_CS)
    for token in ("class DefModExtension_MMTBossKernel", "class MMTBossKernelUtil",
                  '"ShouldBeDead"', '"ShouldBeDowned"', "CoreDestroyed"):
        if token not in cs:
            fail(f"BossKernel.cs 缺少 {token}")

    # ---- 核心血池退役：C#/XML/校验脚本零残留 ----
    for pattern in ("Source/MyModeTest/**/*.cs", "1.7/**/*.xml"):
        for path in glob.glob(pattern, recursive=True):
            if "MMTBossCorePool" in _text(path):
                fail(f"核心血池已退役，{path} 不应再引用 MMTBossCorePool")
    if os.path.exists("Source/MyModeTest/Quests/BossCorePool.cs"):
        fail("BossCorePool.cs 应已删除")
    if os.path.exists("tools/validate/bosscorepool.py"):
        fail("tools/validate/bosscorepool.py 应已删除")

    print("bosskernel: OK")


SUITES = {"bosskernel": validate_bosskernel}
