#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""钢铁环垒（GCF 三阶段固定要塞 Boss）静态验证（由 tools/validate_new.py 自动发现）。

校验点：
- GCFBoss 条件挂载：LoadFolders.xml 有 IfModActive=sanguo.giantcreatureframework；
- 八件套齐全：BodyDef/三阶段 GiantRigDef/动画组/ThingDef+PawnKindDef+弹体/技能/ThinkTree/Keyed/补丁；
- 三阶段变形 comp：stages=3、rig/技能/变形动画引用闭环、EMP>0（机械要塞）、终爆配置；
- 骨架节点：root 统一 hull、节点集合与贴图/动画/弹体引用闭环、pivot/socket 像素 0~512、贴图存在；
- 护盾 comp：XML 字段与 C# 类（Source/MyModeTest/Quests/BossShield.cs）一致、mote Def 存在；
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
    parse_xml,
    read_text,
    require_files,
)

BODIES_XML = "GCFBoss/Defs/Bodies/MMT_Bodies_Fortress.xml"
RIGS_XML = "GCFBoss/Defs/GiantRigDefs/MMT_GiantRigs_Fortress.xml"
ANIMS_XML = "GCFBoss/Defs/GiantAnimDefs/MMT_GiantAnims_Fortress.xml"
RACES_XML = "GCFBoss/Defs/ThingDefs_Races/MMT_Races_Fortress.xml"
TREES_XML = "GCFBoss/Defs/ThinkTreeDefs/MMT_ThinkTrees_Fortress.xml"
ABILITIES_XML = "GCFBoss/Defs/AbilityDefs/MMT_Abilities_Fortress.xml"
MOTES_XML = "GCFBoss/Defs/ThingDefs_Misc/MMT_Motes_Fortress.xml"
PATCH_XML = "GCFBoss/Patches/MMT_Patches_Fortress.xml"
KEYED_XML = "GCFBoss/Languages/ChineseSimplified/Keyed/MMT_GiantFortress_Keys.xml"
SHIELD_CS = "Source/MyModeTest/Quests/BossShield.cs"
PROJ_CS = "Source/MyModeTest/Quests/FortressProjectiles.cs"
IMMOBILE_CS = "Source/MyModeTest/Patches/ImmobilePawn.cs"
KNOCKBACK_CS = "Source/MyModeTest/SkillFX/SkillKnockback.cs"
LOADFOLDERS_XML = "LoadFolders.xml"
TEX_DIR = "GCFBoss/Textures/Things/Pawn/GiantFortress"
SHIELD_MOTE_TEX = "1.7/Textures/Things/Mote/MMT_FortressShieldRing.png"
MISSILE_TEX = "GCFBoss/Textures/Things/Projectile/MMT_FortressMissile.png"

RACE = "MMT_GiantFortress"
KIND = "MMT_BossGiantFortress"
RIGS = ("MMT_FortressRig_P1", "MMT_FortressRig_P2", "MMT_FortressRig_P3")
ANIMS = (
    "MMT_Fortress_Anim_MGFireLeft", "MMT_Fortress_Anim_MGFireRight",
    "MMT_Fortress_Anim_MissileLaunch", "MMT_Fortress_Anim_LaserFire",
    "MMT_Fortress_Anim_MorphOut", "MMT_Fortress_Anim_MorphIn",
    "MMT_Fortress_Anim_Downed", "MMT_Fortress_Anim_Death",
)
BODY_PARTS = (
    "MMT_FortressOuterWall", "MMT_FortressCore", "MMT_FortressTurret",
    "MMT_FortressSilo", "MMT_FortressLaser",
)
TEXTURES = (
    "FortressOuter.png", "FortressMid.png", "FortressCore.png", "Turret.png",
    "SiloClosed.png", "SiloOpen.png", "LaserEmitter.png", "Radar.png",
)
PROJECTILES = ("MMT_Bullet_FortressMG", "MMT_Bullet_FortressMissile", "MMT_Bullet_FortressLaser")
BEAM_ABILITY = "MMT_Fortress_CoreBeam"
SHIELD_MOTE = "MMT_Mote_FortressShieldRing"
STAGE_KEYS = ("MMT_Fortress_Stage_P1", "MMT_Fortress_Stage_P2", "MMT_Fortress_Stage_P3")
# 每阶段必备节点（root 统一 hull 以共享变形/死亡动画）
RIG_NODES = {
    "MMT_FortressRig_P1": {"hull", "mg_turret_left", "mg_turret_right",
                           "silo_nw", "silo_ne", "silo_sw", "silo_se", "radar"},
    "MMT_FortressRig_P2": {"hull", "silo_nw", "silo_ne", "silo_sw", "silo_se"},
    "MMT_FortressRig_P3": {"hull", "laser_n", "laser_ne", "laser_se",
                           "laser_s", "laser_sw", "laser_nw"},
}
# 护盾 comp 必备 XML 字段（与 C# CompProperties_MMTBossShield 一致）
SHIELD_FIELDS = ("maxShield", "regenDelayTicks", "regenPerSecond", "breakDownticks",
                 "activeRigDefName", "shieldTexPath", "shieldMoteScale")


