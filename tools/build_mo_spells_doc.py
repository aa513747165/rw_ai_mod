#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""build_mo_spells_doc.py — 从 Mana Odyssey (MO) 导出全部法术到 docs/mo-spells-catalog.md。

数据源（只读）：MO workshop 目录
  Defs/MagicTrees/MagicTree_*.xml   — 亲和树结构（nodes/links），用于分层
  Defs/Spells/**/*.xml              — ManaOdyssey.SpellDef 法术本体

分层方式：从 core 出发沿 links 做 BFS，每个法术节点的层号 = BFS 深度；
Domain（领域）法术与未挂到树上的法术单独成章。
产物为生成物，要改就改本脚本重跑。

用法：
  python tools/build_mo_spells_doc.py            # 写入 docs/mo-spells-catalog.md
  python tools/build_mo_spells_doc.py --check    # 只校验产物是否最新
"""

import os
import sys
import xml.etree.ElementTree as ET
from collections import deque

MO_CANDIDATES = [
    r"D:/SteamLibrary/steamapps/workshop/content/294100/3846855664",
    r"D:/steamcmd/steamapps/workshop/content/294100/3846855664",
]
# MO 中文翻译 mod（3848404785）：DefInjected 法术 label/description，Keyed 路径/阶位/亲和名
LANG_CANDIDATES = [
    r"D:/steamcmd/steamapps/workshop/content/294100/3848404785",
    r"D:/SteamLibrary/steamapps/workshop/content/294100/3848404785",
]
OUT_PATH = os.path.join(os.path.dirname(__file__), "..", "docs", "mo-spells-catalog.md")

# 特效绑定类子元素（纯演出链接，不进效果摘要）
FX_LINK_ATTRS = {"on", "step", "at", "burstStep", "formStep", "flyer", "thing"}
# cast 块里需要特别标注的布尔/特殊字段
CAST_BOOLS = ["melee", "quick", "landing", "steer", "fixedRange", "openSky", "arc", "noWaiver", "mechs"]
CAST_FIELDS = ["aim", "who", "targets", "weapon", "castTime", "cooldown", "channel", "length",
               "steerSpeed", "lineOfSight"]

AIM_CN = {"Self": "自身", "Point": "地点", "Thing": "目标", "Direction": "方向", "Line": "线段"}

# 官方翻译缺的路径名，人工补译
PATH_FALLBACK = {"Domain": "领域", "Mechanist": "机械师"}


def find_mo_dir():
    for p in MO_CANDIDATES:
        if os.path.isdir(os.path.join(p, "Defs", "Spells")):
            return p
    raise SystemExit("未找到 Mana Odyssey 目录：" + ", ".join(MO_CANDIDATES))


def find_lang_dir():
    for p in LANG_CANDIDATES:
        if os.path.isdir(os.path.join(p, "Languages", "ChineseSimplified")):
            return os.path.join(p, "Languages", "ChineseSimplified")
    return None


def load_translations(lang_dir):
    """返回 (法术翻译 {defName: {label, description}}, keyed {key: text})。"""
    spells = {}
    keyed = {}
    if lang_dir is None:
        return spells, keyed
    di_root = os.path.join(lang_dir, "DefInjected", "ManaOdyssey.SpellDef")
    if os.path.isdir(di_root):
        for f in sorted(os.listdir(di_root)):
            if not f.endswith(".xml"):
                continue
            root = ET.parse(os.path.join(di_root, f)).getroot()
            for el in root:
                if not isinstance(el.tag, str):
                    continue
                dn, _, field = el.tag.partition(".")
                entry = spells.setdefault(dn, {})
                if field in ("label", "description"):
                    entry[field] = (el.text or "").strip()
    keyed_file = os.path.join(lang_dir, "Keyed", "ManaOdyssey.xml")
    if os.path.isfile(keyed_file):
        root = ET.parse(keyed_file).getroot()
        for el in root:
            if isinstance(el.tag, str):
                keyed[el.tag] = (el.text or "").strip()
    return spells, keyed


def text(el, name):
    child = el.find(name)
    return (child.text or "").strip() if child is not None and child.text else None


def parse_spell_file(path):
    """解析一个 Spells XML，返回 defName -> dict。"""
    out = {}
    tree = ET.parse(path)
    for sp in tree.getroot().iter():
        if not (isinstance(sp.tag, str) and sp.tag.endswith("SpellDef")):
            continue
        d = {
            "defName": text(sp, "defName") or "",
            "label": text(sp, "label") or "",
            "description": text(sp, "description") or "",
            "affinity": text(sp, "affinity") or "",
            "path": text(sp, "path") or "",
            "tier": text(sp, "tier") or "",
            "target": text(sp, "target") or "",
            "range": text(sp, "range") or "",
            "mayRequire": sp.get("MayRequire") or "",
        }
        cast = sp.find("cast")
        if cast is not None:
            d["cast"] = {f: text(cast, f) for f in CAST_FIELDS}
            d["cast_bools"] = {b: text(cast, b) for b in CAST_BOOLS if text(cast, b) == "true"}
            d["effects"] = []
            effs = cast.find("effects")
            if effs is not None:
                for li in effs:
                    cls = (li.get("Class") or "").split(".")[-1].replace("SpellEffect_", "")
                    attrs = {}
                    for child in li:
                        tag = child.tag if isinstance(child.tag, str) else ""
                        if not tag or tag in FX_LINK_ATTRS:
                            continue
                        attrs[tag] = (child.text or "").strip()
                    d["effects"].append((cls, attrs))
        out[d["defName"]] = d
    return out


def parse_tree(path):
    """解析 MagicTree XML，返回 (affinity, spell节点层序)。层序: depth -> [(x, defName)]。"""
    tree = ET.parse(path)
    root = tree.getroot()
    tree_def = None
    for el in root.iter():
        if isinstance(el.tag, str) and el.tag.endswith("MagicTreeDef"):
            tree_def = el
            break
    if tree_def is None:
        return None, {}
    affinity = text(tree_def, "affinity") or os.path.basename(path)

    nodes = {}   # id -> (x, y, spell_defName or None)
    edges = {}
    nodes_el = tree_def.find("nodes")
    for li in (nodes_el if nodes_el is not None else []):
        nid = text(li, "id")
        if not nid:
            continue
        pos = text(li, "pos") or "0,0"
        try:
            x, y = (float(p) for p in pos.split(","))
        except ValueError:
            x, y = 0.0, 0.0
        spell = text(li, "spell")
        nodes[nid] = (x, y, spell)
    links_el = tree_def.find("links")
    if links_el is not None:
        for li in links_el:
            pair = (li.text or "").split()
            if len(pair) == 2:
                a, b = pair
                edges.setdefault(a, []).append(b)
                edges.setdefault(b, []).append(a)

    # BFS 从 core 分层
    depth = {"core": 0}
    q = deque(["core"])
    while q:
        cur = q.popleft()
        for nxt in edges.get(cur, []):
            if nxt not in depth:
                depth[nxt] = depth[cur] + 1
                q.append(nxt)

    layers = {}
    for nid, (x, y, spell) in nodes.items():
        if not spell:
            continue  # 跳过被动节点，本档只列法术
        d = depth.get(nid)
        if d is None:
            # 不可达：按 y 坐标近似分层（tierHeight 560，每两层约 560px）
            d = max(1, int(round(-y / 280)) + 1)
        layers.setdefault(d, []).append((x, spell))
    for d in layers:
        layers[d].sort()
    return affinity, layers


def fmt_effect(cls, attrs):
    parts = []
    for k, v in attrs.items():
        parts.append(f"{k}={v}")
    return cls + ("(" + ", ".join(parts) + ")" if parts else "")


def fmt_spell(name, sp, tr=None, keyed=None):
    tr = tr or {}
    keyed = keyed or {}
    lines = []
    label_en = sp["label"] or sp["defName"]
    label_zh = tr.get("label") or label_en
    desc = tr.get("description") or sp["description"]
    path = sp["path"]
    path_zh = keyed.get("MO_Path_" + path, PATH_FALLBACK.get(path, path)) if path else ""
    tier = sp["tier"]
    tier_zh = keyed.get("MO_Tier_" + tier, tier) if tier else ""
    title_bits = [f"**{label_zh}**（{label_en}）`{sp['defName']}`"]
    if sp["mayRequire"]:
        req = sp["mayRequire"].split(".")[-1]
        title_bits.append(f"（需要 {req}）")
    lines.append("#### " + " ".join(title_bits))
    meta = []
    if path_zh:
        meta.append(f"路径：{path_zh}")
    if tier_zh:
        meta.append(f"阶位：{tier_zh}")
    cast = sp.get("cast", {})
    bools = sp.get("cast_bools", {})
    aim = cast.get("aim")
    if aim:
        s = f"瞄准：{AIM_CN.get(aim, aim)}"
        if cast.get("who"):
            s += f"/{cast['who']}"
        if cast.get("targets"):
            s += f"({cast['targets']})"
        meta.append(s)
    if sp["range"]:
        meta.append(f"射程：{sp['range']}")
    if cast.get("length"):
        meta.append(f"长度：{cast['length']}")
    if cast.get("castTime"):
        meta.append(f"施法：{cast['castTime']}s")
    if cast.get("channel"):
        meta.append(f"引导≤{cast['channel']}s")
    if cast.get("steer"):
        meta.append("可转向")
    if cast.get("cooldown"):
        meta.append(f"冷却：{cast['cooldown']}s")
    if cast.get("weapon"):
        meta.append(f"需{cast['weapon']}武器")
    if bools.get("melee"):
        meta.append("近身施放")
    if bools.get("landing"):
        meta.append("位移落点")
    if bools.get("mechs"):
        meta.append("仅限机械体")
    if cast.get("lineOfSight") == "false":
        meta.append("无视视野")
    if bools.get("openSky"):
        meta.append("需露天")
    lines.append("- " + "；".join(meta))
    if desc:
        lines.append(f"- 效果：{desc}")
    effs = sp.get("effects") or []
    if effs:
        lines.append("- 结算：" + "；".join(fmt_effect(c, a) for c, a in effs))
    lines.append("")
    return "\n".join(lines)


def main():
    check = "--check" in sys.argv
    mo = find_mo_dir()
    lang_dir = find_lang_dir()
    spell_tr, keyed = load_translations(lang_dir)

    # 收集全部法术
    spells = {}
    spells_by_affinity = {}
    spells_dir = os.path.join(mo, "Defs", "Spells")
    for root, _dirs, files in os.walk(spells_dir):
        for f in sorted(files):
            if f.endswith(".xml"):
                for dn, d in parse_spell_file(os.path.join(root, f)).items():
                    spells[dn] = d
                    spells_by_affinity.setdefault(d["affinity"], []).append(dn)

    # 收集亲和树
    trees = {}
    mt_dir = os.path.join(mo, "Defs", "MagicTrees")
    for f in sorted(os.listdir(mt_dir)):
        if f.endswith(".xml"):
            aff, layers = parse_tree(os.path.join(mt_dir, f))
            if aff:
                trees[aff] = layers

    def aff_name(aff):
        zh = keyed.get("MO_Affinity_" + aff, aff)
        return zh if zh != aff else aff


    out = []
    out.append("# Mana Odyssey 全部法术目录（按亲和树分层）\n")
    out.append("> 生成物：由 `tools/build_mo_spells_doc.py` 从 MO 只读源导出，勿手改，改脚本重跑。\n")
    out.append(f"> 数据源：`{mo}`")
    if lang_dir:
        out.append(f"> 中文翻译：`{lang_dir}`（缺译时回退英文原文）\n")
    else:
        out.append("> 未找到中文翻译 mod，全部为英文原文。\n")
    total_spells = len(spells)
    out.append(f"> 共 {total_spells} 个法术、{len(trees)} 棵亲和树。层号 = 从树核心沿链接的解锁深度（BFS）；"
               "数值为法术 1 级基准，尺寸/伤害/射程随法术等级与威能成长。\n")
    out.append("\n## 目录\n")
    for aff in sorted(trees):
        n = len(spells_by_affinity.get(aff, []))
        zh = aff_name(aff)
        disp = f"{zh} {aff}" if zh != aff else aff
        out.append(f"- [{disp}](#{aff.lower()})（{n}）")
    out.append("")

    placed = set()
    for aff in sorted(trees):
        layers = trees[aff]
        zh = aff_name(aff)
        head = f"{zh}（{aff}）" if zh != aff else aff
        out.append(f'## {head}<a id="{aff.lower()}"></a>\n')
        # 树上法术
        for d in sorted(layers):
            out.append(f"### 第 {d} 层\n")
            for _x, dn in layers[d]:
                sp = spells.get(dn)
                if sp is None:
                    out.append(f"#### {dn}\n\n- （未在 Spells 中找到定义）\n")
                    continue
                placed.add(dn)
                out.append(fmt_spell(dn, sp, spell_tr.get(dn), keyed))
        # 领域（Domain）法术
        domain_dns = [dn for dn in spells_by_affinity.get(aff, [])
                      if dn not in placed and spells[dn]["path"] == "Domain"]
        if domain_dns:
            out.append("### 领域（Domain）\n")
            for dn in domain_dns:
                placed.add(dn)
                out.append(fmt_spell(dn, spells[dn], spell_tr.get(dn), keyed))
        out.append("")

    # 未挂树的剩余法术
    leftover = [dn for dn in spells if dn not in placed]
    if leftover:
        out.append("## 未挂载到树的法术\n")
        for dn in sorted(leftover, key=lambda x: (spells[x]["affinity"], x)):
            placed.add(dn)
            out.append(fmt_spell(dn, spells[dn], spell_tr.get(dn), keyed))
        out.append("")

    content = "\n".join(out)
    out_path = os.path.normpath(OUT_PATH)
    if check:
        if not os.path.exists(out_path):
            raise SystemExit("FAIL: 产物不存在")
        with open(out_path, "r", encoding="utf-8") as f:
            old = f.read()
        if old != content:
            raise SystemExit("FAIL: 产物过期，请重跑生成")
        print("OK: 产物为最新")
    else:
        os.makedirs(os.path.dirname(out_path), exist_ok=True)
        with open(out_path, "w", encoding="utf-8") as f:
            f.write(content)
        print(f"OK: 写入 {out_path}（{total_spells} 个法术，{len(content)//1024} KB）")


if __name__ == "__main__":
    main()
