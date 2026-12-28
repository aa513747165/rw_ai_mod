#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""副本威胁预算、守卫/Boss/炮塔预算账、防重刷与威胁展示静态校验（由 tools/validate_new.py 自动发现）。"""
from __future__ import annotations

import os
import re
import subprocess
import sys

from validate_mod import ROOT, fail, parse_xml, require_files

DUNGEON_XML = "1.7/Defs/WorldObjectDefs/MMT_WorldObjects_RpgDungeons.xml"
RELIC_XML = "1.7/Defs/WorldObjectDefs/MMT_WorldObjects_RelicHunt.xml"
DUNGEON_CS = "Source/MyModeTest/Quests/Dungeon.cs"
LIFETIME_CS = "Source/MyModeTest/Quests/DungeonMapLifetimePatch.cs"
EXPLORATION_CS = "Source/MyModeTest/Quests/Exploration.cs"
TIERS_XML = "1.7/Defs/Misc/MMT_ProgressionTiers.xml"
PROFILE_CS = "Source/MyModeTest/Progression/ProgressionProfile.cs"
ARCHITE_RUNNER_CS = "Source/MyModeTest/Collectibles/ArchiteEffectRunner.cs"
GENERATOR_PY = "tools/build_mmt_collectibles.py"

DUNGEON_WORKER_PARTS = (
    "MMT_SitePart_TrainingGround",
    "MMT_SitePart_ClassShrine",
    "MMT_SitePart_BossLair",
    "MMT_SitePart_UrbanRuins",
    "MMT_SitePart_RelicSanctum",
)


def _read(rel: str) -> str:
    with open(os.path.join(str(ROOT), rel), encoding="utf-8") as f:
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


def _boss_whitelist(site_part) -> list[str]:
    names: list[str] = []
    for ext in site_part.findall("modExtensions/li"):
        if ext.attrib.get("Class") == "MyModeTest.DungeonLayoutExtension":
            names.extend(li.text for li in ext.findall("bossPawnKindDefNames/li") if li.text)
    return names


