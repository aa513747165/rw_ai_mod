#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Mana Odyssey 软兼容接入静态验证（mmt-mo-magic-panel-design.md §十）。

校验点：
1. MMT_ClassToken 挂 CompProperties_ManaSlotTune（maxExtraSlots ≤ 5），无职业 comp 残留；
2. mapping JSON 的 moAffinity 节点：key 全在 17 个 MO 基础亲和白名单、不与 perk/effects 共存、
   nodeId 前缀 G_MO_、cost 2..4；
3. 生成物 MMT_Talents_General.xml 的 moAffinity 标签集合与 mapping 一致；
4. 连线完整性：G_MO0 存在且 17 个亲和节点均有邻接线；
5. MMT_MagicTree_General.xml / MMT_Spells_General.xml 全部 def 带 MayRequire；
   树 def 的 spell 引用与 SpellDef 文件闭合；links 两端 id 存在且全向上；
6. Keyed 翻译含 MO_Affinity_MMTGeneral；
7. ROM 残留扫描：1.7/Defs 与 Source 无 MMT_Abilities_RoM/MMT_Hediffs_RoMClasses/PawnClass 等引用。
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
TREE_XML = os.path.join(ROOT, "1.7/Defs/MagicTreeDefs/MMT_MagicTree_General.xml")
SPELLS_XML = os.path.join(ROOT, "1.7/Defs/SpellDefs/MMT_Spells_General.xml")
SPELL_HEDIFFS_XML = os.path.join(ROOT, "1.7/Defs/HediffDefs/MMT_Hediffs_ManaSpells.xml")
KEYED_XML = os.path.join(ROOT, "1.7/Languages/ChineseSimplified/Keyed/MMT_ManaBridge.xml")
DEFS_DIR = os.path.join(ROOT, "1.7/Defs")
PATCHES_DIR = os.path.join(ROOT, "1.7/Patches")
SOURCE_DIR = os.path.join(ROOT, "Source/MyModeTest")

MO_PACKAGE = "JellyCreative.AManaOdyssey"
MO_BASE_AFFINITIES = {
    "Fire", "Water", "Earth", "Wind",
    "Wood", "Lightning", "Cloud", "Explosion", "Metal", "Ice", "Blood",
    "Light", "Dark", "Star", "Time", "Death", "AntiMagic",
}

BRIDGE_CS = [
    "Source/MyModeTest/Patches/ManaOdysseyBridge.cs",
    "Source/MyModeTest/Patches/ManaColonistRng.cs",
    "Source/MyModeTest/Patches/ManaTreeInject.cs",
    "Source/MyModeTest/Patches/ManaTreeSync.cs",
    "Source/MyModeTest/Patches/ManaPointsBridge.cs",
    "Source/MyModeTest/Progression/ManaSlotTune.cs",
    "Source/MyModeTest/Progression/MagicPanelWindow.cs",
]


def _read(path: str) -> str:
    with open(path, encoding="utf-8") as f:
        return f.read()


