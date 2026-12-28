#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Boss 阶段召唤随从/世界 Boss 词缀与生命周期/生成预算抑制静态校验（由 tools/validate_new.py 自动发现）。"""
from __future__ import annotations

import re
from pathlib import Path

from validate_mod import child_text, def_map, fail, parse_xml, require_files

WORLDBOSS_CS = "Source/MyModeTest/Quests/WorldBoss.cs"
ELITE_AFFIX_CS = "Source/MyModeTest/Quests/EliteAffix.cs"
SUMMON_SKILL_CS = "Source/MyModeTest/SkillFX/SkillSummon.cs"
BOSSRANK_XML = "1.7/Defs/HediffDefs/MMT_Hediffs_BossRank.xml"
SUMMON_HEDIFF_XML = "1.7/Defs/HediffDefs/MMT_Hediffs_Summon.xml"


def _read(path: str) -> str:
    return Path(path).read_text(encoding="utf-8")


def _method_body(cs: str, signature_pattern: str) -> str:
    """按方法签名正则定位并花括号配对截取完整方法体。"""
    m = re.search(signature_pattern, cs)
    if not m:
        fail(f"找不到方法签名: {signature_pattern}")
    start = cs.find("{", m.end())
    if start < 0:
        fail(f"方法无方法体: {signature_pattern}")
    depth = 0
    for i in range(start, len(cs)):
        ch = cs[i]
        if ch == "{":
            depth += 1
        elif ch == "}":
            depth -= 1
            if depth == 0:
                return cs[m.start():i + 1]
    fail(f"方法花括号未闭合: {signature_pattern}")
    return ""


