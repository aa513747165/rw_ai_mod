#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""BossPool 池纯度、EffectiveBossCost 预算口径与 MinCombatPowerForTier 对齐校验。

校验点：
- 召唤器 XML 白名单与 C# 默认白名单不含未实装的 MMT_BossAncientGuardian，改为已实装的 MMT_BossFireElementalLord，
  且召唤器 XML 白名单无重复项；
- BossPool.cs 自动扫描为高 CP 宽放+黑名单（排除 Dryad、召唤物、特战裸兵、超高装备预算 NPC 与异常黑名单），不再硬性要求 isBoss；
- Candidates 三参签名与 whitelistUnconditional 语义（召唤器显式传 true）；
- EffectiveBossCost 核心血量计价与 PickBosses 新签名、成本扣费、去重兜底实现。
"""
from __future__ import annotations

import os
import re

from validate_mod import ROOT, child_text, def_map, fail, parse_xml, require_files

BOSSPOOL_CS = "Source/MyModeTest/Quests/BossPool.cs"
SUMMONER_CS = "Source/MyModeTest/Quests/BossSummoner.cs"
DUNGEON_BUILDING_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_Dungeon.xml"
TIERS_XML = "1.7/Defs/Misc/MMT_ProgressionTiers.xml"
FIRE_LORD_XML = "1.7/Defs/PawnKindDefs/MMT_PawnKinds_FireElemental.xml"


def _read(rel: str) -> str:
    with open(os.path.join(ROOT, rel), encoding="utf-8") as f:
        return f.read()


def _method_body(src: str, signature_pattern: str) -> str:
    m = re.search(signature_pattern, src)
    if m is None:
        fail(f"未匹配到方法签名: {signature_pattern}")
    brace = src.find("{", m.end())
    if brace < 0:
        fail("方法缺少方法体")
    depth = 0
    for i in range(brace, len(src)):
        if src[i] == "{":
            depth += 1
        elif src[i] == "}":
            depth -= 1
            if depth == 0:
                return src[brace:i + 1]
    fail("方法体大括号未闭合")
    return ""


def validate_boss_pool_budget() -> None:
    require_files([BOSSPOOL_CS, SUMMONER_CS, DUNGEON_BUILDING_XML, TIERS_XML, FIRE_LORD_XML])
    boss_cs = _read(BOSSPOOL_CS)
    summoner_cs = _read(SUMMONER_CS)

    # ---- XML 白名单与实装核对 ----
    buildings = def_map(parse_xml(DUNGEON_BUILDING_XML))
    summoner_def = buildings.get("MMT_BossSummoner")
    if summoner_def is None:
        fail("缺少 MMT_BossSummoner 建筑定义")
    whitelist = None
    for li in summoner_def.findall("comps/li"):
        if li.attrib.get("Class", "") == "MyModeTest.CompProperties_BossSummoner":
            whitelist = [x.text for x in li.findall("bossPawnKindDefNames/li") if x.text]
    if not whitelist:
        fail("MMT_BossSummoner 白名单为空")
    if "MMT_BossAncientGuardian" in whitelist:
        fail("召唤器 XML 白名单仍含未实装的 MMT_BossAncientGuardian")
    if "MMT_BossFireElementalLord" not in whitelist:
        fail("召唤器 XML 白名单缺少 MMT_BossFireElementalLord")
    if len(whitelist) != len(set(whitelist)):
        fail("召唤器 XML 白名单存在重复 defName")
    fire_kinds = def_map(parse_xml(FIRE_LORD_XML))
    if fire_kinds.get("MMT_BossFireElementalLord") is None:
        fail("MMT_BossFireElementalLord 缺少 PawnKindDef 定义")

    # ---- BossSummoner.cs 默认白名单与菜单口径 ----
    if '"MMT_BossAncientGuardian"' in summoner_cs:
        fail("BossSummoner.cs 仍引用 MMT_BossAncientGuardian")
    if not re.search(r'bossPawnKindDefNames\s*=\s*new\s+List<string>\s*\{\s*"MMT_BossFireElementalLord"\s*\}', summoner_cs):
        fail("BossSummoner.cs 默认白名单应改为 MMT_BossFireElementalLord")
    if not re.search(r"BossPool\.Candidates\([^;]*whitelistUnconditional:\s*true", summoner_cs):
        fail("BossSummoner.cs 调用 Candidates 未显式传 whitelistUnconditional: true")

    # ---- 池扩展与黑名单 ----
    if "class DefModExtension_MMTBossPoolExtension : DefModExtension" not in boss_cs:
        fail("缺少 DefModExtension_MMTBossPoolExtension 扩展定义")
    for name in ("Revenant", "Metalhorror", "Nociosphere", "FleshmassNucleus"):
        if not re.search(r'HashSet<string>[\s\S]*?"' + name + r'"', boss_cs):
            fail(f"异常黑名单 HashSet<string> 缺少 {name}")

    # ---- AutoScan 高 CP 宽放 + 黑名单过滤 ----
    auto_body = _method_body(
        boss_cs,
        r"public\s+static\s+List<PawnKindDef>\s+AutoScan\s*\(\s*float\s+minCombatPower\s*\)")
    for token in ("kind.isFighter", "AutoScanMinCombatPower", "IsHostileCapable", "IsExcludedFromAutoScan"):
        if token not in auto_body:
            fail(f"AutoScan 缺少过滤调用: {token}")
    if "isBossIdentity" in auto_body or "kind.isBoss" in auto_body:
        fail("AutoScan 不应再硬性要求 isBoss 身份门槛（兼容第三方不写 isBoss 的 Boss）")
    if "new List<PawnKindDef>(scanCache)" not in auto_body:
        fail("AutoScan 返回缓存本体可能被调用方破坏（应返回副本）")

    excl_body = _method_body(boss_cs, r"public\s+static\s+bool\s+IsExcludedFromAutoScan\s*\(\s*PawnKindDef\s+kind\s*\)")
    for token in ("IsExcludedBossKind", "Dryad", "ExcludedAutoSupportAndSummonDefNames", "neverIncludeInQuests",
                  '"MO_Summon_"', '"Summons_"', "weaponMoney.max", "apparelMoney.max",
                  "MaxAutoBossWeaponMoney", "MaxAutoBossApparelMoney", "IsMmtBossKind"):
        if token not in excl_body:
            fail(f"IsExcludedFromAutoScan 缺少排除项: {token}")
    for kind_name in ("MMT_EliteMedic", "MMT_EliteShieldbearer", "MMT_EliteKamikaze", "MMT_EliteWarcaller",
                      "MMT_EliteBreacher", "MMT_FireElementalLesser"):
        if f'"{kind_name}"' not in boss_cs:
            fail(f"自动扫池排除名单缺少非 Boss 单位 {kind_name}")

    # ---- MinCombatPowerForTier 平缓曲线 ----
    min_body = _method_body(boss_cs, r"public\s+static\s+float\s+MinCombatPowerForTier\s*\(\s*int\s+tierIndex\s*\)")
    if "TierMinBossCombatPower" not in min_body:
        fail("MinCombatPowerForTier 未使用平缓档位数组 TierMinBossCombatPower")
    m_arr = re.search(r"TierMinBossCombatPower\s*=\s*\{(.*?)\};", boss_cs, re.S)
    if m_arr is None:
        fail("未找到 TierMinBossCombatPower 数组定义")
    arr_vals = [float(x) for x in re.findall(r"([\d.]+)f", m_arr.group(1))]
    expected_cp = [40.0, 40.0, 40.0, 60.0, 90.0, 130.0, 180.0, 260.0, 360.0]
    if arr_vals != expected_cp:
        fail(f"TierMinBossCombatPower 数值异常：{arr_vals}，期望 {expected_cp}")
    tiers = def_map(parse_xml(TIERS_XML))
    if len(tiers) < 9:
        fail("位阶表 XML 少于 9 档")

    # ---- Candidates 签名与过滤 ----
    cand_body = _method_body(
        boss_cs,
        r"public\s+static\s+List<PawnKindDef>\s+Candidates\s*\(\s*IEnumerable<string>\s+whitelist\s*,\s*"
        r"float\s+minCombatPower\s*,\s*bool\s+whitelistUnconditional\s*=\s*false\s*\)")
    for token in ("whitelistUnconditional", "kind.isFighter", "IsHostileCapable",
                  "IsExcludedBossKind", "minCombatPower", "kinds[kind.defName]"):
        if token not in cand_body:
            fail(f"Candidates 缺少过滤/去重逻辑: {token}")
    if "neverIncludeInQuests" in cand_body or "IsExcludedFromAutoScan" in cand_body:
        fail("非无条件白名单应豁免自动扫池的 neverQ/召唤前缀/高装备排除，只卡硬黑名单与 minCP")

    # ---- EffectiveBossCost ----
    cost_body = _method_body(boss_cs, r"public\s+static\s+float\s+EffectiveBossCost\s*\(\s*PawnKindDef\s+kind\s*\)")
    for token in ("corePart", "hitPoints", "baseHealthScale", "0.5f", "kind.combatPower",
                  "Mathf.Max", "IsNaN", "IsInfinity"):
        if token not in cost_body:
            fail(f"EffectiveBossCost 缺少实现要素: {token}")

    # ---- PickBosses 跨代理契约签名与预算口径 ----
    pick_body = _method_body(
        boss_cs,
        r"public\s+static\s+List<PawnKindDef>\s+PickBosses\s*\(\s*float\s+budget\s*,\s*IntRange\s+countRange\s*,\s*"
        r"IEnumerable<string>\s+whitelist\s*,\s*float\s+minCombatPower\s*=\s*-1f\s*,\s*"
        r"float\s+maxCombatPower\s*=\s*float\.PositiveInfinity\s*,\s*"
        r"IEnumerable<PawnKindDef>\s+excludeKinds\s*=\s*null\s*,\s*bool\s+excludeHumanlike\s*=\s*false\s*\)")
    for token in ("EffectiveBossCost", "maxCombatPower", "excludeKinds", "excludeHumanlike",
                  "IsExcludedBossKind", "whitelistUnconditional: false", "pool.Remove(pick)",
                  "Mathf.Pow", "target"):
        if token not in pick_body:
            fail(f"PickBosses 缺少预算/过滤实现: {token}")
    if not re.search(r"spent\s*\+=\s*EffectiveBossCost\(", pick_body):
        fail("PickBosses 的 spent 未按 EffectiveBossCost 累计")
    if re.search(r"spent\s*\+=\s*[^;]*\.combatPower", pick_body):
        fail("PickBosses 的 spent 仍在按名义 combatPower 累计")
    if not re.search(r"IsNaN\(budget\)", pick_body) or not re.search(r"IsInfinity\(budget\)", pick_body):
        fail("PickBosses 缺少非有限 budget 保护")
    if "FallbackBudgetTolerance" in boss_cs or re.search(r"budget\s*\*\s*1\.5f", pick_body):
        fail("PickBosses 首轮应保底 1 只最便宜 Boss，不再受 1.5 倍预算门槛卡成 0 只")
    if "if (cheapest != null)" not in pick_body:
        fail("PickBosses 缺少首轮 cheapest 无条件保底分支")

    print("boss_pool_budget: OK")


SUITES = {"boss_pool_budget": validate_boss_pool_budget}
