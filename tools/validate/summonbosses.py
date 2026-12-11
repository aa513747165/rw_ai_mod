#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""召唤兽 Boss 改造（硬依赖 RimWorld: Summons）静态验证（由 tools/validate_new.py 自动发现）。

2026-12-11 起召唤兽 Boss 不再自研移植：直接复用原作 PawnKindDef/race/技能 JobDriver，
MMT 只提供敌对 Boss 化的 AI 决策层（CompSummonBossAI）+ 魔物派系补丁 + 召唤器白名单。

校验点：
- About.xml 声明了对 patrickschwarzer.summons 的硬依赖与 loadAfter；
- 补丁 XML 覆盖全部 11 只原作 PawnKindDef 与 11 个 race ThingDef；
- Boss 召唤器白名单使用原作 defName；
- C# 技能表引用的 JobDef defName 与原作 XML 一致（原作目录存在时核对，缺失则跳过并提示）；
- 登场音效 defName 在原作 SoundDef 中存在。
"""
from __future__ import annotations

import os
import re

from validate_mod import fail, parse_xml

ABOUT_XML = "About/About.xml"
PATCH_XML = "1.7/Patches/MMT_Patch_SummonsBoss.xml"
SUMMONER_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_Dungeon.xml"
AI_CS = "Source/MyModeTest/SummonBoss/SummonBossAI.cs"
TRANSLATION_KIND_XML = "1.7/Languages/ChineseSimplified/DefInjected/PawnKindDef/MMT_SummonsBoss.xml"
TRANSLATION_RACE_XML = "1.7/Languages/ChineseSimplified/DefInjected/ThingDef/MMT_SummonsBoss.xml"
SUMMONS_MOD_DIR = os.environ.get("SUMMONS_MOD_PATH") or next(
    (p for p in (
        r"D:\SteamLibrary\steamapps\workshop\content\294100\3843714467",
        r"D:\steamcmd\steamapps\workshop\content\294100\3843714467",
    ) if os.path.isdir(p)),
    r"D:\SteamLibrary\steamapps\workshop\content\294100\3843714467")

# 11 只召唤兽 Boss（kind 与 race 同名）
BOSS_NAMES = [
    "Varkhan", "Azrakh", "Eiravel", "Isharu", "Kaethros", "Ordrahm",
    "Raizan", "Saryth", "Seylune", "Vaelith", "Aeloth",
]

# AI 技能表用到的原作 JobDef（SummonBossAI.cs 硬编码引用，需与原作 XML 对齐）
EXPECTED_JOBS = [
    "Summons_EmberRock", "Summons_Cremate", "Summons_Doomstar",
    "Summons_Worldbreak", "Summons_VerdantPulse", "Summons_Mend",
    "Summons_ElderTree", "Summons_GuardianRay", "Summons_HealingLight",
    "Summons_Judgment", "Summons_WaterPrison", "Summons_Tsunami",
    "Summons_AnvilWard", "Summons_ForgeBlessing", "Summons_BladeStorm",
    "Summons_Onslaught", "Summons_BallLightning", "Summons_Thunderstorm",
    "Summons_FrostBind", "Summons_GlacierFall", "Summons_PolarNight",
    "Summons_PolarNightJoin", "Summons_Turbine", "Summons_WindBlade",
    "Summons_Tempest",
]


def _check_about():
    root = parse_xml(ABOUT_XML)
    text = open(ABOUT_XML, encoding="utf-8").read()
    if "patrickschwarzer.summons" not in text:
        fail("About.xml 未声明 patrickschwarzer.summons 依赖")
    deps = [d.findtext("packageId") for d in root.iter("li") if d.findtext("packageId")]
    if "patrickschwarzer.summons" not in deps:
        fail("About.xml modDependencies 缺少 patrickschwarzer.summons")
    load_after = [li.text for li in root.find("loadAfter") or []]
    if "patrickschwarzer.summons" not in load_after:
        fail("About.xml loadAfter 缺少 patrickschwarzer.summons")


def _check_patch():
    if not os.path.exists(PATCH_XML):
        fail(f"缺少补丁文件 {PATCH_XML}")
        return
    parse_xml(PATCH_XML)
    text = open(PATCH_XML, encoding="utf-8").read()
    for name in BOSS_NAMES:
        if f'Summons_{name}' not in text:
            fail(f"{PATCH_XML} 未覆盖 Summons_{name}")
    if text.count("CompProperties_SummonBossAI") < 11:
        fail(f"{PATCH_XML} 中 CompProperties_SummonBossAI 不足 11 处")
    if text.count("DefModExtension_MMTMonsterFaction") < 1:
        fail(f"{PATCH_XML} 未挂魔物派系标记")


def _check_summoner_whitelist():
    text = open(SUMMONER_XML, encoding="utf-8").read()
    for name in BOSS_NAMES:
        if f"<li>Summons_{name}</li>" not in text:
            fail(f"召唤器白名单缺少 Summons_{name}")
    # 旧的自研 defName 不应残留
    leftovers = re.findall(r"MMT_Boss(Varkhan|Azrakh|Eiravel|Isharu|Kaethros|Ordrahm|Raizan|Saryth|Seylune|Vaelith|Aeloth)", text)
    if leftovers:
        fail(f"召唤器白名单残留自研 defName: {leftovers}")


def _check_ai_cs():
    text = open(AI_CS, encoding="utf-8").read()
    for job in EXPECTED_JOBS:
        if f'"{job}"' not in text:
            fail(f"{AI_CS} 技能表未引用 {job}")
    for name in BOSS_NAMES:
        if f'"Summons_{name}"' not in text:
            fail(f"{AI_CS} 技能表缺少种族 Summons_{name}")


def _check_against_original():
    """原作目录存在时：核对 JobDef/音效 defName 与原作 XML 一致。"""
    defs_dir = os.path.join(SUMMONS_MOD_DIR, "Common", "Defs")
    if not os.path.isdir(defs_dir):
        print(f"  [跳过] 原作 mod 目录不存在（{SUMMONS_MOD_DIR}），跳过原作 defName 核对")
        return
    original_text = ""
    for root_dir, _dirs, files in os.walk(defs_dir):
        for f in files:
            if f.endswith(".xml"):
                original_text += open(os.path.join(root_dir, f), encoding="utf-8").read()
    for job in EXPECTED_JOBS:
        if f"<defName>{job}</defName>" not in original_text:
            fail(f"原作 XML 中不存在 JobDef {job}（AI 技能表与原作版本不匹配）")
    # 登场音效
    patch_text = open(PATCH_XML, encoding="utf-8").read()
    for snd in re.findall(r"<soundDefName>([^<]+)</soundDefName>", patch_text):
        if f"<defName>{snd}</defName>" not in original_text:
            fail(f"原作 XML 中不存在 SoundDef {snd}（登场音效）")


def _check_translations():
    """11 只 Boss 的 PawnKindDef/种族中文名翻译（Boss 召唤器菜单辨识用）须齐全。"""
    for path, kind in ((TRANSLATION_KIND_XML, "PawnKindDef"), (TRANSLATION_RACE_XML, "ThingDef")):
        if not os.path.exists(path):
            fail(f"缺少召唤兽中文翻译文件 {path}")
            continue
        parse_xml(path)
        text = open(path, encoding="utf-8").read()
        for name in BOSS_NAMES:
            if f"<Summons_{name}.label>" not in text:
                fail(f"{path}（{kind}）缺少 Summons_{name}.label 翻译")


def validate_summonbosses():
    _check_about()
    _check_patch()
    _check_summoner_whitelist()
    _check_ai_cs()
    _check_translations()
    _check_against_original()


SUITES = {"summonbosses": validate_summonbosses}
