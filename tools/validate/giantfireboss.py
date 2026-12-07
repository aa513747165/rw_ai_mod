#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""熔核巨像（GCF 三阶段巨兽 Boss）静态验证（由 tools/validate_new.py 自动发现）。

校验点：
- GCFBoss 条件挂载：LoadFolders.xml 有 IfModActive=sanguo.giantcreatureframework，About.xml loadAfter 登记；
- 四件套齐全：BodyDef/三阶段 GiantRigDef/动画组/ThingDef+PawnKindDef+ThinkTree+新技能；
- 三阶段变形 comp：stages=3、rig/技能/变形动画引用闭环、EMP=0、终爆配置；
- 骨架节点：6 节点、pivot/socket 像素在 0~512、贴图存在；
- BossLair 白名单补丁与 Keyed 阶段名。
"""
from __future__ import annotations

import os
import re
import xml.etree.ElementTree as ET

from validate_mod import (
    assert_equal,
    child_text,
    def_map,
    fail,
    li_values,
    parse_xml,
    read_text,
    require_files,
)

BODIES_XML = "GCFBoss/Defs/Bodies/MMT_Bodies_FireColossus.xml"
RIGS_XML = "GCFBoss/Defs/GiantRigDefs/MMT_GiantRigs_FireColossus.xml"
ANIMS_XML = "GCFBoss/Defs/GiantAnimDefs/MMT_GiantAnims_FireColossus.xml"
RACES_XML = "GCFBoss/Defs/ThingDefs_Races/MMT_Races_FireColossus.xml"
TREES_XML = "GCFBoss/Defs/ThinkTreeDefs/MMT_ThinkTrees_FireColossus.xml"
ABILITIES_XML = "GCFBoss/Defs/AbilityDefs/MMT_Abilities_FireColossus.xml"
PATCH_XML = "GCFBoss/Patches/MMT_Patches_FireColossus.xml"
KEYED_XML = "GCFBoss/Languages/ChineseSimplified/Keyed/MMT_GiantFireColossus_Keys.xml"
FIREBOSS_ABILITIES_XML = "1.7/Defs/AbilityDefs/MMT_Abilities_FireBoss.xml"
LOADFOLDERS_XML = "LoadFolders.xml"
ABOUT_XML = "About/About.xml"
TEX_DIR = "GCFBoss/Textures/Things/Pawn/GiantFireColossus"

RACE = "MMT_GiantFireColossus"
KIND = "MMT_BossGiantFireColossus"
RIGS = ("MMT_GiantFireRig_P1", "MMT_GiantFireRig_P2", "MMT_GiantFireRig_P3")
NODES = ("torso", "head", "arm_left", "arm_right", "leg_left", "leg_right")
ANIMS = (
    "MMT_GiantFire_Anim_Walk", "MMT_GiantFire_Anim_TurnLeft", "MMT_GiantFire_Anim_TurnRight",
    "MMT_GiantFire_Anim_PunchLeft", "MMT_GiantFire_Anim_PunchRight", "MMT_GiantFire_Anim_Ram",
    "MMT_GiantFire_Anim_Downed", "MMT_GiantFire_Anim_Death",
    "MMT_GiantFire_Anim_MorphOut", "MMT_GiantFire_Anim_MorphIn",
)
BODY_PARTS = (
    "MMT_FireColossusTorso", "MMT_FireColossusCore", "MMT_FireColossusHead",
    "MMT_FireColossusArm", "MMT_FireColossusFist", "MMT_FireColossusLeg", "MMT_FireColossusFoot",
)
TEXTURES = ("Torso.png", "Head.png", "Arm.png", "Leg.png")
REUSED_ABILITIES = ("MMT_BossFire_SummonLesser", "MMT_BossFire_FlamePillar", "MMT_BossFire_FireRain")
NEW_ABILITY = "MMT_BossFire_MagmaNova"
STAGE_KEYS = ("MMT_GFC_Stage_P1", "MMT_GFC_Stage_P2", "MMT_GFC_Stage_P3")


def validate_giantfireboss() -> None:
    require_files([BODIES_XML, RIGS_XML, ANIMS_XML, RACES_XML, TREES_XML, ABILITIES_XML,
                   PATCH_XML, KEYED_XML, LOADFOLDERS_XML, ABOUT_XML])

    # ---- 条件挂载与排序 ----
    lf = read_text(LOADFOLDERS_XML)
    if 'IfModActive="sanguo.giantcreatureframework"' not in lf or "GCFBoss" not in lf:
        fail("LoadFolders.xml 缺少 GCFBoss 的 IfModActive 条件挂载")
    if "sanguo.giantcreatureframework" not in read_text(ABOUT_XML):
        fail("About.xml loadAfter 未登记 sanguo.giantcreatureframework")

    # ---- 解剖：7 个 BodyPartDef + BodyDef 核心躯干 ----
    bodies = def_map(parse_xml(BODIES_XML))
    for part in BODY_PARTS:
        if part not in bodies:
            fail(f"BodyPartDef 缺少 {part}")
    if "MMT_GiantFireColossusBody" not in bodies:
        fail("缺少 BodyDef MMT_GiantFireColossusBody")
    body = bodies["MMT_GiantFireColossusBody"]
    core = body.find("corePart")
    if core is None or child_text(core, "def") != "MMT_FireColossusTorso":
        fail("BodyDef 核心件必须是 MMT_FireColossusTorso")

    # ---- 贴图 ----
    for name in TEXTURES:
        path = os.path.join(TEX_DIR, name)
        if not os.path.isfile(path):
            fail(f"缺少贴图 {path}")

    # ---- 动画：10 个齐全；攻击动画带 triggerToolTag 与 impactTick ----
    anims = def_map(parse_xml(ANIMS_XML))
    for anim in ANIMS:
        if anim not in anims:
            fail(f"GiantAnimDef 缺少 {anim}")
    for anim in ("MMT_GiantFire_Anim_PunchLeft", "MMT_GiantFire_Anim_PunchRight", "MMT_GiantFire_Anim_Ram"):
        node = anims[anim]
        if node.find("triggerToolTag") is None or node.find("impactTick") is None:
            fail(f"{anim} 攻击动画缺少 triggerToolTag/impactTick")

    # ---- 骨架：三阶段、6 节点、动画引用闭环、像素坐标合法 ----
    rigs = def_map(parse_xml(RIGS_XML))
    for rig_name in RIGS:
        if rig_name not in rigs:
            fail(f"GiantRigDef 缺少 {rig_name}")
        rig = rigs[rig_name]
        assert_equal(child_text(rig, "healthBarDef"), "GCF_HealthBar_TopBossClean",
                     f"{rig_name} 顶部血条")
        assert_equal(child_text(rig, "onlyDieWhenCoreDestroyed"), "true",
                     f"{rig_name} 仅核心毁坏才死亡")
        nodes = rig.find("nodes")
        if nodes is None:
            fail(f"{rig_name} 缺少 nodes")
        seen = set()
        for node in nodes:
            node_id = child_text(node, "nodeId")
            if node_id not in NODES:
                fail(f"{rig_name} 出现未知节点 {node_id}")
            seen.add(node_id)
            for field in ("pivotPixel", "parentSocketPixel"):
                px = node.findtext(field)
                if px is None or not px.strip():
                    if node_id == "torso" and field == "parentSocketPixel":
                        continue  # 根节点无父挂载点
                    fail(f"{rig_name}/{node_id} 缺少 {field}")
                for v in re.findall(r"-?\d+", px):
                    if not 0 <= int(v) <= 512:
                        fail(f"{rig_name}/{node_id} {field}={px} 超出 0~512 画布")
        if seen != set(NODES):
            fail(f"{rig_name} 节点不全：缺 {set(NODES) - seen}")
        for anim in ANIMS[:8]:
            if anim not in ET.tostring(rig, encoding="unicode"):
                fail(f"{rig_name} 未引用动画 {anim}")
        for attack in rig.iter():
            if attack.tag == "attackAnim" and (attack.text or "") not in ANIMS:
                fail(f"{rig_name} 引用了不存在的 attackAnim {attack.text}")

    # ---- 种族：双 comp、三阶段闭环、终爆 ----
    races = def_map(parse_xml(RACES_XML))
    if RACE not in races:
        fail(f"ThingDef 缺少 {RACE}")
    race = races[RACE]
    race_node = race.find("race")
    assert_equal(child_text(race_node, "renderTree"), "GCF_GiantSkeletalRenderTree", "GCF 渲染树")
    assert_equal(child_text(race_node, "body"), "MMT_GiantFireColossusBody", "自定义解剖")
    assert_equal(child_text(race.find("statBases"), "Flammability"), "0", "免疫点燃")
    assert_equal(child_text(race.find("statBases"), "ArmorRating_Heat"), "1.0", "耐火")

    comps = race.find("comps")
    comp_classes = [c.get("Class") or "" for c in comps] if comps is not None else []
    if "GiantCreatureFramework.CompProperties_GiantRig" not in comp_classes:
        fail("缺少 CompProperties_GiantRig")
    phase = None
    for c in comps:
        if c.get("Class") == "GiantCreatureFramework.CompProperties_GiantPhaseTransform":
            phase = c
    if phase is None:
        fail("缺少 CompProperties_GiantPhaseTransform")
    if int(child_text(phase, "finalMeltdownDamage") or "0") <= 0:
        fail("P3 死亡必须有熔核终爆（finalMeltdownDamage>0）")
    stages = phase.find("stages")
    stage_list = list(stages) if stages is not None else []
    if len(stage_list) != 3:
        fail(f"阶段数必须为 3，当前 {len(stage_list)}")
    reused = def_map(parse_xml(FIREBOSS_ABILITIES_XML))
    new_abilities = def_map(parse_xml(ABILITIES_XML))
    for i, stage in enumerate(stage_list):
        sid = child_text(stage, "stageId")
        rig_ref = child_text(stage, "rigDef")
        if rig_ref not in RIGS:
            fail(f"阶段 {sid} 引用未知 rig {rig_ref}")
        if (child_text(stage, "transitionEmpDamage") or "0") != "0":
            fail(f"阶段 {sid} EMP 必须为 0（元素生物不放 EMP）")
        abilities_node = stage.find("stageAbilities")
        if abilities_node is None:
            fail(f"阶段 {sid} 缺少 stageAbilities")
        for ab in abilities_node:
            name = ab.text
            if name not in reused and name not in new_abilities:
                fail(f"阶段 {sid} 引用未知技能 {name}")
        key = child_text(stage, "stageLabelKey")
        if key not in STAGE_KEYS:
            fail(f"阶段 {sid} stageLabelKey {key} 不在 Keyed 名单")
    p3_abilities = [ab.text for ab in stage_list[2].find("stageAbilities")]
    if NEW_ABILITY not in p3_abilities:
        fail("P3 必须持有熔核新星")

    # ---- 新技能：MMTNova 桶 + 纯 CD ----
    nova = new_abilities.get(NEW_ABILITY)
    if nova is None:
        fail(f"缺少 {NEW_ABILITY}")
    assert_equal(child_text(nova, "aiCanUse"), "true", "熔核新星 AI 可用")
    if nova.find("cooldownTicksRange") is None:
        fail("熔核新星缺少 cooldownTicksRange")
    nova_comps = "".join(c.get("Class") or "" for c in nova.find("comps") or [])
    if "MyModeTest.CompProperties_MMTNova" not in nova_comps:
        fail("熔核新星未接 CompProperties_MMTNova")

    # ---- PawnKindDef：档位/魔物派系/不给技能（阶段注入） ----
    kinds = def_map(parse_xml(RACES_XML))
    kind = kinds.get(KIND)
    if kind is None:
        fail(f"PawnKindDef 缺少 {KIND}")
    assert_equal(child_text(kind, "race"), RACE, "巨像种族引用")
    power = int(child_text(kind, "combatPower") or "0")
    if power < 150:
        fail(f"combatPower {power} 低于 Boss 召唤器自动扫描门槛 150")
    assert_equal(child_text(kind, "isFighter"), "true", "isFighter")
    if "DefModExtension_MMTMonsterFaction" not in ET.tostring(kind, encoding="unicode"):
        fail("巨像未挂 DefModExtension_MMTMonsterFaction（魔物派系路由）")
    if kind.find("abilities") is not None:
        fail("巨像 PawnKindDef 不应预挂技能（由阶段 comp 注入）")

    # ---- ThinkTree：4 技能节点 + GCF 部位战斗走位 ----
    tree_text = read_text(TREES_XML)
    for ab in (*REUSED_ABILITIES, NEW_ABILITY):
        if f"<ability>{ab}</ability>" not in tree_text:
            fail(f"ThinkTree 缺少 {ab} 的 JobGiver_AIAbilityFight 节点")
    if "GiantCreatureFramework.JobGiver_GiantPartCombatPositioning" not in tree_text:
        fail("ThinkTree 缺少 GCF 部位战斗走位节点")

    # ---- BossLair 白名单补丁 ----
    patch = read_text(PATCH_XML)
    if 'defName="MMT_SitePart_BossLair"' not in patch:
        fail("BossLair 补丁 xpath 未指向 MMT_SitePart_BossLair")
    if f"<li>{KIND}</li>" not in patch:
        fail("BossLair 补丁未登记巨像 PawnKindDef")

    # ---- Keyed 阶段名 ----
    keyed = read_text(KEYED_XML)
    for key in STAGE_KEYS:
        if f"<{key}>" not in keyed:
            fail(f"Keyed 缺少阶段名 {key}")

    print("giantfireboss: OK")


SUITES = {"giantfireboss": validate_giantfireboss}
