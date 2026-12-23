#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""三级调谐/突破凭证与碎片（初级/高级/传奇）静态验证（2026-12-23 二次修订，validate_new.py 自动发现）。

校验点：
- 三个成品凭证（MMT_ClassToken 初级凭证 / MMT_ClassTokenAdvanced 高级凭证 / MMT_ClassTokenLegendary 传奇凭证）
  与三个独立碎片（MMT_ClassTokenFragment 初级凭证碎片 / 高级 / 传奇碎片）ThingDef、comp、贴图齐全；
- 三个碎片各自 3 合 1 配方产出对应成品，且全部登记在装备强化台 MMT_WeaponEnhanceBench；
- 委托概率掷点：碎片 50%（1~2 个）/ 成品 40%（1 张）；门槛：初级碎片 F（全阶段）/ 成品 B（rank 4），
  高级碎片 B（rank 4）/ 成品 S（rank 6），传奇碎片 S（rank 6）/ 成品 SSS（rank 8）；
- Boss 掉落随机化：WorldBoss 与 RpgQuestChain 奖励使用 Rand.Range，Boss 巢穴库房固定 1~1/2~2 已改区间。
"""
from __future__ import annotations

import os

from validate_mod import ROOT, child_text, def_map, fail, parse_xml, require_files

TOKEN_XML = "1.7/Defs/ThingDefs_Items/MMT_Items_ClassToken.xml"
FRAG_XML = "1.7/Defs/ThingDefs_Items/MMT_Items_DungeonLoot.xml"
RECIPE_XML = "1.7/Defs/RecipeDefs/MMT_Recipes_Dungeon.xml"
BENCH_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_WeaponEnhance.xml"
DUNGEON_XML = "1.7/Defs/WorldObjectDefs/MMT_WorldObjects_RpgDungeons.xml"
TIERS_XML = "1.7/Defs/Misc/MMT_ProgressionTiers.xml"
TIERS_HELPER_CS = "Source/MyModeTest/Progression/ManaTokenTiers.cs"
SLOT_TUNE_CS = "Source/MyModeTest/Progression/ManaSlotTune.cs"
BREAKTHROUGH_CS = "Source/MyModeTest/Progression/ManaBreakthrough.cs"
RITUAL_CS = "Source/MyModeTest/Progression/ManaRitualCircle.cs"
GUILD_QUEST_CS = "Source/MyModeTest/Quests/GuildQuest.cs"
BOARD_CS = "Source/MyModeTest/Quests/GuildBoardQuestBridge.cs"
WORLD_BOSS_CS = "Source/MyModeTest/Quests/WorldBoss.cs"
CHAIN_CS = "Source/MyModeTest/Quests/RpgQuestChain.cs"

TOKENS = {
    "MMT_ClassToken": ("初级凭证", "Things/Item/MMT/MMT_ClassToken"),
    "MMT_ClassTokenAdvanced": ("高级凭证", "Things/Item/MMT/MMT_ClassTokenAdvanced"),
    "MMT_ClassTokenLegendary": ("传奇凭证", "Things/Item/MMT/MMT_ClassTokenLegendary"),
}
FRAGMENTS = {
    "MMT_ClassTokenFragment": ("初级凭证碎片", "Things/Item/MMT/MMT_ClassTokenFragment"),
    "MMT_ClassTokenAdvancedFragment": ("高级凭证碎片", "Things/Item/MMT/MMT_ClassTokenAdvancedFragment"),
    "MMT_ClassTokenLegendaryFragment": ("传奇凭证碎片", "Things/Item/MMT/MMT_ClassTokenLegendaryFragment"),
}
RECIPES = {
    "MMT_CraftClassToken": ("MMT_ClassTokenFragment", "MMT_ClassToken"),
    "MMT_CraftClassTokenAdvanced": ("MMT_ClassTokenAdvancedFragment", "MMT_ClassTokenAdvanced"),
    "MMT_CraftClassTokenLegendary": ("MMT_ClassTokenLegendaryFragment", "MMT_ClassTokenLegendary"),
}


def _read(rel: str) -> str:
    with open(os.path.join(ROOT, rel), encoding="utf-8") as f:
        return f.read()


def _comp_classes(thing) -> set:
    comps = thing.find("comps")
    return {li.attrib.get("Class") for li in comps.findall("li")} if comps is not None else set()


def _check_item(thing, name: str, label: str, tex: str, need_comps: bool) -> None:
    if thing is None:
        fail(f"缺少 ThingDef {name}")
        return
    if child_text(thing, "label") != label:
        fail(f"{name} label 应为「{label}」，实际 {child_text(thing, 'label')}")
    if child_text(thing, "graphicData/texPath") != tex:
        fail(f"{name} texPath 不符")
    if not os.path.exists(os.path.join(ROOT, "1.7/Textures", tex + ".png")):
        fail(f"{name} 缺少贴图 {tex}.png")
    if need_comps:
        classes = _comp_classes(thing)
        if "MyModeTest.CompProperties_ManaSlotTune" not in classes or "MyModeTest.CompProperties_ManaBreakthrough" not in classes:
            fail(f"{name} 必须同时挂调谐与突破 comp")


def validate_token_tiers() -> None:
    require_files([TOKEN_XML, FRAG_XML, RECIPE_XML, BENCH_XML, DUNGEON_XML, TIERS_XML,
                   TIERS_HELPER_CS, SLOT_TUNE_CS, BREAKTHROUGH_CS, RITUAL_CS, GUILD_QUEST_CS, BOARD_CS, WORLD_BOSS_CS, CHAIN_CS])

    tokens = def_map(parse_xml(TOKEN_XML))
    for name, (label, tex) in TOKENS.items():
        _check_item(tokens.get(name), name, label, tex, True)
        if "魔法阵" not in (child_text(tokens[name], "description") or ""):
            fail(f"{name} 描述应说明需在魔法阵举行仪式")

    frags = def_map(parse_xml(FRAG_XML))
    for name, (label, tex) in FRAGMENTS.items():
        _check_item(frags.get(name), name, label, tex, False)

    recipes = def_map(parse_xml(RECIPE_XML))
    bench = _read(BENCH_XML)
    for rname, (frag_def, prod_def) in RECIPES.items():
        r = recipes.get(rname)
        if r is None:
            fail(f"缺少配方 {rname}")
            continue
        assert_count = child_text(r, "ingredients/li/count")
        if assert_count != "3":
            fail(f"{rname} 碎片消耗应为 3，实际 {assert_count}")
        if child_text(r, f"products/{prod_def}") != "1":
            fail(f"{rname} 应产出 {prod_def}×1")
        if f"<li>{rname}</li>" not in bench:
            fail(f"装备强化台未登记配方 {rname}")

    # 位阶表不再给保底 tokenCount（委托改概率掷点）
    for t in parse_xml(TIERS_XML).findall("MyModeTest.MMT_ProgressionTierDef"):
        if child_text(t, "tokenCount") != "0":
            fail(f"位阶表 {child_text(t, 'defName')} tokenCount 应为 0（改概率掷点）")

    helper = _read(TIERS_HELPER_CS)
    for needle in ("extraSlots <= 0 ? Primary : extraSlots == 1 ? Advanced : Legendary",
                   "currentStage < 6 ? Primary : currentStage < 12 ? Advanced : Legendary"):
        if needle not in helper:
            fail(f"ManaTokenTiers.cs 缺少档位映射: {needle}")

    gq = _read(GUILD_QUEST_CS)
    for needle in ("TokenFragmentChance = 0.5f", "TokenProductChance = 0.4f",
                   "PrimaryFragmentMinRank = 0", "PrimaryTokenMinRank = 4",
                   "AdvancedFragmentMinRank = 4", "AdvancedTokenMinRank = 6",
                   "LegendaryFragmentMinRank = 6", "LegendaryTokenMinRank = 8",
                   "Rand.Range(1, 3)", "AddTokenDrops(rank, drops)"):
        if needle not in gq:
            fail(f"GuildQuest.cs 缺少概率凭证规则/接线: {needle}")
    if "TokenRewardText(rec.rank)" not in _read(BOARD_CS):
        fail("GuildBoardQuestBridge.cs 未使用概率凭证奖励说明")

    wb = _read(WORLD_BOSS_CS)
    for needle in ("Rand.Range(1, 3)", "Rand.Range(0, 2)", "Rand.Range(1, 7)"):
        if needle not in wb:
            fail(f"WorldBoss.cs 掉落未随机化（缺 {needle}）")
    chain = _read(CHAIN_CS)
    for needle in ("Rand.Range(1, 3)", "Rand.Range(0, 2)", "count <= 0"):
        if needle not in chain:
            fail(f"RpgQuestChain.cs 奖励未随机化或缺零数量保护（缺 {needle}）")

    # Boss 巢穴据点库房不再有 1~1 / 2~2 固定区间
    for part in parse_xml(DUNGEON_XML).findall("SitePartDef"):
        if child_text(part, "defName") != "MMT_SitePart_BossLair":
            continue
        for li in part.findall("modExtensions/li/tieredRewards/li"):
            cr = child_text(li, "countRange")
            if cr in ("1~1", "2~2"):
                fail(f"Boss 巢穴库房仍存在固定 countRange {cr}")
        for li in part.findall("modExtensions/li/gearRewards/li"):
            c = child_text(li, "count")
            if c in ("1~1", "2~2"):
                fail(f"Boss 巢穴装备箱仍存在固定 count {c}")


SUITES = {"token_tiers": validate_token_tiers}
