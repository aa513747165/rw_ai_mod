#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""MO 召唤生物 Boss 全自建克隆（硬依赖 Mana Odyssey，与 MO 完全隔离）静态验证
（由 tools/validate_new.py 自动发现）。

2026-12-17 起 MO Boss 走「全自建克隆」：race/PawnKindDef 全部 MMT 自建（生成物，
tools/build_mmt_mo_boss_kinds.py 产出，单核心部件身体 + Boss AI/登场/kernel 全在克隆里），
MO 原版 Def 唯一改动 = think tree 补 LordDuty 子树（对 MO 召唤物 no-op）。

校验点：
- About.xml 声明硬依赖与 loadAfter；csproj 引用 AManaOdyssey.dll；
- 补丁 XML 只剩 think tree LordDuty（comps 补丁已全部迁移进克隆 race）；
- 生成物 kinds：58 只副本、魔物派系标记、race 指向克隆；
- 生成物 races：58 个克隆、单核心身体、kernel 标记、PainShockThreshold、
  顶阶 7 只带技能表+登场演出；
- 白名单登记全部 58 只 MMT_MOBoss_* defName；
- 技能表 spell 引用与 MO Defs/Spells 实际名单一致（MO 目录存在时核对）；
- 生成器 --check 幂等。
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
GENERATED_KINDS_XML = "1.7/Defs/PawnKindDefs/MMT_PawnKinds_MOBoss.xml"
GENERATED_RACES_XML = "1.7/Defs/ThingDefs_Races/MMT_Races_MOBoss.xml"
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

# 7 只顶阶旗舰 Boss（短名；克隆 race 带技能表+登场演出）
APEX_NAMES = [
    "Leviathan", "Greatstag", "AtlasTortoise", "Qilin",
    "WinterWolf", "UmbralBehemoth", "BrassColossus",
]


def _text(path: str) -> str:
    return open(path, encoding="utf-8").read()


def _check_about():
    root = parse_xml(ABOUT_XML)
    text = _text(ABOUT_XML)
    if MO_PACKAGE_ID not in text:
        fail(f"About.xml 未声明 {MO_PACKAGE_ID} 依赖")
    deps = [d.findtext("packageId") for d in root.iter("li") if d.findtext("packageId")]
    if MO_PACKAGE_ID not in deps:
        fail(f"About.xml modDependencies 缺少 {MO_PACKAGE_ID}")
    load_after = [li.text for li in root.find("loadAfter") or []]
    if MO_PACKAGE_ID not in load_after:
        fail(f"About.xml loadAfter 缺少 {MO_PACKAGE_ID}")


def _check_csproj():
    text = _text(CSPROJ)
    if "AManaOdyssey" not in text:
        fail(f"{CSPROJ} 未引用 AManaOdyssey.dll")
    if "ManaOdysseyModPath" not in text:
        fail(f"{CSPROJ} 缺少 ManaOdysseyModPath 属性")


def _check_patch():
    """补丁只剩 think tree LordDuty；comps 补丁已全部迁移进克隆 race（MO 原版 race 零改动）。"""
    if not os.path.exists(PATCH_XML):
        fail(f"缺少补丁文件 {PATCH_XML}")
        return
    parse_xml(PATCH_XML)
    text = _text(PATCH_XML)
    if "treeDef>LordDuty</treeDef>" not in text:
        fail(f"{PATCH_XML} 未给 MO_Summon think tree 补 LordDuty 子树")
    if "CompProperties_" in text:
        fail(f"{PATCH_XML} 不应再挂 comp（克隆体系后 comp 全在 MMT_Races_MOBoss.xml 生成物里）")
    if "Defs/ThingDef[" in text or "Defs/PawnKindDef[" in text:
        fail(f"{PATCH_XML} 不应再补丁 MO 的 ThingDef/PawnKindDef（隔离要求：全套走 MMT 克隆）")


