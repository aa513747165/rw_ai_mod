#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""召唤兽 Boss 全自建克隆（硬依赖 RimWorld: Summons）静态验证（由 tools/validate_new.py 自动发现）。

2026-12-17 起召唤兽 Boss 走「全自建克隆」：只用原作贴图/音效/技能演出，race/PawnKindDef 全部
MMT 自建（生成物，tools/build_mmt_summon_bosses.py 产出），原作 Def 零改动、补丁文件已删除。

校验点：
- About.xml 声明了对 patrickschwarzer.summons 的硬依赖与 loadAfter；
- 旧补丁 1.7/Patches/MMT_Patch_SummonsBoss.xml 已删除（克隆自带 comp/标记）；
- 生成物 race 克隆：11 只、原作 CompSummoned 等 comps/modExtensions 保留、单核心身体、
  kernel 标记、登场音效 defName 与原作 SoundDef 一致；
- 生成物 kind 克隆：11 只、魔物派系标记、中文名；
- 召唤器白名单用 MMT_SummonBoss_* 且无原作 defName 残留；
- C# 技能表键为克隆 race defName，JobDef 引用与原作 XML 一致；
- 原作中文翻译文件仍在（服务原作玩家侧召唤物）。
"""
from __future__ import annotations

import os
import re
import subprocess
import sys

from validate_mod import fail, parse_xml

ABOUT_XML = "About/About.xml"
OLD_PATCH_XML = "1.7/Patches/MMT_Patch_SummonsBoss.xml"
SUMMONER_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_Dungeon.xml"
RACES_XML = "1.7/Defs/ThingDefs_Races/MMT_Races_SummonBoss.xml"
KINDS_XML = "1.7/Defs/PawnKindDefs/MMT_PawnKinds_SummonBoss.xml"
GENERATOR = "tools/build_mmt_summon_bosses.py"
AI_CS = "Source/MyModeTest/SummonBoss/SummonBossAI.cs"
TRANSLATION_KIND_XML = "1.7/Languages/ChineseSimplified/DefInjected/PawnKindDef/MMT_SummonsBoss.xml"
TRANSLATION_RACE_XML = "1.7/Languages/ChineseSimplified/DefInjected/ThingDef/MMT_SummonsBoss.xml"
SUMMONS_MOD_DIR = os.environ.get("SUMMONS_MOD_PATH") or next(
    (p for p in (
        r"D:\SteamLibrary\steamapps\workshop\content\294100\3843714467",
        r"D:\steamcmd\steamapps\workshop\content\294100\3843714467",
    ) if os.path.isdir(p)),
    r"D:\SteamLibrary\steamapps\workshop\content\294100\3843714467")

# 11 只召唤兽 Boss
BOSS_NAMES = [
    "Varkhan", "Azrakh", "Eiravel", "Isharu", "Kaethros", "Ordrahm",
    "Raizan", "Saryth", "Seylune", "Vaelith", "Aeloth",
]

# AI 技能表用到的原作 JobDef（SummonBossAI.cs 硬编码引用，需与原作 XML 一致）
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


def _text(path: str) -> str:
    return open(path, encoding="utf-8").read()


def _check_about():
    root = parse_xml(ABOUT_XML)
    text = _text(ABOUT_XML)
    if "patrickschwarzer.summons" not in text:
        fail("About.xml 未声明 patrickschwarzer.summons 依赖")
    deps = [d.findtext("packageId") for d in root.iter("li") if d.findtext("packageId")]
    if "patrickschwarzer.summons" not in deps:
        fail("About.xml modDependencies 缺少 patrickschwarzer.summons")
    load_after = [li.text for li in root.find("loadAfter") or []]
    if "patrickschwarzer.summons" not in load_after:
        fail("About.xml loadAfter 缺少 patrickschwarzer.summons")


def _check_old_patch_removed():
    if os.path.exists(OLD_PATCH_XML):
        fail(f"旧补丁 {OLD_PATCH_XML} 应已删除（克隆 race 自带 comp/标记，原作零改动）")


def _check_generated():
    for path in (RACES_XML, KINDS_XML):
        if not os.path.exists(path):
            fail(f"缺少生成物 {path}（请跑 {GENERATOR} --write）")
    races = _text(RACES_XML)
    kinds = _text(KINDS_XML)
    for name in BOSS_NAMES:
        if f"<defName>MMT_SummonBoss_{name}</defName>" not in races:
            fail(f"{RACES_XML} 缺少 race 克隆 MMT_SummonBoss_{name}")
        if f"<defName>MMT_SummonBoss_{name}</defName>" not in kinds:
            fail(f"{KINDS_XML} 缺少 kind 克隆 MMT_SummonBoss_{name}")
    # race 克隆：单核心身体 + kernel 门控 + 原作技能管线/演出全保留
    if races.count("<body>MMT_Body_BossCore</body>") != 11:
        fail(f"{RACES_XML} 单核心身体应为 11 处")
    if races.count('Class="MyModeTest.DefModExtension_MMTBossKernel"') != 11:
        fail(f"{RACES_XML} kernel 门控标记应为 11 处")
    if races.count("CompProperties_SummonBossAI") != 11:
        fail(f"{RACES_XML} Boss AI comp 应为 11 处")
    if races.count("CompProperties_MMTBossEntrance") != 11:
        fail(f"{RACES_XML} 登场演出 comp 应为 11 处")
    if races.count("RimWorldSummons.CompProperties_Summoned") != 11:
        fail(f"{RACES_XML} 原作 CompSummoned（技能管线）应保留 11 处")
    for ext in ("PresenceExtension", "SummonFxExtension", "StrideExtension"):
        if ext not in races:
            fail(f"{RACES_XML} 原作演出扩展 {ext} 未保留")
    # kind 克隆：魔物派系标记 + 中文名
    if kinds.count("DefModExtension_MMTMonsterFaction") != 11:
        fail(f"{KINDS_XML} 魔物派系标记应为 11 处")
    for name in ("灰烬之王", "冰之炽天使", "驭风者"):
        if name not in kinds:
            fail(f"{KINDS_XML} 缺少中文名「{name}」")
    # 幂等校验：与生成器输出一致
    env = dict(os.environ, PYTHONIOENCODING="utf-8")
    r = subprocess.run([sys.executable, GENERATOR, "--check"], env=env,
                       capture_output=True, text=True, encoding="utf-8", errors="replace")
    if r.returncode != 0:
        fail(f"生成器幂等校验失败：{(r.stdout + r.stderr).strip()}")


def _check_summoner_whitelist():
    text = _text(SUMMONER_XML)
    for name in BOSS_NAMES:
        if f"<li>MMT_SummonBoss_{name}</li>" not in text:
            fail(f"召唤器白名单缺少 MMT_SummonBoss_{name}")
    if re.search(r"<li>Summons_(Varkhan|Azrakh|Eiravel|Isharu|Kaethros|Ordrahm|Raizan|Saryth|Seylune|Vaelith|Aeloth)</li>", text):
        fail("召唤器白名单残留原作 defName（应走 MMT_SummonBoss 克隆）")


def _check_ai_cs():
    text = _text(AI_CS)
    for job in EXPECTED_JOBS:
        if f'"{job}"' not in text:
            fail(f"{AI_CS} 技能表未引用 {job}")
    for name in BOSS_NAMES:
        if f'"MMT_SummonBoss_{name}"' not in text:
            fail(f"{AI_CS} 技能表缺少克隆种族 MMT_SummonBoss_{name}")
    # 旧 race defName 键不应残留
    for name in BOSS_NAMES:
        if f'table["Summons_{name}"]' in text:
            fail(f"{AI_CS} 技能表残留旧 race 键 Summons_{name}")


def _check_against_original():
    """原作目录存在时：核对 JobDef/登场音效 defName 与原作 XML 一致。"""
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
    # 登场音效（生成物 race 克隆引用）
    races = _text(RACES_XML)
    for snd in sorted(set(re.findall(r"<soundDefName>([^<]+)</soundDefName>", races))):
        if f"<defName>{snd}</defName>" not in original_text:
            fail(f"原作 XML 中不存在 SoundDef {snd}（登场音效）")


def _check_translations():
    """原作 11 只的中文翻译文件保留（服务玩家侧原作召唤物的显示名）。"""
    for path in (TRANSLATION_KIND_XML, TRANSLATION_RACE_XML):
        if not os.path.exists(path):
            fail(f"缺少召唤兽中文翻译文件 {path}")
            continue
        text = _text(path)
        for name in BOSS_NAMES:
            if f"<Summons_{name}.label>" not in text:
                fail(f"{path} 缺少 Summons_{name}.label 翻译")


def validate_summonbosses():
    _check_about()
    _check_old_patch_removed()
    _check_generated()
    _check_summoner_whitelist()
    _check_ai_cs()
    _check_translations()
    _check_against_original()
    print("summonbosses: OK")


SUITES = {"summonbosses": validate_summonbosses}
