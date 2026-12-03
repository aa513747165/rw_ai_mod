#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""MMT 天赋树生成器（mmt-class-design.md v2 → mmt-mo-magic-panel-design.md）。

输入：
  - tools/data/mmt_talent_tree_mapping.json（唯一人工维护点：通用树布局；
    families 段为家族树主题配置存档，ROM 职业体系移除后暂不生成家族树，主题重构为后续待办）
  - 1.7/Defs/HediffDefs/MMT_Hediffs_PawnProgress.xml（19 个旧 perk 的 label/description）

产出（全部生成物，勿手改）：
  - 1.7/Defs/TalentDefs/MMT_Talents_General.xml（通用历练树，主数据）
  - 1.7/Defs/HediffDefs/MMT_Hediffs_Talents.xml（全部节点被动 Hediff）
  - 1.7/Textures/UI/TalentTree/（Isekai 授权贴图：节点形状/图标/UI 底图/世界图标）

树结构硬约束（生成时校验；原为 MO 镜像正确性前提，2026-12-02 镜像移除后保留布局相关的两条）：
  - 纯树：连线数 = 节点数 - 1 且全连通；
  - moAffinity 觉醒节点必须是叶子（亲和槽门禁不能阻塞主链天赋）；
  - 支路深度：G_Start 到每个 moAffinity 觉醒节点的路径上至少有 6 个中间节点。

2026-12-03：历练树重设计为散状星座布局（17 条亲和主题支路从 G_Start 放射），
删除「单向攀爬（y 严格递减）」校验（该约束仅为已移除的 MO 镜像服务）。

2026-12-02：MO 镜像（MMT_MagicTree_General.xml，affinity=MMTGeneral）随「历练亲和树」
需求整体移除，映射表 moSpells 段同步删除；历练天赋树只走 MMT 自有窗口渲染。

用法：
  python tools/build_mmt_talent_trees.py          # 落盘
  python tools/build_mmt_talent_trees.py --check  # 只校验不落盘
