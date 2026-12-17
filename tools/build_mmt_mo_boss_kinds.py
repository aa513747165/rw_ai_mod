#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""MO 召唤生物 Boss 全套克隆生成器（产物是生成物，要改就改本脚本重跑）。

2026-12-17 起召唤系 Boss 走「全自建克隆」：只用 MO 的贴图与法术，race/PawnKindDef 全部自建，
MO 原版 Def 零改动（MO 玩家侧召唤物彻底不受影响）。克隆 race 用共享单核心部件身体
MMT_Body_BossCore（唯一部件 HP = 总血条，护甲/减伤/治疗走原版原生结算），baseHealthScale
按「原身体 Σ部件 hitPoints × 原 scale ÷ 核心部件 hitPoints(1000)」等比换算，总血量与 MO 原版一致。

数据源：
- MO 召唤生物定义：$MANAODYSSEY_MOD_PATH/Defs/Summons/Summons_Creatures.xml（58 只）
- MO 官方中文翻译：3848404785 DefInjected PawnKindDef/ThingDef（中文 label/description）
- 原版身体 Σ部件 hitPoints：$RIMWORLD_PATH/Data/Core/Defs/Bodies/*.xml

产物：
- 1.7/Defs/PawnKindDefs/MMT_PawnKinds_MOBoss.xml（58 只 kind 副本：drawSize 翻倍+魔物派系标记+中文名）
- 1.7/Defs/ThingDefs_Races/MMT_Races_MOBoss.xml（58 个 race 克隆：单核心身体 + Boss AI comp
  （7 只顶阶带技能表/登场演出）+ DefModExtension_MMTBossKernel）

用法：
    python tools/build_mmt_mo_boss_kinds.py --write    # 生成/覆盖
    python tools/build_mmt_mo_boss_kinds.py --check    # 幂等校验（不一致返回 1）
    python tools/build_mmt_mo_boss_kinds.py --report   # 打印 原总HP vs 新核心HP 对照
"""
from __future__ import annotations

import copy
import glob
import os
import re
import sys
import xml.etree.ElementTree as ET

OUT_KINDS_XML = "1.7/Defs/PawnKindDefs/MMT_PawnKinds_MOBoss.xml"
OUT_RACES_XML = "1.7/Defs/ThingDefs_Races/MMT_Races_MOBoss.xml"
CORE_PART_HP = 1000.0

MO_MOD_DIR = os.environ.get("MANAODYSSEY_MOD_PATH") or next(
    (p for p in (
        r"D:\SteamLibrary\steamapps\workshop\content\294100\3846855664",
        r"D:\steamcmd\steamapps\workshop\content\294100\3846855664",
    ) if os.path.isdir(p)),
    r"D:\SteamLibrary\steamapps\workshop\content\294100\3846855664")
MO_CN_DIR = os.environ.get("MO_CN_MOD_PATH") or next(
    (p for p in (
        r"D:\steamcmd\steamapps\workshop\content\294100\3848404785",
        r"D:\SteamLibrary\steamapps\workshop\content\294100\3848404785",
    ) if os.path.isdir(p)),
    r"D:\steamcmd\steamapps\workshop\content\294100\3848404785")
RIMWORLD_DIR = os.environ.get("RIMWORLD_PATH") or next(
    (p for p in (r"D:\RimWorld v1.7.4979",) if os.path.isdir(p)),
    r"D:\RimWorld v1.7.4979")

# 7 只顶阶（combatPower 900）的 Boss AI 技能表（技能=MO 原版法术，施放走 MO SpellRun 管线；
# mode 缺省 = cast 普通施放，CastFromSource = 以自身为源）
TOP_SKILLS = {
    "Leviathan": [
        ("MO_Spell_Water_HydroLance", 6, None, 22),
        ("MO_Spell_Water_Geyser", 12, "CastFromSource", 25),
        ("MO_Spell_Water_TidalWave", 18, None, 18),
        ("MO_Spell_Water_Tsunami", 45, "CastFromSource", 28),
    ],
    "Greatstag": [
        ("MO_Spell_Wood_WoodStake", 5, None, 25),
        ("MO_Spell_Wood_Thornbloom", 12, "CastFromSource", 25),
        ("MO_Spell_Wood_DeepForest", 25, "CastFromSource", 25),
        ("MO_Spell_Wood_WorldTree", 50, "CastFromSource", 28),
    ],
    "AtlasTortoise": [
        ("MO_Spell_Earth_StoneBullet", 5, None, 25),
        ("MO_Spell_Earth_StoneSpire", 12, "CastFromSource", 25),
        ("MO_Spell_Earth_Earthquake", 25, "CastFromSource", 25),
        ("MO_Spell_Earth_Worldbreaker", 50, "CastFromSource", 28),
    ],
    "Qilin": [
        ("MO_Spell_Cloud_CloudShot", 5, None, 25),
        ("MO_Spell_Cloud_Downburst", 12, "CastFromSource", 25),
        ("MO_Spell_Cloud_Hailstorm", 25, "CastFromSource", 25),
        ("MO_Spell_Cloud_Heavenfall", 50, "CastFromSource", 28),
    ],
    "WinterWolf": [
        ("MO_Spell_Ice_IceShard", 5, None, 25),
        ("MO_Spell_Ice_Icefall", 12, "CastFromSource", 25),
        ("MO_Spell_Ice_Blizzard", 25, "CastFromSource", 25),
        ("MO_Spell_Ice_AbsoluteZero", 50, "CastFromSource", 28),
    ],
    "UmbralBehemoth": [
        ("MO_Spell_Dark_DarkEmber", 5, None, 25),
        ("MO_Spell_Dark_GravityWell", 15, "CastFromSource", 25),
        ("MO_Spell_Dark_EventHorizon", 30, "CastFromSource", 25),
        ("MO_Spell_Dark_BlackHole", 50, "CastFromSource", 28),
    ],
    "BrassColossus": [
        ("MO_Spell_Earth_Boulder", 8, None, 25),
        ("MO_Spell_Metal_Sawblade", 12, None, 18),
        ("MO_Spell_Metal_BladeRain", 25, "CastFromSource", 25),
        ("MO_Spell_Metal_SwordOfHeaven", 50, "CastFromSource", 28),
    ],
}


def _fmt(v: float) -> str:
    """数值格式化：最多两位小数，去尾随零。"""
    s = f"{v:.2f}".rstrip("0").rstrip(".")
    return s if s else "0"


def _scale_vec2(text: str, factor: float = 2.0) -> str:
    m = re.match(r"\(\s*([0-9.eE+-]+)\s*,\s*([0-9.eE+-]+)\s*\)", text.strip())
    if not m:
        raise ValueError(f"向量解析失败: {text!r}")
    return f"({_fmt(float(m.group(1)) * factor)}, {_fmt(float(m.group(2)) * factor)})"


def _scale_vec3(text: str, factor: float = 2.0) -> str:
    m = re.match(r"\(\s*([0-9.eE+-]+)\s*,\s*([0-9.eE+-]+)\s*,\s*([0-9.eE+-]+)\s*\)", text.strip())
    if not m:
        raise ValueError(f"向量解析失败: {text!r}")
    return f"({_fmt(float(m.group(1)) * factor)}, {_fmt(float(m.group(2)) * factor)}, {_fmt(float(m.group(3)) * factor)})"


def _load_cn() -> dict:
    """MO 官方中文翻译：defName → (label, description)（PawnKindDef 与 ThingDef 两册合并）。"""
    cn = {}
    for sub in ("PawnKindDef/PawnKindDef_Summons_Creatures.xml",
                "ThingDef/ThingDef_Summons_Creatures.xml"):
        path = os.path.join(MO_CN_DIR, "Languages", "ChineseSimplified", "DefInjected", *sub.split("/"))
        if not os.path.exists(path):
            continue
        root = ET.parse(path).getroot()
        for elem in root:
            m = re.match(r"(MO_Summon_[A-Za-z]+)\.(label|description)", elem.tag)
            if m:
                cn.setdefault(m.group(1), {})[m.group(2)] = (elem.text or "").strip()
    return cn


def _resolve_parented(root, tag):
    """按 Name/ParentName 解析抽象继承链，返回 defName → 合并后的元素（父字段被子覆盖）。"""
    named = {}
    for el in root.findall(tag):
        if el.get("Name"):
            named[el.get("Name")] = el
    merged = {}

    def merge(el):
        parent_name = el.get("ParentName")
        if parent_name and parent_name in named:
            base = copy.deepcopy(merge(named[parent_name]))
            for child in el:
                old = base.find(child.tag)
                if old is not None:
                    base.remove(old)
                base.append(child)
            base.attrib.clear()
            base.attrib.update(el.attrib)
            return base
        return el

    for el in root.findall(tag):
        dn = el.findtext("defName")
        if dn:
            merged[dn] = merge(el)
    return merged


def _load_core_body_hp() -> dict:
    """原版身体 Σ部件 hitPoints：BodyPartDef（含抽象继承）→ BodyDef 遍历 corePart 求和。"""
    bodies_dir = os.path.join(RIMWORLD_DIR, "Data", "Core", "Defs", "Bodies")
    part_hp = {}
    for f in glob.glob(os.path.join(bodies_dir, "BodyParts_*.xml")):
        for dn, el in _resolve_parented(ET.parse(f).getroot(), "BodyPartDef").items():
            part_hp[dn] = float(el.findtext("hitPoints") or 0)
    bodies = {}
    for f in glob.glob(os.path.join(bodies_dir, "Bodies_*.xml")):
        for el in ET.parse(f).getroot().findall("BodyDef"):
            dn = el.findtext("defName")
            if not dn:
                continue
            total = 0.0
            core = el.find("corePart")
            if core is not None:
                for rec in core.iter("li"):
                    d = rec.findtext("def")
                    if d:
                        total += part_hp.get(d, 0.0)
            bodies[dn] = total
    return bodies


def _comps_xml(short_name: str) -> str:
    """克隆 race 的 comps 节点：Boss AI（顶阶带技能表）+ 顶阶登场演出。"""
    lines = ["<comps>", '<li Class="MyModeTest.CompProperties_MOSummonBossAI"']
    skills = TOP_SKILLS.get(short_name)
    if skills:
        lines.append("><skills>")
        for spell, cd, mode, rng in skills:
            entry = f"<li><spell>{spell}</spell><cooldownSeconds>{cd}</cooldownSeconds>"
            if mode:
                entry += f"<mode>{mode}</mode>"
            entry += f"<maxRange>{rng}</maxRange></li>"
            lines.append(entry)
        lines.append("</skills></li>")
    else:
        lines[-1] += " />"
    if skills:
        lines.append('<li Class="MyModeTest.CompProperties_MMTBossEntrance">'
                     "<onlyMonsterFaction>true</onlyMonsterFaction></li>")
    lines.append("</comps>")
    return "".join(lines)


def generate_races(cn: dict, body_hp: dict) -> str:
    """58 个 race 克隆：单核心身体 + HP 等比换算 + Boss AI/登场/kernel 标记。"""
    src = os.path.join(MO_MOD_DIR, "Defs", "Summons", "Summons_Creatures.xml")
    root = ET.parse(src).getroot()
    lines = ['<?xml version="1.0" encoding="utf-8"?>',
             '<Defs>',
             '  <!-- MO 召唤生物 Boss 专用 race 克隆：生成物，由 tools/build_mmt_mo_boss_kinds.py 产出。',
             '       与 MO 完全隔离（MO 原版 race 零改动）：单核心部件身体 MMT_Body_BossCore（唯一部件=总血条，',
             '       护甲/减伤/治疗走原版原生结算），baseHealthScale 按原总血量等比换算；',
             '       挂 Boss AI comp（7 只顶阶带技能表+登场演出）与 DefModExtension_MMTBossKernel 门控标记。 -->']
    count = 0
    for race in root.findall("ThingDef"):
        if race.get("ParentName") != "MO_SummonBase":
            continue
        mo_name = race.findtext("defName")
        short = mo_name.removeprefix("MO_Summon_")
        body = race.findtext("race/body")
        hs = float(race.findtext("race/baseHealthScale") or 1)
        if body not in body_hp or body_hp[body] <= 0:
            raise SystemExit(f"[FAIL] 原版身体 {body}（{mo_name}）Σ hitPoints 解析失败")
        new_hs = hs * body_hp[body] / CORE_PART_HP

        el = copy.deepcopy(race)
        el.find("defName").text = "MMT_MOBossRace_" + short
        label = el.find("label")
        label.text = cn.get(mo_name, {}).get("label") or label.text or mo_name
        desc_text = cn.get(mo_name, {}).get("description")
        if desc_text:
            desc = el.find("description")
            if desc is None:
                desc = ET.SubElement(el, "description")
            desc.text = desc_text
        stats = el.find("statBases")
        if stats is None:
            stats = ET.SubElement(el, "statBases")
        pain = ET.SubElement(stats, "PainShockThreshold")
        pain.text = "999"
        race_node = el.find("race")
        race_node.find("body").text = "MMT_Body_BossCore"
        race_node.find("baseHealthScale").text = _fmt(new_hs)
        el.append(ET.fromstring(_comps_xml(short)))
        el.append(ET.fromstring(
            '<modExtensions><li Class="MyModeTest.DefModExtension_MMTBossKernel" /></modExtensions>'))
        ET.indent(el, space="  ")
        lines.append("  " + ET.tostring(el, encoding="unicode").replace("\n", "\n  "))
        lines.append("")
        count += 1
    lines.append("</Defs>")
    if count != 58:
        raise SystemExit(f"[FAIL] MO 召唤生物数量漂移：预期 58 只，实际解析 {count} 只（{src}）")
    return "\n".join(lines) + "\n"


def generate_kinds(cn: dict) -> str:
    """58 只 PawnKindDef 副本：race 指向克隆 race，其余沿用既有规则。"""
    src = os.path.join(MO_MOD_DIR, "Defs", "Summons", "Summons_Creatures.xml")
    root = ET.parse(src).getroot()
    lines = ['<?xml version="1.0" encoding="utf-8"?>',
             '<Defs>',
             '  <!-- MO 召唤生物 Boss 专用 PawnKindDef 副本：生成物，由 tools/build_mmt_mo_boss_kinds.py 产出。',
             '       要改就改脚本重跑（数据源 = MO Summons_Creatures.xml + MO 官方中文翻译）。',
             '       与 MO 完全隔离：race 指向 MMT 自建克隆 race（MMT_Races_MOBoss.xml），',
             '       本副本 drawSize/阴影放大一倍 + 魔物派系标记 + 中文名写死。 -->']
    count = 0
    for kind in root.findall("PawnKindDef"):
        if kind.get("ParentName") != "MO_SummonKindBase":
            continue
        mo_name = kind.findtext("defName")
        short = mo_name.removeprefix("MO_Summon_")
        combat = kind.findtext("combatPower")
        boss_name = "MMT_MOBoss_" + short
        label = cn.get(mo_name, {}).get("label") or kind.findtext("label") or mo_name
        desc = cn.get(mo_name, {}).get("description") or kind.findtext("description") or ""
        bgd = kind.find("lifeStages/li/bodyGraphicData")
        lines += [
            f'  <PawnKindDef ParentName="MO_SummonKindBase">',
            f'    <defName>{boss_name}</defName>',
            f'    <label>{label}</label>',
            f'    <description>{desc}</description>' if desc else None,
            f'    <race>MMT_MOBossRace_{short}</race>',
            f'    <combatPower>{combat}</combatPower>',
            '    <modExtensions>',
            '      <li Class="MyModeTest.DefModExtension_MMTMonsterFaction" />',
            '    </modExtensions>',
            '    <lifeStages>',
            '      <li>',
            '        <bodyGraphicData>',
            f'          <texPath>{bgd.findtext("texPath")}</texPath>',
            f'          <graphicClass>{bgd.findtext("graphicClass")}</graphicClass>',
            f'          <drawSize>{_scale_vec2(bgd.findtext("drawSize"))}</drawSize>',
        ]
        sd = bgd.find("shadowData")
        if sd is not None:
            lines += [
                f'          <shadowData><volume>{_scale_vec3(sd.findtext("volume"))}</volume>'
                f'<offset>{_scale_vec3(sd.findtext("offset"))}</offset></shadowData>',
            ]
        lines += [
            '        </bodyGraphicData>',
            '      </li>',
            '    </lifeStages>',
            '  </PawnKindDef>',
            '',
        ]
        count += 1
    lines.append('</Defs>')
    text = "\n".join(l for l in lines if l is not None) + "\n"
    if count != 58:
        raise SystemExit(f"[FAIL] MO 召唤生物数量漂移：预期 58 只，实际解析 {count} 只（{src}）")
    return text


def _report(cn: dict, body_hp: dict) -> None:
    src = os.path.join(MO_MOD_DIR, "Defs", "Summons", "Summons_Creatures.xml")
    root = ET.parse(src).getroot()
    print(f"{'Boss':<20}{'身体':<38}{'原总HP':>10}{'新核心HP':>10}{'新scale':>9}")
    for race in root.findall("ThingDef"):
        if race.get("ParentName") != "MO_SummonBase":
            continue
        mo_name = race.findtext("defName")
        body = race.findtext("race/body")
        hs = float(race.findtext("race/baseHealthScale") or 1)
        old_hp = hs * body_hp[body]
        new_hs = float(_fmt(hs * body_hp[body] / CORE_PART_HP))
        print(f"{mo_name.removeprefix('MO_Summon_'):<20}{body:<38}{old_hp:>10.1f}"
              f"{new_hs * CORE_PART_HP:>10.1f}{new_hs:>9}")


def main() -> int:
    cn = _load_cn()
    body_hp = _load_core_body_hp()
    if "--report" in sys.argv:
        _report(cn, body_hp)
        return 0
    outputs = {
        OUT_KINDS_XML: generate_kinds(cn),
        OUT_RACES_XML: generate_races(cn, body_hp),
    }
    if "--check" in sys.argv:
        ok = True
        for path, text in outputs.items():
            if not os.path.exists(path) or open(path, encoding="utf-8").read() != text:
                print(f"[FAIL] {path} 与生成结果不一致，请重跑 --write")
                ok = False
        if ok:
            print("[OK] MO Boss 克隆产物与生成结果一致（58 只 × kinds/races）")
        return 0 if ok else 1
    for path, text in outputs.items():
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
        print(f"[OK] 已生成 {path}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
