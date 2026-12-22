#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""IOK（MANA ODYSSEY: MARTIAL ARTS UNLIMITED）兼容整合静态验证
（mmt-martial-compat-design.md；新链，由 tools/validate_new.py 自动发现）：

- 硬依赖：About.xml modDependency/loadAfter 含 hito.isekaioverkill；csproj 引用 IsekaiOverkill.dll；
- 桥三件套存在且挂点齐全：MartialBridge（Temper XP 钩子）/MartialPointsBridge（洞察四件套）/
  MartialStageGate（StageCapFor 门禁），均已在 MyModeTestMod 注册；
- 页签放行：ManaColonistRng.ItabVisiblePostfix 含 HasMartialAwakening；
- 体术突破：ManaBreakthrough 含 DoMartialBreakthrough；
- 天赋树：通用树生成物含 G_Martial 叶子（挂 G_FR3 烈焰淬体之下、深度 7）与 MMT_Talent_G_Martial hediff；
- 天赋树生成器 --check 幂等。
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
TREE_XML = "1.7/Defs/TalentDefs/MMT_Talents_General.xml"
HEDIFF_XML = "1.7/Defs/HediffDefs/MMT_Hediffs_Talents.xml"
GENERATOR = "tools/build_mmt_talent_trees.py"


def _text(path: str) -> str:
    return open(path, encoding="utf-8").read()


def validate_martial() -> None:
    require_files([ABOUT_XML, CSPROJ, BRIDGE_CS, POINTS_CS, GATE_CS,
                   RNG_CS, BREAKTHROUGH_CS, ENTRY_CS, TREE_XML, HEDIFF_XML])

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

    # ---- 天赋树生成物：G_Martial 叶子挂 G_FR3 之下、深度 7、hediff 生成 ----
    tree_root = parse_xml(TREE_XML)
    node_ids = []
    conns = []
    for li in tree_root.iter("li"):
        nid = li.findtext("nodeId")
        if nid and nid.strip():
            node_ids.append(nid.strip())
        elif li.text and "~" in li.text:
            conns.append(li.text.strip())
    if "G_Martial" not in node_ids:
        fail("通用树生成物缺少 G_Martial 节点（重跑 build_mmt_talent_trees.py）")
    if "G_FR3~G_Martial" not in conns and "G_Martial~G_FR3" not in conns:
        fail("通用树缺少 G_FR3~G_Martial 连线（武术觉醒须挂烈焰淬体之下）")
    # 深度校验：BFS 自 G_Start
    adj = {}
    for c in conns:
        a, b = c.split("~")
        adj.setdefault(a, []).append(b)
        adj.setdefault(b, []).append(a)
    depth = {"G_Start": 0}
    queue = ["G_Start"]
    while queue:
        u = queue.pop(0)
        for v in adj.get(u, []):
            if v not in depth:
                depth[v] = depth[u] + 1
                queue.append(v)
    if depth.get("G_Martial", 0) < 7:
        fail("G_Martial 深度 %s < 7（与亲和叶同级要求）" % depth.get("G_Martial"))
    hediffs = def_map(parse_xml(HEDIFF_XML))
    if "MMT_Talent_G_Martial" not in hediffs:
        fail("MMT_Hediffs_Talents.xml 缺少 MMT_Talent_G_Martial（重跑生成器）")

    # ---- 生成器幂等 ----
    env = dict(os.environ)
    env["PYTHONIOENCODING"] = "utf-8"
    proc = subprocess.run([sys.executable, GENERATOR, "--check"],
                          capture_output=True, text=True, encoding="utf-8", env=env)
    if proc.returncode != 0:
        fail("build_mmt_talent_trees.py --check 未通过：\n" + (proc.stdout + proc.stderr)[-2000:])


SUITES = {"martial": validate_martial}
