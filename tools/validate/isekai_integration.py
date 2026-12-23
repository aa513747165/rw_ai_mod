#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Isekai 统一成长 / 星座特殊节点注入与点池统一 / 合并委托池 / 扫描副本接缝静态校验。"""
from __future__ import annotations

from validate_mod import fail, parse_xml, require_files, child_text


def _read(path: str) -> str:
    with open(path, encoding="utf-8") as f:
        return f.read()


def validate_isekai_integration() -> None:
    bridge = "Source/MyModeTest/Progression/IsekaiLevelBridge.cs"
    const_bridge = "Source/MyModeTest/Progression/IsekaiConstellationBridge.cs"
    const_patch = "1.7/Patches/MMT_Patch_IsekaiConstellation.xml"
    quest = "Source/MyModeTest/Quests/UnifiedQuestBridge.cs"
    progress = "Source/MyModeTest/Progression/PawnProgress.cs"
    stat_bridge = "Source/MyModeTest/Progression/IsekaiStatPointBridge.cs"
    guild = "Source/MyModeTest/Quests/GuildQuest.cs"
    maze = "Source/MyModeTest/Quests/Maze/MazeBridgePatches.cs"
    explorer = "Source/MyModeTest/Quests/Exploration.cs"
    patch_xml = "1.7/Patches/MMT_Patch_PawnProgress.xml"
    explorer_xml = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_Exploration.xml"

    require_files([bridge, const_bridge, const_patch, quest, progress, stat_bridge, guild, maze, explorer, patch_xml, explorer_xml])

    b = _read(bridge)
    for token in ("int.MaxValue",
                  "ic.currentLevel = Mathf.Max(1, mmt.level)", "IsekaiStatCapBridge.ClampSixStats", "PawnStatGenerator",
                  "WorldBossReward", "dungeon clear", "dungeon boss slain",
                  "Patch_Unified_BlockIsekaiNativeLevelUp", '"LevelUp"',
                  "Patch_Unified_IsekaiHuntAwardXp", "AwardXP", "PayIsekaiHuntMmtXp",
                  "EdlTierIndexFor", "SyncEdlRankToIsekai", "GetRankString", "AssignRankTrait"):
        if token not in b:
            fail(f"IsekaiLevelBridge.cs 缺少: {token}")
    if "ResetToNewborn(" in b or "ic.DevAddLevel(" in b:
        fail("IsekaiLevelBridge.cs 镜像同步须为 O(1) 直写，不得调用 ResetToNewborn/DevAddLevel 避免洗六维星座或循环开销")

    cb = _read(const_bridge)
    for token in ("Window_SkillTree", "PassiveTreeTracker", "SpecialNodes",
                  "talentPoints", "availablePoints", "TryUnlockChain", "constellationUnlocks",
                  "ReconcileRemovedSpecials", "RevokeMartialAwakening", "RevokeNodeAffinity",
                  "IsekaiStatPointBridge", "PushSuppress"):
        if token not in cb:
            fail(f"IsekaiConstellationBridge.cs 缺少: {token}")

    q = _read(quest)
    for token in ("GetTicksBetweenQuests", "GuildQuestSettings", "ApplySettings",
                  "DungeonQuestTracker", "TickSchedule", "TryExecute",
                  "DungeonContractFactory.TryPost", "MultiFloorReports.TryPost",
                  "baseChance = 0f"):
        if token not in q:
            fail(f"UnifiedQuestBridge.cs 缺少: {token}")

    p = _read(progress)
    for token in ("public const int MaxLevel = int.MaxValue;", "gainedPoints += 1;",
                  "IsekaiLevelBridge.SyncLevelToIsekai", "new IsekaiLeveling.UI.Window_SkillTree(pawn)",
                  "statBoundTalentBaseline", "IsekaiStatPointBridge.SyncFromTalentPool"):
        if token not in p:
            fail(f"PawnProgress.cs 缺少: {token}")

    g = _read(guild)
    for token in ("TryTriggerIsekaiHunt", "TryTriggerIsekaiDungeonQuest", "TryOfferMmtHunt",
                  "MMTSettings.UnifiedIsekaiHuntShare", "MMTSettings.UnifiedDungeonQuestShare"):
        if token not in g:
            fail(f"GuildQuest.cs 统一委托池缺少: {token}")

    m = _read(maze)
    for token in ("Patch_Maze_SyncCurrentLayer", "NotifyFloorEntered", "gc.currentLayer = floor"):
        if token not in m:
            fail(f"MazeBridgePatches.cs 缺少层数同步接缝: {token}")

    ex = _read(explorer)
    for token in ("IsekaiMultiFloor", "IsekaiContract", "TryGenerateIsekaiMultiFloor",
                  "TryGenerateIsekaiContract", "MultiFloorQuest.Post"):
        if token not in ex:
            fail(f"Exploration.cs 缺少 Isekai 副本扫描: {token}")

    root = parse_xml(explorer_xml)
    sources = {}
    for comp in root.iter("li"):
        if comp.attrib.get("Class") == "MyModeTest.CompProperties_DeepSpaceScanner":
            for li in comp.findall("sitePool/li"):
                src = (li.findtext("source") or "MMT").strip()
                if src != "MMT":
                    sources[src] = float(child_text(li, "weight"))
    for need in ("IsekaiMultiFloor", "IsekaiContract"):
        if sources.get(need, 0) <= 0:
            fail(f"扫描仪 sitePool 缺少 Isekai 副本条目 {need}")

    px = _read(patch_xml)
    if "CompProperties_PawnProgress" not in px or "ITab_Pawn_Progress" in px:
        fail("MMT_Patch_PawnProgress.xml 应挂历练 comp 且不再挂旧独立 ITab")

    sb = _read(stat_bridge)
    for token in ("SyncFromTalentPool", "statBoundTalentBaseline", "PushSuppress", "PopSuppress",
                  "Patch_StatBind_BlockNativeDevLevelStats", "DevAddLevel", "autoDistributeStats = false",
                  "Patch_StatBind_RespecOrbConvert", "CompUseEffect_Respec"):
        if token not in sb:
            fail(f"IsekaiStatPointBridge.cs 缺少属性点绑定要素: {token}")

    mpb = _read("Source/MyModeTest/Patches/ManaPointsBridge.cs")
    mab = _read("Source/MyModeTest/Patches/MartialPointsBridge.cs")
    if "IsekaiStatPointBridge" not in mpb or "IsekaiStatPointBridge" not in mab:
        fail("MO/IOK 历练池边界未接入 IsekaiStatPointBridge")
    for token in ("RespecSuppressPrefix", "RespecSuppressPostfix", "PushSuppress"):
        if token not in mab:
            fail(f"MartialPointsBridge.cs 缺少 IOK Respec 退款防重发: {token}")

    core_cs = "Source/MyModeTest/Progression/ManaCoreAbsorbPatch.cs"
    core_xml = "1.7/Patches/MMT_Patch_ManaCoreXp.xml"
    require_files([core_cs, core_xml])
    ccs = _read(core_cs)
    for token in ("CompUseEffect_ManaCore", "Transpiler", "GrantAbsorbXp",
                  "mmt.AddXp(xp, showMote: true)", "StaticConstructorOnStartup",
                  "Isekai_SmallManaCore", "Isekai_ManaCore", "Isekai_BigManaCore", "Isekai_HugeManaCore"):
        if token not in ccs:
            fail(f"ManaCoreAbsorbPatch.cs 缺少: {token}")

    root = parse_xml(core_xml)
    values = {}
    recipe_counts = {}
    for op in root.findall("Operation"):
        xpath = op.findtext("xpath") or ""
        if 'defName="' not in xpath:
            continue
        name = xpath.split('defName="', 1)[1].split('"', 1)[0]
        xp = op.find("value/xpAmount")
        if xp is not None:
            values[name] = int(xp.text)
        cnt = op.find("value/count")
        if cnt is None:
            cnt = op.find("value/Isekai_SmallManaCore")
        if cnt is not None:
            recipe_counts[name] = int(cnt.text)
    expected = {"Isekai_SmallManaCore": 200, "Isekai_ManaCore": 600,
                "Isekai_BigManaCore": 1800, "Isekai_HugeManaCore": 5400}
    if values != expected:
        fail(f"MMT_Patch_ManaCoreXp.xml xpAmount 不符合预期 {expected}，实际 {values}")
    expected_recipes = {"Isekai_FuseBigManaCore": 9, "Isekai_SplitBigManaCore": 9,
                        "Isekai_FuseHugeManaCore": 27, "Isekai_SplitHugeManaCore": 27}
    if recipe_counts != expected_recipes:
        fail(f"MMT_Patch_ManaCoreXp.xml 转换配方小魔核数量不符合预期 {expected_recipes}，实际 {recipe_counts}")

    print("isekai_integration: OK")


SUITES = {"isekai_integration": validate_isekai_integration}
