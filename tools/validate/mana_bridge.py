#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Mana Odyssey 软兼容接入静态验证（mmt-mo-magic-panel-design.md §十；2026-12-02 修订）。

校验点：
1. MMT_ClassToken 挂 CompProperties_ManaSlotTune（maxExtraSlots ≤ 5）与
   CompProperties_ManaBreakthrough（升阶突破），无职业 comp 残留；
2. mapping JSON 的 moAffinity 节点：key 全在 17 个 MO 基础亲和白名单、不与 perk/effects 共存、
   nodeId 前缀 G_MO_、cost 2..4；moSpells 段已随历练亲和树移除（不得再出现）；
3. 生成物 MMT_Talents_General.xml 的 moAffinity 标签集合与 mapping 一致；
4. 连线完整性：17 个亲和节点均有邻接线，且各支路中间节点 >= 6（散状星座布局，2026-12-03 起 G_MO0 中枢节点取消）；
5. 历练亲和树（MMTGeneral MO 镜像）移除扫描：Source/1.7/1.7 Languages 中无 MMTGeneral /
   ManaTreeInject / ManaTreeSync / MO_Affinity_MMTGeneral 残留，镜像三件套文件不存在；
6. ROM 残留扫描：1.7/Defs 与 Source 无 MMT_Abilities_RoM/MMT_Hediffs_RoMClasses/PawnClass 等引用。
"""
from __future__ import annotations

import json
import os
import re
import xml.etree.ElementTree as ET

from validate_mod import ROOT, fail, require_files

TOKEN_XML = os.path.join(ROOT, "1.7/Defs/ThingDefs_Items/MMT_Items_ClassToken.xml")
MAPPING_JSON = os.path.join(ROOT, "tools/data/mmt_talent_tree_mapping.json")
GENERAL_XML = os.path.join(ROOT, "1.7/Defs/TalentDefs/MMT_Talents_General.xml")
DEFS_DIR = os.path.join(ROOT, "1.7/Defs")
PATCHES_DIR = os.path.join(ROOT, "1.7/Patches")
LANG_DIR = os.path.join(ROOT, "1.7/Languages")
SOURCE_DIR = os.path.join(ROOT, "Source/MyModeTest")

# 历练亲和树移除（2026-12-02）：以下文件不得再存在
REMOVED_FILES = [
    "1.7/Defs/MagicTreeDefs/MMT_MagicTree_General.xml",
    "1.7/Defs/SpellDefs/MMT_Spells_General.xml",
    "1.7/Defs/HediffDefs/MMT_Hediffs_ManaSpells.xml",
    "Source/MyModeTest/Patches/ManaTreeInject.cs",
    "Source/MyModeTest/Patches/ManaTreeSync.cs",
]

MO_BASE_AFFINITIES = {
    "Fire", "Water", "Earth", "Wind",
    "Wood", "Lightning", "Cloud", "Explosion", "Metal", "Ice", "Blood",
    "Light", "Dark", "Star", "Time", "Death", "AntiMagic",
}

BRIDGE_CS = [
    "Source/MyModeTest/Patches/ManaOdysseyBridge.cs",
    "Source/MyModeTest/Patches/ManaColonistRng.cs",
    "Source/MyModeTest/Patches/ManaStageGate.cs",
    "Source/MyModeTest/Patches/ManaBridgeDebug.cs",
    "Source/MyModeTest/Patches/ManaPointsBridge.cs",
    "Source/MyModeTest/Progression/ManaSlotTune.cs",
    "Source/MyModeTest/Progression/ManaBreakthrough.cs",
    "Source/MyModeTest/Progression/MagicPanelWindow.cs",
]


def _read(path: str) -> str:
    with open(path, encoding="utf-8") as f:
        return f.read()


def validate_mana_bridge() -> None:
    require_files([os.path.relpath(p, ROOT) for p in [TOKEN_XML, MAPPING_JSON, GENERAL_XML]] + BRIDGE_CS)

    # 1. ClassToken：调谐 comp + 突破 comp + 无职业 comp 残留
    token = _read(TOKEN_XML)
    if "MyModeTest.CompProperties_ManaSlotTune" not in token:
        fail("MMT_ClassToken 未挂 CompProperties_ManaSlotTune")
    if "MyModeTest.CompProperties_ManaBreakthrough" not in token:
        fail("MMT_ClassToken 未挂 CompProperties_ManaBreakthrough（升阶突破，需求 4）")
    m = re.search(r"<maxExtraSlots>(\d+)</maxExtraSlots>", token)
    if not m or not (1 <= int(m.group(1)) <= 5):
        fail("MMT_ClassToken maxExtraSlots 应在 1..5")
    for residue in ("CompProperties_ClassMentor", "CompClassMentor"):
        if residue in token:
            fail(f"MMT_ClassToken 存在职业 comp 残留: {residue}")

    # 2. mapping JSON moAffinity 节点规则
    mapping = json.load(open(MAPPING_JSON, encoding="utf-8"))
    g = mapping["generalTree"]
    if g.get("moSpells"):
        fail("mapping JSON 不得再含 moSpells 段（历练亲和树已移除）")
    mo_nodes = {}
    for n in g["nodes"]:
        key = n.get("moAffinity")
        if not key:
            continue
        nid = n["nodeId"]
        if key not in MO_BASE_AFFINITIES:
            fail(f"{nid}: moAffinity '{key}' 不在 MO 基础亲和白名单")
        if n.get("perk") or n.get("effects"):
            fail(f"{nid}: moAffinity 不得与 perk/effects 共存")
        if not nid.startswith("G_MO_"):
            fail(f"{nid}: moAffinity 节点 nodeId 应以 G_MO_ 前缀")
        cost = int(n.get("cost", 1))
        if not (2 <= cost <= 4):
            fail(f"{nid}: moAffinity 节点 cost 应在 2..4，实际 {cost}")
        mo_nodes[nid] = key
    if len(mo_nodes) != 17:
        fail(f"moAffinity 节点应为 17 个（全 MO 基础亲和），实际 {len(mo_nodes)}")
    if set(mo_nodes.values()) != MO_BASE_AFFINITIES:
        fail(f"moAffinity 覆盖不全：缺 {sorted(MO_BASE_AFFINITIES - set(mo_nodes.values()))}")

    # 3. 生成物 moAffinity 集合与 mapping 一致
    gen = ET.parse(GENERAL_XML).getroot()
    gen_mo = sorted(t.text for t in gen.iter("moAffinity"))
    if gen_mo != sorted(mo_nodes.values()):
        fail(f"生成物 moAffinity 与 mapping 不一致：{gen_mo} vs {sorted(mo_nodes.values())}（需重跑生成器）")

    # 4. 连线完整性：17 个亲和节点均有邻接线，且支路中间节点 >= 6（散状星座布局，2026-12-03）
    node_ids = {n["nodeId"] for n in g["nodes"]}
    adj = {}
    for conn in g["connections"]:
        a, _, b = conn.partition("~")
        adj.setdefault(a, []).append(b)
        adj.setdefault(b, []).append(a)
    for nid in mo_nodes:
        if nid not in adj:
            fail(f"{nid}: 亲和节点无邻接线")
    # 支路深度：从 G_Start BFS，觉醒节点深度-1 = 中间节点数
    depth = {"G_Start": 0}
    queue = ["G_Start"]
    while queue:
        cur = queue.pop(0)
        for nxt in adj.get(cur, []):
            if nxt not in depth:
                depth[nxt] = depth[cur] + 1
                queue.append(nxt)
    for nid in mo_nodes:
        if depth.get(nid, 0) - 1 < 6:
            fail(f"{nid}: 支路中间节点不足 6 个（路径深度 {depth.get(nid, -1)}）")

    # 5. 历练亲和树移除扫描（2026-12-02：MMTGeneral 镜像已整体下线）
    for rel in REMOVED_FILES:
        if os.path.isfile(os.path.join(ROOT, rel)):
            fail(f"历练亲和树残留文件应删除: {rel}")
    mirror_patterns = ("MMTGeneral", "ManaTreeInject", "ManaTreeSync", "MO_Affinity_MMTGeneral")
    for base, exts in ((DEFS_DIR, (".xml",)), (PATCHES_DIR, (".xml",)),
                       (LANG_DIR, (".xml",)), (SOURCE_DIR, (".cs",))):
        for dirpath, _dirs, files in os.walk(base):
            for fn in files:
                if not fn.endswith(exts):
                    continue
                text = _read(os.path.join(dirpath, fn))
                for pat in mirror_patterns:
                    if pat in text:
                        fail(f"历练亲和树残留：{os.path.relpath(os.path.join(dirpath, fn), ROOT)} 引用 {pat}")

    # 6. ROM 残留扫描（Def/Patch XML 与 C# 源码）
    residue_patterns = (
        "MMT_Abilities_RoM", "MMT_Hediffs_RoMClasses", "MMT_Hediffs_ClassSystem",
        "MMT_Projectiles_RoM", "MMT_GameConditions_RoM", "MMT_Sounds_RoM", "MMT_Flecks_RoM",
        "MMT_Buildings_RoMSummons", "MMT_ClassMentor", "MMT_AttuneClass", "MMT_Misc_ClassSystem",
        "PawnClassUtil", "ClassAbilityEffects", "CompMMTSummonTurret", "MMT_ClassDefOf",
    )
    for base, exts in ((DEFS_DIR, (".xml",)), (PATCHES_DIR, (".xml",)), (SOURCE_DIR, (".cs",))):
        for dirpath, _dirs, files in os.walk(base):
            for fn in files:
                if not fn.endswith(exts):
                    continue
                text = _read(os.path.join(dirpath, fn))
                for pat in residue_patterns:
                    if pat in text:
                        fail(f"ROM 残留：{os.path.relpath(os.path.join(dirpath, fn), ROOT)} 引用 {pat}")

    # C# 接线
    bridge = _read(os.path.join(ROOT, BRIDGE_CS[0]))
    for token in ("public static bool Available", "GrantAffinity", "DivergentsOf",
                  "StageGateAvailable", "ClampRefinement", "TryBreakthrough", "DevFillStageExperience"):
        if token not in bridge:
            fail(f"ManaOdysseyBridge.cs 缺少: {token}")
    mod = _read(os.path.join(ROOT, "Source/MyModeTest/Core/MyModeTestMod.cs"))
    for token in ("ManaOdysseyBridge.TryInit", "ManaColonistRng.TryPatch",
                  "ManaStageGate.TryPatch", "ManaPointsBridge.TryPatch"):
        if token not in mod:
            fail(f"MyModeTestMod.cs 未注册: {token}")

    print(f"mana_bridge: OK（亲和觉醒 {len(mo_nodes)} 节点，升阶门禁+凭证突破已接线）")


SUITES = {"mana_bridge": validate_mana_bridge}
