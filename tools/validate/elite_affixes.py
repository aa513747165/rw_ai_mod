#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""精英词缀系统静态校验（mmt-progression-difficulty-design.md §5.2/§7.5）。

校验点：
- 词缀 XML 字段完备（weight/minTierIndex/conflictGroup/rewardFactor/hexColor/effectKind）；
- hexColor 为 #RRGGBB 格式；minTierIndex ∈ [2,8] 且对应位阶 affixChance > 0；
- 字段-类型一致性：Trigger 需 triggerHpPct；Sustain 需 regen/leech/thorns 之一；
  Aura 需 auraRadius + 引用存在的光环 HediffDef；Skill 需引用存在的 AbilityDef；
- conflictGroup 合法（trigger/stat/sustain/aura/skill），同组至少 2 条候选才有互斥意义；
- BossRank Hediff 10 档 minSeverity 0~9 连续（F 起挂标记）；MMT_WorldBoss 挂 BossPhase comp；
- MMT_BossPhase hediff（tierDriven 阶段化）存在且接线齐全；
- 光环 buff 带 TimedExpire；唤雷技能图标贴图存在；
- Boss 血条 HUD 贴图齐备（10 词缀图标+5 段位徽章+框体+阶段徽记，命名映射 MMT_Affix_X→MMT_AffixIcon_X）；
- EliteAffix.cs 关键实现接线齐全；BossHud.cs 贴图加载/回退接线齐全。
"""
from __future__ import annotations

import re
from pathlib import Path

from validate_mod import assert_equal, child_text, def_map, fail, parse_xml, require_files

AFFIXES_XML = "1.7/Defs/Misc/MMT_EliteAffixes.xml"
HEDIFF_XML = "1.7/Defs/HediffDefs/MMT_Hediffs_EliteAffix.xml"
BOSSRANK_XML = "1.7/Defs/HediffDefs/MMT_Hediffs_BossRank.xml"
ABILITY_XML = "1.7/Defs/AbilityDefs/MMT_Abilities_EliteAffix.xml"
TIERS_XML = "1.7/Defs/Misc/MMT_ProgressionTiers.xml"
AFFIX_CS = "Source/MyModeTest/Quests/EliteAffix.cs"
HUD_CS = "Source/MyModeTest/Quests/BossHud.cs"
HUD_TEX_DIR = Path("1.7/Textures/UI/BossHud")

EXPECTED_AFFIXES = [
    "MMT_Affix_Berserk", "MMT_Affix_Indomitable", "MMT_Affix_Tough", "MMT_Affix_Swift",
    "MMT_Affix_Regen", "MMT_Affix_Leech", "MMT_Affix_Thorns", "MMT_Affix_WarCry",
    "MMT_Affix_HardSkin", "MMT_Affix_StormCaller",
]
VALID_KINDS = {"Stat", "Trigger", "Sustain", "Aura", "Skill"}
VALID_GROUPS = {"trigger", "stat", "sustain", "aura", "skill"}
HEX_RE = re.compile(r"^#[0-9A-Fa-f]{6}$")
RANKS = ["F", "E", "D", "C", "B", "A", "S", "SS", "SSS"]

# 词缀段位门槛逐条断言（mmt-boss-tier-design §5.2 下放：D 段起出词缀）
EXPECTED_AFFIX_GATES = {
    "MMT_Affix_Tough": 2, "MMT_Affix_Swift": 2,
    "MMT_Affix_Berserk": 3, "MMT_Affix_Indomitable": 3,
    "MMT_Affix_Leech": 4, "MMT_Affix_Thorns": 4,
    "MMT_Affix_WarCry": 5, "MMT_Affix_HardSkin": 5,
    "MMT_Affix_Regen": 6, "MMT_Affix_StormCaller": 6,
}


def _read(path: str) -> str:
    return Path(path).read_text(encoding="utf-8")


def validate_elite_affixes() -> None:
    require_files([AFFIXES_XML, HEDIFF_XML, BOSSRANK_XML, ABILITY_XML, TIERS_XML, AFFIX_CS, HUD_CS])

    affixes = def_map(parse_xml(AFFIXES_XML))
    hediffs = def_map(parse_xml(HEDIFF_XML))
    bossrank = def_map(parse_xml(BOSSRANK_XML))
    abilities = def_map(parse_xml(ABILITY_XML))
    tiers = def_map(parse_xml(TIERS_XML))

    if set(affixes) != set(EXPECTED_AFFIXES):
        fail("词缀集合不符：仅XML %s / 缺失 %s"
             % (sorted(set(affixes) - set(EXPECTED_AFFIXES)),
                sorted(set(EXPECTED_AFFIXES) - set(affixes))))

    # 位阶 affixChance 表（供 minTierIndex 衔接校验）
    chance_by_index = {}
    for i, rank in enumerate(RANKS):
        node = tiers.get(f"MMT_Tier_{rank}")
        if node is not None:
            chance_by_index[i] = float(child_text(node, "affixChance") or "0")

    groups: dict[str, int] = {}
    for name, node in affixes.items():
        weight = float(child_text(node, "weight") or "0")
        if weight <= 0:
            fail(f"{name} weight 必须 > 0")
        gate = int(child_text(node, "minTierIndex") or "-1")
        if gate < 2 or gate > 8:
            fail(f"{name} minTierIndex 必须 ∈ [2,8]（词缀 D 段起出现），实际 {gate}")
        elif chance_by_index.get(gate, 0.0) <= 0:
            fail(f"{name} minTierIndex={gate} 对应位阶 {RANKS[gate]} affixChance 为 0，词缀永不出现")
        exp_gate = EXPECTED_AFFIX_GATES.get(name)
        if exp_gate is not None and gate != exp_gate:
            fail(f"{name} minTierIndex: 期望 {exp_gate}，实际 {gate}")
        group = child_text(node, "conflictGroup")
        if group not in VALID_GROUPS:
            fail(f"{name} conflictGroup 非法: {group}")
        groups[group] = groups.get(group, 0) + 1
        reward = float(child_text(node, "rewardFactor") or "0")
        if reward < 1.0:
            fail(f"{name} rewardFactor 必须 ≥ 1，实际 {reward}")
        color = child_text(node, "hexColor")
        if not HEX_RE.match(color or ""):
            fail(f"{name} hexColor 应为 #RRGGBB 格式: {color}")
        kind = child_text(node, "effectKind")
        if kind not in VALID_KINDS:
            fail(f"{name} effectKind 非法: {kind}")
            continue
        # 字段-类型一致性
        if kind == "Trigger":
            hp = float(child_text(node, "triggerHpPct") or "0")
            if hp <= 0 or hp >= 1:
                fail(f"{name} Trigger 需 triggerHpPct ∈ (0,1)，实际 {hp}")
        elif kind == "Sustain":
            if not any(node.findtext(f) for f in ("regenAmount", "leechFactor", "thornsFactor")):
                fail(f"{name} Sustain 需 regenAmount/leechFactor/thornsFactor 至少其一")
        elif kind == "Aura":
            if float(child_text(node, "auraRadius") or "0") <= 0:
                fail(f"{name} Aura 需 auraRadius > 0")
            ref = child_text(node, "auraHediffDefName")
            if ref not in hediffs:
                fail(f"{name} auraHediffDefName 引用不存在的 HediffDef: {ref}")
        elif kind == "Skill":
            ref = child_text(node, "grantAbilityDefName")
            if ref not in abilities:
                fail(f"{name} grantAbilityDefName 引用不存在的 AbilityDef: {ref}")
        # Stat/Trigger 至少带一个属性
        if kind in ("Stat", "Trigger") and node.find("statFactors") is None and node.find("statOffsets") is None:
            fail(f"{name} {kind} 词缀应带 statFactors 或 statOffsets")

    # 互斥组至少 2 条候选才有互斥意义（skill 组为预留扩展位，允许单条）
    for group, count in groups.items():
        if count < 2 and group != "skill":
            fail(f"conflictGroup={group} 只有 {count} 条词缀，互斥无意义")

    # BossRank Hediff：10 档 minSeverity 0~9 连续（F 起挂标记，0/1 为白板段）
    rank_node = bossrank.get("MMT_BossRank")
    if rank_node is None:
        fail("缺少 MMT_BossRank HediffDef")
    else:
        severities = [int(s) for s in re.findall(r"<minSeverity>(\d+)</minSeverity>",
                                                 re.search(r"<defName>MMT_BossRank</defName>.*?</HediffDef>",
                                                           _read(BOSSRANK_XML), re.S).group(0))]
        if severities != list(range(10)):
            fail(f"MMT_BossRank stage minSeverity 应为 0~9 连续，实际 {severities}")
        if child_text(rank_node, "hediffClass") != "MyModeTest.Hediff_MMTBossRank":
            fail("MMT_BossRank hediffClass 应为 MyModeTest.Hediff_MMTBossRank（ShouldRemove=false 防 F 档 severity=0 被移除）")
        comp_cls = [li.attrib.get("Class", "") for li in rank_node.findall("comps/li")]
        if "MyModeTest.HediffCompProperties_BossSkillAI" not in comp_cls:
            fail("MMT_BossRank 缺少 HediffCompProperties_BossSkillAI（技能池施法 AI）")
    world = bossrank.get("MMT_WorldBoss")
    if world is None:
        fail("缺少 MMT_WorldBoss HediffDef")
    else:
        if child_text(world, "hediffClass") != "MyModeTest.Hediff_MMTWorldBoss":
            fail("MMT_WorldBoss hediffClass 应为 MyModeTest.Hediff_MMTWorldBoss")
        comp_cls = [li.attrib.get("Class", "") for li in world.findall("comps/li")]
        if "MyModeTest.HediffCompProperties_BossPhase" not in comp_cls:
            fail("MMT_WorldBoss 缺少 HediffCompProperties_BossPhase")

    # MMT_BossPhase：位阶驱动的通用阶段化 hediff（S+ 段 Boss 用）
    phase = bossrank.get("MMT_BossPhase")
    if phase is None:
        fail("缺少 MMT_BossPhase HediffDef（位阶驱动阶段化）")
    else:
        if child_text(phase, "hediffClass") != "MyModeTest.Hediff_MMTBossPhase":
            fail("MMT_BossPhase hediffClass 应为 MyModeTest.Hediff_MMTBossPhase")
        comp_cls = [li.attrib.get("Class", "") for li in phase.findall("comps/li")]
        if "MyModeTest.HediffCompProperties_BossPhase" not in comp_cls:
            fail("MMT_BossPhase 缺少 HediffCompProperties_BossPhase")
        if not re.search(r"<defName>MMT_BossPhase</defName>.*?<tierDriven>true</tierDriven>",
                         _read(BOSSRANK_XML), re.S):
            fail("MMT_BossPhase 的 BossPhase comp 应 tierDriven=true")

    # 词缀宿主 Hediff + 光环 buff
    host = hediffs.get("MMT_EliteAffix")
    if host is None:
        fail("缺少 MMT_EliteAffix HediffDef")
    elif child_text(host, "hediffClass") != "MyModeTest.Hediff_MMT_Affix":
        fail("MMT_EliteAffix hediffClass 应为 MyModeTest.Hediff_MMT_Affix")
    for aura in ("MMT_EliteAuraWarCry", "MMT_EliteAuraHardSkin"):
        node = hediffs.get(aura)
        if node is None:
            fail(f"缺少光环 buff {aura}")
            continue
        comp_cls = [li.attrib.get("Class", "") for li in node.findall("comps/li")]
        if "MyModeTest.HediffCompProperties_TimedExpire" not in comp_cls:
            fail(f"{aura} 缺少 HediffCompProperties_TimedExpire（光环需短时效刷新）")

    # 唤雷技能：图标贴图存在
    storm = abilities.get("MMT_Affix_ChainLightning")
    if storm is None:
        fail("缺少 AbilityDef MMT_Affix_ChainLightning")
    else:
        icon = child_text(storm, "iconPath")
        if icon and not Path(f"1.7/Textures/{icon}.png").exists():
            fail(f"MMT_Affix_ChainLightning 图标贴图缺失 {icon}")
        storm_exts = [li.attrib.get("Class", "") for li in storm.findall("modExtensions/li")]
        if "MyModeTest.DefModExtension_MMTEliteSkillAI" not in storm_exts:
            fail("MMT_Affix_ChainLightning 缺少 DefModExtension_MMTEliteSkillAI（AI 施放标记）")
        if "MyModeTest.DefModExtension_MMTBossSkill" in storm_exts:
            fail("MMT_Affix_ChainLightning 不应挂 DefModExtension_MMTBossSkill（会挤进 30 随机池）")
    if host is not None and "MyModeTest.HediffCompProperties_EliteSkillAI" not in [
            li.attrib.get("Class", "") for li in host.findall("comps/li")]:
        fail("MMT_EliteAffix 宿主缺少 HediffCompProperties_EliteSkillAI（非 Boss 词缀精英技能施放）")

    # Boss 血条 HUD 贴图：词缀图标（命名映射 defName 后缀）+ 段位徽章 + 框体 + 阶段徽记
    for name in affixes:
        icon = HUD_TEX_DIR / (name.replace("MMT_Affix_", "MMT_AffixIcon_") + ".png")
        if not icon.exists():
            fail(f"词缀图标贴图缺失 {icon}")
    for badge in ("MMT_TierBadge_A", "MMT_TierBadge_S", "MMT_TierBadge_SS",
                  "MMT_TierBadge_SSS", "MMT_TierBadge_World",
                  "MMT_PhasePip"):
        if not (HUD_TEX_DIR / f"{badge}.png").exists():
            fail(f"HUD 贴图缺失 {badge}.png")

    # EliteAffix.cs 关键实现接线
    cs = _read(AFFIX_CS)
    for token in ("MMT_EliteAffixDef", "Hediff_MMT_Affix",
                  "HediffComp_EliteTrigger", "HediffComp_EliteAura", "HediffComp_EliteRegen",
                  "HediffComp_TimedExpire", "Patch_EliteAffixSustain",
                  "ApplyBossRank", "ApplyEliteGuard", "RollAffixes", "ApplyAffix",
                  "KillRewardFactor", "DropAffixLoot", "AffixPrefix",
                  "HealWorstInjury", "BossRankOf", "GrantBossSkills", "MMT_BossPhase",
                  "Hediff_MMTBossRank", "Patch_AffixKillLoot"):
        if token not in cs:
            fail(f"EliteAffix.cs 缺少: {token}")

    # 防回归：多词缀共存（禁原生合并）、光环刷新重置倒计时、近战增伤用 MeleeDamageFactor（非武器侧属性）
    for token in ("override bool TryMergeWith", "return false;", "ResetTimer()"):
        if token not in cs:
            fail(f"EliteAffix.cs 缺少防回归接线: {token}")
    for path in (AFFIXES_XML, HEDIFF_XML, BOSSRANK_XML, "1.7/Defs/HediffDefs/MMT_Hediffs_BossSkills.xml"):
        if "<MeleeWeapon_DamageMultiplier>" in _read(path):
            fail(f"{path} 人物 stage 不应使用武器属性 MeleeWeapon_DamageMultiplier（应为 MeleeDamageFactor）")

    # BossHud.cs 贴图加载/缺图回退接线（框体已改版为纯代码绘制，不再查框体贴图）
    hud = _read(HUD_CS)
    for token in ("ContentFinder<Texture2D>", "BadgeForRank", "AffixIcon",
                  "PipTex", "MMT_TierBadge_",
                  "MMT_PhasePip", "MMT_AffixIcon_", "TierColor"):
        if token not in hud:
            fail(f"BossHud.cs 缺少: {token}")

    print("elite_affixes: OK")


SUITES = {"elite_affixes": validate_elite_affixes}