def validate_giantfortress() -> None:
    require_files([BODIES_XML, RIGS_XML, ANIMS_XML, RACES_XML, TREES_XML, ABILITIES_XML,
                   MOTES_XML, PATCH_XML, KEYED_XML, SHIELD_CS, PROJ_CS, IMMOBILE_CS,
                   KNOCKBACK_CS, LOADFOLDERS_XML])

    # ---- 条件挂载 ----
    lf = read_text(LOADFOLDERS_XML)
    if 'IfModActive="sanguo.giantcreatureframework"' not in lf or "GCFBoss" not in lf:
        fail("LoadFolders.xml 缺少 GCFBoss 的 IfModActive 条件挂载")

    # ---- 解剖：5 个 BodyPartDef + BodyDef ----
    bodies = def_map(parse_xml(BODIES_XML))
    for part in BODY_PARTS:
        if part not in bodies:
            fail(f"BodyPartDef 缺少 {part}")
    if "MMT_GiantFortressBody" not in bodies:
        fail("缺少 BodyDef MMT_GiantFortressBody")
    body = bodies["MMT_GiantFortressBody"]
    core = body.find("corePart")
    if core is None or child_text(core, "def") != "MMT_FortressOuterWall":
        fail("BodyDef 核心件必须是 MMT_FortressOuterWall")

    # ---- 贴图 ----
    for name in TEXTURES:
        path = os.path.join(TEX_DIR, name)
        if not os.path.isfile(path):
            fail(f"缺少贴图 {path}")
    if not os.path.isfile(SHIELD_MOTE_TEX):
        fail(f"缺少护盾 mote 贴图 {SHIELD_MOTE_TEX}")

    # ---- 动画：8 个齐全；远程攻击动画带 impactTick；无循环动画 ----
    anims = def_map(parse_xml(ANIMS_XML))
    for anim in ANIMS:
        if anim not in anims:
            fail(f"GiantAnimDef 缺少 {anim}")
    for anim in ("MMT_Fortress_Anim_MGFireLeft", "MMT_Fortress_Anim_MGFireRight",
                 "MMT_Fortress_Anim_MissileLaunch", "MMT_Fortress_Anim_LaserFire"):
        if anims[anim].find("impactTick") is None:
            fail(f"{anim} 远程攻击动画缺少 impactTick")
    for anim in ANIMS:
        assert_equal(child_text(anims[anim], "loop"), "false", f"{anim} 循环标记")

    # ---- 骨架：三阶段节点集合、引用闭环、像素坐标合法 ----
    rigs = def_map(parse_xml(RIGS_XML))
    for rig_name in RIGS:
        if rig_name not in rigs:
            fail(f"GiantRigDef 缺少 {rig_name}")
        rig = rigs[rig_name]
        assert_equal(child_text(rig, "onlyDieWhenCoreDestroyed"), "true",
                     f"{rig_name} 仅核心毁坏才死亡")
        assert_equal(child_text(rig, "crushBuildingsAndTerrain"), "false",
                     f"{rig_name} 固定要塞不碾压")
        if rig.find("walkAnim") is not None or rig.find("meleeAttackAnims") is not None:
            fail(f"{rig_name} 不应有行走/近战动画")
        nodes = rig.find("nodes")
        if nodes is None:
            fail(f"{rig_name} 缺少 nodes")
        seen = set()
        for node in nodes:
            node_id = child_text(node, "nodeId")
            if node_id not in RIG_NODES[rig_name]:
                fail(f"{rig_name} 出现未知节点 {node_id}")
            seen.add(node_id)
            for field in ("pivotPixel", "parentSocketPixel"):
                px = node.findtext(field)
                if px is None or not px.strip():
                    if node_id == "hull" and field == "parentSocketPixel":
                        continue  # 根节点无父挂载点
                    fail(f"{rig_name}/{node_id} 缺少 {field}")
                for v in re.findall(r"-?\d+", px):
                    if not 0 <= int(v) <= 512:
                        fail(f"{rig_name}/{node_id} {field}={px} 超出 0~512 画布")
            tex = child_text(node, "texPath")
            if tex and not tex.startswith("Things/Pawn/GiantFortress/"):
                fail(f"{rig_name}/{node_id} 贴图路径不在 GiantFortress 目录：{tex}")
            for attack in node.iter("partAttacks"):
                for li in attack:
                    kind = child_text(li, "kind")
                    if kind != "Ranged":
                        fail(f"{rig_name}/{node_id} 出现非远程部位攻击 {kind}")
                    proj = child_text(li, "projectileDef")
                    if proj not in PROJECTILES:
                        fail(f"{rig_name}/{node_id} 引用未知弹体 {proj}")
                    anim = child_text(li, "attackAnim")
                    if anim not in ANIMS:
                        fail(f"{rig_name}/{node_id} 引用未知 attackAnim {anim}")
        if seen != RIG_NODES[rig_name]:
            fail(f"{rig_name} 节点不全：缺 {RIG_NODES[rig_name] - seen}")
        rig_xml = ET.tostring(rig, encoding="unicode")
        for anim in ("MMT_Fortress_Anim_Downed", "MMT_Fortress_Anim_Death"):
            if anim not in rig_xml:
                fail(f"{rig_name} 未引用 {anim}")

    # 全武器组必须 isTurret 且 maxTurretAimAngleDeg>=175（GCF ShouldRotateHullTowardTarget
    # 仅在此条件下不请求转船体——固定要塞船体永不旋转的前提）
    p1_xml = ET.tostring(rigs["MMT_FortressRig_P1"], encoding="unicode")
    p2_xml = ET.tostring(rigs["MMT_FortressRig_P2"], encoding="unicode")
    p3_xml = ET.tostring(rigs["MMT_FortressRig_P3"], encoding="unicode")
    # P1：2 机枪 + 4 井 = 6；P2：4 井 = 4；P3：6 激光 = 6
    for rig_name, want in (("MMT_FortressRig_P1", 6), ("MMT_FortressRig_P2", 4), ("MMT_FortressRig_P3", 6)):
        xml = {"MMT_FortressRig_P1": p1_xml, "MMT_FortressRig_P2": p2_xml, "MMT_FortressRig_P3": p3_xml}[rig_name]
        if xml.count("<isTurret>true</isTurret>") != want:
            fail(f"{rig_name} 必须有 {want} 个 isTurret 武器节点（全回转=船体不转的前提）")
        if xml.count("<maxTurretAimAngleDeg>180</maxTurretAimAngleDeg>") != want:
            fail(f"{rig_name} 必须有 {want} 个 maxTurretAimAngleDeg=180")
        if xml.count("<rushWhenEnemyFar>false</rushWhenEnemyFar>") != 1:
            fail(f"{rig_name} 必须关闭 rushWhenEnemyFar（固定要塞不走位）")
    if p3_xml.count("fortress_laser_") != 6:
        fail("P3 必须有 6 门激光部位攻击")

    # ---- 种族：三 comp、三阶段闭环、EMP>0、终爆、护盾字段 ----
    races = def_map(parse_xml(RACES_XML))
    if RACE not in races:
        fail(f"ThingDef 缺少 {RACE}")
    race = races[RACE]
    race_node = race.find("race")
    assert_equal(child_text(race_node, "renderTree"), "GCF_GiantSkeletalRenderTree", "GCF 渲染树")
    assert_equal(child_text(race_node, "body"), "MMT_GiantFortressBody", "自定义解剖")
    assert_equal(child_text(race.find("statBases"), "MoveSpeed"), "0", "零移速站桩锁死")
    assert_equal(child_text(race.find("statBases"), "Flammability"), "0", "免疫点燃")

    comps = race.find("comps")
    comp_classes = [c.get("Class") or "" for c in comps] if comps is not None else []
    if "GiantCreatureFramework.CompProperties_GiantRig" not in comp_classes:
        fail("缺少 CompProperties_GiantRig")
    if "MyModeTest.CompProperties_MMTBossShield" not in comp_classes:
        fail("缺少 CompProperties_MMTBossShield")
    phase = None
    shield = None
    for c in comps:
        if c.get("Class") == "GiantCreatureFramework.CompProperties_GiantPhaseTransform":
            phase = c
        if c.get("Class") == "MyModeTest.CompProperties_MMTBossShield":
            shield = c
    if phase is None:
        fail("缺少 CompProperties_GiantPhaseTransform")
    if int(child_text(phase, "finalMeltdownDamage") or "0") <= 0:
        fail("P3 死亡必须有终爆（finalMeltdownDamage>0）")
    stages = phase.find("stages")
    stage_list = list(stages) if stages is not None else []
    if len(stage_list) != 3:
        fail(f"阶段数必须为 3，当前 {len(stage_list)}")
    abilities = def_map(parse_xml(ABILITIES_XML))
    for stage in stage_list:
        sid = child_text(stage, "stageId")
        rig_ref = child_text(stage, "rigDef")
        if rig_ref not in RIGS:
            fail(f"阶段 {sid} 引用未知 rig {rig_ref}")
        if int(child_text(stage, "transitionEmpDamage") or "0") <= 0:
            fail(f"阶段 {sid} EMP 必须大于 0（机械要塞转阶段放 EMP）")
        key = child_text(stage, "stageLabelKey")
        if key not in STAGE_KEYS:
            fail(f"阶段 {sid} stageLabelKey {key} 不在 Keyed 名单")
        abilities_node = stage.find("stageAbilities")
        if abilities_node is not None:
            for ab in abilities_node:
                if ab.text not in abilities:
                    fail(f"阶段 {sid} 引用未知技能 {ab.text}")
    # 仅 P3 持有主光束
    for i, stage in enumerate(stage_list):
        node = stage.find("stageAbilities")
        has_beam = node is not None and any(ab.text == BEAM_ABILITY for ab in node)
        if has_beam != (i == 2):
            fail("主光束技能必须且只能挂在 P3")

    # 护盾 comp 字段与 C# 类一致
    if shield is None:
        fail("缺少护盾 comp 节点")
    for field in SHIELD_FIELDS:
        if shield.find(field) is None:
            fail(f"护盾 comp 缺少字段 {field}")
    assert_equal(child_text(shield, "activeRigDefName"), "MMT_FortressRig_P3", "护盾仅 P3 生效")
    cs = read_text(SHIELD_CS)
    for token in ("class CompProperties_MMTBossShield", "class CompMMTBossShield",
                  "HarmonyPatch(typeof(Pawn), \"PreApplyDamage\")"):
        if token not in cs:
            fail(f"BossShield.cs 缺少 {token}")
    for field in SHIELD_FIELDS:
        if ("public float " + field not in cs and "public int " + field not in cs
                and "public string " + field not in cs):
            fail(f"BossShield.cs 缺少护盾字段 {field}")

    # ---- 护盾 mote Def：1.7 必须具体 Mote 子类 + 显式 <mote> 属性块（否则每 tick NRE）----
    motes = def_map(parse_xml(MOTES_XML))
    if SHIELD_MOTE not in motes:
        fail(f"缺少 mote ThingDef {SHIELD_MOTE}")
    else:
        mote_def = motes[SHIELD_MOTE]
        tc = child_text(mote_def, "thingClass")
        if tc in ("Mote", ""):
            fail(f"{SHIELD_MOTE} thingClass={tc} 非法：1.7 中 Verse.Mote 是抽象类")
        if mote_def.find("mote") is None:
            fail(f"{SHIELD_MOTE} 缺少 <mote> 属性块（Mote.Tick 读 def.mote 会 NRE）")

    # ---- 真正的不动：DefModExtension_MMTImmobile 标记 + 锁死补丁 + 击退免疫 ----
    # （MoveSpeed=0 在 1.7 只是 450 tick/格慢爬，不是不动）
    race_def = races.get(RACE)
    if race_def is None:
        fail(f"缺少 ThingDef {RACE}")
    elif "DefModExtension_MMTImmobile" not in ET.tostring(race_def, encoding="unicode"):
        fail(f"{RACE} 未挂 DefModExtension_MMTImmobile（位移锁死标记）")
    immobile_cs = read_text(IMMOBILE_CS)
    for token in ("class DefModExtension_MMTImmobile", "TicksPerMoveCardinal",
                  "TicksPerMoveDiagonal", "MMTImmobileUtil"):
        if token not in immobile_cs:
            fail(f"ImmobilePawn.cs 缺少 {token}")
    if "MMTImmobileUtil.IsImmobile" not in read_text(KNOCKBACK_CS):
        fail("SkillKnockback.cs 缺少锁死位移 pawn 的击退免疫分支")

    # ---- 弹体：导弹=自定义类（垂直上升段+巡航爆炸），激光=自定义类（连续光束绘制）----
    for proj in PROJECTILES:
        if proj not in races:
            fail(f"缺少弹体 ThingDef {proj}")
    proj_cs = read_text(PROJ_CS)
    for token in ("class DefModExtension_FortressMissile", "class Projectile_FortressMissile : Projectile_Explosive",
                  "class DefModExtension_FortressLaser", "class Projectile_FortressLaser : Bullet"):
        if token not in proj_cs:
            fail(f"FortressProjectiles.cs 缺少 {token}")
    missile = races.get("MMT_Bullet_FortressMissile")
    if missile is not None:
        assert_equal(child_text(missile, "thingClass"), "MyModeTest.Projectile_FortressMissile", "导弹弹体类")
        assert_equal(child_text(missile.find("graphicData"), "texPath"),
                     "Things/Projectile/MMT_FortressMissile", "导弹自定义贴图")
        proj_props = missile.find("projectile")
        assert_equal(child_text(proj_props, "flyOverhead"), "true", "导弹高空抛射")
        if child_text(proj_props, "explosionRadius") is None:
            fail("导弹缺少 explosionRadius")
        if proj_props.findtext("arcHeightFactor") is not None:
            fail("导弹不应再设 arcHeightFactor（弹道全段自绘，arcHeightFactor 已失效；弧高走扩展 cruiseArcHeightCells）")
        ext = missile.find("modExtensions")
        if ext is None or "DefModExtension_FortressMissile" not in ET.tostring(ext, encoding="unicode"):
            fail("导弹缺少 DefModExtension_FortressMissile（上升段参数）")
        if ext is not None and ext.findtext(".//riseTicks") is None:
            fail("导弹扩展缺少 riseTicks（垂直上升时长）")
        if ext is not None and ext.findtext(".//cruiseArcHeightCells") is None:
            fail("导弹扩展缺少 cruiseArcHeightCells（巡航抛物线高度）")
        # 远程弹体必须挂剔除豁免，否则飞过迷雾/发射井出屏后整段消失
        if missile.findtext("seeThroughFog") != "true":
            fail("导弹缺少 seeThroughFog=true（迷雾格剔除会让弹体整段消失）")
        if missile.findtext("drawOffscreen") != "true":
            fail("导弹缺少 drawOffscreen=true（视口剔除会让弹体离屏消失）")
        if not os.path.isfile(MISSILE_TEX):
            fail(f"缺少导弹贴图 {MISSILE_TEX}")
    laser = races.get("MMT_Bullet_FortressLaser")
    if laser is not None:
        assert_equal(child_text(laser, "thingClass"), "MyModeTest.Projectile_FortressLaser", "激光弹体类")
        ext = laser.find("modExtensions")
        if ext is None or "DefModExtension_FortressLaser" not in ET.tostring(ext, encoding="unicode"):
            fail("激光缺少 DefModExtension_FortressLaser（光束视觉参数）")
        beam_tex = ext.findtext(".//beamTexPath") if ext is not None else None
        if not beam_tex:
            fail("激光扩展缺少 beamTexPath")
        elif not os.path.isfile(os.path.join("1.7/Textures", beam_tex + ".png")) \
                and not os.path.isfile(os.path.join("GCFBoss/Textures", beam_tex + ".png")):
            fail(f"激光光束贴图不存在：{beam_tex}")

    # ---- 主光束技能：MMTBeam 桶 + 纯 CD ----
    beam = abilities.get(BEAM_ABILITY)
    if beam is None:
        fail(f"缺少 {BEAM_ABILITY}")
    assert_equal(child_text(beam, "aiCanUse"), "true", "主光束 AI 可用")
    if beam.find("cooldownTicksRange") is None:
        fail("主光束缺少 cooldownTicksRange")
    beam_comps = "".join(c.get("Class") or "" for c in beam.find("comps") or [])
    if "MyModeTest.CompProperties_MMTBeam" not in beam_comps:
        fail("主光束未接 CompProperties_MMTBeam")

    # ---- PawnKindDef：档位/魔物派系/不给技能（阶段注入） ----
    kind = races.get(KIND)
    if kind is None:
        fail(f"PawnKindDef 缺少 {KIND}")
    assert_equal(child_text(kind, "race"), RACE, "要塞种族引用")
    power = int(child_text(kind, "combatPower") or "0")
    if power < 150:
        fail(f"combatPower {power} 低于 Boss 召唤器自动扫描门槛 150")
    assert_equal(child_text(kind, "isFighter"), "true", "isFighter")
    if "DefModExtension_MMTMonsterFaction" not in ET.tostring(kind, encoding="unicode"):
        fail("要塞未挂 DefModExtension_MMTMonsterFaction（魔物派系路由）")
    if kind.find("abilities") is not None:
        fail("要塞 PawnKindDef 不应预挂技能（由阶段 comp 注入）")

    # ---- ThinkTree：主光束节点 + GCF 部位战斗走位 ----
    tree_text = read_text(TREES_XML)
    if f"<ability>{BEAM_ABILITY}</ability>" not in tree_text:
        fail("ThinkTree 缺少主光束的 JobGiver_AIAbilityFight 节点")
    if "GiantCreatureFramework.JobGiver_GiantPartCombatPositioning" not in tree_text:
        fail("ThinkTree 缺少 GCF 部位战斗走位节点")

    # ---- BossLair 白名单补丁 ----
    patch = read_text(PATCH_XML)
    if 'defName="MMT_SitePart_BossLair"' not in patch:
        fail("BossLair 补丁 xpath 未指向 MMT_SitePart_BossLair")
    if f"<li>{KIND}</li>" not in patch:
        fail("BossLair 补丁未登记要塞 PawnKindDef")

    # ---- Keyed 阶段名 ----
    keyed = read_text(KEYED_XML)
    for key in STAGE_KEYS:
        if f"<{key}>" not in keyed:
            fail(f"Keyed 缺少阶段名 {key}")

    print("giantfortress: OK")


SUITES = {"giantfortress": validate_giantfortress}