def validate_boss_phase_budget() -> None:
    require_files([
        WORLDBOSS_CS, ELITE_AFFIX_CS, SUMMON_SKILL_CS, BOSSRANK_XML, SUMMON_HEDIFF_XML,
    ])
    wb = _read(WORLDBOSS_CS)
    affix_cs = _read(ELITE_AFFIX_CS)
    summon_cs = _read(SUMMON_SKILL_CS)

    # 1. SpawnWave：不再克隆 Boss 自身 + 派系随从池 + 预算抑制 + 限时 Hediff + 挂 Lord
    wave = _method_body(wb, r"private\s+void\s+SpawnWave\s*\(\s*Pawn\s+boss\s*\)")
    for stale in ("tierDriven ? boss.kindDef", "boss.kindDef : null"):
        if stale in wave:
            fail(f"SpawnWave 仍残留以 Boss 自身 kind 作默认召唤物的写法: {stale}")
    for needle in (
        "Props.summonWaveKindDefName",
        "CollectWaveFollowerPool(boss)",
        "kind == boss.kindDef",
        "EnemyGearBudgetUtil.PushSuppress()",
        "EnemyGearBudgetUtil.PopSuppress()",
        "finally",
        "boss.GetLord()",
        ".AddPawn(add)",
        "MMTSummonUtil.SummonAnimalHediff",
        "HediffComp_MMTSummonAnimal",
        "ticksLeft = PhaseWaveDurationTicks",
    ):
        if needle not in wave:
            fail(f"SpawnWave 缺少接线: {needle}")
    if not re.search(r"PhaseWaveDurationTicks\s*=\s*30000\b", wb):
        fail("缺少 PhaseWaveDurationTicks = 30000（0.5 天）常量定义")

    pool = _method_body(wb, r"CollectWaveFollowerPool\s*\(\s*Pawn\s+boss\s*\)")
    for needle in (
        "pawnGroupMakers",
        "PawnGroupKindDefOf.Combat",
        "PawnGroupKindWorker_Normal",
        "k.combatPower < 20f",
        "k.combatPower > 200f",
        "k.isBoss",
        "k == boss.kindDef",
        '"MMT_MOBoss_"',
        '"MMT_SummonBoss_"',
        "k.RaceProps.neverIncludeInQuests",
        "BossPool.FactionSupportsKind(boss.Faction, k)",
    ):
        if needle not in pool:
            fail(f"CollectWaveFollowerPool 缺少随从过滤条件: {needle}")
    for fallback in ('"Mech_Scyther"', '"Megascarab"'):
        if fallback not in wave:
            fail(f"SpawnWave 缺少派系池为空时的原版小怪回退: {fallback}")

    # 限时 Hediff 机制依赖核对（防 SkillSummon 侧改名或失效导致只挂空 hediff）
    summon_hediffs = def_map(parse_xml(SUMMON_HEDIFF_XML))
    summon_node = summon_hediffs.get("MMT_SummonAnimal")
    if summon_node is None:
        fail("缺少限时召唤 HediffDef MMT_SummonAnimal")
    else:
        comp_classes = [li.attrib.get("Class", "") for li in summon_node.findall("comps/li")]
        if "MyModeTest.HediffCompProperties_MMTSummonAnimal" not in comp_classes:
            fail("MMT_SummonAnimal 缺少 HediffCompProperties_MMTSummonAnimal comp")
    for needle in ("class HediffComp_MMTSummonAnimal", "ticksLeft -= delta", "Pawn.Destroy(DestroyMode.Vanish)"):
        if needle not in summon_cs:
            fail(f"SkillSummon.cs 限时召唤机制变化，需同步核对 Boss 阶段召唤: 缺 {needle}")

    # 2. 世界 Boss 生成：预算抑制、死词条排除、Lord 挂载
    post_gen = _method_body(wb, r"public\s+override\s+void\s+PostMapGenerate\s*\(\s*Map\s+map\s*\)")
    for needle in (
        "EnemyGearBudgetUtil.PushSuppress()",
        "EnemyGearBudgetUtil.PopSuppress()",
        "RollAffixes(boss, 8, 3,",
        '"MMT_Affix_Tough"',
        '"MMT_Affix_Indomitable"',
        "AttachSiteLords(map, cell, sitePawns)",
    ):
        if needle not in post_gen:
            fail(f"世界 Boss PostMapGenerate 缺少接线: {needle}")

    attach_lords = _method_body(wb, r"AttachSiteLords\s*\(\s*Map\s+map\s*,\s*IntVec3\s+center\s*,\s*List<Pawn>\s+pawns\s*\)")
    for needle in ("LordMaker.MakeNewLord", "LordJob_SitePawns", "lord.AddPawn(pawn)", "pawn.GetLord()"):
        if needle not in attach_lords:
            fail(f"AttachSiteLords 缺少 Lord 创建/复用/挂载逻辑: {needle}")

    # 3. 生命周期：SpawnSite 重置 rewarded、GameComponentTick 清理悬空引用、ExposeData key 保留
    spawn_site = _method_body(wb, r"private\s+bool\s+SpawnSite\s*\(\s*Map\s+home\s*\)")
    if "rewarded = false;" not in spawn_site:
        fail("SpawnSite 未重置 rewarded = false（会导致首次发奖后后续世界 Boss 永不再发奖）")
    if "site.Destroyed" not in spawn_site:
        fail("SpawnSite 缺少对已 Destroyed 的 site 残留引用清理")

    tick = _method_body(wb, r"public\s+override\s+void\s+GameComponentTick\s*\(\s*\)")
    cleanup_pos = tick.find("boss.Destroyed")
    eligible_pos = tick.find("Eligible(")
    for needle in ("site.Destroyed", "boss.Dead && !rewarded", "GiveReward()", "boss.Discarded", "site == null"):
        if needle not in tick:
            fail(f"GameComponentTick 缺少生命周期清理逻辑: {needle}")
    if cleanup_pos < 0 or eligible_pos < 0 or cleanup_pos > eligible_pos:
        fail("GameComponentTick 必须在检查 Eligible 年度兜底之前清理悬空 Boss/站点引用")

    eligible = _method_body(wb, r"private\s+bool\s+Eligible\s*\(\s*Map\s+home\s*\)")
    if "site == null || site.Destroyed" not in eligible:
        fail("Eligible 未兼容 site 为 Destroyed 的残留引用")

    for key in ("worldBossLastEventTick", "worldBossSite", "worldBossPawn", "worldBossRewarded"):
        if key not in wb:
            fail(f"ExposeData 存档 key 被改动或丢失: {key}")

    # 4. EliteAffix.cs：RollAffixes 可选排除参数；ApplyBossRank 签名不变
    roll = _method_body(affix_cs, r"public\s+static\s+void\s+RollAffixes\s*\(\s*Pawn\s+pawn\s*,\s*int\s+tierIndex\s*,\s*int\s+count\s*,\s*IEnumerable<string>\s+excludeDefNames\s*=\s*null\s*\)")
    if "excludeDefNames" not in roll or "excluded.Contains(a.defName)" not in roll:
        fail("RollAffixes 未在候选池构建时按 excludeDefNames 过滤词缀")
    if not re.search(r"public\s+static\s+void\s+ApplyBossRank\s*\(\s*Pawn\s+pawn\s*,\s*int\s+tierIndex\s*\)", affix_cs):
        fail("ApplyBossRank 签名被改动（外部调用方依赖原签名）")

    # 5. XML：MMT_BossPhase comp 不指向 Boss 自身，tierDriven 保持 true
    bossrank = def_map(parse_xml(BOSSRANK_XML))
    phase_node = bossrank.get("MMT_BossPhase")
    if phase_node is None:
        fail("缺少 MMT_BossPhase HediffDef")
    else:
        comp = None
        for li in phase_node.findall("comps/li"):
            if li.attrib.get("Class") == "MyModeTest.HediffCompProperties_BossPhase":
                comp = li
                break
        if comp is None:
            fail("MMT_BossPhase 缺少 BossPhase comp")
        else:
            if child_text(comp, "tierDriven") != "true":
                fail("MMT_BossPhase comp tierDriven 应为 true")
            wave_kind = comp.findtext("summonWaveKindDefName")
            if wave_kind and "Boss" in wave_kind:
                fail(f"MMT_BossPhase 的 summonWaveKindDefName 不应配置为 Boss 自身类 kind: {wave_kind}")

    print("boss_phase_budget: OK")


SUITES = {"boss_phase_budget": validate_boss_phase_budget}
