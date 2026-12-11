#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""MO 召唤生物 Boss 专用 PawnKindDef 副本生成器（产物是生成物，要改就改本脚本重跑）。

数据源：
- MO 召唤生物定义：$MANAODYSSEY_MOD_PATH/Defs/Summons/Summons_Creatures.xml（58 只）
- MO 官方中文翻译：D:/steamcmd/.../3848404785 DefInjected PawnKindDef（中文 label/description）

产物：1.7/Defs/PawnKindDefs/MMT_PawnKinds_MOBoss.xml
- defName：MMT_MOBoss_<原名>（MO_Summon_Leviathan → MMT_MOBoss_Leviathan）
- ParentName 沿用 MO_SummonKindBase（继承 ecoSystemWeight=0 / overrideDeathOnDownedChance=0）
- race 指向 MO 原 race（共享统计/身体，MO 零改动）
- drawSize 与 shadowData 等比放大一倍（与 MO 原版召唤物视觉区分 Boss）
- 挂 DefModExtension_MMTMonsterFaction（BossPool 路由进 MMT_Monster 派系）

用法：
    python tools/build_mmt_mo_boss_kinds.py --write   # 生成/覆盖
    python tools/build_mmt_mo_boss_kinds.py --check   # 幂等校验（不一致返回 1）
"""
from __future__ import annotations

import os
import re
import sys
import xml.etree.ElementTree as ET

OUT_XML = "1.7/Defs/PawnKindDefs/MMT_PawnKinds_MOBoss.xml"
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


def _fmt(v: float) -> str:
    """数值格式化：最多两位小数，去尾随零。"""
    s = f"{v:.2f}".rstrip("0").rstrip(".")
    return s if s else "0"


def _scale_vec2(text: str, factor: float = 2.0) -> str:
    """(a, b) 向量文本等比缩放。"""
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
    """MO 官方中文翻译：defName → (label, description)。"""
    path = os.path.join(MO_CN_DIR, "Languages", "ChineseSimplified", "DefInjected",
                        "PawnKindDef", "PawnKindDef_Summons_Creatures.xml")
    cn = {}
    if os.path.exists(path):
        root = ET.parse(path).getroot()
        for elem in root:
            m = re.match(r"(MO_Summon_[A-Za-z]+)\.(label|description)", elem.tag)
            if m:
                cn.setdefault(m.group(1), {})[m.group(2)] = (elem.text or "").strip()
    return cn


def generate() -> str:
    src = os.path.join(MO_MOD_DIR, "Defs", "Summons", "Summons_Creatures.xml")
    root = ET.parse(src).getroot()
    cn = _load_cn()
    lines = ['<?xml version="1.0" encoding="utf-8"?>',
             '<Defs>',
             '  <!-- MO 召唤生物 Boss 专用 PawnKindDef 副本：生成物，由 tools/build_mmt_mo_boss_kinds.py 产出。',
             '       要改就改脚本重跑（数据源 = MO Summons_Creatures.xml + MO 官方中文翻译）。',
             '       与 MO 完全隔离：MO 原版 PawnKindDef 零改动（MO 召唤物保持原尺寸/无派系标记），',
             '       本副本 drawSize/阴影放大一倍 + 魔物派系标记 + 中文名写死。 -->']
    count = 0
    for kind in root.findall("PawnKindDef"):
        if kind.get("ParentName") != "MO_SummonKindBase":
            continue
        mo_name = kind.findtext("defName")
        race = kind.findtext("race")
        combat = kind.findtext("combatPower")
        boss_name = "MMT_MOBoss_" + mo_name.removeprefix("MO_Summon_")
        label = cn.get(mo_name, {}).get("label") or kind.findtext("label") or mo_name
        desc = cn.get(mo_name, {}).get("description") or kind.findtext("description") or ""
        bgd = kind.find("lifeStages/li/bodyGraphicData")
        lines += [
            f'  <PawnKindDef ParentName="MO_SummonKindBase">',
            f'    <defName>{boss_name}</defName>',
            f'    <label>{label}</label>',
            f'    <description>{desc}</description>' if desc else None,
            f'    <race>{race}</race>',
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


def main() -> int:
    check = "--check" in sys.argv
    text = generate()
    if check:
        if not os.path.exists(OUT_XML):
            print(f"[FAIL] 缺少产物 {OUT_XML}，请先 --write")
            return 1
        old = open(OUT_XML, encoding="utf-8").read()
        if old != text:
            print(f"[FAIL] {OUT_XML} 与生成结果不一致，请重跑 --write")
            return 1
        print(f"[OK] {OUT_XML} 与生成结果一致（58 只）")
        return 0
    os.makedirs(os.path.dirname(OUT_XML), exist_ok=True)
    with open(OUT_XML, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    print(f"[OK] 已生成 {OUT_XML}（58 只）")
    return 0


if __name__ == "__main__":
    sys.exit(main())
