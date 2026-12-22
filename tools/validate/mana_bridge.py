#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Mana Odyssey 软兼容接入静态验证（mmt-mo-magic-panel-design.md §十；2026-12-02 修订）。

校验点：
1. MMT_ClassToken 挂 CompProperties_ManaSlotTune（maxExtraSlots ≤ 5）与
   CompProperties_ManaBreakthrough（升阶突破），无职业 comp 残留；
2. mapping JSON 的 moAffinity 节点：key 全在 17 个 MO 基础亲和白名单、不与 perk/effects 共存、
   nodeId 前缀 G_MO_、cost 2..4；moSpells 段已随历练亲和树移除（不得再出现）；
3. 注入补丁 1.7/Patches/MMT_Patch_IsekaiConstellation.xml 的 17 个亲和节点集合与 mapping 一致，
   且 IsekaiConstellationBridge.cs 的 SpecialNodes 表 moAffinity 映射一致；
4. 分支末端规则：每个亲和节点挂在指定原生树分支末端锚点（原生度=1、非 Start），自身为叶子，
   且锚点在原生树中距该树 Start 的深度 >= 6；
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
PATCH_XML = os.path.join(ROOT, "1.7/Patches/MMT_Patch_IsekaiConstellation.xml")
ISEKAI_TREES_DIR = os.environ.get(
    "ISEKAILEVELING_MOD_PATH", r"D:\steamcmd\steamapps\workshop\content\294100\3657580708"
) + "/Defs/PassiveTrees"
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
    "Source/MyModeTest/Progression/IsekaiConstellationBridge.cs",
]


def _read(path: str) -> str:
    with open(path, encoding="utf-8") as f:
        return f.read()