def validate_dungeon_budget() -> None:
    require_files([DUNGEON_XML, RELIC_XML, DUNGEON_CS, LIFETIME_CS, EXPLORATION_CS,
                   ARCHITE_RUNNER_CS, GENERATOR_PY])

    # ---- 1. 关闭原版自动检测定时袭击 + 圣所生成器同步与幂等 ----
    dungeon_root = parse_xml(DUNGEON_XML)
    parts = {n.findtext("defName"): n for n in dungeon_root.findall("SitePartDef")}
    for name in DUNGEON_WORKER_PARTS:
        if name == "MMT_SitePart_RelicSanctum":
            continue
        node = parts.get(name)
        if node is None:
            fail(f"副本 XML 缺少 SitePartDef {name}")
        if node.findtext("disallowsAutomaticDetectionTimerStart") != "true":
            fail(f"{name} 未设置 disallowsAutomaticDetectionTimerStart=true")
        if "MMT_BossAncientGuardian" in _boss_whitelist(node):
            fail(f"{name} Boss 白名单仍含未实装的 MMT_BossAncientGuardian")

    # 文件内全部 MMT SitePartDef 均关闭自动检测定时器
    for node in dungeon_root.findall("SitePartDef"):
        name = node.findtext("defName") or ""
        if name.startswith("MMT_SitePart_") and node.findtext("disallowsAutomaticDetectionTimerStart") != "true":
            fail(f"{name} 缺少 disallowsAutomaticDetectionTimerStart=true")

    relic_root = parse_xml(RELIC_XML)
    sanctum = next((n for n in relic_root.findall("SitePartDef")
                    if n.findtext("defName") == "MMT_SitePart_RelicSanctum"), None)
    if sanctum is None:
        fail("圣所 XML 缺少 MMT_SitePart_RelicSanctum")
    else:
        if sanctum.findtext("disallowsAutomaticDetectionTimerStart") != "true":
            fail("圣所生成 XML 未同步 disallowsAutomaticDetectionTimerStart=true")
        whitelist = _boss_whitelist(sanctum)
        if "MMT_BossAncientGuardian" in whitelist or "MMT_BossFireElementalLord" not in whitelist:
            fail(f"圣所 Boss 白名单应为已实装的 MMT_BossFireElementalLord，实际 {whitelist}")

    gen_src = _read(GENERATOR_PY)
    if 'sub(s, "disallowsAutomaticDetectionTimerStart", "true")' not in gen_src:
        fail("build_mmt_collectibles.py 的 build_sitepart_xml 未写入 disallowsAutomaticDetectionTimerStart")
    relic_block = gen_src[gen_src.find("def build_sitepart_xml()"):gen_src.find("def build_category_xml()") if "def build_category_xml()" in gen_src else len(gen_src)]
    if "MMT_BossAncientGuardian" in relic_block or "MMT_BossFireElementalLord" not in relic_block:
        fail("build_mmt_collectibles.py 圣所白名单未改为 MMT_BossFireElementalLord")

    env = dict(os.environ)
    env["PYTHONIOENCODING"] = "utf-8"
    proc = subprocess.run([sys.executable, GENERATOR_PY, "--check"], cwd=str(ROOT), env=env,
                          capture_output=True, text=True, encoding="utf-8", timeout=120)
    if proc.returncode != 0:
        fail("build_mmt_collectibles.py --check 未通过（生成 XML 与生成器不同步）：\n"
             + (proc.stdout + proc.stderr)[-1500:])

    # ---- 2. Dungeon.cs 预算拆分、守卫/炮塔/Boss/防重刷 ----
    dg = _read(DUNGEON_CS)
    for needle in (
        "public const float MaxSiteThreatPoints = 20000f;",
        "public const float MaxBossBudgetShareOfT = 0.6f;",
        "ComputeBudgetSplit(",
        "TryMarkGenerated(site)",
        "EnemyGearBudgetUtil.PushSuppress();",
        "EnemyGearBudgetUtil.PopSuppress();",
        "CanGenerateFrom(parms)",
        "PawnGroupKindWorker_Normal",
        "PawnGroupKindDefOf.Combat",
        "PawnGroupKindDefOf.Settlement",
        "mcp.threatPoints = guardBudget;",
        "BossPool.EffectiveBossCost(kind)",
        "excludeKinds:",
        "SpawnEmergencyGuards(",
        "claimedParts",
        "DungeonBlueprintStore.PickFor(def, tier, map.Size)",
    ):
        if needle not in dg:
            fail(f"Dungeon.cs 缺少预算/守卫/防重刷关键实现: {needle}")

    if "Mathf.Max(500f" in dg:
        fail("守卫预算仍存在 Mathf.Max(500f 固定下限膨胀")

    split_body = _method_body(
        dg, r"public\s+static\s+void\s+ComputeBudgetSplit\s*\([^)]*\)\s*")
    for token in ("SanitizeBudget(threatPoints)", "MaxSiteThreatPoints", "bossBudgetFactor",
                  "smoothBbf", "bossMinBudget", "MaxBossBudgetShareOfT", "fortBudget = 0f",
                  "GuardBudgetFraction", "FortBudgetFraction"):
        if token not in split_body:
            fail(f"ComputeBudgetSplit 缺少预算拆分要素: {token}")

    # 位阶 bossMinBudget 与 FallbackTiers 同步，且整体受 MaxBossBudgetShareOfT 上限约束不顶满 T
    from validate_mod import child_text, def_map
    tiers = def_map(parse_xml(TIERS_XML))
    expected_min_boss = [80.0, 110.0, 150.0, 220.0, 350.0, 550.0, 850.0, 1300.0, 1900.0]
    for rank, exp_mb in zip(("F", "E", "D", "C", "B", "A", "S", "SS", "SSS"), expected_min_boss):
        node = tiers.get(f"MMT_Tier_{rank}")
        if node is None:
            fail(f"位阶表缺少 MMT_Tier_{rank}")
        mb = float(child_text(node, "bossMinBudget") or 0)
        if abs(mb - exp_mb) > 1e-4:
            fail(f"{rank} bossMinBudget 期望 {exp_mb}，实际 {mb}")
    profile_cs = _read(PROFILE_CS)
    m_mb = re.search(r"bossMinBudgetRows\s*=\s*\{(.*?)\};", profile_cs)
    if m_mb is None:
        fail("ProgressionProfile.FallbackTiers 缺少 bossMinBudgetRows 兜底数组")
    mb_vals = [float(x) for x in re.findall(r"([\d.]+)f", m_mb.group(1))]
    if mb_vals != expected_min_boss or "bossMinBudget = bossMinBudgetRows[r.idx]" not in profile_cs:
        fail("FallbackTiers bossMinBudgetRows 与 XML bossMinBudget 不同步")

    boss_spawn_body = _method_body(
        dg, r"private\s+static\s+void\s+TrySpawnBoss\s*\([^)]*\)")
    if "bossBudgetLeftTotal * 1.5f" in boss_spawn_body:
        fail("TrySpawnBoss 首只仍卡 1.5 倍门槛，会挡住 PickBosses 首轮保底 Boss")
    if "altCost > remaining && spawnedKinds.Count > 0" not in boss_spawn_body:
        fail("TrySpawnBoss 重抽未区分‘已有 Boss 严格预算 / 巢穴无 Boss 允许首只保底’")

    pgm_body = _method_body(
        dg, r"public\s+override\s+void\s+PostMapGenerate\s*\(\s*Map\s+map\s*\)")
    for token in ("multiCount", "ComputeBudgetSplit", "guardBudget", "fortBudget", "bossBudget",
                  "TryMarkGenerated", "PushSuppress", "PopSuppress"):
        if token not in pgm_body:
            fail(f"PostMapGenerate 缺少统一预算/抑制接线: {token}")

    guard_body = _method_body(
        dg, r"private\s+static\s+List<Pawn>\s+GenerateGuards\s*\([^)]*\)")
    for token in ("budget * 1.15f", "ComputeMakerBudget", "CanMakerGenerate", "spent + OptionCost(o) <= budget",
                  "maxPerKind", "guard++ < 64", "count < 32", "FactionSupportsKind"):
        if token not in guard_body:
            fail(f"GenerateGuards 缺少预算约束/预检: {token}")

    pick_body = _method_body(
        dg, r"private\s+static\s+TurretCandidate\s+TryPickTurret\s*\([^)]*\)")
    for token in ("costMarketValue", "budgetLeftMV", "TurretTechAllowed", "turretDefs"):
        if token not in pick_body:
            fail(f"TryPickTurret 缺少市价预算/双分支科技过滤: {token}")
    mv_body = _method_body(dg, r"private\s+static\s+float\s+TurretMarketCost\s*\([^)]*\)")
    if "BaseMarketValue" not in mv_body or "Mathf.Max(10f" not in mv_body:
        fail("TurretMarketCost 未统一按 BaseMarketValue（最低 10）计价")

    for token in ("CompInteractable", "CompMannable", "CompInitiatable", "CompCanBeDormant",
                  "Building_TurretFoam", "BaseMarketValue", "FortMarketValuePerThreatPoint",
                  "IsAssignableFrom", "CanFactionOwnAutoTurret"):
        if token not in dg:
            fail(f"炮塔安全过滤/市价记账缺少: {token}")

    # ---- 3. 地图保留补丁与跨地图防重刷 GameComponent ----
    life = _read(LIFETIME_CS)
    for token in ("nameof(Site.ShouldRemoveMapNow)", "__result = false", "alsoRemoveWorldObject = false",
                  "SitePartWorker_MMT_Dungeon", "DungeonLayoutExtension", "class GameComponent_DungeonSpawnState",
                  "GameComponent_DungeonSpawnState(Game game)", "Scribe_Collections.Look(ref spawnedSiteIds",
                  "LookMode.Value", "TryMarkGenerated(Site site)"):
        if token not in life:
            fail(f"DungeonMapLifetimePatch.cs 缺少: {token}")

    # ---- 4. Exploration 威胁显示与星盘 homeMap ----
    ex = _read(EXPLORATION_CS)
    for token in ("siteThreatFactor", "totalThreatFactor", "MaxSiteThreatPoints=20000", "据点类型威胁系数 ×2.0"):
        if token not in ex:
            fail(f"Exploration.cs 威胁展示/注释未同步: {token}")
    if "III 档威胁系数 ×2.5" in ex or "0.7×段位威胁系数+0.3" in ex:
        fail("Exploration.cs 仍残留旧威胁公式/旧 DEV 巢穴描述")

    ar = _read(ARCHITE_RUNNER_CS)
    if "Map reference = Find.AnyPlayerHomeMap ?? user.Map;" not in ar:
        fail("ArchiteEffectRunner.cs 星盘建点 reference 未优先取主基地 homeMap")

    print("dungeon_budget: OK")


SUITES = {"dungeon_budget": validate_dungeon_budget}
