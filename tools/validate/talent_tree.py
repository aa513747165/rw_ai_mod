#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""星座特殊节点系统静态验证（2026-12-22 起取代旧通用历练树套件）。

校验点：
- 旧 MMT 通用历练树产物/面板/内嵌页文件已删除，C# 源码无 TalentTreeUtil / TalentTreePanel /
  MMT_TalentTreeDef / IsekaiTalentTreeEmbed / Window_MagicPanel 残留引用；
- 生成器 build_mmt_talent_trees.py --check 幂等；
- 注入补丁 1.7/Patches/MMT_Patch_IsekaiConstellation.xml：17 个特殊节点（17 MO 亲和，武术随 MO 亲和同步解锁），
  挂在原生对应树度=1 的非 Start 末端锚点外侧、自身为叶子（度=1），坐标不压原生节点、图标存在；
- C# IsekaiConstellationBridge.cs 门禁/效果/统一历练池物化写回/洗点联动回退 MO 与 IOK/旧档迁移接线齐全；
- PawnProgress.cs 点池字段、奇偶点数、旧档迁移、gizmo 直达原生星座窗口；
- 旧被动 Hediff 存档兼容表与公会世界图标仍完整。
"""
from __future__ import annotations

import json
import math
import os
import re
import subprocess
import sys
import xml.etree.ElementTree as ET

from validate_mod import ROOT, fail, require_files

PATCH_XML = os.path.join(ROOT, "1.7/Patches/MMT_Patch_IsekaiConstellation.xml")
MAPPING_JSON = os.path.join(ROOT, "tools/data/mmt_talent_tree_mapping.json")
GENERATOR = os.path.join(ROOT, "tools/build_mmt_talent_trees.py")
HEDIFFS_XML = os.path.join(ROOT, "1.7/Defs/HediffDefs/MMT_Hediffs_Talents.xml")
SITE_XML = os.path.join(ROOT, "1.7/Defs/WorldObjectDefs/MMT_WorldObjects_GuildQuest.xml")
TEX_DIR = os.path.join(ROOT, "1.7/Textures")
SOURCE_DIR = os.path.join(ROOT, "Source/MyModeTest")
BRIDGE_CS = os.path.join(SOURCE_DIR, "Progression/IsekaiConstellationBridge.cs")
PROGRESS_CS = os.path.join(SOURCE_DIR, "Progression/PawnProgress.cs")
LEVEL_BRIDGE_CS = os.path.join(SOURCE_DIR, "Progression/IsekaiLevelBridge.cs")
QUEST_CS = os.path.join(SOURCE_DIR, "Quests/GuildQuest.cs")
ISEKAI = os.environ.get("ISEKAILEVELING_MOD_PATH", r"D:\steamcmd\steamapps\workshop\content\294100\3657580708")
ISEKAI_TREES_DIR = os.path.join(ISEKAI, "Defs/PassiveTrees")
ISEKAI_TEX_DIR = os.path.join(ISEKAI, "Textures")

REMOVED_FILES = [
    "1.7/Defs/TalentDefs/MMT_Talents_General.xml",
    "Source/MyModeTest/Progression/TalentTreeDef.cs",
    "Source/MyModeTest/Progression/TalentTreeWindow.cs",
    "Source/MyModeTest/Progression/MagicPanelWindow.cs",
    "Source/MyModeTest/Progression/IsekaiTalentTreeEmbed.cs",
]

BANNED_CSHARP_TOKENS = (
    "TalentTreeUtil", "TalentTreePanel", "MMT_TalentTreeDef", "TalentNodeRecord",
    "IsekaiTalentTreeEmbed", "Window_TalentTree", "Window_MagicPanel",
)


def _read(path: str) -> str:
    with open(path, encoding="utf-8") as f:
        return f.read()


def validate_talent_tree():
    require_files([
        os.path.relpath(p, ROOT) for p in
        [PATCH_XML, MAPPING_JSON, GENERATOR, HEDIFFS_XML, SITE_XML, BRIDGE_CS, PROGRESS_CS, LEVEL_BRIDGE_CS, QUEST_CS]
    ])

    for rel in REMOVED_FILES:
        if os.path.isfile(os.path.join(ROOT, rel)):
            fail(f"旧通用历练树文件应已删除: {rel}")

    # 全 C# 源码扫描旧框架符号残留
    for dirpath, _dirs, files in os.walk(SOURCE_DIR):
        for fn in files:
            if fn.endswith(".cs"):
                text = _read(os.path.join(dirpath, fn))
                for tok in BANNED_CSHARP_TOKENS:
                    if tok in text:
                        fail(f"{os.path.relpath(os.path.join(dirpath, fn), ROOT)} 残留旧天赋树符号: {tok}")

    # 生成器幂等
    env = dict(os.environ, PYTHONIOENCODING="utf-8")
    proc = subprocess.run([sys.executable, GENERATOR, "--check"],
                          capture_output=True, text=True, encoding="utf-8", env=env)
    if proc.returncode != 0:
        fail("build_mmt_talent_trees.py --check 未通过：\n" + (proc.stdout + proc.stderr)[-2000:])

    # 解析 Isekai 原生树
    native_nodes_by_def = {}
    native_adj_by_def = {}
    all_native_ids = set()
    for fn in os.listdir(ISEKAI_TREES_DIR):
        if not fn.endswith(".xml"):
            continue
        for tr in ET.parse(os.path.join(ISEKAI_TREES_DIR, fn)).getroot():
            dn = tr.findtext("defName")
            nodes = {li.findtext("nodeId"): (float(li.findtext("x")), float(li.findtext("y")), li.findtext("nodeType"))
                     for li in tr.find("nodes").findall("li")}
            adj = {k: set() for k in nodes}
            for c in tr.find("connections").findall("li"):
                a, b = c.text.split("~")
                adj[a].add(b)
                adj[b].add(a)
            native_nodes_by_def[dn] = nodes
            native_adj_by_def[dn] = adj
            all_native_ids.update(nodes.keys())

    mapping = json.load(open(MAPPING_JSON, encoding="utf-8"))
    spec = mapping.get("constellation") or {}
    map_nodes = {n["nodeId"]: n for n in spec.get("nodes", [])}
    if len(map_nodes) != 17 or len(spec.get("nodes", [])) != 17:
        fail(f"mapping constellation.nodes 应为 17 个不重复 MO 亲和节点，实际 {len(spec.get('nodes', []))}")

    # 解析补丁 XML（按 Operation 的 xpath 归属目标树）
    patch_root = ET.parse(PATCH_XML).getroot()
    added_nodes = {}  # nid -> (tree_def, cost, x, y, icon)
    added_edges = []
    for op in patch_root.findall("Operation"):
        if op.attrib.get("Class") != "PatchOperationAdd":
            fail("补丁只允许 PatchOperationAdd 操作")
        xp = op.findtext("xpath") or ""
        m = re.match(r'^/Defs/IsekaiLeveling\.SkillTree\.PassiveTreeDef\[defName="([^"]+)"\]/(nodes|connections)$', xp)
        if not m:
            fail(f"补丁 xpath 非法: {xp}")
        tree_def, target_field = m.group(1), m.group(2)
        if tree_def not in native_nodes_by_def:
            fail(f"补丁目标 PassiveTreeDef 在 Isekai 中不存在: {tree_def}")
        val = op.find("value")
        for li in (list(val) if val is not None else []):
            if target_field == "nodes":
                nid = li.findtext("nodeId")
                if not nid or nid in added_nodes or nid in all_native_ids:
                    fail(f"补丁 nodeId 为空/重复/撞原生 ID: {nid}")
                added_nodes[nid] = (
                    tree_def, int(li.findtext("cost") or 0),
                    float(li.findtext("x")), float(li.findtext("y")), li.findtext("icon") or "",
                )
                if li.findtext("nodeType") != "Keystone":
                    fail(f"{nid}: 注入节点 nodeType 应为 Keystone")
                if li.find("bonuses") is None or len(li.find("bonuses")) != 0:
                    fail(f"{nid}: 觉醒节点 bonuses 应为空列表 <bonuses />")
            else:
                conn = (li.text or "").strip()
                parts = conn.split("~")
                if len(parts) != 2:
                    fail(f"非法连线: {conn}")
                added_edges.append((parts[0], parts[1]))

    if set(added_nodes) != set(map_nodes):
        fail(f"补丁节点集合与 mapping 不一致: {sorted(set(added_nodes) ^ set(map_nodes))}")

    for nid, mn in map_nodes.items():
        tree_def, cost, px, py, icon = added_nodes[nid]
        tdn = f"PassiveTree_{mn['treeClass']}"
        if tree_def != tdn:
            fail(f"{nid}: 注入树 {tree_def} 与 mapping 期望 {tdn} 不符")
        if cost != int(mn["cost"]) or not (2 <= cost <= 4):
            fail(f"{nid}: cost 不符 ({cost} vs mapping {mn['cost']})")
        if not icon.startswith("SkillTree/Icons/") or not os.path.isfile(os.path.join(ISEKAI_TEX_DIR, icon + ".png")):
            fail(f"{nid}: 图标在 Isekai Textures 下不存在: {icon}")

        # 连线必须恰好一条，且连向 mapping 指定 anchor
        my_edges = [e for e in added_edges if nid in e]
        if len(my_edges) != 1:
            fail(f"{nid}: 注入连线数应为 1（叶子），实际 {len(my_edges)}")
        e0 = my_edges[0]
        other = e0[1] if e0[0] == nid else e0[0]
        anc = mn["anchor"]
        if other != anc:
            fail(f"{nid}: 注入连线另一端 {other} 应为 mapping 锚点 {anc}")

        # 原生锚点须为度=1 的非 Start 叶节点；注入后锚点度=2、新节点度=1
        n_nodes = native_nodes_by_def[tree_def]
        n_adj = native_adj_by_def[tree_def]
        if anc not in n_nodes or n_nodes[anc][2] == "Start" or len(n_adj[anc]) != 1:
            fail(f"{nid}: 锚点 {anc} 非原生度=1 非 Start 末端叶节点")
        ax, ay, _ = n_nodes[anc]
        dist_anchor = math.hypot(px - ax, py - ay)
        if abs(dist_anchor - float(spec.get("stepDistance", 2.0))) > 0.08:
            fail(f"{nid}: 距锚点距离 {dist_anchor:.2f} 偏离延伸步长 2.0")
        for other_id, (ox, oy, _) in n_nodes.items():
            if other_id == anc:
                continue
            d = math.hypot(px - ox, py - oy)
            if d < 1.5:
                fail(f"{nid} ({px},{py}) 与原生节点 {other_id} 距离过近 ({d:.2f})")

    # 全图原生 + 注入后自原生 Start 全连通（任意注入点不应成孤岛）
    for tree_def, n_nodes in native_nodes_by_def.items():
        own_added = {nid for nid, v in added_nodes.items() if v[0] == tree_def}
        valid_ids = set(n_nodes) | own_added
        adj = {k: set(v) for k, v in native_adj_by_def[tree_def].items()}
        for nid in own_added:
            adj[nid] = set()
        for a, b in added_edges:
            if a in valid_ids and b in valid_ids:
                adj[a].add(b)
                adj[b].add(a)
        start = next(k for k, v in n_nodes.items() if v[2] == "Start")
        seen = {start}
        q = [start]
        while q:
            cur = q.pop(0)
            for nb in adj.get(cur, ()):
                if nb not in seen:
                    seen.add(nb)
                    q.append(nb)
        expect = set(n_nodes) | {nid for nid, v in added_nodes.items() if v[0] == tree_def}
        if expect - seen:
            fail(f"{tree_def}: 注入后仍有节点从原生 Start 不可达: {sorted(expect - seen)}")

    # C# 接线核对
    cs = _read(BRIDGE_CS)
    for token in (
        "SpecialNodes", "ManaOdysseyBridge.GrantAffinity", "MartialAwakeningHediff",
        "ForceUnlockNode", "constellationUnlocks", "ReconcileRemovedSpecials", "MigrateLegacyTalentTree",
        "availablePoints", "talentPoints", "TryUnlockChain", "FullRespec", "ResetToFresh",
        "OnLevelUp", "RetroactiveGrant", "CompUseEffect_StarFragment", "Window_SkillTree",
        "CheckSpecialGate", "AttunedCount", "AffinitySlots",
        "RevokeMartialAwakening", "RevokeNodeAffinity", "DemoteMageIfNoAttuned",
        "mmtGrantedMage", "BeginRespecOrResetOp", "EndRespecOrResetOp",
    ):
        if token not in cs:
            fail(f"IsekaiConstellationBridge.cs 缺少: {token}")
    for stale in ("BeginPreservingOp", "EnsureLedgerRestored", "s_preservedCost"):
        if stale in cs:
            fail(f"IsekaiConstellationBridge.cs 仍残留旧洗点保留逻辑: {stale}")

    mo_bridge = _read(os.path.join(SOURCE_DIR, "Patches/ManaOdysseyBridge.cs"))
    for token in ("RevokeNodeAffinity", "DemoteMageIfNoAttuned", "attuned.RemoveAll", "DivergentsOf(baseKey)"):
        if token not in mo_bridge:
            fail(f"ManaOdysseyBridge.cs 缺少洗点回退 MO 方法/接线: {token}")

    martial_bridge = _read(os.path.join(SOURCE_DIR, "Patches/MartialBridge.cs"))
    for token in ("RevokeMartialAwakening", "schools", "BodyType, \"Respec\"", "RemoveHediff(h)"):
        if token not in martial_bridge:
            fail(f"MartialBridge.cs 缺少洗点回退 IOK 接线: {token}")

    progress = _read(PROGRESS_CS)
    for token in (
        "public const int MaxLevel = int.MaxValue;", "level % 2 == 0 ? 2 : 1",
        "constellationUnlocks", "mmtGrantedMage", "isekaiConstellationMigrated", "MigrateLegacyTalentTree",
        "SyncPoolForPawn", "new IsekaiLeveling.UI.Window_SkillTree(pawn)",
        "talentPoints", "MMT_Perk_Masterwork",
    ):
        if token not in progress:
            fail(f"PawnProgress.cs 缺少: {token}")

    lb = _read(LEVEL_BRIDGE_CS)
    if "DevAddLevel" not in lb or "SyncLevelToIsekai" not in lb:
        fail("IsekaiLevelBridge.cs 等级同步接缝缺失")

    hediffs_text = _read(HEDIFFS_XML)
    if "<defName>MMT_Talent_G_Martial</defName>" not in hediffs_text or "<MeleeHitChance>1</MeleeHitChance>" not in hediffs_text:
        fail("MMT_Hediffs_Talents.xml 缺少带命中加成的 MMT_Talent_G_Martial")

    for name in ("Isekai_Expedition", "Isekai_Hunt", "Isekai_Raid"):
        if not os.path.isfile(os.path.join(TEX_DIR, "UI/TalentTree/World", name + ".png")):
            fail(f"公会站点世界图标缺失: UI/TalentTree/World/{name}.png")

    quest_cs = _read(QUEST_CS)
    for token in ("class QuestPart_MMTHunt", "class GameComponent_GuildQuests",
                  "class SitePartWorker_MMT_GuildHunt", "CheckCompletion"):
        if token not in quest_cs:
            fail(f"GuildQuest.cs 缺少: {token}")

    print(f"talent_tree: OK（Isekai 星座注入 {len(added_nodes)} 个特殊节点，统一历练池与洗点 MO/IOK 回退已接线）")


SUITES = {"talent_tree": validate_talent_tree}