def validate_mana_bridge() -> None:
    require_files([os.path.relpath(p, ROOT) for p in [TOKEN_XML, MAPPING_JSON, PATCH_XML]] + BRIDGE_CS)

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
    if "generalTree" in mapping:
        fail("mapping JSON 不得再含 generalTree 段（旧通用历练树已移除）")
    g = mapping.get("constellation") or {}
    if g.get("moSpells"):
        fail("mapping JSON 不得再含 moSpells 段（历练亲和树已移除）")
    mo_nodes = {}
    mo_meta = {}
    for n in g.get("nodes", []):
        key = n.get("moAffinity")
        if not key:
            continue
        nid = n["nodeId"]
        if key not in MO_BASE_AFFINITIES:
            fail(f"{nid}: moAffinity '{key}' 不在 MO 基础亲和白名单")
        if n.get("martial"):
            fail(f"{nid}: moAffinity 不得与 martial 共存")
        if not nid.startswith("G_MO_"):
            fail(f"{nid}: moAffinity 节点 nodeId 应以 G_MO_ 前缀")
        cost = int(n.get("cost", 1))
        if not (2 <= cost <= 4):
            fail(f"{nid}: moAffinity 节点 cost 应在 2..4，实际 {cost}")
        mo_nodes[nid] = key
        mo_meta[nid] = n
    if len(mo_nodes) != 17:
        fail(f"moAffinity 节点应为 17 个（全 MO 基础亲和），实际 {len(mo_nodes)}")
    if set(mo_nodes.values()) != MO_BASE_AFFINITIES:
        fail(f"moAffinity 覆盖不全：缺 {sorted(MO_BASE_AFFINITIES - set(mo_nodes.values()))}")

    # Isekai 原生 12 树索引（只读）
    native_by_class = {}
    native_def_to_class = {}
    for fn in os.listdir(ISEKAI_TREES_DIR):
        if not fn.endswith(".xml"):
            continue
        for tr in ET.parse(os.path.join(ISEKAI_TREES_DIR, fn)).getroot():
            tc = tr.findtext("treeClass")
            dn = tr.findtext("defName")
            native_def_to_class[dn] = tc
            nodes = {li.findtext("nodeId"): li.findtext("nodeType") for li in tr.find("nodes").findall("li")}
            adj = {k: set() for k in nodes}
            for c in tr.find("connections").findall("li"):
                a, b = c.text.split("~")
                adj[a].add(b)
                adj[b].add(a)
            start = next(k for k, t in nodes.items() if t == "Start")
            depth = {start: 0}
            q = [start]
            while q:
                cur = q.pop(0)
                for nxt in adj[cur]:
                    if nxt not in depth:
                        depth[nxt] = depth[cur] + 1
                        q.append(nxt)
            native_by_class[tc] = {"adj": adj, "types": nodes, "depth": depth, "defName": dn}

    # 3. 注入补丁节点集合与 mapping 一致 + C# SpecialNodes 映射一致
    patch_root = ET.parse(PATCH_XML).getroot()
    patch_nodes = {}
    patch_conns = []
    for op in patch_root.findall("Operation"):
        xp = op.findtext("xpath") or ""
        val = op.find("value")
        if val is None:
            continue
        for li in val.findall("li"):
            if li.find("nodeId") is not None:
                nid = li.findtext("nodeId")
                patch_nodes[nid] = (xp, int(li.findtext("cost") or 0))
            elif li.text and "~" in li.text:
                patch_conns.append(li.text.strip())

    expected_ids = set(mo_nodes) | {"G_Martial"}
    if set(patch_nodes) != expected_ids:
        fail(f"补丁注入节点集合不符：{sorted(set(patch_nodes) ^ expected_ids)}")

    cs_special = _read(os.path.join(ROOT, "Source/MyModeTest/Progression/IsekaiConstellationBridge.cs"))
    cs_mo = {}
    for m in re.finditer(r'\["([^"]+)"\]\s*=\s*new ConstellationSpecialNode\s*\{[^}]*moAffinity\s*=\s*(?:"([^"]+)"|null)', cs_special):
        cs_mo[m.group(1)] = m.group(2)
    for nid, key in mo_nodes.items():
        if cs_mo.get(nid) != key:
            fail(f"C# SpecialNodes[{nid}] moAffinity 不符：{cs_mo.get(nid)} vs {key}")
    if cs_mo.get("G_Martial") is not None or "G_Martial" not in cs_mo:
        fail("C# SpecialNodes 缺少 moAffinity=null 的 G_Martial 条目")

    # 4. 分支末端叶节点与原生路径深度校验
    for nid, n in mo_meta.items():
        tc = n.get("treeClass")
        anc = n.get("anchor")
        if tc not in native_by_class:
            fail(f"{nid}: 未知 treeClass {tc}")
            continue
        nt = native_by_class[tc]
        if anc not in nt["adj"]:
            fail(f"{nid}: 锚点 {anc} 不在 {tc} 原生树中")
            continue
        if nt["types"][anc] == "Start" or len(nt["adj"][anc]) != 1:
            fail(f"{nid}: 锚点 {anc} 必须是原生非 Start 末端叶节点（邻居数={len(nt['adj'][anc])}）")
        if nt["depth"].get(anc, 0) < 6:
            fail(f"{nid}: 锚点 {anc} 距原生 Start 深度 {nt['depth'].get(anc, 0)} < 6，不在深分支末端")
        xp, cost = patch_nodes[nid]
        if f'defName="{nt["defName"]}"' not in xp:
            fail(f"{nid}: 补丁 XPath 目标树 defName 不符：{xp}")
        if cost != int(n.get("cost", 1)):
            fail(f"{nid}: 补丁 cost {cost} 与 mapping 不一致")
        if f"{anc}~{nid}" not in patch_conns and f"{nid}~{anc}" not in patch_conns:
            fail(f"{nid}: 补丁缺少与锚点 {anc} 的连线")
        deg = sum(1 for c in patch_conns if nid in c.split("~"))
        if deg != 1:
            fail(f"{nid}: 注入节点必须是叶子（注入连线度={deg}，期望 1）")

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
