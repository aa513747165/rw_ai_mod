#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""召唤兽 Boss 全套克隆生成器（产物是生成物，要改就改本脚本重跑）。

2026-12-17 起召唤兽 Boss 走「全自建克隆」：只用原作 RimWorld: Summons 的贴图/音效/技能演出
（renderTree、modExtensions 演出扩展、CompSummoned 技能管线、JobDriver 全部原样保留引用），
race/PawnKindDef 全部自建，原作 Def 零改动（玩家侧召唤物彻底不受影响）。
克隆 race 用共享单核心部件身体 MMT_Body_BossCore（唯一部件 HP = 总血条，护甲/减伤/治疗走
原版原生结算），baseHealthScale 按「原身体 Σ部件 hitPoints × 原 scale ÷ 核心部件 hitPoints(1000)」
等比换算，总血量与原作一致。

数据源：
- 原作召唤兽定义：$SUMMONS_MOD_PATH/Common/Defs/Creatures/*.xml（11 只 Boss）
- 中文名：1.7/Languages/ChineseSimplified/DefInjected/{ThingDef,PawnKindDef}/MMT_SummonsBoss.xml
- 原版身体 Σ部件 hitPoints：$RIMWORLD_PATH/Data/Core/Defs/Bodies/*.xml

产物：
- 1.7/Defs/ThingDefs_Races/MMT_Races_SummonBoss.xml（11 个 race 克隆：原作 comps/modExtensions
  全保留 + Boss AI/登场演出 comp + DefModExtension_MMTBossKernel，单核心身体+HP 换算）
- 1.7/Defs/PawnKindDefs/MMT_PawnKinds_SummonBoss.xml（11 只 kind 克隆：drawSize 翻倍+
  魔物派系标记+中文名）

用法：
    python tools/build_mmt_summon_bosses.py --write    # 生成/覆盖
    python tools/build_mmt_summon_bosses.py --check    # 幂等校验（不一致返回 1）
    python tools/build_mmt_summon_bosses.py --report   # 打印 原总HP vs 新核心HP 对照
"""
from __future__ import annotations

import copy
import os
import re
import sys
import xml.etree.ElementTree as ET

from build_mmt_mo_boss_kinds import (
    CORE_PART_HP,
    _fmt,
    _load_core_body_hp,
    _scale_vec2,
    _scale_vec3,
)

OUT_RACES_XML = "1.7/Defs/ThingDefs_Races/MMT_Races_SummonBoss.xml"
OUT_KINDS_XML = "1.7/Defs/PawnKindDefs/MMT_PawnKinds_SummonBoss.xml"
CN_RACE_XML = "1.7/Languages/ChineseSimplified/DefInjected/ThingDef/MMT_SummonsBoss.xml"
CN_KIND_XML = "1.7/Languages/ChineseSimplified/DefInjected/PawnKindDef/MMT_SummonsBoss.xml"

SUMMONS_MOD_DIR = os.environ.get("SUMMONS_MOD_PATH") or next(
    (p for p in (
        r"D:\SteamLibrary\steamapps\workshop\content\294100\3843714467",
        r"D:\steamcmd\steamapps\workshop\content\294100\3843714467",
    ) if os.path.isdir(p)),
    r"D:\SteamLibrary\steamapps\workshop\content\294100\3843714467")

# 11 只召唤兽 Boss（原作 kind 与 race 同名 Summons_<名>；文件 =  Creatures/<名>.xml，姐妹在 Sisters.xml）
BOSS_NAMES = [
    "Varkhan", "Azrakh", "Eiravel", "Isharu", "Kaethros", "Ordrahm",
    "Raizan", "Saryth", "Seylune", "Vaelith", "Aeloth",
]
BOSS_FILES = {
    "Seylune": "Sisters.xml",
    "Vaelith": "Sisters.xml",
}

# 登场演出音效（沿用已退役补丁的映射；姐妹共用 Sisters_Entrance）
ENTRANCE_SOUNDS = {
    "Seylune": "Summons_Sisters_Entrance",
    "Vaelith": "Summons_Sisters_Entrance",
}


def _boss_file(name: str) -> str:
    return BOSS_FILES.get(name, f"{name}.xml")


def _scale_draw_size(text: str, factor: float = 2.0) -> str:
    """drawSize 等比缩放：标量（4.8）或 (x, y) 向量都支持。"""
    text = text.strip()
    if text.startswith("("):
        return _scale_vec2(text, factor)
    return _fmt(float(text) * factor)


def _load_cn() -> dict:
    """召唤兽中文名：Summons_<名> → label（race 与 kind 两册合并，label 同源）。"""
    cn = {}
    for path in (CN_RACE_XML, CN_KIND_XML):
        if not os.path.exists(path):
            continue
        for elem in ET.parse(path).getroot():
            m = re.match(r"(Summons_[A-Za-z]+)\.label", elem.tag)
            if m:
                cn[m.group(1)] = (elem.text or "").strip()
    return cn


def _deep_merge(base: ET.Element, child: ET.Element) -> ET.Element:
    """RimWorld 式递归继承合并：child 元素按 tag 覆盖 base 同 tag 元素，双方都有子元素则递归。"""
    merged = copy.deepcopy(base)
    for ce in child:
        old = merged.find(ce.tag)
        if old is None:
            merged.append(ce)
        elif len(old) and len(ce):
            merged[ list(merged).index(old) ] = _deep_merge(old, ce)
        else:
            merged[list(merged).index(old)] = copy.deepcopy(ce)
    # 节点自身属性只保留 child 的（与 RimWorld XML 继承一致）：
    # 否则基类的 Name/Abstract 会漏进合并结果（Sisters.xml 两只姐妹曾因此
    # 带上 Summons_SisterBase + Abstract=True → 重名注册失败、race 丢失）。
    merged.attrib.clear()
    merged.attrib.update(child.attrib)
    return merged


def _load_boss_defs(name: str):
    """读取一只 Boss 的 race ThingDef（解析文件内抽象基类合并）与 PawnKindDef。"""
    path = os.path.join(SUMMONS_MOD_DIR, "Common", "Defs", "Creatures", _boss_file(name))
    root = ET.parse(path).getroot()
    named = {el.get("Name"): el for el in root.findall("ThingDef") if el.get("Name")}
    race = None
    kind = None
    for el in root.findall("ThingDef"):
        if el.findtext("defName") == f"Summons_{name}":
            race = el
            break
    if race is None:
        raise SystemExit(f"[FAIL] {path} 中找不到 race Summons_{name}")
    parent = race.get("ParentName")
    if parent and parent in named:
        race = _deep_merge(named[parent], race)
    for el in root.findall("PawnKindDef"):
        if el.findtext("defName") == f"Summons_{name}":
            kind = el
            break
    if kind is None:
        raise SystemExit(f"[FAIL] {path} 中找不到 PawnKindDef Summons_{name}")
    return race, kind


def generate_races(cn: dict, body_hp: dict) -> str:
    """11 个 race 克隆：原作 comps/modExtensions 全保留 + 单核心身体 + HP 换算 + AI/登场/kernel。"""
    lines = ['<?xml version="1.0" encoding="utf-8"?>',
             '<Defs>',
             '  <!-- 召唤兽 Boss 专用 race 克隆：生成物，由 tools/build_mmt_summon_bosses.py 产出。',
             '       只用原作的贴图/音效/技能演出（renderTree、modExtensions 演出扩展、CompSummoned 技能管线',
             '       原样保留引用），race 全自建、原作零改动。单核心部件身体 MMT_Body_BossCore（唯一部件=总血条，',
             '       护甲/减伤/治疗走原版原生结算），baseHealthScale 按原总血量等比换算；',
             '       追加 Boss AI/登场演出 comp 与 DefModExtension_MMTBossKernel 门控标记。 -->']
    for name in BOSS_NAMES:
        race, _kind = _load_boss_defs(name)
        body = race.findtext("race/body")
        hs = float(race.findtext("race/baseHealthScale") or 1)
        if body not in body_hp or body_hp[body] <= 0:
            raise SystemExit(f"[FAIL] 原版身体 {body}（Summons_{name}）Σ hitPoints 解析失败")
        new_hs = hs * body_hp[body] / CORE_PART_HP

        el = copy.deepcopy(race)
        el.set("ParentName", "AnimalThingBase")
        el.find("defName").text = "MMT_SummonBoss_" + name
        label = el.find("label")
        label.text = cn.get(f"Summons_{name}") or label.text or name
        stats = el.find("statBases")
        if stats is None:
            stats = ET.SubElement(el, "statBases")
        ET.SubElement(stats, "PainShockThreshold").text = "999"
        race_node = el.find("race")
        race_node.find("body").text = "MMT_Body_BossCore"
        race_node.find("baseHealthScale").text = _fmt(new_hs)
        # comps：原作全保留（CompSummoned 技能管线/Glower），追加 Boss AI + 登场演出
        comps = el.find("comps")
        if comps is None:
            comps = ET.SubElement(el, "comps")
        sound = ENTRANCE_SOUNDS.get(name, f"Summons_{name}_Entrance")
        comps.append(ET.fromstring('<li Class="MyModeTest.CompProperties_SummonBossAI" />'))
        comps.append(ET.fromstring(
            f'<li Class="MyModeTest.CompProperties_MMTBossEntrance">'
            f"<soundDefName>{sound}</soundDefName></li>"))
        # modExtensions：原作演出扩展全保留，追加 kernel 门控标记
        exts = el.find("modExtensions")
        if exts is None:
            exts = ET.SubElement(el, "modExtensions")
        exts.append(ET.fromstring('<li Class="MyModeTest.DefModExtension_MMTBossKernel" />'))
        ET.indent(el, space="  ")
        lines.append("  " + ET.tostring(el, encoding="unicode").replace("\n", "\n  "))
        lines.append("")
    lines.append("</Defs>")
    return "\n".join(lines) + "\n"


def generate_kinds(cn: dict) -> str:
    """11 只 PawnKindDef 克隆：race 指向克隆 race，drawSize/阴影放大一倍 + 魔物派系标记 + 中文名。"""
    lines = ['<?xml version="1.0" encoding="utf-8"?>',
             '<Defs>',
             '  <!-- 召唤兽 Boss 专用 PawnKindDef 克隆：生成物，由 tools/build_mmt_summon_bosses.py 产出。',
             '       race 指向 MMT 自建克隆 race（MMT_Races_SummonBoss.xml），drawSize/阴影放大一倍',
             '       + 魔物派系标记 + 中文名写死；原作 PawnKindDef 零改动。 -->']
    for name in BOSS_NAMES:
        _race, kind = _load_boss_defs(name)
        boss_name = "MMT_SummonBoss_" + name
        label = cn.get(f"Summons_{name}") or kind.findtext("label") or name
        bgd = kind.find("lifeStages/li/bodyGraphicData")
        lines += [
            f'  <PawnKindDef ParentName="AnimalKindBase">',
            f'    <defName>{boss_name}</defName>',
            f'    <label>{label}</label>',
            f'    <race>{boss_name}</race>',
            f'    <combatPower>{kind.findtext("combatPower")}</combatPower>',
            f'    <ecoSystemWeight>{kind.findtext("ecoSystemWeight") or 0}</ecoSystemWeight>',
            '    <canArriveManhunter>false</canArriveManhunter>',
            '    <modExtensions>',
            '      <li Class="MyModeTest.DefModExtension_MMTMonsterFaction" />',
            '    </modExtensions>',
            '    <lifeStages>',
            '      <li>',
            '        <bodyGraphicData>',
            f'          <texPath>{bgd.findtext("texPath")}</texPath>',
            f'          <graphicClass>{bgd.findtext("graphicClass")}</graphicClass>',
            f'          <drawSize>{_scale_draw_size(bgd.findtext("drawSize"))}</drawSize>',
        ]
        sd = bgd.find("shadowData")
        if sd is not None:
            lines.append(
                f'          <shadowData><volume>{_scale_vec3(sd.findtext("volume"))}</volume>'
                f'<offset>{_scale_vec3(sd.findtext("offset"))}</offset></shadowData>')
        lines += [
            '        </bodyGraphicData>',
            '      </li>',
            '    </lifeStages>',
            '  </PawnKindDef>',
            '',
        ]
    lines.append("</Defs>")
    return "\n".join(lines) + "\n"


def _report(body_hp: dict) -> None:
    print(f"{'Boss':<12}{'身体':<38}{'原总HP':>10}{'新核心HP':>10}{'新scale':>9}")
    for name in BOSS_NAMES:
        race, _kind = _load_boss_defs(name)
        body = race.findtext("race/body")
        hs = float(race.findtext("race/baseHealthScale") or 1)
        old_hp = hs * body_hp[body]
        new_hs = float(_fmt(hs * body_hp[body] / CORE_PART_HP))
        print(f"{name:<12}{body:<38}{old_hp:>10.1f}{new_hs * CORE_PART_HP:>10.1f}{new_hs:>9}")


def main() -> int:
    cn = _load_cn()
    body_hp = _load_core_body_hp()
    if "--report" in sys.argv:
        _report(body_hp)
        return 0
    outputs = {
        OUT_RACES_XML: generate_races(cn, body_hp),
        OUT_KINDS_XML: generate_kinds(cn),
    }
    if "--check" in sys.argv:
        ok = True
        for path, text in outputs.items():
            if not os.path.exists(path) or open(path, encoding="utf-8").read() != text:
                print(f"[FAIL] {path} 与生成结果不一致，请重跑 --write")
                ok = False
        if ok:
            print("[OK] 召唤兽 Boss 克隆产物与生成结果一致（11 只 × races/kinds）")
        return 0 if ok else 1
    for path, text in outputs.items():
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
        print(f"[OK] 已生成 {path}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
