#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""天赋树系统静态验证（ROM 职业体系移除后：仅通用历练树）。

校验点：
- 生成物齐全：通用树 XML、节点被动 Hediff XML、Isekai 授权贴图；
- 图结构：唯一 Start(cost 0)、连线引用有效、全图从 Start 连通、cost 规则；
- 19 个旧 perk 全部节点化；
- 引用闭环：节点 hediff/icon 全部存在；被动 stat 对照游戏 StatDef 白名单；
- C# 接线：TalentTreeDef/TalentTreeWindow/GuildQuest/PawnProgress 关键符号。
"""
from __future__ import annotations

import os
import re
import xml.etree.ElementTree as ET

from validate_mod import ROOT, fail, require_files

GAME_STATS = r"D:/RimWorld v1.7.4979/Data/Core/Defs/Stats"
GAME_ROYALTY = r"D:/RimWorld v1.7.4979/Data/Royalty/Defs"
GENERAL_XML = os.path.join(ROOT, "1.7/Defs/TalentDefs/MMT_Talents_General.xml")
HEDIFFS_XML = os.path.join(ROOT, "1.7/Defs/HediffDefs/MMT_Hediffs_Talents.xml")
PERKS_XML = os.path.join(ROOT, "1.7/Defs/HediffDefs/MMT_Hediffs_PawnProgress.xml")
SITE_XML = os.path.join(ROOT, "1.7/Defs/WorldObjectDefs/MMT_WorldObjects_GuildQuest.xml")
TEX_DIR = os.path.join(ROOT, "1.7/Textures")
PROGRESS_CS = os.path.join(ROOT, "Source/MyModeTest/Progression/PawnProgress.cs")
TREE_CS = os.path.join(ROOT, "Source/MyModeTest/Progression/TalentTreeDef.cs")
WINDOW_CS = os.path.join(ROOT, "Source/MyModeTest/Progression/TalentTreeWindow.cs")
QUEST_CS = os.path.join(ROOT, "Source/MyModeTest/Quests/GuildQuest.cs")

TREE_TAG = "MyModeTest.MMT_TalentTreeDef"

# 与生成器 STAT_WHITELIST 同步
STAT_WHITELIST = {
    "MeleeHitChance", "MeleeDodgeChance", "ShootingAccuracyPawn", "AimingDelayFactor",
    "MoveSpeed", "ArmorRating_Sharp", "ArmorRating_Blunt", "ArmorRating_Heat",
    "PainShockThreshold", "MentalBreakThreshold", "ToxicResistance",
    "PsychicSensitivity", "PsychicEntropyMax", "PsychicEntropyRecoveryRate", "MeditationFocusGain",
    "WorkSpeedGlobal", "GeneralLaborSpeed", "PlantWorkSpeed", "ResearchSpeed", "GlobalLearningFactor",
    "ImmunityGainSpeed", "InjuryHealingFactor", "MedicalTendQuality",
    "SocialImpact", "NegotiationAbility", "TradePriceImprovement",
    "TameAnimalChance", "TrainAnimalChance", "ArrestSuccessChance",
}

PERK_DEFS = [
    "MMT_Perk_Veteran", "MMT_Perk_Brawler", "MMT_Perk_Tough", "MMT_Perk_Fleet",
    "MMT_Perk_FastHeal", "MMT_Perk_BattleSense", "MMT_Perk_Deft", "MMT_Perk_Miner",
    "MMT_Perk_Farmer", "MMT_Perk_Builder", "MMT_Perk_Scholar", "MMT_Perk_Chef",
    "MMT_Perk_IronBody", "MMT_Perk_EfficientGut", "MMT_Perk_DeepSleep", "MMT_Perk_MindWall",
    "MMT_Perk_GritMind", "MMT_Perk_PackMule", "MMT_Perk_Masterwork",
]


def _read(path: str) -> str:
    with open(path, encoding="utf-8") as f:
        return f.read()


def _game_stats() -> set[str]:
    stats: set[str] = set()
    for d in (GAME_STATS, os.path.join(GAME_ROYALTY, "Stats")):
        if not os.path.isdir(d):
            continue
        for fn in os.listdir(d):
            if fn.endswith(".xml"):
                for m in re.findall(r"<defName>([^<]+)</defName>", _read(os.path.join(d, fn))):
                    stats.add(m)
    return stats


def _parse_tree(path: str):
    """返回 [(defName, kind, nodes, connections)]；nodes 为 dict。"""
    root = ET.parse(path).getroot()
    trees = []
    for el in root.findall(TREE_TAG):
        nodes = {}
        for li in el.find("nodes") or []:
            nid = li.findtext("nodeId")
            nodes[nid] = {
                "nodeType": li.findtext("nodeType") or "Minor",
                "cost": int(li.findtext("cost") or 1),
                "hediff": li.findtext("hediff"),
                "icon": li.findtext("icon"),
            }
        conns = [c.text for c in el.find("connections") or []]
        trees.append({
            "defName": el.findtext("defName"),
            "treeKind": el.findtext("treeKind"),
            "nodes": nodes,
            "connections": conns,
        })
    return trees


def _check_tree_graph(tree):
    name = tree["defName"]
    nodes = tree["nodes"]
    starts = [n for n, nd in nodes.items() if nd["nodeType"] == "Start"]
    if len(starts) != 1:
        fail(f"{name}: Start 节点数 {len(starts)} != 1")
    for nid in starts:
        if nodes[nid]["cost"] != 0:
            fail(f"{name}: Start 节点 {nid} cost 应为 0")
    adj = {n: set() for n in nodes}
    for conn in tree["connections"]:
        a, _, b = (conn or "").partition("~")
        if a not in nodes or b not in nodes:
            fail(f"{name}: 连线引用未知节点 {conn}")
            continue
        adj[a].add(b)
        adj[b].add(a)
    # 连通性（从 Start BFS）
    if starts:
        seen = set()
        stack = list(starts)
        while stack:
            cur = stack.pop()
            if cur in seen:
                continue
            seen.add(cur)
            stack.extend(adj[cur])
        orphan = set(nodes) - seen
        if orphan:
            fail(f"{name}: {len(orphan)} 个节点与 Start 不连通（如 {sorted(orphan)[:3]}）")
    for nid, nd in nodes.items():
        if nd["cost"] < 0:
            fail(f"{name}.{nid}: cost 为负")
        if nd["nodeType"] == "Keystone" and nd["cost"] < 2:
            fail(f"{name}.{nid}: Keystone cost 应 >= 2")


def validate_talent_tree():
    require_files([os.path.relpath(p, ROOT) for p in
                   [GENERAL_XML, HEDIFFS_XML, SITE_XML, TREE_CS, WINDOW_CS, QUEST_CS, PROGRESS_CS]])
    # 贴图
    for name in ("NodeMinor", "NodeNotable", "NodeKeystone", "NodeStart",
                 "NodeMinorActive", "NodeNotableActive", "NodeKeystoneActive", "NodeStartActive"):
        if not os.path.isfile(os.path.join(TEX_DIR, "UI/TalentTree", name + ".png")):
            fail(f"天赋树节点形状贴图缺失: UI/TalentTree/{name}.png")
    icons_dir = os.path.join(TEX_DIR, "UI/TalentTree/Icons")
    if not os.path.isdir(icons_dir) or len([f for f in os.listdir(icons_dir) if f.endswith(".png")]) < 20:
        fail("天赋树通用图标目录缺失或数量不足（UI/TalentTree/Icons）")
    for name in ("Isekai_Expedition", "Isekai_Hunt", "Isekai_Raid"):
        if not os.path.isfile(os.path.join(TEX_DIR, "UI/TalentTree/World", name + ".png")):
            fail(f"公会站点世界图标缺失: UI/TalentTree/World/{name}.png")

    general = _parse_tree(GENERAL_XML)
    if len(general) != 1 or general[0]["treeKind"] != "General":
        fail("通用树文件应含且仅含一棵 General 树")
        return
    gtree = general[0]
    _check_tree_graph(gtree)

    # 19 perk 节点化
    perk_nodes = {nd["hediff"] for nd in gtree["nodes"].values() if nd["hediff"]}
    for perk in PERK_DEFS:
        if perk not in perk_nodes:
            fail(f"旧 perk {perk} 未在通用树节点化")

    # 节点 hediff 引用闭环
    gen_hediffs = set(re.findall(r"<defName>(MMT_Talent_[^<]+)</defName>", _read(HEDIFFS_XML)))
    perk_hediffs = set(re.findall(r"<defName>(MMT_Perk_[^<]+)</defName>", _read(PERKS_XML)))
    for nid, nd in gtree["nodes"].items():
        h = nd["hediff"]
        if h and h not in gen_hediffs and h not in perk_hediffs:
            fail(f"通用树.{nid}: hediff {h} 未定义")
        icon = nd["icon"]
        if icon and not os.path.isfile(os.path.join(TEX_DIR, icon + ".png")):
            fail(f"通用树.{nid}: 图标缺失 {icon}.png")

    # 被动 stat 白名单 + 游戏 StatDef
    game_stats = _game_stats()
    hediffs_text = _read(HEDIFFS_XML)
    for stat in STAT_WHITELIST:
        if stat not in game_stats:
            fail(f"白名单 stat {stat} 在游戏 StatDef 中不存在（拼写？）")
    for m in re.finditer(r"<(statOffsets|statFactors)>((?:\s*<[A-Za-z]+>[^<]*</[A-Za-z]+>)+)\s*</\1>", hediffs_text):
        for stat in re.findall(r"<([A-Za-z]+)>", m.group(2)):
            if stat not in game_stats:
                fail(f"天赋被动 Hediff 引用未知 stat: {stat}")

    # C# 接线
    tree_cs = _read(TREE_CS)
    for token in ("class MMT_TalentTreeDef", "class TalentNodeRecord", "CanUnlock", "FindUnlockChain",
                  "TryUnlockWithChain", "public static void Migrate"):
        if token not in tree_cs:
            fail(f"TalentTreeDef.cs 缺少: {token}")
    # ROM 职业残留扫描（本套件范围内）
    for token in ("ClassUnlock", "PawnClassUtil", "classBaseName", "requireTier"):
        if token in tree_cs:
            fail(f"TalentTreeDef.cs 存在 ROM 职业残留: {token}")
    window_cs = _read(WINDOW_CS)
    for token in ("class Window_TalentTree", "ClipSegment", "HandlePanZoom"):
        if token not in window_cs:
            fail(f"TalentTreeWindow.cs 缺少: {token}")
    quest_cs = _read(QUEST_CS)
    for token in ("class QuestPart_MMTHunt", "class GameComponent_GuildQuests",
                  "class SitePartWorker_MMT_GuildHunt", "CheckCompletion"):
        if token not in quest_cs:
            fail(f"GuildQuest.cs 缺少: {token}")
    progress_cs = _read(PROGRESS_CS)
    if "public const int MaxLevel = 200;" not in progress_cs:
        fail("CompPawnProgress.MaxLevel 应为 200（难度设计 §6.4 方案 B）")
    for field in ("talentPoints", "unlockedTalents", "perkMigrated"):
        if field not in progress_cs:
            fail(f"CompPawnProgress 缺少字段 {field}")

    print(f"talent_tree: OK（通用树 {len(gtree['nodes'])} 节点，{len(gen_hediffs)} 被动 Hediff）")


SUITES = {"talent_tree": validate_talent_tree}
