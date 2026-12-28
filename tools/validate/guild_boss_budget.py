#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""公会委托 Boss 预算、普通狩猎池净化、世界狩猎 Lord 与休眠敌人清剿判定静态验证。"""
from __future__ import annotations

from pathlib import Path

from validate_mod import ROOT, fail, require_files

GUILD_QUEST_CS = "Source/MyModeTest/Quests/GuildQuest.cs"
RELIC_HUNT_CS = "Source/MyModeTest/Collectibles/RelicHuntQuest.cs"


def _read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def _block(text: str, marker: str) -> str:
    start = text.find(marker)
    if start < 0:
        fail(f"找不到结构标记：{marker}")
    brace = text.find("{", start)
    if brace < 0:
        fail(f"结构缺少方法体：{marker}")
    depth = 0
    for idx in range(brace, len(text)):
        ch = text[idx]
        if ch == "{":
            depth += 1
        elif ch == "}":
            depth -= 1
            if depth == 0:
                return text[brace:idx + 1]
    fail(f"结构大括号未闭合：{marker}")
    return ""


def _check_dormant_hostility(text: str, label: str, expected_count: int) -> None:
    needle = "GenHostility.AnyHostileActiveThreatToPlayer("
    calls = text.count(needle)
    if calls != expected_count:
        fail(f"{label} 敌对感知调用数量应为 {expected_count}，实际 {calls}")
    pos = 0
    while True:
        idx = text.find(needle, pos)
        if idx < 0:
            break
        end = text.find(")", idx)
        call = text[idx:end + 1] if end >= 0 else text[idx:]
        if "countDormantPawnsAsHostile" not in call and f"{needle}map, true)" not in call:
            fail(f"{label} 敌对感知未计入休眠敌人：{call}")
        pos = idx + len(needle)


def validate_guild_boss_budget() -> None:
    require_files([GUILD_QUEST_CS, RELIC_HUNT_CS])
    gq = _read(GUILD_QUEST_CS)
    relic = _read(RELIC_HUNT_CS)

    build_pool = _block(gq, "private static void BuildPool()")
    for token in (
        "kind.RaceProps.neverIncludeInQuests",
        "kind.isBoss",
        "MMT_MOBoss_",
        "MMT_SummonBoss_",
        "MMT_FireElementalLesser",
        '"Summon"',
    ):
        if token not in build_pool:
            fail(f"BuildPool 缺少狩猎池净化条件：{token}")

    boss_targets = _block(gq, "public static List<PawnKindDef> PickBossHuntTargets(int rank)")
    for token in (
        "BossPool.MinCombatPowerForTier(rank)",
        "bandMax > 10000f",
        "maxCombatPower: bandMax",
        "excludeHumanlike: true",
        "minCombatPower: cpMin",
        "PickCreature(rank)",
    ):
        if token not in boss_targets:
            fail(f"PickBossHuntTargets 缺少新区间口径：{token}")
    for stale in ("tier.combatPowerRange.max *", "kind.RaceProps.Humanlike"):
        if stale in boss_targets:
            fail(f"PickBossHuntTargets 仍残留旧口径：{stale}")

    pick_targets = _block(gq, "private List<PawnKindDef> PickTargets()")
    for token in ("TargetCount(rank)", "retry < 10", "kinds.Contains(kind)", "kinds.Add(kind)"):
        if token not in pick_targets:
            fail(f"PickTargets 缺少多只目标去重逻辑：{token}")

    spawn_hostile = _block(gq, "public static Pawn SpawnHostile(")
    for token in ("EnemyGearBudgetUtil.PushSuppress()", "try", "finally", "EnemyGearBudgetUtil.PopSuppress()", "PawnGenerator.GeneratePawn", "ManhunterPermanent"):
        if token not in spawn_hostile:
            fail(f"SpawnHostile 缺少生成抑制或敌对化：{token}")
    if spawn_hostile.find("PushSuppress") > spawn_hostile.find("GeneratePawn") or spawn_hostile.find("PopSuppress") < spawn_hostile.find("GeneratePawn"):
        fail("SpawnHostile 的 Push/PopSuppress 未包住 PawnGenerator.GeneratePawn")

    if "bossBudgetFactor > 0f" in gq:
        fail("普通委托头领开关仍耦合 bossBudgetFactor")
    if gq.count("bool leaderEnabled = !bossHunt;") != 2:
        fail("本地与世界普通狩猎头领开关应均为 !bossHunt")

    world_worker = _block(gq, "public class SitePartWorker_MMT_GuildHunt : SitePartWorker")
    for token in ("LordMaker.MakeNewLord", "LordJob_AssaultColony", "HostileTo(Faction.OfPlayer)", "assaultLords", "lord.AddPawn(target)"):
        if token not in world_worker:
            fail(f"SitePartWorker_MMT_GuildHunt 缺少派系 Lord 挂载：{token}")

    _check_dormant_hostility(gq, "GuildQuest.cs", 1)
    _check_dormant_hostility(relic, "RelicHuntQuest.cs", 3)

    print("guild_boss_budget: OK")


SUITES = {"guild_boss_budget": validate_guild_boss_budget}
