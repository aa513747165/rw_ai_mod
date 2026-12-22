#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""IOK（MANA ODYSSEY: MARTIAL ARTS UNLIMITED）兼容整合静态验证
（mmt-martial-compat-design.md；新链，由 tools/validate_new.py 自动发现）：

- 硬依赖：About.xml modDependency/loadAfter 含 hito.isekaioverkill；csproj 引用 IsekaiOverkill.dll；
- 桥三件套存在且挂点齐全：MartialBridge（Temper XP 钩子）/MartialPointsBridge（洞察四件套）/
  MartialStageGate（StageCapFor 门禁），均已在 MyModeTestMod 注册；
- 页签放行：ManaColonistRng.ItabVisiblePostfix 含 HasMartialAwakening；
- 体术突破：ManaBreakthrough 含 DoMartialBreakthrough；
- 星座武术觉醒：Isekai 星座注入补丁含 G_Martial 末端叶节点（挂决斗家分支末端锚点、cost 3）与 MMT_Talent_G_Martial hediff，
  IsekaiConstellationBridge 负责解锁时发放该 hediff；
- 星座补丁生成器 --check 幂等。
"""
from __future__ import annotations

import os
import subprocess
import sys

from validate_mod import (
    def_map,
    fail,
    parse_xml,
    require_files,
)

ABOUT_XML = "About/About.xml"
CSPROJ = "Source/MyModeTest/MyModeTest.csproj"
BRIDGE_CS = "Source/MyModeTest/Patches/MartialBridge.cs"
POINTS_CS = "Source/MyModeTest/Patches/MartialPointsBridge.cs"
GATE_CS = "Source/MyModeTest/Patches/MartialStageGate.cs"
RNG_CS = "Source/MyModeTest/Patches/ManaColonistRng.cs"
BREAKTHROUGH_CS = "Source/MyModeTest/Progression/ManaBreakthrough.cs"
ENTRY_CS = "Source/MyModeTest/Core/MyModeTestMod.cs"
PATCH_XML = "1.7/Patches/MMT_Patch_IsekaiConstellation.xml"
HEDIFF_XML = "1.7/Defs/HediffDefs/MMT_Hediffs_Talents.xml"
CONST_BRIDGE_CS = "Source/MyModeTest/Progression/IsekaiConstellationBridge.cs"
GENERATOR = "tools/build_mmt_talent_trees.py"


def _text(path: str) -> str:
    return open(path, encoding="utf-8").read()


def validate_martial() -> None:
    require_files([ABOUT_XML, CSPROJ, BRIDGE_CS, POINTS_CS, GATE_CS,
                   RNG_CS, BREAKTHROUGH_CS, ENTRY_CS, PATCH_XML, HEDIFF_XML, CONST_BRIDGE_CS])

    # ---- 硬依赖接线 ----
    about = _text(ABOUT_XML)
    if about.count("hito.isekaioverkill") < 2:
        fail("About.xml 需同时含 hito.isekaioverkill 的 modDependency 与 loadAfter")
    csproj = _text(CSPROJ)
    for token in ("IsekaiOverkillModPath", "ISEKAIOVERKILL_MOD_PATH",
                  'Reference Include="IsekaiOverkill"'):
        if token not in csproj:
            fail(f"csproj 缺少 {token}")

    # ---- 桥三件套 ----
    bridge = _text(BRIDGE_CS)
    for token in ("IsekaiOverkill.Arts.Body", "Temper", "TemperXpPostfix",
                  "HasMartialAwakening", "MMT_Talent_G_Martial",
                  "MartialStageCap", "TryMartialBreakthrough", "PracticeAtCapTop"):
        if token not in bridge:
            fail(f"MartialBridge.cs 缺少 {token}")
    points = _text(POINTS_CS)
    for token in ('AccessTools.Method(bodyType, "Award")', '"Unlock"', '"Learn"',
                  '"Boost"', '"Create"', '"MigrateLessons"', '"insight"',
                  "AwardSweepPostfix", "DisplayPostfix", "MaterializePrefix",
                  "WriteBackPostfix", "MigrateSweepPostfix", "suppressSweep"):
        if token not in points:
            fail(f"MartialPointsBridge.cs 缺少 {token}")
    gate = _text(GATE_CS)
    for token in ("IsekaiOverkill.Arts.MartialTuning", "StageCapFor", "StageCapForPrefix"):
        if token not in gate:
            fail(f"MartialStageGate.cs 缺少 {token}")
    # 门禁/洞察桥必须依赖桥探测（防 IOK 版本变动后挂错补丁）
    for path, name in ((POINTS_CS, "MartialPointsBridge"), (GATE_CS, "MartialStageGate")):
        if "MartialBridge.Available" not in _text(path):
            fail(f"{name} 必须以 MartialBridge.Available 为挂载前提")

    # ---- 注册 ----
    entry = _text(ENTRY_CS)
    for token in ("MartialBridge.TryPatch(harmony)", "MartialPointsBridge.TryPatch(harmony)",
                  "MartialStageGate.TryPatch(harmony)"):
        if token not in entry:
            fail(f"MyModeTestMod.cs 未注册 {token}")

    # ---- 页签放行 + 体术突破 ----
    if "MartialBridge.HasMartialAwakening(pawn)" not in _text(RNG_CS):
        fail("ManaColonistRng.ItabVisiblePostfix 缺少 HasMartialAwakening 放行")
    bt = _text(BREAKTHROUGH_CS)
    for token in ("DoMartialBreakthrough", "体术突破", "PracticeAtCapTop", "MartialStageCap"):
        if token not in bt:
            fail(f"ManaBreakthrough.cs 缺少 {token}")

    # ---- 星座注入补丁：G_Martial 叶子挂决斗家分支末端、cost 3，解锁发 MMT_Talent_G_Martial hediff ----
    patch_root = parse_xml(PATCH_XML)
    martial_nodes = []
    conns = []
    for op in patch_root.findall("Operation"):
        val = op.find("value")
        if val is None:
            continue
        for li in val.findall("li"):
            nid = li.findtext("nodeId")
            if nid and nid.strip():
                if nid.strip() == "G_Martial":
                    martial_nodes.append((op.findtext("xpath") or "", li))
            elif li.text and "~" in li.text:
                conns.append(li.text.strip())
    if len(martial_nodes) != 1:
        fail("Isekai 星座注入补丁应恰好 1 个 G_Martial 节点（重跑 build_mmt_talent_trees.py）")
    xp, mnode = martial_nodes[0]
    if "PassiveTree_Duelist" not in xp:
        fail(f"G_Martial 应注入决斗家星座 PassiveTree_Duelist，实际 xpath={xp}")
    if (mnode.findtext("cost") or "") != "3":
        fail("G_Martial cost 应为 3")
    degree = sum(1 for c in conns if "G_Martial" in c.split("~"))
    if degree != 1:
        fail(f"G_Martial 必须为叶子节点（注入连线度={degree}）")
    if not any("~G_Martial" in c or c.startswith("G_Martial~") for c in conns):
        fail("G_Martial 缺少与宿主分支末端的连线")

    hediffs = def_map(parse_xml(HEDIFF_XML))
    if "MMT_Talent_G_Martial" not in hediffs:
        fail("MMT_Hediffs_Talents.xml 缺少 MMT_Talent_G_Martial（存档兼容表必须保留）")
    cb = _text(CONST_BRIDGE_CS)
    for token in ('["G_Martial"]', "MartialAwakeningHediff", "pawn.health.AddHediff(hdef)"):
        if token not in cb:
            fail(f"IsekaiConstellationBridge.cs 缺少武术觉醒解锁接线: {token}")

    # ---- 生成器幂等 ----
    env = dict(os.environ)
    env["PYTHONIOENCODING"] = "utf-8"
    proc = subprocess.run([sys.executable, GENERATOR, "--check"],
                          capture_output=True, text=True, encoding="utf-8", env=env)
    if proc.returncode != 0:
        fail("build_mmt_talent_trees.py --check 未通过：\n" + (proc.stdout + proc.stderr)[-2000:])


SUITES = {"martial": validate_martial}
