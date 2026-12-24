#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Boss 技能池静态校验（mmt-boss-tier-design.md §9）。

校验点：
- 30 个 MMT_BSkill_* AbilityDef 齐全，modExtension（DefModExtension_MMTBossSkill）完备：
  minTierIndex ∈ [0,8]、weight > 0、aiMode 合法；
- 每个段位 0~8 至少 1 条池技能可入池（minTierIndex ≤ 段位）；
- 图标贴图存在（1.7/Textures/<iconPath>.png）；
- BuffFX/Aura comp 的 buffDefName 引用 MMT_Hediffs_BossSkills.xml 中存在的 HediffDef，
  且被引用 hediff 带 HediffCompProperties_Disappears（时限自然消退）；
- 光环 comp（MMT_BSHA_* 脉冲 hediff）时长 < 光环 durationTicks；
- BossSkillPool.cs / EliteAffix.cs 关键实现接线齐全；位阶 XML 九段含 bossSkillCount。
"""
from __future__ import annotations

import re
from pathlib import Path

from validate_mod import assert_equal, child_text, def_map, fail, parse_xml, require_files

POOL_XML = "1.7/Defs/AbilityDefs/MMT_Abilities_BossPool.xml"
HEDIFF_XML = "1.7/Defs/HediffDefs/MMT_Hediffs_BossSkills.xml"
TIERS_XML = "1.7/Defs/Misc/MMT_ProgressionTiers.xml"
POOL_CS = "Source/MyModeTest/Quests/BossSkillPool.cs"
AFFIX_CS = "Source/MyModeTest/Quests/EliteAffix.cs"

EXPECTED_SKILLS = [
    # 自身增益（7）
    "MMT_BSkill_WarFury", "MMT_BSkill_SwiftWind", "MMT_BSkill_GiantMight",
    "MMT_BSkill_GroupRage", "MMT_BSkill_GroupSwift", "MMT_BSkill_Warlord",
    "MMT_BSkill_Annihilation",
    # 减益诅咒（9）
    "MMT_BSkill_SlowCurse", "MMT_BSkill_WeakCurse", "MMT_BSkill_ArmorBreak",
    "MMT_BSkill_CorrodeBreath", "MMT_BSkill_FearShout", "MMT_BSkill_GroupSlow",
    "MMT_BSkill_BlindFog", "MMT_BSkill_DespairRealm", "MMT_BSkill_SoulCrush",
    # 治疗（4）
    "MMT_BSkill_SelfMend", "MMT_BSkill_HealRing", "MMT_BSkill_MassHeal",
    "MMT_BSkill_LifeTide",
    # 减伤/护盾（4）
    "MMT_BSkill_HardCarapace", "MMT_BSkill_BarrierShield",
    "MMT_BSkill_UnbreakableWall", "MMT_BSkill_EnergyAegis",
    # 持续光环（6）
    "MMT_BSkill_RallyAura", "MMT_BSkill_BladeAura", "MMT_BSkill_IronWallAura",
    "MMT_BSkill_DreadAura", "MMT_BSkill_WitherAura", "MMT_BSkill_OverlordDomain",
]

EXPECTED_HEDIFF_COUNT = 24  # 18 一次性 buff/debuff/减伤 + 6 光环脉冲
VALID_AI_MODES = {"SelfBuff", "AllyBuffAura", "EnemyDebuffAura", "Heal", "Debuff"}
BUFF_COMPS = ("MyModeTest.CompProperties_MMTBuffFX", "MyModeTest.CompProperties_MMTAura")
RANKS = ["F", "E", "D", "C", "B", "A", "S", "SS", "SSS"]


def _read(path: str) -> str:
    return Path(path).read_text(encoding="utf-8")


def validate_bossskillpool() -> None:
    require_files([POOL_XML, HEDIFF_XML, TIERS_XML, POOL_CS, AFFIX_CS])

    abilities = def_map(parse_xml(POOL_XML))
    hediffs = def_map(parse_xml(HEDIFF_XML))

    pool = {k: v for k, v in abilities.items() if k.startswith("MMT_BSkill_")}
    if set(pool) != set(EXPECTED_SKILLS):
        fail("技能池集合不符：仅XML %s / 缺失 %s"
             % (sorted(set(pool) - set(EXPECTED_SKILLS)),
                sorted(set(EXPECTED_SKILLS) - set(pool))))

    if len(hediffs) != EXPECTED_HEDIFF_COUNT:
        fail(f"BossSkills hediff 应有 {EXPECTED_HEDIFF_COUNT} 个，实有 {len(hediffs)} 个")

    tier_available: dict[int, int] = {i: 0 for i in range(9)}
    for name, node in pool.items():
        ext = node.find("modExtensions/li")
        if ext is None or ext.attrib.get("Class") != "MyModeTest.DefModExtension_MMTBossSkill":
            fail(f"{name} 缺少 DefModExtension_MMTBossSkill")
            continue
        tier = int(child_text(ext, "minTierIndex") or "-1")
        if tier < 0 or tier > 8:
            fail(f"{name} minTierIndex 必须 ∈ [0,8]，实际 {tier}")
        else:
            for t in range(tier, 9):
                tier_available[t] += 1
        if float(child_text(ext, "weight") or "0") <= 0:
            fail(f"{name} weight 必须 > 0")
        mode = child_text(ext, "aiMode")
        if mode not in VALID_AI_MODES:
            fail(f"{name} aiMode 非法: {mode}")
        min_allies = int(ext.findtext("minAllies") or "0")
        if mode == "AllyBuffAura" and min_allies < 1:
            fail(f"{name} AllyBuffAura 友方光环 minAllies 应 ≥1（防单人空放群体增益），实际 {min_allies}")
        if mode == "EnemyDebuffAura":
            if min_allies < 1:
                fail(f"{name} EnemyDebuffAura minAllies 应 ≥1，实际 {min_allies}")
            for comp in node.findall("comps/li"):
                if comp.attrib.get("Class") == "MyModeTest.CompProperties_MMTAura" and comp.findtext("targetFriendly") != "false":
                    fail(f"{name} EnemyDebuffAura 光环 comp 必须 targetFriendly=false")
        if mode == "Heal":
            heal_comps = [c for c in node.findall("comps/li") if c.attrib.get("Class") == "MyModeTest.CompProperties_MMTSkillHeal"]
            if not heal_comps or float(heal_comps[0].findtext("maxHpFraction") or "0") <= 0:
                fail(f"{name} Heal 治疗池应按目标最大生命比例 maxHpFraction 配置，避免 HealthScale 脱节")
        # 图标贴图存在
        icon = child_text(node, "iconPath")
        if not icon or not Path(f"1.7/Textures/{icon}.png").exists():
            fail(f"{name} 图标贴图缺失 {icon}")
        # BuffFX/Aura 引用 hediff 存在且带 Disappears（shieldMode 力场盾无 buffDefName，跳过）
        for comp in node.findall("comps/li"):
            if comp.attrib.get("Class") in BUFF_COMPS:
                if comp.findtext("shieldMode") == "true":
                    continue
                ref = child_text(comp, "buffDefName")
                if not ref:
                    fail(f"{name} {comp.attrib.get('Class')} 缺少 buffDefName")
                elif ref not in hediffs:
                    fail(f"{name} buffDefName 引用不存在的 HediffDef: {ref}")
                else:
                    comp_cls = [li.attrib.get("Class", "") for li in hediffs[ref].findall("comps/li")]
                    if "HediffCompProperties_Disappears" not in comp_cls:
                        fail(f"{name} 引用的 {ref} 缺少 HediffCompProperties_Disappears")

    # 每段至少 1 条池技能可用
    for t in range(9):
        if tier_available[t] < 1:
            fail(f"段位 {RANKS[t]}（tierIndex={t}）无可入池技能")

    # 光环脉冲 hediff 时长应小于光环总时长（光环 1800/2100 tick，脉冲 90~120）
    for name, node in hediffs.items():
        if name.startswith("MMT_BSHA_"):
            secs = re.findall(r"<disappearsAfterTicks>(\d+)~\d+</disappearsAfterTicks>",
                              re.search(r"<defName>%s</defName>.*?</HediffDef>" % name,
                                        _read(HEDIFF_XML), re.S).group(0))
            if not secs or int(secs[0]) > 300:
                fail(f"{name} 光环脉冲 hediff 时长应 ≤300 tick，实际 {secs}")

    # BossSkillPool.cs 关键实现接线
    cs = _read(POOL_CS)
    for token in ("DefModExtension_MMTBossSkill", "GrantBossSkills", "HediffComp_BossSkillAI",
                  "HediffCompProperties_BossSkillAI", "MMTBossSkillAI", "EnemyDebuffAura",
                  "DefModExtension_MMTEliteSkillAI", "HediffComp_EliteSkillAI", "TryCastMarkedEliteSkills"):
        if token not in cs:
            fail(f"BossSkillPool.cs 缺少: {token}")

    # EliteAffix.cs 接入技能池授予
    affix_cs = _read(AFFIX_CS)
    if "GrantBossSkills" not in affix_cs:
        fail("EliteAffix.cs 缺少 GrantBossSkills 调用（ApplyBossRank 未接技能池）")

    # 位阶 XML 九段含 bossSkillCount（技能池授予名额来源）
    tiers = def_map(parse_xml(TIERS_XML))
    for rank in RANKS:
        node = tiers.get(f"MMT_Tier_{rank}")
        if node is None or not child_text(node, "bossSkillCount"):
            fail(f"位阶 {rank} 缺少 bossSkillCount 字段")

    print("bossskillpool: OK")


SUITES = {"bossskillpool": validate_bossskillpool}