def validate_mana_bridge() -> None:
    require_files([os.path.relpath(p, ROOT) for p in
                   [TOKEN_XML, MAPPING_JSON, GENERAL_XML, TREE_XML, SPELLS_XML, SPELL_HEDIFFS_XML, KEYED_XML]]
                  + BRIDGE_CS)

    # 1. ClassToken：调谐 comp + 无职业 comp 残留
    token = _read(TOKEN_XML)
    if "MyModeTest.CompProperties_ManaSlotTune" not in token:
        fail("MMT_ClassToken 未挂 CompProperties_ManaSlotTune")
    m = re.search(r"<maxExtraSlots>(\d+)</maxExtraSlots>", token)
    if not m or not (1 <= int(m.group(1)) <= 5):
        fail("MMT_ClassToken maxExtraSlots 应在 1..5")
    for residue in ("CompProperties_ClassMentor", "CompClassMentor"):
        if residue in token:
            fail(f"MMT_ClassToken 存在职业 comp 残留: {residue}")

    # 2. mapping JSON moAffinity 节点规则
    mapping = json.load(open(MAPPING_JSON, encoding="utf-8"))
    g = mapping["generalTree"]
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

    # 4. 连线完整性：G_MO0 存在且 17 个亲和节点均有邻接线
    node_ids = {n["nodeId"] for n in g["nodes"]}
    if "G_MO0" not in node_ids:
        fail("通用树缺少亲和觉醒入口 G_MO0（奥术启蒙）")
    adj = set()
    for conn in g["connections"]:
        a, _, b = conn.partition("~")
        adj.add(a)
        adj.add(b)
    for nid in mo_nodes:
        if nid not in adj:
            fail(f"{nid}: 亲和节点无邻接线")

    # 5. MO 树/法术 XML：MayRequire + spell 闭合 + links 全向上 + 整树镜像闭合
    for path, tags in ((TREE_XML, ("ManaOdyssey.MagicTreeDef",)),
                       (SPELLS_XML, ("ManaOdyssey.SpellDef",)),
                       (SPELL_HEDIFFS_XML, ("HediffDef",))):
        root = ET.parse(path).getroot()
        for tag in tags:
            for el in root.findall(tag):
                if el.get("MayRequire") != MO_PACKAGE:
                    fail(f"{os.path.basename(path)}: def {el.findtext('defName')} 缺 MayRequire={MO_PACKAGE}")
    if "生成物" not in _read(TREE_XML):
        fail("MMT_MagicTree_General.xml 应为生成器产出（最终设计：整树镜像，勿手改）")
    spell_defs = {m for m in re.findall(r"<defName>(MMT_Spell_[^<]+)</defName>", _read(SPELLS_XML))}
    tree_root = ET.parse(TREE_XML).getroot()
    tree_def = tree_root.find("ManaOdyssey.MagicTreeDef")
    nodes = {}
    spell_nodes = set()
    for li in tree_def.find("nodes") or []:
        nid = li.findtext("id")
        spell = li.findtext("spell")
        if spell:
            if spell not in spell_defs:
                fail(f"历练树节点 {nid}: spell {spell} 在 MMT_Spells_General.xml 中未定义")
            spell_nodes.add(nid)
        pos = (li.findtext("pos") or "0,0").split(",")
        nodes[nid] = (float(pos[0]), float(pos[1]))
    if tree_def.findtext("affinity") != "MMTGeneral":
        fail("历练树 affinity 应为 MMTGeneral")
    # 整树镜像：MO 树的被动节点集合 == 天赋树主数据节点集合（一棵树，两种渲染）
    mirror_passives = set(nodes) - spell_nodes
    if mirror_passives != node_ids:
        fail(f"MO 镜像与天赋主数据节点集合不一致：缺 {sorted(node_ids - mirror_passives)[:5]}，"
             f"多 {sorted(mirror_passives - node_ids)[:5]}（需重跑生成器）")
    mo_spells = g.get("moSpells") or []
    if {s["nodeId"] for s in mo_spells} != spell_nodes:
        fail("moSpells 与镜像法术节点不一致（需重跑生成器）")
    core_y = float((tree_def.findtext("core") or "0,336").split(",")[1])
    for link in tree_def.find("links") or []:
        parts = (link.text or "").split()
        if len(parts) != 2:
            fail(f"历练树 link 格式错误: {link.text}")
            continue
        a, b = parts
        ya = core_y if a == "core" else nodes.get(a, (None, None))[1]
        yb = core_y if b == "core" else nodes.get(b, (None, None))[1]
        if ya is None or yb is None:
            fail(f"历练树 link 引用未知节点: {link.text}")
        elif yb >= ya:
            fail(f"历练树 link 未向上: {link.text}（{a}.y={ya} → {b}.y={yb}）")

    # 6. Keyed 翻译
    if "MO_Affinity_MMTGeneral" not in _read(KEYED_XML):
        fail("Keyed 缺少 MO_Affinity_MMTGeneral")

    # 7. ROM 残留扫描（Def/Patch XML 与 C# 源码）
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
    for token in ("public static bool Available", "GrantAffinity", "DivergentsOf", "GeneralTreeKey"):
        if token not in bridge:
            fail(f"ManaOdysseyBridge.cs 缺少: {token}")
    mod = _read(os.path.join(ROOT, "Source/MyModeTest/Core/MyModeTestMod.cs"))
    for token in ("ManaOdysseyBridge.TryInit", "ManaColonistRng.TryPatch",
                  "ManaTreeInject.TryPatch", "ManaTreeSync.TryPatch", "ManaPointsBridge.TryPatch"):
        if token not in mod:
            fail(f"MyModeTestMod.cs 未注册: {token}")

    print(f"mana_bridge: OK（亲和觉醒 {len(mo_nodes)} 节点，历练树 {len(nodes)} 节点，法术 {len(spell_defs)} 个）")


SUITES = {"mana_bridge": validate_mana_bridge}
