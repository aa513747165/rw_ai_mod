#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""MO 召唤生物 Boss 改造（硬依赖 Mana Odyssey，与 MO 完全隔离）静态验证（由 tools/validate_new.py 自动发现）。

隔离结构：MO 原版 Def 只经 XPath「追加 MMT 自有节点」（think tree 补 LordDuty + 7 顶阶 race 挂
Boss AI/登场演出 comp，均对 MO 召唤物 no-op/派系门禁）；Boss 本体走 MMT 自建的 MMT_MOBoss_*
PawnKindDef 副本（生成物，tools/build_mmt_mo_boss_kinds.py 产出，贴图放大一倍+魔物派系标记）。

校验点：
- About.xml 声明了对 JellyCreative.AManaOdyssey 的硬依赖与 loadAfter；csproj 引用 AManaOdyssey.dll；
- 补丁 XML：think tree Insert、7 只顶阶 comp（Boss AI+登场演出 onlyMonsterFaction）齐全；
- 生成物 MMT_PawnKinds_MOBoss.xml：58 只副本、魔物派系标记、与生成器幂等一致（--check）；
- 白名单登记全部 58 只 MMT_MOBoss_* defName；
- 技能表 spell 引用与 MO Defs/Spells 实际名单一致（MO 目录存在时核对，缺失则跳过并提示）；
- ability 引用的 MMT AbilityDef 在 1.7/Defs/AbilityDefs/ 中存在。
"""
from __future__ import annotations

import os
import re
import subprocess
import sys

from validate_mod import fail, parse_xml

ABOUT_XML = "About/About.xml"
CSPROJ = "Source/MyModeTest/MyModeTest.csproj"
PATCH_XML = "1.7/Patches/MMT_Patch_MOSummonBoss.xml"
SUMMONER_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_Dungeon.xml"
GENERATED_XML = "1.7/Defs/PawnKindDefs/MMT_PawnKinds_MOBoss.xml"
GENERATOR = "tools/build_mmt_mo_boss_kinds.py"
AI_CS = "Source/MyModeTest/SummonBoss/MOSummonBossAI.cs"
ABILITY_DEFS_DIR = "1.7/Defs/AbilityDefs"
MO_MOD_DIR = os.environ.get("MANAODYSSEY_MOD_PATH") or next(
    (p for p in (
        r"D:\SteamLibrary\steamapps\workshop\content\294100\3846855664",
        r"D:\steamcmd\steamapps\workshop\content\294100\3846855664",
    ) if os.path.isdir(p)),
    r"D:\SteamLibrary\steamapps\workshop\content\294100\3846855664")

MO_PACKAGE_ID = "JellyCreative.AManaOdyssey"

# 7 只顶阶旗舰 Boss（race defName，comp 补丁挂在共享 race 上）
APEX_RACES = [
    "MO_Summon_Leviathan",
    "MO_Summon_Greatstag",
    "MO_Summon_AtlasTortoise",
    "MO_Summon_Qilin",
    "MO_Summon_WinterWolf",
    "MO_Summon_UmbralBehemoth",
    "MO_Summon_BrassColossus",
]


def _check_about():
    root = parse_xml(ABOUT_XML)
    text = open(ABOUT_XML, encoding="utf-8").read()
    if MO_PACKAGE_ID not in text:
        fail(f"About.xml 未声明 {MO_PACKAGE_ID} 依赖")
    deps = [d.findtext("packageId") for d in root.iter("li") if d.findtext("packageId")]
    if MO_PACKAGE_ID not in deps:
        fail(f"About.xml modDependencies 缺少 {MO_PACKAGE_ID}")
    load_after = [li.text for li in root.find("loadAfter") or []]
    if MO_PACKAGE_ID not in load_after:
        fail(f"About.xml loadAfter 缺少 {MO_PACKAGE_ID}")


def _check_csproj():
    text = open(CSPROJ, encoding="utf-8").read()
    if "AManaOdyssey" not in text:
        fail(f"{CSPROJ} 未引用 AManaOdyssey.dll")
    if "ManaOdysseyModPath" not in text:
        fail(f"{CSPROJ} 缺少 ManaOdysseyModPath 属性")


def _check_patch():
    if not os.path.exists(PATCH_XML):
        fail(f"缺少补丁文件 {PATCH_XML}")
        return
    parse_xml(PATCH_XML)
    text = open(PATCH_XML, encoding="utf-8").read()
    if "treeDef>LordDuty</treeDef>" not in text:
        fail(f"{PATCH_XML} 未给 MO_Summon think tree 补 LordDuty 子树")
    if text.count("CompProperties_MOSummonBossAI") < 7:
        fail(f"{PATCH_XML} 中 CompProperties_MOSummonBossAI 不足 7 处（顶阶 7 只）")
    if text.count("CompProperties_MMTBossEntrance") < 7:
        fail(f"{PATCH_XML} 中 CompProperties_MMTBossEntrance 不足 7 处")
    if text.count("<onlyMonsterFaction>true</onlyMonsterFaction>") < 7:
        fail(f"{PATCH_XML} 登场演出 onlyMonsterFaction 门禁不足 7 处（MO 玩家侧召唤物防误触发）")
    for name in APEX_RACES:
        if f'defName="{name}"' not in text:
            fail(f"{PATCH_XML} 未覆盖顶阶 race {name}")
    # 隔离要求：补丁不再改 MO 的 PawnKindDef（副本化后派系标记/贴图放大全走 MMT 生成物）
    if "Defs/PawnKindDef[" in text or "Defs/PawnKindDef/" in text:
        fail(f"{PATCH_XML} 不应再补丁 MO 的 PawnKindDef（隔离要求：副本走 MMT_MOBoss 生成物）")


def _check_generated():
    if not os.path.exists(GENERATED_XML):
        fail(f"缺少生成物 {GENERATED_XML}（请跑 {GENERATOR} --write）")
        return
    parse_xml(GENERATED_XML)
    text = open(GENERATED_XML, encoding="utf-8").read()
    if text.count("<PawnKindDef ParentName=\"MO_SummonKindBase\">") != 58:
        fail(f"{GENERATED_XML} 副本数量应为 58 只")
    if text.count("MMT_MOBoss_") != 58:
        fail(f"{GENERATED_XML} MMT_MOBoss_ defName 应为 58 个")
    if text.count("DefModExtension_MMTMonsterFaction") != 58:
        fail(f"{GENERATED_XML} 魔物派系标记应为 58 处")
    # 幂等校验：与生成器输出一致（MO 目录缺失时生成器自报失败）
    env = dict(os.environ, PYTHONIOENCODING="utf-8")
    r = subprocess.run([sys.executable, GENERATOR, "--check"], env=env,
                       capture_output=True, text=True, encoding="utf-8", errors="replace")
    if r.returncode != 0:
        fail(f"生成器幂等校验失败：{(r.stdout + r.stderr).strip()}")


def _check_whitelist():
    text = open(SUMMONER_XML, encoding="utf-8").read()
    count = len(re.findall(r"<li>MMT_MOBoss_[A-Za-z]+</li>", text))
    if count != 58:
        fail(f"召唤器白名单 MMT_MOBoss_* 应为 58 个，实际 {count} 个")
    for name in APEX_RACES:
        boss = "MMT_MOBoss_" + name.removeprefix("MO_Summon_")
        if f"<li>{boss}</li>" not in text:
            fail(f"召唤器白名单缺少顶阶 {boss}")
    # MO 原版 defName 不应直接进白名单（隔离后走 MMT 副本）
    if re.search(r"<li>MO_Summon_[A-Za-z]+</li>", text):
        fail("召唤器白名单残留 MO 原版 defName（应走 MMT_MOBoss 副本）")


def _check_skill_refs():
    """技能表 spell 引用与 MO Defs/Spells 一致；ability 引用在 MMT AbilityDefs 中存在。"""
    text = open(PATCH_XML, encoding="utf-8").read()
    spells = sorted(set(re.findall(r"<spell>([^<]+)</spell>", text)))
    if len(spells) < 7 * 2:
        fail(f"{PATCH_XML} 技能表 MO 法术条目过少（{len(spells)} 个）")
    abilities = sorted(set(re.findall(r"<ability>([^<]+)</ability>", text)))
    spells_dir = os.path.join(MO_MOD_DIR, "Defs", "Spells")
    if not os.path.isdir(spells_dir):
        print(f"  [跳过] MO mod 目录不存在（{MO_MOD_DIR}），跳过法术 defName 核对")
    else:
        mo_spells_text = ""
        for root_dir, _dirs, files in os.walk(spells_dir):
            for f in files:
                if f.endswith(".xml"):
                    mo_spells_text += open(os.path.join(root_dir, f), encoding="utf-8").read()
        for sp in spells:
            if f"<defName>{sp}</defName>" not in mo_spells_text:
                fail(f"MO Defs/Spells 中不存在法术 {sp}（技能表与 MO 版本不匹配）")
    if abilities:
        mmt_ability_text = ""
        if os.path.isdir(ABILITY_DEFS_DIR):
            for f in os.listdir(ABILITY_DEFS_DIR):
                if f.endswith(".xml"):
                    mmt_ability_text += open(os.path.join(ABILITY_DEFS_DIR, f), encoding="utf-8").read()
        for ab in abilities:
            if f"<defName>{ab}</defName>" not in mmt_ability_text:
                fail(f"1.7/Defs/AbilityDefs 中不存在 MMT 技能 {ab}")


def _check_ai_cs():
    if not os.path.exists(AI_CS):
        fail(f"缺少 AI 文件 {AI_CS}")
        return
    text = open(AI_CS, encoding="utf-8").read()
    for marker in ("CompMOSummonBossAI", "SpellRun", "CastFromSource", "MMTMonsterFaction"):
        if marker not in text:
            fail(f"{AI_CS} 未包含 {marker}")


def validate_moboss():
    _check_about()
    _check_csproj()
    _check_patch()
    _check_generated()
    _check_whitelist()
    _check_ai_cs()
    _check_skill_refs()


SUITES = {"moboss": validate_moboss}