def _check_generated():
    for path in (GENERATED_KINDS_XML, GENERATED_RACES_XML):
        if not os.path.exists(path):
            fail(f"缺少生成物 {path}（请跑 {GENERATOR} --write）")
    kinds = _text(GENERATED_KINDS_XML)
    races = _text(GENERATED_RACES_XML)
    # kinds：58 只副本、魔物派系标记、race 指向克隆
    if kinds.count('<PawnKindDef ParentName="MO_SummonKindBase">') != 58:
        fail(f"{GENERATED_KINDS_XML} 副本数量应为 58 只")
    if kinds.count("DefModExtension_MMTMonsterFaction") != 58:
        fail(f"{GENERATED_KINDS_XML} 魔物派系标记应为 58 处")
    if kinds.count("<race>MMT_MOBossRace_") != 58:
        fail(f"{GENERATED_KINDS_XML} race 应全部指向 MMT_MOBossRace_ 克隆")
    # races：58 个克隆、单核心身体、kernel、PainShockThreshold、AI comp
    if races.count("<defName>MMT_MOBossRace_") != 58:
        fail(f"{GENERATED_RACES_XML} race 克隆应为 58 个")
    if races.count("<body>MMT_Body_BossCore</body>") != 58:
        fail(f"{GENERATED_RACES_XML} 单核心身体应为 58 处")
    if races.count('Class="MyModeTest.DefModExtension_MMTBossKernel"') != 58:
        fail(f"{GENERATED_RACES_XML} kernel 门控标记应为 58 处")
    if races.count("<PainShockThreshold>999</PainShockThreshold>") != 58:
        fail(f"{GENERATED_RACES_XML} PainShockThreshold 999 应为 58 处")
    if races.count("CompProperties_MOSummonBossAI") != 58:
        fail(f"{GENERATED_RACES_XML} Boss AI comp 应为 58 处")
    if races.count("CompProperties_MMTBossEntrance") != 7:
        fail(f"{GENERATED_RACES_XML} 登场演出 comp 应为 7 处（顶阶）")
    for name in APEX_NAMES:
        if f"<defName>MMT_MOBossRace_{name}</defName>" not in races:
            fail(f"{GENERATED_RACES_XML} 缺少顶阶克隆 MMT_MOBossRace_{name}")
    # 幂等校验：与生成器输出一致（覆盖 kinds+races 两个产物）
    env = dict(os.environ, PYTHONIOENCODING="utf-8")
    r = subprocess.run([sys.executable, GENERATOR, "--check"], env=env,
                       capture_output=True, text=True, encoding="utf-8", errors="replace")
    if r.returncode != 0:
        fail(f"生成器幂等校验失败：{(r.stdout + r.stderr).strip()}")


def _check_whitelist():
    text = _text(SUMMONER_XML)
    count = len(re.findall(r"<li>MMT_MOBoss_[A-Za-z]+</li>", text))
    if count != 58:
        fail(f"召唤器白名单 MMT_MOBoss_* 应为 58 个，实际 {count} 个")
    for name in APEX_NAMES:
        if f"<li>MMT_MOBoss_{name}</li>" not in text:
            fail(f"召唤器白名单缺少顶阶 MMT_MOBoss_{name}")
    if re.search(r"<li>MO_Summon_[A-Za-z]+</li>", text):
        fail("召唤器白名单残留 MO 原版 defName（应走 MMT_MOBoss 副本）")


def _check_skill_refs():
    """技能表 spell 引用（生成物 races XML）与 MO Defs/Spells 一致。"""
    races = _text(GENERATED_RACES_XML)
    spells = sorted(set(re.findall(r"<spell>([^<]+)</spell>", races)))
    if len(spells) < 7 * 2:
        fail(f"{GENERATED_RACES_XML} 技能表 MO 法术条目过少（{len(spells)} 个）")
    abilities = sorted(set(re.findall(r"<ability>([^<]+)</ability>", races)))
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
    text = _text(AI_CS)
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
    print("moboss: OK")


SUITES = {"moboss": validate_moboss}