"""
import json
import os
import shutil
import sys
import xml.etree.ElementTree as ET
from collections import OrderedDict

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TALENT_JSON = os.path.join(ROOT, "tools/data/mmt_talent_tree_mapping.json")
PERK_XML = os.path.join(ROOT, "1.7/Defs/HediffDefs/MMT_Hediffs_PawnProgress.xml")
OUT_GENERAL = os.path.join(ROOT, "1.7/Defs/TalentDefs/MMT_Talents_General.xml")
OUT_HEDIFFS = os.path.join(ROOT, "1.7/Defs/HediffDefs/MMT_Hediffs_Talents.xml")
OUT_TEX_DIR = os.path.join(ROOT, "1.7/Textures/UI/TalentTree")
ISEKAI = r"D:\steamcmd\steamapps\workshop\content\294100\3657580708"

HEADER = "<!-- 生成物：tools/build_mmt_talent_trees.py 由 tools/data/mmt_talent_tree_mapping.json 生成，请勿手改 -->"

# MO 基础亲和白名单（mmt-mo-magic-panel-design.md §一：Primary 4 + Secondary 7 + Primordial 6）
MO_BASE_AFFINITIES = {
    "Fire", "Water", "Earth", "Wind",
    "Wood", "Lightning", "Cloud", "Explosion", "Metal", "Ice", "Blood",
    "Light", "Dark", "Star", "Time", "Death", "AntiMagic",
}

# 允许使用的原版 StatDef（防手误；新 stat 先确认 defName 再加）
STAT_WHITELIST = {
    "MeleeHitChance", "MeleeDodgeChance", "ShootingAccuracyPawn", "AimingDelayFactor",
    "MoveSpeed", "ArmorRating_Sharp", "ArmorRating_Blunt", "ArmorRating_Heat",
    "PainShockThreshold", "MentalBreakThreshold", "ToxicResistance",
    "PsychicSensitivity", "PsychicEntropyMax", "PsychicEntropyRecoveryRate", "MeditationFocusGain",
    "WorkSpeedGlobal", "GeneralLaborSpeed", "PlantWorkSpeed", "ResearchSpeed", "GlobalLearningFactor",
    "ImmunityGainSpeed", "InjuryHealingFactor", "MedicalTendQuality",
    "SocialImpact", "NegotiationAbility", "TradePriceImprovement",
    "TameAnimalChance", "TrainAnimalChance", "ArrestSuccessChance",
}

errors = []


def err(msg):
    errors.append(msg)
    print("错误: " + msg, file=sys.stderr)


def esc(s):
    return (str(s).replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;"))


def x(tag, value, indent):
    return " " * indent + "<%s>%s</%s>" % (tag, esc(value), tag)


def load_json(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f, object_pairs_hook=OrderedDict)


def parse_perk_hediffs():
    """旧 perk defName → (label, description)。"""
    result = {}
    if not os.path.isfile(PERK_XML):
        return result
    tree = ET.parse(PERK_XML)
    for el in tree.getroot().findall("HediffDef"):
        name = el.findtext("defName")
        if name and name.startswith("MMT_Perk_"):
            result[name] = (el.findtext("label") or name, el.findtext("description") or "")
    return result


def check_stats(effects, ctx):
    for section in ("statOffsets", "statFactors"):
        for stat in (effects.get(section) or {}):
            if stat not in STAT_WHITELIST:
                err("%s: 未知 stat '%s'（不在白名单）" % (ctx, stat))


def fmt_num(v):
    if isinstance(v, float) and v == int(v):
        return str(int(v))
    return ("%.4f" % v).rstrip("0").rstrip(".")


def emit_hediff(def_name, label, description, effects, lines):
    lines.append("  <HediffDef>")
    lines.append(x("defName", def_name, 4))
    lines.append(x("label", label, 4))
    if description:
        lines.append(x("description", description, 4))
    lines.append("    <isBad>false</isBad>")
    lines.append("    <everCurableByItem>false</everCurableByItem>")
    lines.append("    <stages>")
    lines.append("      <li>")
    lines.append("        <becomeVisible>false</becomeVisible>")
    offsets = effects.get("statOffsets") or {}
    factors = effects.get("statFactors") or {}
    if offsets:
        lines.append("        <statOffsets>")
        for stat, val in offsets.items():
            lines.append("          <%s>%s</%s>" % (stat, fmt_num(val), stat))
        lines.append("        </statOffsets>")
    if factors:
        lines.append("        <statFactors>")
        for stat, val in factors.items():
            lines.append("          <%s>%s</%s>" % (stat, fmt_num(val), stat))
        lines.append("        </statFactors>")
    lines.append("      </li>")
    lines.append("    </stages>")
    lines.append("  </HediffDef>")


def emit_node(node, lines):
    """node: dict with keys nodeId/label/description/nodeType/icon/x/y/cost/hediff"""
    lines.append("      <li>")
    lines.append(x("nodeId", node["nodeId"], 8))
    lines.append(x("label", node["label"], 8))
    if node.get("description"):
        lines.append(x("description", node["description"], 8))
    lines.append(x("nodeType", node["nodeType"], 8))
    if node.get("icon"):
        lines.append(x("icon", node["icon"], 8))
    lines.append(x("x", fmt_num(node["x"]), 8))
    lines.append(x("y", fmt_num(node["y"]), 8))
    lines.append(x("cost", node.get("cost", 1), 8))
    if node.get("hediff"):
        lines.append(x("hediff", node["hediff"], 8))
    if node.get("moAffinity"):
        lines.append(x("moAffinity", node["moAffinity"], 8))
    lines.append("      </li>")


def emit_tree(tree_def, lines):
    lines.append("  <MyModeTest.MMT_TalentTreeDef>")
    lines.append(x("defName", tree_def["defName"], 4))
    lines.append(x("label", tree_def["label"], 4))
    if tree_def.get("description"):
        lines.append(x("description", tree_def["description"], 4))
    lines.append(x("treeKind", tree_def["treeKind"], 4))
    lines.append("    <nodes>")
    for node in tree_def["nodes"]:
        emit_node(node, lines)
    lines.append("    </nodes>")
    lines.append("    <connections>")
    for conn in tree_def["connections"]:
        lines.append(x("li", conn, 6))
    lines.append("    </connections>")
    lines.append("  </MyModeTest.MMT_TalentTreeDef>")


def build_general(mapping, perks):
    """通用树：节点 hediff 字段解析（perk 引用 / effects 生成），返回 (tree_def, hediffs)。"""
    g = mapping["generalTree"]
    nodes = []
    hediffs = []  # (defName, label, description, effects)
    ids = set()
    for n in g["nodes"]:
        node_id = n["nodeId"]
        if node_id in ids:
            err("通用树节点 id 重复: " + node_id)
        ids.add(node_id)
        node = {
            "nodeId": node_id,
            "nodeType": n.get("nodeType", "Minor"),
            "icon": n.get("icon"),
            "x": float(n["x"]),
            "y": float(n["y"]),
            "cost": int(n.get("cost", 1)),
        }
        # perk / effects / moAffinity 至多其一
        exclusive = [k for k in ("perk", "effects", "moAffinity") if n.get(k)]
        if len(exclusive) > 1:
            err("%s: perk/effects/moAffinity 至多其一，实际 %s" % (node_id, exclusive))
        if n.get("perk"):
            if n["perk"] not in perks:
                err("%s: 引用的 perk Hediff %s 不存在" % (node_id, n["perk"]))
                node["label"] = node_id
                node["description"] = ""
            else:
                node["label"], node["description"] = perks[n["perk"]]
            node["hediff"] = n["perk"]
        elif n.get("effects"):
            check_stats(n["effects"], node_id)
            node["label"] = n.get("label", node_id)
            node["description"] = n.get("description", "")
            node["hediff"] = "MMT_Talent_" + node_id
            hediffs.append((node["hediff"], node["label"], node["description"], n["effects"]))
        else:
            node["label"] = n.get("label", node_id)
            node["description"] = n.get("description", "")
        if n.get("moAffinity"):
            if n["moAffinity"] not in MO_BASE_AFFINITIES:
                err("%s: moAffinity '%s' 不在 MO 基础亲和白名单" % (node_id, n["moAffinity"]))
            if not node_id.startswith("G_MO_"):
                err("%s: moAffinity 节点 nodeId 应以 G_MO_ 前缀" % node_id)
            node["moAffinity"] = n["moAffinity"]
        nodes.append(node)
    # 连接校验
    for conn in g["connections"]:
        a, _, b = conn.partition("~")
        if a not in ids or b not in ids:
            err("通用树连线引用未知节点: " + conn)
    check_tree_structure(g, ids)
    tree_def = {
        "defName": g["defName"],
        "label": g["label"],
        "description": g.get("description", ""),
        "treeKind": "General",
        "nodes": nodes,
        "connections": list(g["connections"]),
    }
    return tree_def, hediffs


def check_tree_structure(g, ids):
    """纯树 + 觉醒叶子 + 支路深度的结构硬约束（散状星座布局，无坐标方向约束）。"""
    adj = {}
    for conn in g["connections"]:
        a, _, b = conn.partition("~")
        if a in ids and b in ids:
            adj.setdefault(a, []).append(b)
            adj.setdefault(b, []).append(a)
    # 纯树：边数 = 节点数-1 且全连通
    if len(g["connections"]) != len(ids) - 1:
        err("通用树连线数 %d != 节点数-1 %d（必须为纯树）" % (len(g["connections"]), len(ids) - 1))
    seen = {"G_Start"}
    depth = {"G_Start": 0}
    queue = ["G_Start"]
    while queue:
        u = queue.pop(0)
        for v in adj.get(u, []):
            if v not in seen:
                seen.add(v)
                depth[v] = depth[u] + 1
                queue.append(v)
    if len(seen) != len(ids):
        err("通用树不连通: " + ", ".join(sorted(set(ids) - seen)))
    # 觉醒节点必须是叶子（亲和槽门禁不能阻塞主链天赋），且支路中间节点 >= 6
    child_of = {}
    for conn in g["connections"]:
        a, _, b = conn.partition("~")
        if a not in depth or b not in depth:
            continue
        parent, child = (a, b) if depth[a] < depth[b] else (b, a)
        child_of[child] = parent
    for n in g["nodes"]:
        if not n.get("moAffinity"):
            continue
        if n["nodeId"] in child_of.values():
            err("觉醒节点不是叶子: " + n["nodeId"])
        # depth = 边数；中间节点数 = depth - 1（不含 G_Start 与觉醒节点本身）
        if depth.get(n["nodeId"], 0) - 1 < 6:
            err("觉醒节点支路中间节点不足 6 个: %s（路径深度 %d）" % (n["nodeId"], depth.get(n["nodeId"], -1)))


def copy_isekai_textures(check_only=False):
    """复制 Isekai 授权贴图（幂等）。"""
    copied = []
    sk = os.path.join(ISEKAI, "Textures", "SkillTree")
    if not os.path.isdir(sk):
        err("Isekai 贴图目录不存在: " + sk)
        return copied
    targets = []
    for name in ("NodeMinor", "NodeNotable", "NodeKeystone", "NodeStart",
                 "NodeMinorActive", "NodeNotableActive", "NodeKeystoneActive", "NodeStartActive",
                 "ClassPanel", "DetailPanel", "SkillTreeContainerBG", "ConstellationBg", "ClassTab", "MagicCircle"):
        targets.append((os.path.join(sk, name + ".png"), OUT_TEX_DIR))
    icons_dir = os.path.join(sk, "Icons")
    if os.path.isdir(icons_dir):
        for fn in os.listdir(icons_dir):
            if fn.endswith(".png"):
                targets.append((os.path.join(icons_dir, fn), os.path.join(OUT_TEX_DIR, "Icons")))
    world_dir = os.path.join(ISEKAI, "Textures", "World")
    for sub in ("", "Sites"):
        d = os.path.join(world_dir, sub) if sub else world_dir
        if os.path.isdir(d):
            for fn in os.listdir(d):
                if fn.endswith(".png"):
                    targets.append((os.path.join(d, fn), os.path.join(OUT_TEX_DIR, "World")))
    for src, dst_dir in targets:
        if not os.path.isfile(src):
            err("Isekai 贴图缺失: " + src)
            continue
        dst = os.path.join(dst_dir, os.path.basename(src))
        if check_only:
            if not os.path.isfile(dst):
                err("贴图未复制: " + os.path.relpath(dst, ROOT))
            continue
        os.makedirs(dst_dir, exist_ok=True)
        if not os.path.isfile(dst) or os.path.getsize(dst) != os.path.getsize(src):
            shutil.copyfile(src, dst)
            copied.append(dst)
    return copied


def write_file(path, lines, check_only, changed):
    content = "\n".join(lines) + "\n"
    if os.path.isfile(path):
        with open(path, encoding="utf-8") as f:
            if f.read() == content:
                return False
    if check_only:
        changed.append(os.path.relpath(path, ROOT))
        return True
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        f.write(content)
    return True


def main():
    check_only = "--check" in sys.argv
    mapping = load_json(TALENT_JSON)
    perks = parse_perk_hediffs()

    general_tree, general_hediffs = build_general(mapping, perks)

    changed = []
    # 通用树 XML
    lines = ['<?xml version="1.0" encoding="utf-8"?>', HEADER, "<Defs>"]
    emit_tree(general_tree, lines)
    lines.append("</Defs>")
    write_file(OUT_GENERAL, lines, check_only, changed)
    # 被动 Hediff XML
    lines = ['<?xml version="1.0" encoding="utf-8"?>', HEADER, "<Defs>"]
    seen = set()
    for def_name, label, desc, effects in general_hediffs:
        if def_name in seen:
            err("Hediff defName 重复: " + def_name)
            continue
        seen.add(def_name)
        emit_hediff(def_name, label, desc, effects, lines)
    lines.append("</Defs>")
    write_file(OUT_HEDIFFS, lines, check_only, changed)
    # 贴图
    copied = copy_isekai_textures(check_only)

    print("天赋树：通用树 %d 节点；被动 Hediff %d 个；贴图复制 %d 张"
          % (len(general_tree["nodes"]), len(seen), len(copied)))
    if changed:
        print("待更新文件: " + ", ".join(changed))
    if errors:
        print("共 %d 个错误" % len(errors), file=sys.stderr)
        sys.exit(1)
    if check_only and changed:
        sys.exit(1)


if __name__ == "__main__":
    main()
