#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""MMT 星座特殊节点生成器（2026-12-22 起取代旧通用历练树生成器）。

原 MMT 通用历练树（MMT_Talents_General.xml，109 个被动 + 17 亲和）已整体移除；
MO 亲和与武术觉醒改为直接注入 Isekai 12 棵原生星座树（PassiveTreeDef）语义匹配的分支末端。

输入（唯一人工维护点）：
  - tools/data/mmt_talent_tree_mapping.json 的 constellation 段（nodeId/label/description/icon/cost/
    moAffinity 或 martial/treeClass/anchor）
  - Isekai 只读原生源文件 3657580708/Defs/PassiveTrees/*.xml（校验锚点存在、度=1 的末端叶节点、
    计算延伸坐标、校验与全部原生节点不重叠、nodeId 不与原生冲突）

产出（生成物，勿手改）：
  - 1.7/Patches/MMT_Patch_IsekaiConstellation.xml（XPath PatchOperationAdd 注入 nodes 与 connections）

不产出也不删除：
  - 1.7/Defs/HediffDefs/MMT_Hediffs_Talents.xml 保留不动（旧存档已挂载的被动 hediff 引用不丢失、避免红字；
    其中 MMT_Talent_G_Martial 继续作为武术觉醒凭证由 IsekaiConstellationBridge 发放）。
  - 1.7/Textures/UI/TalentTree/World/* 世界图标仍供公会委托站点使用，节点 UI 贴图不再使用。

用法：
  python tools/build_mmt_talent_trees.py          # 落盘
  python tools/build_mmt_talent_trees.py --check  # 只校验不落盘（幂等）
"""
from __future__ import annotations

import json
import math
import os
import sys
import xml.etree.ElementTree as ET
from xml.sax.saxutils import escape

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TALENT_JSON = os.path.join(ROOT, "tools/data/mmt_talent_tree_mapping.json")
LEGACY_HEDIFFS_XML = os.path.join(ROOT, "1.7/Defs/HediffDefs/MMT_Hediffs_Talents.xml")
OUT_PATCH_XML = os.path.join(ROOT, "1.7/Patches/MMT_Patch_IsekaiConstellation.xml")
ISEKAI = os.environ.get("ISEKAILEVELING_MOD_PATH", r"D:\steamcmd\steamapps\workshop\content\294100\3657580708")
ISEKAI_TREES_DIR = os.path.join(ISEKAI, "Defs/PassiveTrees")
ISEKAI_ICONS_DIR = os.path.join(ISEKAI, "Textures/SkillTree/Icons")

MO_BASE_AFFINITIES = {
    "Fire", "Water", "Earth", "Wind",
    "Wood", "Lightning", "Cloud", "Explosion", "Metal", "Ice", "Blood",
    "Light", "Dark", "Star", "Time", "Death", "AntiMagic",
}

# 树输出顺序（与 Isekai 页签习惯一致）
TREE_ORDER = [
    "Knight", "Mage", "Paladin", "Sage", "Ranger", "Duelist",
    "Crafter", "Leader", "Survivor", "Berserker", "Alchemist", "Beastmaster",
]

MIN_DIST_OTHER = 1.5
MIN_DIST_SPECIAL = 1.8


def err(msg: str):
    print("[FAIL] " + msg, file=sys.stderr)
    sys.exit(1)


def fmt(v: float) -> str:
    s = f"{v:.2f}".rstrip("0").rstrip(".")
    return "0" if s in ("", "-0") else s


def load_isekai_trees():
    if not os.path.isdir(ISEKAI_TREES_DIR):
        err(f"Isekai PassiveTrees 目录不存在: {ISEKAI_TREES_DIR}")
    trees = {}
    all_ids = set()
    for fn in os.listdir(ISEKAI_TREES_DIR):
        if not fn.endswith(".xml"):
            continue
        root = ET.parse(os.path.join(ISEKAI_TREES_DIR, fn)).getroot()
        for tr in root:
            if tr.tag != "IsekaiLeveling.SkillTree.PassiveTreeDef":
                continue
            tc = tr.findtext("treeClass")
            def_name = tr.findtext("defName")
            nodes = {}
            nodes_el = tr.find("nodes")
            for li in (list(nodes_el) if nodes_el is not None else []):
                nid = li.findtext("nodeId")
                nodes[nid] = (
                    float(li.findtext("x") or 0),
                    float(li.findtext("y") or 0),
                    li.findtext("nodeType") or "Minor",
                )
                all_ids.add(nid)
            adj = {k: [] for k in nodes}
            conns_el = tr.find("connections")
            for c in (list(conns_el) if conns_el is not None else []):
                if not c.text or "~" not in c.text:
                    continue
                a, b = [p.strip() for p in c.text.split("~", 1)]
                if a in adj and b in adj:
                    adj[a].append(b)
                    adj[b].append(a)
            trees[tc] = {"defName": def_name, "nodes": nodes, "adj": adj}
    return trees, all_ids


def build_patch_text() -> str:
    with open(TALENT_JSON, encoding="utf-8") as f:
        mapping = json.load(f)
    spec = mapping.get("constellation") or {}
    entries = spec.get("nodes") or []
    step = float(spec.get("stepDistance", 2.0))

    trees, all_native_ids = load_isekai_trees()
    seen_ids = set()
    mo_keys = []
    martial_count = 0
    planned = {}  # nodeId -> (treeClass, anchor, x, y, entry)

    for e in entries:
        nid = e.get("nodeId")
        tc = e.get("treeClass")
        anc = e.get("anchor")
        if not nid or nid in seen_ids or nid in all_native_ids:
            err(f"nodeId 为空/重复/与原生冲突: {nid}")
        seen_ids.add(nid)
        if tc not in trees:
            err(f"{nid}: 未知 Isekai treeClass {tc}")
        t = trees[tc]
        if anc not in t["nodes"]:
            err(f"{nid}: 锚点 {anc} 不存在于 {tc} 树")
        neighbors = t["adj"][anc]
        if len(neighbors) != 1 or t["nodes"][anc][2] == "Start":
            err(f"{nid}: 锚点 {anc} 必须是度=1 的非 Start 分支末端叶节点，实际邻居 {neighbors}")
        ax, ay, _ = t["nodes"][anc]
        nx, ny = t["nodes"][neighbors[0]][0], t["nodes"][neighbors[0]][1]
        dx, dy = ax - nx, ay - ny
        length = math.hypot(dx, dy)
        if length < 1e-4:
            err(f"{nid}: 锚点 {anc} 与其前置 {neighbors[0]} 坐标重合，无法计算延伸方向")
        px = round(ax + step * dx / length, 2)
        py = round(ay + step * dy / length, 2)

        for other_id, (ox, oy, _) in t["nodes"].items():
            if other_id == anc:
                continue
            d = math.hypot(px - ox, py - oy)
            if d < MIN_DIST_OTHER:
                err(f"{nid} 坐标 ({px},{py}) 距原生节点 {other_id} 过近 ({d:.2f} < {MIN_DIST_OTHER})")
        for other_nid, (otc, _, opx, opy, _) in planned.items():
            if otc == tc and math.hypot(px - opx, py - opy) < MIN_DIST_SPECIAL:
                err(f"{nid} 与同树特殊节点 {other_nid} 距离过近")
        planned[nid] = (tc, anc, px, py, e)

        cost = int(e.get("cost", 1))
        if not (2 <= cost <= 4):
            err(f"{nid}: 觉醒节点 cost 应在 2..4，实际 {cost}")
        icon = e.get("icon") or ""
        icon_name = icon[len("SkillTree/Icons/"):] if icon.startswith("SkillTree/Icons/") else ""
        if not icon_name or not os.path.isfile(os.path.join(ISEKAI_ICONS_DIR, icon_name + ".png")):
            err(f"{nid}: 图标在 Isekai Textures 下不存在: {icon}")

        mo = e.get("moAffinity")
        if mo:
            mo_keys.append(mo)
            if mo not in MO_BASE_AFFINITIES:
                err(f"{nid}: moAffinity {mo} 不在 MO 基础 17 亲和白名单")
        elif e.get("martial"):
            martial_count += 1
            if nid != "G_Martial":
                err(f"{nid}: martial 觉醒节点 nodeId 应为 G_Martial")
        else:
            err(f"{nid}: 必须配置 moAffinity 或 martial=true")

    if sorted(mo_keys) != sorted(MO_BASE_AFFINITIES) or len(mo_keys) != 17:
        err(f"MO 亲和节点集合不等于基础 17 亲和: {mo_keys}")
    if martial_count != 1:
        err(f"武术觉醒节点应恰好 1 个，实际 {martial_count}")
    if not os.path.isfile(LEGACY_HEDIFFS_XML) or "MMT_Talent_G_Martial" not in open(LEGACY_HEDIFFS_XML, encoding="utf-8").read():
        err("1.7/Defs/HediffDefs/MMT_Hediffs_Talents.xml 缺少 MMT_Talent_G_Martial（旧档兼容与武术觉醒凭证必须保留）")

    lines = [
        '<?xml version="1.0" encoding="utf-8"?>',
        "<!--",
        "  生成物：tools/build_mmt_talent_trees.py 由 tools/data/mmt_talent_tree_mapping.json 生成，请勿手改。",
        "  向 Isekai 12 棵原生星座树（PassiveTreeDef）对应主题分支末端追加 MMT 特殊节点：",
        "  17 个 MO 亲和觉醒（moAffinity）+ 1 个武术觉醒（G_Martial）。节点均为叶子（Keystone 外观），",
        "  效果/门禁由 Source/MyModeTest/Progression/IsekaiConstellationBridge.cs 按 nodeId 驱动；",
        "  bonuses 留空（纯觉醒效果节点），点数走 Isekai availablePoints 与 MMT talentPoints 同一历练池。",
        "-->",
        "<Patch>",
    ]
    for tc in TREE_ORDER:
        group = [planned[k] for k in sorted(planned) if planned[k][0] == tc]
        if not group:
            continue
        tree_def = trees[tc]["defName"]
        base_xpath = f"/Defs/IsekaiLeveling.SkillTree.PassiveTreeDef[defName=\"{tree_def}\"]"
        lines.append('  <Operation Class="PatchOperationAdd">')
        lines.append(f"    <xpath>{base_xpath}/nodes</xpath>")
        lines.append("    <value>")
        for _, _, px, py, e in group:
            lines.append("      <li>")
            lines.append(f"        <nodeId>{escape(e['nodeId'])}</nodeId>")
            lines.append(f"        <label>{escape(e['label'])}</label>")
            lines.append(f"        <description>{escape(e['description'])}</description>")
            lines.append("        <nodeType>Keystone</nodeType>")
            lines.append(f"        <icon>{escape(e['icon'])}</icon>")
            lines.append(f"        <x>{fmt(px)}</x><y>{fmt(py)}</y>")
            lines.append(f"        <cost>{int(e['cost'])}</cost>")
            lines.append("        <bonuses />")
            lines.append("      </li>")
        lines.append("    </value>")
        lines.append("  </Operation>")
        lines.append('  <Operation Class="PatchOperationAdd">')
        lines.append(f"    <xpath>{base_xpath}/connections</xpath>")
        lines.append("    <value>")
        for _, anc, _, _, e in group:
            lines.append(f"      <li>{escape(anc)}~{escape(e['nodeId'])}</li>")
        lines.append("    </value>")
        lines.append("  </Operation>")
    lines.append("</Patch>")
    return "\n".join(lines) + "\n"


def main():
    text = build_patch_text()
    check_only = "--check" in sys.argv
    if check_only:
        if not os.path.isfile(OUT_PATCH_XML) or open(OUT_PATCH_XML, encoding="utf-8").read() != text:
            err("MMT_Patch_IsekaiConstellation.xml 与生成器输出不一致（需重跑 build_mmt_talent_trees.py）")
        print("talent_tree generator check: OK")
        return
    os.makedirs(os.path.dirname(OUT_PATCH_XML), exist_ok=True)
    with open(OUT_PATCH_XML, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    print(f"wrote {os.path.relpath(OUT_PATCH_XML, ROOT)} ({text.count('<nodeId>')} nodes)")


if __name__ == "__main__":
    main()
