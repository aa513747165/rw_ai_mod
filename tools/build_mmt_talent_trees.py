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
  - 1.7/Defs/MagicTreeDefs/MMT_MagicTree_General.xml（MO 镜像：整棵历练树的
    ManaOdyssey.MagicTreeDef 版本，affinity=MMTGeneral，带 MayRequire，MO 缺席整批跳过；
    含映射表 moSpells 段的 4 个法术节点，坐标按 MO_SCALE/MO_Y_OFFSET 换算为树像素系）
  - 1.7/Textures/UI/TalentTree/（Isekai 授权贴图：节点形状/图标/UI 底图/世界图标）

树结构硬约束（生成时校验，mmt-mo-magic-panel-design.md §六）：
  - 纯树：连线数 = 节点数 - 1 且全连通（MO Open 规则 ≡ MMT 邻接规则的前提）；
  - 单向攀爬：离 G_Start 远的一端 y 严格更小（y 递减 = MO 树向上）；
  - moAffinity 觉醒节点必须是叶子（亲和槽门禁不能阻塞主链天赋）。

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
OUT_MIRROR = os.path.join(ROOT, "1.7/Defs/MagicTreeDefs/MMT_MagicTree_General.xml")
SPELLS_XML = os.path.join(ROOT, "1.7/Defs/SpellDefs/MMT_Spells_General.xml")

# MO 镜像坐标换算：MMT 1 单位 = 100 树像素（rank 1.4 单位 = 140px = MO 一行 tier 高度），
# G_Start 映射到 core(0,336) 上方 56px 处。
MO_SCALE = 100.0
MO_Y_OFFSET = 280.0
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
    """纯树 + 单向攀爬 + 觉醒叶子的结构硬约束（MO 镜像正确性前提）。"""
    pos = {n["nodeId"]: (float(n["x"]), float(n["y"])) for n in g["nodes"]}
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
    # 单向攀爬：离 G_Start 远的一端 y 严格更小
    child_of = {}
    for conn in g["connections"]:
        a, _, b = conn.partition("~")
        if a not in depth or b not in depth:
            continue
        parent, child = (a, b) if depth[a] < depth[b] else (b, a)
        child_of[child] = parent
        if pos[child][1] >= pos[parent][1] - 0.05:
            err("连线未向上: %s（父 y=%.1f 子 y=%.1f）" % (conn, pos[parent][1], pos[child][1]))
    # 觉醒节点必须是叶子（亲和槽门禁不能阻塞主链天赋）
    for n in g["nodes"]:
        if n.get("moAffinity") and n["nodeId"] in child_of.values():
            err("觉醒节点不是叶子: " + n["nodeId"])
    # MO 镜像法术节点：父节点存在、向上、引用已定义的 MMT 法术
    spell_defs = set()
    if os.path.isfile(SPELLS_XML):
        for el in ET.parse(SPELLS_XML).getroot():
            name = el.findtext("defName")
            if name:
                spell_defs.add(name)
    for s in g.get("moSpells") or []:
        if s["parent"] not in ids:
            err("moSpells 父节点未知: " + s["nodeId"])
        elif float(s["y"]) >= pos[s["parent"]][1] - 0.05:
            err("moSpells 节点未向上: " + s["nodeId"])
        if s["spell"] not in spell_defs:
            err("moSpells 引用未定义的法术: %s -> %s" % (s["nodeId"], s["spell"]))


MO_PASSIVE_SIZE = {"Start": "Small", "Minor": "Notable", "Notable": "Notable", "Keystone": "Keystone"}


def mo_pos(x, y):
    return "%d,%d" % (round(x * MO_SCALE), round(y * MO_SCALE + MO_Y_OFFSET))


def emit_mirror(tree_def, mo_spells, lines):
    """MO 镜像：整棵历练树以 ManaOdyssey.MagicTreeDef 形式输出（最终设计：一棵树，两种渲染）。
    状态/扣费/效果全部由 ManaTreeSync 读写 PawnProgress 主数据，镜像只提供 MO 树窗口的结构。"""
    lines.append('  <ManaOdyssey.MagicTreeDef MayRequire="JellyCreative.AManaOdyssey">')
    lines.append(x("defName", "MMT_Tree_General", 4))
    lines.append(x("affinity", "MMTGeneral", 4))
    lines.append(x("tierHeight", "560", 4))
    lines.append(x("core", "0,336", 4))
    lines.append("    <nodes>")
    for node in tree_def["nodes"]:
        size = MO_PASSIVE_SIZE.get(node["nodeType"], "Notable")
        li = "      <li>" + x("id", node["nodeId"], 0) + x("passive", size, 0)
        li += x("label", node["label"], 0)
        li += x("pos", mo_pos(node["x"], node["y"]), 0) + "</li>"
        lines.append(li)
    for s in mo_spells:
        li = "      <li>" + x("id", s["nodeId"], 0) + x("spell", s["spell"], 0)
        li += x("pos", mo_pos(float(s["x"]), float(s["y"])), 0) + "</li>"
        lines.append(li)
    lines.append("    </nodes>")
    lines.append("    <links>")
    lines.append("      <li>core G_Start</li>")
    # MO 连线格式 "a b"：低端（y 大）在前；MMT 连线无向，按 y 排序
    by_id = {n["nodeId"]: n for n in tree_def["nodes"]}
    for conn in tree_def["connections"]:
        a, _, b = conn.partition("~")
        if by_id[a]["y"] < by_id[b]["y"]:
            a, b = b, a
        lines.append(x("li", a + " " + b, 6))
    for s in mo_spells:
        lines.append(x("li", s["parent"] + " " + s["nodeId"], 6))
    lines.append("    </links>")
    lines.append("  </ManaOdyssey.MagicTreeDef>")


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
    # MO 镜像（整棵历练树的 MagicTreeDef 版本 + moSpells 法术节点）
    mo_spells = mapping["generalTree"].get("moSpells") or []
    lines = ['<?xml version="1.0" encoding="utf-8"?>', HEADER, "<Defs>"]
    emit_mirror(general_tree, mo_spells, lines)
    lines.append("</Defs>")
    write_file(OUT_MIRROR, lines, check_only, changed)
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
