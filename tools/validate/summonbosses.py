#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""召唤兽 Boss 移植（RimWorld: Summons，已获授权）静态验证（由 tools/validate_new.py 自动发现）。

校验点（逐只 Boss）：
- 种族/PawnKindDef/技能/ThinkTree 四件套齐全，关键字段符合设计（纯 CD 技能、
  fleshType Insectoid 派系路由、combatPower 与原作一致、abilities 列表与 ThinkTree 节点互相对应）；
- 三向贴图（_south/_east/_north）与发光叠层、技能图标、音效文件存在；
- Boss 召唤器白名单已登记。
"""
from __future__ import annotations

import os

from validate_mod import (
    assert_equal,
    child_text,
    def_map,
    fail,
    li_values,
    parse_xml,
    require_files,
)

SUMMONER_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_Dungeon.xml"
SOUNDS_XML = "1.7/Defs/SoundDefs/MMT_Sounds_SummonBoss.xml"
PROJ_XML = "1.7/Defs/ThingDefs_Misc/MMT_Projectiles_SummonBoss.xml"
DELAYED_STRIKE_XML = "1.7/Defs/ThingDefs_Misc/MMT_DelayedStrike.xml"
CS_DIR = "Source/MyModeTest/SummonBoss"
TEX_ROOT = "1.7/Textures/Things/Pawn/Summons"
SND_ROOT = "1.7/Sounds/Summons"

# 每只 Boss 一档：defName 前缀/种族/PawnKind/技能/贴图目录/发光目录/音效目录/combatPower。
# 按移植批次逐只追加。
BOSSES = [
    {
        "name": "Varkhan",
        "race": "MMT_SummonVarkhan",
        "kind": "MMT_BossVarkhan",
        "abilities": ("MMT_BossVarkhan_EmberRock", "MMT_BossVarkhan_Doomstar"),
        "combat_power": "500",
        "move_speed": "4.6",
        "tex_dirs": ("Varkhan", "VarkhanAura", "VarkhanGlow"),
        "sound_dir": "Varkhan",
        "sounds": ("MMT_SummonVarkhan_Entrance", "MMT_SummonVarkhan_Ecstasy"),
        "icons": ("Varkhan_Special", "Varkhan_Ecstasy"),
        "race_xml": "1.7/Defs/ThingDefs_Races/MMT_Races_SummonVarkhan.xml",
        "kind_xml": "1.7/Defs/PawnKindDefs/MMT_PawnKinds_SummonVarkhan.xml",
        "tree_xml": "1.7/Defs/ThinkTreeDefs/MMT_ThinkTrees_SummonVarkhan.xml",
        "ability_xml": "1.7/Defs/AbilityDefs/MMT_Abilities_SummonVarkhan.xml",
    },
]


def _check_boss(b: dict) -> None:
    name = b["name"]
    require_files([b["race_xml"], b["kind_xml"], b["tree_xml"], b["ability_xml"]])

    # ---- 种族 ----
    races = def_map(parse_xml(b["race_xml"]))
    if b["race"] not in races:
        fail(f"{name} 种族 ThingDef 缺少 {b['race']}")
    race = races[b["race"]]
    race_node = race.find("race")
    stats = race.find("statBases")
    if race_node is None or stats is None:
        fail(f"{name} 种族缺少 race/statBases")
    assert_equal(child_text(stats, "MoveSpeed"), b["move_speed"], f"{name} 移速（原作数值）")
    assert_equal(child_text(race_node, "fleshType"), "Insectoid",
                 f"{name} fleshType（仅伤害风味；派系路由走 PawnKindDef modExtension）")
    assert_equal(child_text(race_node, "thinkTreeMain"), "MMT_Summon" + name, f"{name} 主 ThinkTree")
    assert_equal(child_text(race_node, "thinkTreeConstant"), "MMT_SummonBossConstant", f"{name} constant ThinkTree")
    if race_node.findtext("bloodDef") is not None and race_node.find("bloodDef").get("IsNull") != "True":
        fail(f"{name} 应无血液（召唤兽不流血）")

    # ---- PawnKind ----
    kinds = def_map(parse_xml(b["kind_xml"]))
    if b["kind"] not in kinds:
        fail(f"{name} PawnKindDef 缺少 {b['kind']}")
    kind = kinds[b["kind"]]
    assert_equal(child_text(kind, "race"), b["race"], f"{name} PawnKind race")
    assert_equal(child_text(kind, "combatPower"), b["combat_power"], f"{name} combatPower（与原作一致）")
    abs_ = [li.text for li in kind.findall("abilities/li")]
    for a in b["abilities"]:
        if a not in abs_:
            fail(f"{name} PawnKind abilities 缺少 {a}")
    exts = kind.findall("modExtensions/li")
    if not any(e.get("Class") == "MyModeTest.DefModExtension_MMTMonsterFaction" for e in exts):
        fail(f"{name} PawnKind 缺少 DefModExtension_MMTMonsterFaction（魔物派系路由）")

    # ---- ThinkTree：每个技能各挂一个 JobGiver_AIAbilityFight ----
    tree_text = open(b["tree_xml"], encoding="utf-8").read()
    for a in b["abilities"]:
        if f"<ability>{a}</ability>" not in tree_text:
            fail(f"{name} ThinkTree 缺少技能节点 {a}")
    if "MMT_SummonBossConstant" not in tree_text:
        fail("共享 constant 树 MMT_SummonBossConstant 未定义")

    # ---- 技能：纯 CD、aiCanUse、无灵能 ----
    abilities = def_map(parse_xml(b["ability_xml"]))
    for a in b["abilities"]:
        if a not in abilities:
            fail(f"{name} AbilityDef 缺少 {a}")
        ab = abilities[a]
        if child_text(ab, "aiCanUse") != "true" or child_text(ab, "ai_IsOffensive") != "true":
            fail(f"{a} 必须 aiCanUse + ai_IsOffensive（JobGiver_AIAbilityFight 驱动）")
        if ab.find("cooldownTicksRange") is None:
            fail(f"{a} 必须为纯 CD 路线（cooldownTicksRange）")
        if ab.find("comps/li") is None:
            fail(f"{a} 缺少效果桶 comp")

    # ---- 贴图：本体/光环/发光三向 ----
    for d in b["tex_dirs"]:
        for suffix in ("_south", "_east", "_north"):
            path = f"{TEX_ROOT}/{d}/{d}{suffix}.png"
            if not os.path.isfile(path):
                fail(f"{name} 贴图缺失 {path}")

    # ---- 技能图标 ----
    for icon in b["icons"]:
        path = f"{TEX_ROOT}/Abilities/{icon}.png"
        if not os.path.isfile(path):
            fail(f"{name} 技能图标缺失 {path}")

    # ---- 音效：SoundDef + ogg 文件 ----
    sounds = def_map(parse_xml(SOUNDS_XML))
    for s in b["sounds"]:
        if s not in sounds:
            fail(f"{name} SoundDef 缺少 {s}")
        clip = sounds[s].find(".//clipPath")
        if clip is None or not clip.text:
            fail(f"{s} 缺少 clipPath")
        ogg = f"1.7/Sounds/{clip.text}.ogg"
        if not os.path.isfile(ogg):
            fail(f"{s} 音频文件缺失 {ogg}")

    # ---- Boss 召唤器白名单 ----
    summoner_text = open(SUMMONER_XML, encoding="utf-8").read()
    if f"<li>{b['kind']}</li>" not in summoner_text:
        fail(f"{name} 未登记进 Boss 召唤器白名单（{SUMMONER_XML}）")


def validate_summonbosses() -> None:
    require_files([SUMMONER_XML, SOUNDS_XML, PROJ_XML, DELAYED_STRIKE_XML])
    for cs in ("BossEntrance.cs", "EmberRock.cs", "SummonBossDebugActions.cs"):
        if not os.path.isfile(os.path.join(CS_DIR, cs)):
            fail(f"召唤兽 Boss C# 文件缺失 {CS_DIR}/{cs}")
    # 二段喷发计时器（末日星类技能依赖）
    delayed = def_map(parse_xml(DELAYED_STRIKE_XML))
    if "MMT_EruptionTimer" not in delayed:
        fail("MMT_DelayedStrike.xml 缺少 MMT_EruptionTimer（二段喷发计时器）")
    for b in BOSSES:
        _check_boss(b)


SUITES = {"summonbosses": validate_summonbosses}
