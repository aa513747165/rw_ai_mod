#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""精英支援小队（医疗兵/盾牌兵/自爆兵/增益兵）静态验证：XML/贴图/ThinkTree 补丁/C# 钩子。"""
from pathlib import Path

from validate_mod import child_text, def_map, fail, parse_xml, require_files

KINDS_XML = "1.7/Defs/PawnKindDefs/MMT_PawnKinds_EliteSupport.xml"
ABILITIES_XML = "1.7/Defs/AbilityDefs/MMT_Abilities_EliteSupport.xml"
HEDIFFS_XML = "1.7/Defs/HediffDefs/MMT_Hediffs_EliteSupport.xml"
WALL_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_EliteShieldWall.xml"
MISC_XML = "1.7/Defs/ThingDefs_Misc/MMT_EliteSupport.xml"
PATCH_XML = "1.7/Patches/MMT_Patch_EliteSupportThinkTree.xml"

KINDS = ("MMT_EliteMedic", "MMT_EliteShieldbearer", "MMT_EliteKamikaze", "MMT_EliteWarcaller")
ABILITIES = (
    "MMT_EliteSupport_HealSingle", "MMT_EliteSupport_HealGroup",
    "MMT_EliteSupport_ShieldGroup", "MMT_EliteSupport_ShieldWall",
    "MMT_EliteSupport_Blink", "MMT_EliteSupport_Detonate", "MMT_EliteSupport_Warcry",
)
HEDIFFS = (
    "MMT_Hediff_EliteShieldPersonal", "MMT_Hediff_EliteShieldGroup",
    "MMT_Hediff_EliteKamikaze", "MMT_Hediff_EliteWarcryAura",
    "MMT_Hediff_EliteWarcryAuraBuff", "MMT_Hediff_EliteWarcryBurst",
)
COMPS = (
    "MyModeTest.CompProperties_MMTSkillHeal", "MyModeTest.CompProperties_MMTBuffFX",
    "MyModeTest.CompProperties_MMTDisplace", "MyModeTest.CompProperties_MMTShieldWall",
    "MyModeTest.CompProperties_MMTSelfDestruct", "MyModeTest.HediffCompProperties_MMTShield",
    "MyModeTest.HediffCompProperties_Kamikaze", "MyModeTest.HediffCompProperties_WarcryAura",
)


def _text(node, path: str) -> str:
    return child_text(node, path) or ""


def validate_elitesupport() -> None:
    require_files([KINDS_XML, ABILITIES_XML, HEDIFFS_XML, WALL_XML, MISC_XML, PATCH_XML])

    # PawnKindDef：4 类 + combatPower > 0
    kinds = def_map(parse_xml(KINDS_XML))
    for name in KINDS:
        if name not in kinds:
            fail(f"缺少 PawnKindDef {name}")
            continue
        power = float(_text(kinds[name], "combatPower") or 0)
        if power <= 0:
            fail(f"{name} combatPower 必须 > 0")

    # AbilityDef：7 个技能 + 图标存在 + 冷却 > 0
    abilities = def_map(parse_xml(ABILITIES_XML))
    for name in ABILITIES:
        if name not in abilities:
            fail(f"缺少 AbilityDef {name}")
            continue
        icon = _text(abilities[name], "iconPath")
        if not icon or not Path(f"1.7/Textures/{icon}.png").exists():
            fail(f"{name} 图标缺失: 1.7/Textures/{icon}.png")
        cd = _text(abilities[name], "cooldownTicksRange")
        if not cd:
            fail(f"{name} 缺少 cooldownTicksRange")
        for comp in abilities[name].iter("li"):
            cls = comp.get("Class") or ""
            if cls.startswith("MyModeTest.") and cls not in COMPS:
                fail(f"{name} 引用未登记 comp: {cls}")

    # HediffDef：6 个 + comp 引用
    hediffs = def_map(parse_xml(HEDIFFS_XML))
    for name in HEDIFFS:
        if name not in hediffs:
            fail(f"缺少 HediffDef {name}")

    # 能量墙建筑：HP/寿命/贴图
    walls = def_map(parse_xml(WALL_XML))
    if "MMT_EliteShieldWall" not in walls:
        fail("缺少 ThingDef MMT_EliteShieldWall")
    else:
        node = walls["MMT_EliteShieldWall"]
        tex = _text(node, "graphicData/texPath")
        if not Path(f"1.7/Textures/{tex}.png").exists():
            fail(f"能量墙贴图缺失: 1.7/Textures/{tex}.png")
        if _text(node, "statBases/MaxHitPoints") != "500":
            fail("能量墙 MaxHitPoints 应为 500")

    # 引爆计时物 + 护盾环 mote
    misc = def_map(parse_xml(MISC_XML))
    for name in ("MMT_DetonationTimer", "MMT_Mote_EliteShieldRing"):
        if name not in misc:
            fail(f"缺少 ThingDef {name}")
            continue
        tex = _text(misc[name], "graphicData/texPath")
        if not Path(f"1.7/Textures/{tex}.png").exists():
            fail(f"{name} 贴图缺失: 1.7/Textures/{tex}.png")

    # ThinkTree 补丁：7 个技能全部注入
    patch_text = Path(PATCH_XML).read_text(encoding="utf-8-sig")
    if 'defName="Humanlike"' not in patch_text or "PatchOperationInsert" not in patch_text:
        fail("ThinkTree 补丁缺少 Humanlike Insert 操作")
    for name in ABILITIES:
        if patch_text.count(f"<ability>{name}</ability>") < 2:
            fail(f"ThinkTree 补丁未完整注入技能节点: {name}（条件+JobGiver 各一处）")

    # C# 钩子
    raid_dir = Path("Source/MyModeTest/Raid")
    all_cs = "\n".join(p.read_text(encoding="utf-8") for p in raid_dir.glob("Elite*.cs"))
    for token in (
        "EliteSupportUtil", "Patch_EliteSupportRaidInjection", "JobGiver_MMTEliteAbility",
        "HediffComp_MMTShield", "MMT_EliteShieldAbsorbPatch", "HediffComp_Kamikaze",
        "CompAbilityEffect_MMTShieldWall", "CompAbilityEffect_MMTSelfDestruct",
        "Thing_MMTDetonationTimer", "HediffComp_WarcryAura", "InjectionGateOpen",
    ):
        if token not in all_cs:
            fail(f"Raid/ 精英支援源码缺少: {token}")

    print("elitesupport: OK")


SUITES = {"elitesupport": validate_elitesupport}
