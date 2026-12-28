#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""超凡收藏体系生成器（20 超凡基因 + 20 超凡植入物 + 20 圣物 + 2 圣物线索 + 能力/心情/配置/据点 + 贴图）。

XML 产物为生成物：要改就改本脚本的数据表后重跑。
PNG 保护：82 张终稿已导入（128×128 RGBA 低分辨率版），生成器只在 PNG 缺失时补画占位图，绝不覆盖已有 PNG；
--check 只校验 12 个 XML 与源表字节一致，并校验 82 张 PNG 存在且为非空有效 PNG。
提示词文档只在首次生成时写入，手工标注状态不被覆盖。

用法：
  python tools/build_mmt_collectibles.py          # 生成/覆盖 XML，缺失时补占位 PNG
  python tools/build_mmt_collectibles.py --check  # 幂等校验 XML 与贴图完整性
"""
from __future__ import annotations

import copy
import io
import math
import os
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

BIOTECH_PKG = "Ludeon.RimWorld.Biotech"
TEX_ROOT = "1.7/Textures/Things/Item/MMT/Collectibles"
TEX_REL = "Things/Item/MMT/Collectibles"


def S(kind: str, **kw) -> dict:
    d = {"kind": kind}
    d.update(kw)
    return d


def Combo(*children: dict, **kw) -> dict:
    d = S("Combo", children=list(children), **kw)
    return d


def RP(draws: int, children: list[tuple[float, dict]]) -> dict:
    cs = []
    for weight, child in children:
        c = copy.deepcopy(child)
        c["weight"] = weight
        cs.append(c)
    return S("RandomPool", intParam=draws, children=cs)


def Act(label: str, desc: str, effect: dict, cost: int = 1, icon: str | None = None) -> dict:
    a = {"label": label, "desc": desc, "cost": cost, "effect": effect}
    if icon:
        a["iconPath"] = icon
    return a


BAD_WEATHERS = ["HeatWave", "ColdSnap", "Eclipse", "SolarFlare", "ToxicFallout", "VolcanicWinter", "Flashstorm"]


def sub(parent: ET.Element, tag: str, text=None, **attrs) -> ET.Element:
    el = ET.SubElement(parent, tag, {k: str(v) for k, v in attrs.items()})
    if text is not None:
        el.text = fmt(text)
    return el


def set_vals(parent: ET.Element, tag: str, mapping: dict) -> None:
    box = sub(parent, tag)
    for k, v in mapping.items():
        sub(box, k, fmt(v))


def fmt(v) -> str:
    if isinstance(v, bool):
        return "true" if v else "false"
    if isinstance(v, float):
        return str(int(v)) if v.is_integer() else str(v)
    return str(v)


def write_spec(parent: ET.Element, spec: dict, tag: str = "effect") -> ET.Element:
    el = sub(parent, tag)
    sub(el, "kind", spec["kind"])
    for key, val in spec.items():
        if key == "kind":
            continue
        if key == "children":
            box = sub(el, "children")
            for c in val:
                write_spec(box, c, "li")
        elif key == "gameConditions":
            box = sub(el, "gameConditions")
            for c in val:
                sub(box, "li", c)
        elif key == "itemEntries":
            box = sub(el, "itemEntries")
            for e in val:
                li = sub(box, "li")
                sub(li, "thingDef", e["thingDef"])
                for k in ("min", "max", "chance"):
                    if k in e:
                        sub(li, k, fmt(e[k]))
        elif val is not None:
            sub(el, key, fmt(val))
    return el


def write_actions(parent: ET.Element, actions: list[dict]) -> None:
    box = sub(parent, "actions")
    for a in actions:
        li = sub(box, "li")
        sub(li, "label", a["label"])
        sub(li, "desc", a["desc"])
        if a.get("iconPath"):
            sub(li, "iconPath", a["iconPath"])
        sub(li, "cost", a.get("cost", 1))
        write_spec(li, a["effect"])


def new_root() -> ET.Element:
    return ET.Element("Defs")


def to_xml_bytes(root: ET.Element) -> bytes:
    ET.indent(root, space="  ")
    body = ET.tostring(root, encoding="utf-8")
    return b'<?xml version="1.0" encoding="utf-8"?>\n' + body + b"\n"


# ==================== 能力 ====================

def build_abilities_xml() -> bytes:
    root = new_root()
    base = sub(root, "AbilityDef", Name="MMT_ArchiteAbilityBase", Abstract="True")
    sub(base, "casterMustBeCapableOfViolence", "false")
    sub(base, "displayGizmoWhileUndrafted", "true")
    sub(base, "disableGizmoWhileUndrafted", "false")
    sub(base, "sendMessageOnCooldownComplete", "true")
    sub(base, "hostile", "false")

    def abl(def_name, label, desc, icon, cd, warmup=0.8):
        a = sub(root, "AbilityDef", ParentName="MMT_ArchiteAbilityBase")
        sub(a, "defName", def_name)
        sub(a, "label", label)
        sub(a, "description", desc)
        sub(a, "iconPath", icon)
        sub(a, "cooldownTicksRange", cd)
        return a

    def verb(a, vclass="Verb_CastAbility", range_=10, self_t=False, pawns=False, locs=False, buildings=False, items=False, los=True, extra_tp=None, sound=None):
        vp = sub(a, "verbProperties")
        sub(vp, "verbClass", vclass)
        sub(vp, "range", range_)
        sub(vp, "warmupTime", 0.8 if range_ != -1 else 0.3)
        if not los:
            sub(vp, "requireLineOfSight", "false")
        if sound:
            sub(vp, "soundCast", sound)
        tp = sub(vp, "targetParams")
        sub(tp, "canTargetSelf", fmt(self_t))
        sub(tp, "canTargetPawns", fmt(pawns))
        sub(tp, "canTargetBuildings", fmt(buildings))
        sub(tp, "canTargetLocations", fmt(locs))
        sub(tp, "canTargetItems", fmt(items))
        if extra_tp:
            for k, v in extra_tp.items():
                sub(tp, k, v)
        return vp

    # 1. 灵感
    a = abl("MMT_Ability_ArchiteInspiration", "缪斯启迪", "激发自己或一名殖民者的随机灵感，并附带 60 秒灵能专注（无视灵能敏感度消耗与熵值，非灵能者也可用）。", "UI/Abilities/WordOfInspiration", 150000)
    sub(a, "casterMustBeCapableOfViolence", "false")
    sb = sub(a, "statBases")
    sub(sb, "Ability_Duration", 60)
    verb(a, "Verb_CastAbility", 15, self_t=True, pawns=True, extra_tp={"onlyTargetColonists": "true"})
    comps = sub(a, "comps")
    c1 = sub(comps, "li", Class="RimWorld.CompProperties_AbilityGiveInspiration")
    sub(c1, "compClass", "CompAbilityEffect_GiveInspiration")
    sub(c1, "canTargetBaby", "false")
    c2 = sub(comps, "li", Class="RimWorld.CompProperties_AbilityGiveHediff")
    sub(c2, "compClass", "CompAbilityEffect_GiveHediff")
    sub(c2, "hediffDef", "PsychicFocus")
    sub(c2, "psychic", "false")
    sub(c2, "durationSecondsOverride", "60~60")

    # 2. 喷火
    a = abl("MMT_Ability_ArchiteFireSpew", "龙息喷火", "向前方喷吐高燃超凡火流，引燃目标与沿途可燃物。", "UI/Abilities/FireSpew", 2500, None)
    sub(a, "aiCanUse", "false")
    sub(a, "warmupStartSound", "FireSpew_Warmup")
    vp = verb(a, "Verb_CastAbility", 11, locs=True, sound="FireSpew_Resolve")
    vp.find("warmupTime").text = "1"
    comps = sub(a, "comps")
    c = sub(comps, "li", Class="CompProperties_AbilityFireSpew")
    sub(c, "range", 11)
    sub(c, "lineWidthEnd", 4)
    sub(c, "filthDef", "Filth_FlammableBile")
    sub(c, "effecterDef", "Fire_Spew")
    sub(c, "canHitFilledCells", "true")

    # 3. 酸雾
    a = abl("MMT_Ability_ArchiteAcidSpray", "蚀骨酸雾", "向目标区域喷洒强腐蚀性酸液，腐蚀敌人护甲与血肉。", "UI/Abilities/AcidSpray", 18000, None)
    sub(a, "warmupStartSound", "AcidSpray_Warmup")
    vp = verb(a, "Verb_CastAbility", 14.9, locs=True, sound="AcidSpray_Resolve")
    vp.find("warmupTime").text = "0.5"
    comps = sub(a, "comps")
    c = sub(comps, "li", Class="CompProperties_AbilitySprayLiquid")
    sub(c, "projectileDef", "Proj_Acid")
    sub(c, "numCellsToHit", 12)
    sub(c, "sprayEffecter", "AcidSpray_Directional")

    # 4. 隐身
    a = abl("MMT_Ability_ArchiteInvisibility", "折光隐身", "使自身进入灵能隐身状态 12 秒（敌人无法感知）。", "UI/Abilities/Invisibility", 4200)
    sb = sub(a, "statBases")
    sub(sb, "Ability_Duration", 12)
    verb(a, "Verb_CastAbility", -1, self_t=True)
    comps = sub(a, "comps")
    c = sub(comps, "li", Class="RimWorld.CompProperties_AbilityGiveHediff")
    sub(c, "compClass", "CompAbilityEffect_GiveHediff")
    sub(c, "hediffDef", "PsychicInvisibility")
    sub(c, "psychic", "false")
    sub(c, "onlyApplyToSelf", "true")
    sub(c, "durationSecondsOverride", "12~12")

    # 5. 专注
    a = abl("MMT_Ability_ArchiteFocus", "灵能专注", "使自己或 18 格内一名殖民者获得 60 秒灵能专注（视觉/听觉/移动能力提升 30%）。", "UI/Abilities/Focus", 18000)
    sb = sub(a, "statBases")
    sub(sb, "Ability_Duration", 60)
    verb(a, "Verb_CastAbility", 18, self_t=True, pawns=True, extra_tp={"onlyTargetColonists": "true"})
    comps = sub(a, "comps")
    c = sub(comps, "li", Class="RimWorld.CompProperties_AbilityGiveHediff")
    sub(c, "compClass", "CompAbilityEffect_GiveHediff")
    sub(c, "hediffDef", "PsychicFocus")
    sub(c, "psychic", "false")
    sub(c, "durationSecondsOverride", "60~60")

    # 6/7. 跳跃
    for dn, label, cd, rng, desc in [
        ("MMT_Ability_ArchiteJump", "残影跃迁", 1200, 22, "凭借超凡爆发力跃向 22 格内的任意位置（无视视线阻挡，无需血源或灵能消耗）。"),
        ("MMT_Ability_ArchiteSkyJump", "浮空掠影", 900, 24, "踏空而行跃向 24 格内的目标位置（无视视线阻挡，无额外消耗）。"),
    ]:
        a = abl(dn, label, desc, "UI/Abilities/Longjump", cd, None)
        sub(a, "jobDef", "CastJump")
        vp = verb(a, "Verb_CastAbilityJump", rng, locs=True, los=False, sound="Longjump_Jump")
        vp.find("warmupTime").text = "0.5"
        sub(vp, "label", "跳跃")
        sub(vp, "violent", "false")
        sub(vp, "forceNormalTimeSpeed", "false")
        sub(vp, "soundLanding", "Longjump_Land")

    # 8. 拔地造墙
    a = abl("MMT_Ability_ArchiteWallraise", "拔地造墙", "从地底唤起十字形岩石壁垒（5 格），临时阻挡敌人。", "UI/Abilities/Wallraise", 10800)
    vp = verb(a, "Verb_CastAbility", 24.9, locs=True)
    vp.find("warmupTime").text = "1"
    comps = sub(a, "comps")
    c = sub(comps, "li", Class="CompProperties_AbilityWallraise")
    sub(c, "compClass", "CompAbilityEffect_Wallraise")
    pat = sub(c, "pattern")
    for p in ["(0, 0)", "(1, 0)", "(-1, 0)", "(0, 1)", "(0, -1)"]:
        sub(pat, "li", p)
    sub(c, "screenShakeIntensity", "1.0")
    sub(c, "clamorType", "Ability")
    sub(c, "clamorRadius", 25)
    sub(c, "sound", "PsycastWallraise")

    # 9. 复活
    a = abl("MMT_Ability_ArchiteResurrect", "血源复苏", "接触一具尸体将其复活（无血源消耗，不继承血族身份；仍沿用原版复活可能带来的健康隐患）。", "UI/Abilities/Resurrect", 900000, None)
    sub(a, "jobDef", "CastAbilityOnThingMelee")
    sub(a, "warmupMote", "Mote_ResurrectAbility")
    sub(a, "warmupStartSound", "Resurrect_Cast")
    vp = verb(a, "Verb_CastAbilityTouch", -1, sound="Resurrect_Resolve")
    vp.find("warmupTime").text = "2"
    sub(vp, "drawAimPie", "false")
    tp = vp.find("targetParams")
    for ch in list(tp):
        tp.remove(ch)
    for k, v in [("canTargetPawns", "false"), ("canTargetBuildings", "false"), ("canTargetCorpses", "true"), ("canTargetMechs", "false")]:
        sub(tp, k, v)
    comps = sub(a, "comps")
    sub(comps, "li", Class="CompProperties_Resurrect")

    # 10. 点金术
    a = abl("MMT_Ability_ArchiteTransmute", "点金炼化", "远程将 12 格内的钢铁堆、钢渣块或钢材质建筑重构成玻璃钢、黄金、铀或生化铁。", "UI/Abilities/TransmuteSteel", 100000)
    sub(a, "showPsycastEffects", "false")
    vp = verb(a, "Verb_CastAbility", 12, buildings=True, items=True, extra_tp={
        "thingCategory": "Item", "mapObjectTargetsMustBeAutoAttackable": "false"
    })
    vp.find("warmupTime").text = "2"
    sub(vp, "drawAimPie", "false")
    comps = sub(a, "comps")
    c = sub(comps, "li", Class="CompProperties_Transmute")
    sub(c, "failedMessage", "只能对钢铁、钢渣块或钢材质物品/建筑使用点金炼化。")
    er = sub(c, "elementRatios")
    for src, ratio in [("Steel", 1), ("ChunkSlagSteel", 15)]:
        li = sub(er, "li")
        sub(li, "sourceStuff", src)
        sub(li, "ratio", ratio)
    os_box = sub(c, "outcomeStuff")
    oi_box = sub(c, "outcomeItems")
    for item in ["Plasteel", "Gold", "Uranium", "Bioferrite"]:
        sub(os_box, "li", item)
        sub(oi_box, "li", item)

    return to_xml_bytes(root)


# ==================== 心情 / 辅助 Buff ====================

THOUGHTS = [
    ("MMT_Thought_Euphoria", "超凡欢愉", "超凡机器接管了愉悦回路，世界从未如此明亮。", 15, 1, False),
    ("MMT_Thought_Feast", "圣杯盛宴", "丰饶圣杯赐下的饱足感与温暖在胃里回荡。", 16, 2, False),
    ("MMT_Thought_Dream", "星枕安梦", "在梦神的星辉下做了一场漫长而温柔的好梦。", 10, 1, False),
    ("MMT_Thought_Aurora", "极光祝福", "极光拂过天幕，心灵仿佛也被洗涤一新。", 12, 2, False),
    ("MMT_Thought_Epiphany", "超凡顿悟", "万千杂念归于清明，智慧与力量在心中奔涌。", 12, 2, False),
    ("MMT_Thought_PandoraBacklash", "魔核反噬", "许愿的代价是精神深处泛起的一阵刺痛与不安。", -10, 1, False),
]


def build_thoughts_xml() -> bytes:
    root = new_root()
    for dn, label, desc, mood, days, _ in THOUGHTS:
        t = sub(root, "ThoughtDef")
        sub(t, "defName", dn)
        sub(t, "durationDays", days)
        sub(t, "stackLimit", 1)
        sub(t, "developmentalStageFilter", "Adult")
        stages = sub(t, "stages")
        li = sub(stages, "li")
        sub(li, "label", label)
        sub(li, "description", desc)
        sub(li, "baseMoodEffect", mood)
    return to_xml_bytes(root)


BUFFS = [
    ("MMT_Buff_ArchiteSurge", "超凡超频", "神经与肌肉被超凡纳米流超频驱动，行动与工作风驰电掣。",
     {"WorkSpeedGlobal": 1.35, "MoveSpeed": 1.35, "InjuryHealingFactor": 1.5}, {"MeleeHitChance": 0.15}, {}),
    ("MMT_Buff_TitanAegis", "泰坦守护力场", "厚重力场覆盖全身，大幅降低受到的伤害。",
     {"IncomingDamageFactor": 0.7}, {"PainShockThreshold": 0.2}, {}),
    ("MMT_Buff_AuraMinor", "炉心微力场", "来自守护炉心的微弱庇护力场。",
     {"IncomingDamageFactor": 0.92}, {}, {}),
    ("MMT_Buff_CrownCommand", "统御威光", "统御王冠的威能加持，士气与身手一齐攀升。",
     {"WorkSpeedGlobal": 1.3, "MoveSpeed": 1.25, "InjuryHealingFactor": 1.3}, {"MeleeDodgeChance": 0.06}, {}),
    ("MMT_Buff_NanoHeal", "纳米愈合潮", "纳米医疗群在创口间穿梭，伤势飞速愈合。",
     {"InjuryHealingFactor": 3.0, "ImmunityGainSpeed": 2.0}, {}, {}),
    ("MMT_Buff_WakeRefresh", "深眠焕醒", "深度静滞休眠后的神清气爽，睡意来得更慢、脚步更轻快。",
     {"RestFallRateFactor": 0.4, "MoveSpeed": 1.1}, {}, {}),
]


def build_buffs_xml() -> bytes:
    root = new_root()
    for dn, label, desc, factors, offsets, caps in BUFFS:
        h = sub(root, "HediffDef")
        sub(h, "defName", dn)
        sub(h, "label", label)
        sub(h, "description", desc)
        sub(h, "hediffClass", "HediffWithComps")
        sub(h, "isBad", "false")
        sub(h, "initialSeverity", 1)
        stages = sub(h, "stages")
        li = sub(stages, "li")
        sub(li, "minSeverity", 0)
        if factors:
            set_vals(li, "statFactors", factors)
        if offsets:
            set_vals(li, "statOffsets", offsets)
        if caps:
            cap_box = sub(li, "capMods")
            for k, v in caps.items():
                c = sub(cap_box, "li")
                sub(c, "capacity", k)
                sub(c, "postFactor", v)
        comps = sub(h, "comps")
        c = sub(comps, "li", Class="MyModeTest.HediffCompProperties_MMTDuration")
        sub(c, "durationTicks", 3600)
        sub(c, "showRemainingTime", "true")
    return to_xml_bytes(root)


# ==================== 全局配置与圣所 SitePart ====================

def build_config_xml() -> bytes:
    root = new_root()
    c = sub(root, "MyModeTest.MMT_CollectibleConfigDef")
    sub(c, "defName", "MMT_CollectibleConfig")
    sub(c, "minDropTierIndex", 6)
    sub(c, "genePoolWeight", 1)
    sub(c, "implantPoolWeight", 1)
    sub(c, "normalEnemyCollectibleChance", 0.0015)
    sub(c, "normalEnemyClueChance", 0.0005)
    sub(c, "eliteCollectibleChance", 0.01)
    sub(c, "eliteClueChance", 0.0025)
    arr = sub(c, "bossDropChancesByRank")
    for v in [0, 0, 0, 0, 0, 0, 0.2, 0.35, 0.5]:
        sub(arr, "li", v)
    sub(c, "bossClueChance", 0.15)
    sub(c, "worldBossCollectibleChance", 0.4)
    sub(c, "worldBossClueChance", 0.4)
    sub(c, "armoryCollectibleChance", 0.4)
    sub(c, "minDungeonTier", 2)
    sub(c, "dungeonCollectibleChance", 0.2)
    sub(c, "dungeonClueChance", 0.08)
    sub(c, "mazeMinFloor", 10)
    sub(c, "mazeFloorBaseChance", 0.04)
    sub(c, "mazeFloorStepPerTenFloors", 0.01)
    sub(c, "mazeFloorMaxChance", 0.12)
    sub(c, "mazeBossCollectibleChance", 0.35)
    sub(c, "mazeBossClueChance", 0.2)
    return to_xml_bytes(root)


def build_sitepart_xml() -> bytes:
    root = new_root()
    s = sub(root, "SitePartDef")
    sub(s, "defName", "MMT_SitePart_RelicSanctum")
    sub(s, "label", "超凡圣所")
    sub(s, "description", "超凡圣物封印于此。强大守卫与自动防御系统拱卫着深处的宝库核心，唯有真正的强者才能夺得其中秘宝。")
    sub(s, "workerClass", "MyModeTest.SitePartWorker_MMT_Dungeon")
    sub(s, "siteTexture", "World/WorldObjects/Sites/MMT_SiteBossLair")
    sub(s, "expandingIconTexture", "World/WorldObjects/Sites/MMT_SiteBossLair")
    sub(s, "wantsThreatPoints", "true")
    # 关闭原版自动检测定时袭击（TimedDetectionRaids），避免圣所驻留期间刷额外原版袭击
    sub(s, "disallowsAutomaticDetectionTimerStart", "true")
    # 故意不挂 MMT_ExplorationSite 标签：圣所只能由圣物线索/星盘召唤，不进随机深空扫描与公会委托池
    exts = sub(s, "modExtensions")
    dle = sub(exts, "li", Class="MyModeTest.DungeonLayoutExtension")
    sub(dle, "wallDefName", "Wall")
    sub(dle, "doorDefName", "Door")
    sub(dle, "wallRadiusRange", "16~20")
    sub(dle, "vaultRadiusRange", "3~4")
    sub(dle, "postCountRange", "4~6")
    sub(dle, "entranceCountRange", "2~2")
    sub(dle, "bossBudgetFraction", "0.45")
    sub(dle, "bossCountRange", "1~2")
    kinds = sub(dle, "bossPawnKindDefNames")
    sub(kinds, "li", "MMT_BossFireElementalLord")
    covers = sub(dle, "coverDefs")
    cv = sub(covers, "li")
    sub(cv, "defName", "Sandbags")
    sub(cv, "weight", 1)
    lights = sub(dle, "lightDefs")
    lt = sub(lights, "li")
    sub(lt, "defName", "TorchLamp")
    sub(lt, "weight", 1)

    sre = sub(exts, "li", Class="MyModeTest.StockpileRewardExtension")
    tr = sub(sre, "tieredRewards")
    rewards = [
        ("MMT_AncientAlloy", "5~8", 2, None),
        ("MMT_ArchotechShard", "5~8", 2, None),
        ("MMT_XpBook", "2~4", 3, None),
        ("MMT_ClassTokenFragment", "2~3", 3, 4),
        ("MMT_ClassTokenFragment", "3~4", 5, None),
        ("MMT_AncientDatacore", "0~1", 4, None),
        ("MMT_AncientDatacore", "1~2", 5, None),
    ]
    for dn, cr, mn, mx in rewards:
        li = sub(tr, "li")
        sub(li, "thingDefName", dn)
        sub(li, "countRange", cr)
        sub(li, "minTier", mn)
        if mx is not None:
            sub(li, "maxTier", mx)
    gr = sub(sre, "gearRewards")
    for cnt, mn, mx in [("1~1", 2, 3), ("0~1", 4, 4), ("1~1", 5, None)]:
        li = sub(gr, "li")
        sub(li, "count", cnt)
        sub(li, "minTier", mn)
        if mx is not None:
            sub(li, "maxTier", mx)
    return to_xml_bytes(root)


def build_category_xml() -> bytes:
    root = new_root()
    c = sub(root, "ThingCategoryDef")
    sub(c, "defName", "MMT_CollectibleRelics")
    sub(c, "label", "超凡圣物")
    sub(c, "parent", "ItemsMisc")
    return to_xml_bytes(root)


# ==================== 20 超凡基因 ====================

GENES = [
    dict(suffix="ArchitePhoenix", name="凤凰涅槃基因", minRank=6, biostatMet=-2, biostatCpx=6,
         desc="体内沉睡的超凡凤凰火种：遭遇致命伤害时原地涅槃，免除本次死亡、恢复约一半伤势与失血。火种触发后需 5 天重新充能（可在基因页查看次数，或用于自带行动期间持续守护）。纯被动守护，无需手动操作。",
         ext=dict(cheatDeathKind=1, maxCharges=1, rechargeTicks=300000), actions=[],
         custom=["凤凰免死（1/1 次，回充 5 天）：抵消一次死亡并原地恢复生命体征"],
         visual="一枚悬浮的金红色凤凰羽状基因螺旋晶体，核心燃烧着不灭的橙金圣火，翅膀状能量纹路环绕", colors=((255, 110, 30), (255, 215, 80))),
    dict(suffix="ArchiteHomeward", name="归乡跃迁基因", minRank=6, biostatMet=-1,
         desc="改写空间坐标的超凡基因。基因携带者可在底部主动栏使用「归乡跃迁」，消耗 1 次共享充能跨地图传回己方主基地。共享池上限 2 次，每 2 天自动回充 1 次。",
         ext=dict(maxCharges=2, rechargeTicks=120000),
         actions=[Act("归乡跃迁", "立即将自己跨地图传送回己方主基地安全落点（若已在主基地则不消耗次数）。", S("TeleportHome", radius=0))],
         visual="一枚蓝紫色空间坐标螺旋基因晶体，中央镶嵌着指向家园方向的微缩星图罗盘与跃迁光环", colors=((50, 140, 255), (160, 120, 255))),
    dict(suffix="ArchiteBond", name="羁绊跃迁基因", minRank=6,
         desc="以精神羁绊锁定队友位置的超凡基因。主动「羁绊跃迁」可从队友列表中挑选一名存活队友，将自己跨地图传送到其身边。共享池 2 次，每 3 天回充 1 次。",
         ext=dict(maxCharges=2, rechargeTicks=180000),
         actions=[Act("羁绊跃迁", "选择任意地图上的存活队友，立即跨地图传送至该队友身边。", S("TeleportToTeammate"))],
         visual="两枚相互缠绕的心形双螺旋基因光链，青色与玫瑰金色光线交织形成共鸣桥梁", colors=((40, 210, 210), (255, 130, 190))),
    dict(suffix="ArchiteSustenance", name="超凡自给基因", minRank=6, biostatMet=4,
         desc="超凡代谢重构基因：被动新陈代谢效率提高（biostatMet +4），睡意积累降低 20%。主动「生命补给」一键将自身饱食、清醒、娱乐三项需求全部拉满并清除营养不良/食物中毒；另附带冷却型「灵能专注」能力（5 分钟冷却，无限次）。生命补给共享池 2 次，每 1.5 天回充 1 次。",
         statFactors={"RestFallRateFactor": 0.8}, abilities=["MMT_Ability_ArchiteFocus"],
         ext=dict(maxCharges=2, rechargeTicks=90000),
         actions=[Act("生命补给", "一键将自身饱食、清醒、娱乐全部回满，并治愈营养不良与食物中毒。", S("RefillNeeds", radius=0, mask=7))],
         visual="翠绿色生机勃勃的生命树状基因双螺旋，叶片间流淌着金色营养光液与饱满果实光点", colors=((60, 220, 110), (200, 255, 120))),
    dict(suffix="ArchiteMuse", name="灵感缪斯基因", minRank=6,
         desc="赋予携带者冷却型能力「缪斯启迪」（冷却 2.5 天，无限次使用）：对自己或一名殖民者激发随机灵感，并附加 60 秒灵能专注。无需任何灵能焦点或血源消耗，非灵能者亦可使用。",
         statFactors={"GlobalLearningFactor": 1.15}, abilities=["MMT_Ability_ArchiteInspiration"],
         custom=["冷却型能力：缪斯启迪（2.5 天冷却，随机灵感 + 60 秒专注）"],
         visual="银白色琴弦状基因光纹环绕一颗星芒竖琴核心，音波化作金色灵感火花四散飞舞", colors=((180, 170, 255), (255, 220, 120))),
    dict(suffix="ArchiteClotting", name="超速凝血基因", minRank=6,
         desc="纯被动超凡基因：伤口愈合速度 ×4、免疫力获取速度 ×1.5；每 2000 tick 自动凝血，降低流血失血程度并加速浅表伤口闭合，永不使用次数。",
         statFactors={"InjuryHealingFactor": 4.0, "ImmunityGainSpeed": 1.5},
         ext=dict(clottingTick=True),
         custom=["被动凝血：每 33 秒自动降低失血与轻微伤口严重度"],
         visual="绯红与珍珠白交织的基因链，周围环绕着迅速凝成晶盾的血小板能量微粒", colors=((210, 40, 70), (255, 170, 180))),
    dict(suffix="ArchiteBulwark", name="不朽壁垒基因", minRank=6,
         desc="纯被动防御基因：受到伤害降低 25%（受 MMT 承伤下限护栏约束），自然利刃/钝器护甲 +0.08，痛阈休克阈值 +0.15。",
         statFactors={"IncomingDamageFactor": 0.75}, statOffsets={"ArmorRating_Sharp": 0.08, "ArmorRating_Blunt": 0.08, "PainShockThreshold": 0.15},
         visual="古铜金色盾牌形基因晶格，层叠六边形能量装甲板组成坚不可摧的壁垒纹理", colors=((190, 140, 50), (255, 220, 130))),
    dict(suffix="ArchiteBlurRunner", name="残影疾行基因", minRank=6,
         desc="被动移动速度大幅提升、近战闪避 +0.08；赋予冷却型能力「残影跃迁」（20 秒冷却，无视视线阻挡跳跃 22 格，无限次，无血源消耗）。",
         statOffsets={"MoveSpeed": 0.6, "MeleeDodgeChance": 0.08}, statFactors={"MoveSpeed": 1.2},
         abilities=["MMT_Ability_ArchiteJump"],
         visual="电光蓝与青色拉长的速度残影基因链，后方拖出多重幻影轨迹与风压涡流", colors=((40, 200, 255), (140, 255, 230))),
    dict(suffix="ArchiteSerene", name="超凡禅静基因", minRank=6,
         desc="纯被动心灵基因：社交斗殴概率归零、攻击型精神崩溃权重归零、越狱倾向归零，睡意积累降低 40%，娱乐下降速度降低 40%。",
         geneBool={"socialFightChanceFactor": 0, "aggroMentalBreakSelectionChanceFactor": 0, "prisonBreakMTBFactor": 0},
         statFactors={"RestFallRateFactor": 0.6, "JoyFallRateFactor": 0.6},
         visual="月白与淡青色的莲花状基因光纹，中心湖面如镜般平静，环绕柔和冥想涟漪", colors=((150, 220, 220), (235, 250, 255))),
    dict(suffix="ArchiteGenius", name="神匠灵智基因", minRank=6,
         desc="纯被动神匠基因：全局学习系数提升 60%、全局工作速度 ×1.35、研究速度 ×1.5，并永久无视黑暗作业惩罚。",
         geneBool={"ignoreDarkness": True},
         statFactors={"GlobalLearningFactor": 1.6, "WorkSpeedGlobal": 1.35, "ResearchSpeed": 1.5},
         visual="琥珀金与靛蓝色发光齿轮大脑基因结构，精密齿轮组围绕神经元光球高速咬合运转", colors=((255, 175, 40), (80, 120, 255))),
    dict(suffix="ArchiteNightEye", name="鹰眼全视基因", minRank=6,
         desc="纯被动鹰眼基因：永久无视黑暗，视力能力上限 +20%，远程射击精度系数 ×1.3、中程 ×1.15。",
         geneBool={"ignoreDarkness": True}, statFactors={"ShootingAccuracyFactor_Long": 1.3, "ShootingAccuracyFactor_Medium": 1.15},
         capMods=[("Sight", "postFactor", 1.2)],
         visual="金绿色猛禽之瞳基因晶体，放射状虹膜纹理中央一枚锐利十字准星与暗夜星光", colors=((90, 230, 140), (255, 230, 60))),
    dict(suffix="ArchiteTitanSkin", name="钢化肌骨基因", minRank=6,
         desc="纯被动钢化基因：利刃护甲 +0.12、钝器护甲 +0.12、热能护甲 +0.2（自然护甲受全局上限管控），负重携带能力 +50。",
         statOffsets={"ArmorRating_Sharp": 0.12, "ArmorRating_Blunt": 0.12, "ArmorRating_Heat": 0.2, "CarryingCapacity": 50},
         visual="银灰色金属肌肉纤维编织的基因结构，表面覆盖冷光钛合金鳞片与青色能量脉络", colors=((160, 175, 195), (90, 210, 255))),
    dict(suffix="ArchitePyroGland", name="龙息烈焰基因", minRank=6, biostatMet=-2,
         desc="赋予冷却型能力「龙息喷火」（42 秒冷却，无限次）：向前方扇形区域喷吐可燃超凡火流。非血族也可用，不耗血源。",
         abilities=["MMT_Ability_ArchiteFireSpew"], biostatCpx=6,
         visual="赤红与熔橙色的龙形火囊基因腺体，表面裂纹喷薄出滚滚烈焰与火星", colors=((255, 60, 30), (255, 190, 40))),
    dict(suffix="ArchiteAcidGland", name="蚀骨酸雾基因", minRank=6, biostatMet=-2,
         desc="赋予冷却型能力「蚀骨酸雾」（5 分钟冷却，无限次）：向 14.9 格内目标区域喷洒强酸液弹，腐蚀命中的敌人。",
         abilities=["MMT_Ability_ArchiteAcidSpray"],
         visual="荧光黄绿与暗紫色毒囊基因结构，半透明质膜包裹着冒泡的腐蚀性酸液滴", colors=((150, 240, 30), (90, 40, 130))),
    dict(suffix="ArchiteInvisibility", name="折光隐身基因", minRank=6,
         desc="赋予冷却型能力「折光隐身」（70 秒冷却，持续 12 秒，无限次）：使自身光学与灵能信号同时隐形。非灵能者可用。",
         abilities=["MMT_Ability_ArchiteInvisibility"],
         visual="半透明棱镜折射晶体的基因链，周围景物光波被折射扭曲成彩虹色透明涟漪", colors=((160, 220, 255), (230, 200, 255))),
    dict(suffix="ArchiteSkyLeap", name="浮空掠影基因", minRank=6,
         desc="被动移速 +0.2；赋予冷却型能力「浮空掠影」（15 秒冷却，无限次，无视视线跳跃 24 格，无血源消耗）。",
         statOffsets={"MoveSpeed": 0.2}, abilities=["MMT_Ability_ArchiteSkyJump"],
         visual="天青与云白色羽翼状基因翼片，底部喷射出反重力悬浮环与升腾气流", colors=((80, 190, 255), (235, 250, 255))),
    dict(suffix="ArchiteBloodResurrect", name="血源复苏基因", minRank=6, biostatMet=-2, biostatCpx=8,
         desc="赋予冷却型能力「血源复苏」（15 天超长冷却，无限次但极罕见）：接触复活一具尸体，不消耗血源、不要求血族身份（仍沿用原版复活健康风险）。",
         abilities=["MMT_Ability_ArchiteResurrect"],
         visual="深红与白金交织的圣杯形基因核心，一滴蕴含生命回路的金色血滴悬浮于双螺旋中央", colors=((170, 20, 50), (255, 210, 120))),
    dict(suffix="ArchiteAlchemy", name="点金炼化基因", minRank=6,
         desc="赋予冷却型能力「点金炼化」（约 1.67 天冷却，无限次）：远程将 12 格内的钢铁/钢渣转化为玻璃钢、黄金、铀或生化铁（无灵能熵值消耗）。",
         abilities=["MMT_Ability_ArchiteTransmute"],
         visual="黄金与秘银色炼金圆阵环绕的基因锥体，铁灰色矿石在阵中被重组成璀璨金砖与金锭", colors=((235, 185, 40), (200, 230, 255))),
    dict(suffix="ArchiteAegis", name="超凡灵盾基因", minRank=6,
         desc="纯被动灵盾基因：自带 120 点超凡灵盾值，承伤时灵盾优先吸收伤害（EMP 与原版护盾逻辑分离），每 30 秒自动恢复 15 点盾值；移速额外 +0.1。",
         statOffsets={"MoveSpeed": 0.1}, ext=dict(shieldMax=120, shieldRegenPerHalfMin=15),
         custom=["超凡灵盾：120 点护盾，每 30 秒回复 15 点（非护盾腰带类实体盾，直接吸收伤害）"],
         visual="青蓝与银白交织的六边形蜂窝能量护盾基因球，表面一层透明发光的灵能护膜正在回充", colors=((40, 190, 255), (210, 250, 255))),
    dict(suffix="ArchiteVoidWeaver", name="虚空织造基因", minRank=7, biostatMet=-3, biostatCpx=10, biostatArc=2,
         desc="SS 级超凡基因：①主动「虚空星门·归乡」将自身与周围 8 格内队友一并传回主基地；②主动「本图群体跃迁」携带周围最多 5 名队友瞬移至附近随机安全点。两者共用 3 次充能池（2 天回 1 次）。另永久授予冷却能力「拔地造墙」（3 分钟冷却，十字造墙）。",
         abilities=["MMT_Ability_ArchiteWallraise"],
         ext=dict(maxCharges=3, rechargeTicks=120000),
         actions=[
             Act("虚空星门·归乡", "撕裂虚空开启星门，将自身及周围 8 格内队友一起传回己方主基地。", S("TeleportHome", radius=8), cost=1),
             Act("本图群体跃迁", "带着周围 10 格内最多 5 名队友一起跃迁到本图 15 格半径内的随机安全位置。", S("BlinkRandom", radius=15, intParam=10, intParam2=5), cost=1),
         ],
         visual="深紫与星点银光交织的虚空星门基因环，环内是微缩星云旋涡与几何空间折叠裂缝", colors=((120, 50, 240), (230, 200, 255))),
]


def write_stat_box(parent, tag, d):
    if d:
        set_vals(parent, tag, d)


def write_cap_mods(parent, caps):
    if caps:
        box = sub(parent, "capMods")
        for capacity, field, val in caps:
            li = sub(box, "li")
            sub(li, "capacity", capacity)
            sub(li, field, val)


def ext_xml(parent, cls_name, ext: dict, actions: list[dict], default_icon: str | None = None) -> None:
    if default_icon:
        for a in actions:
            a.setdefault("iconPath", default_icon)
    if not ext and not actions:
        return
    mods = parent.find("modExtensions")
    if mods is None:
        mods = sub(parent, "modExtensions")
    li = sub(mods, "li", Class=cls_name)
    for k, v in ext.items():
        if isinstance(v, str) and k in ("rechargeThing",):
            sub(li, k, v)
        else:
            sub(li, k, fmt(v))
    if actions:
        write_actions(li, actions)


def build_genes_xml() -> bytes:
    root = new_root()
    b = sub(root, "GeneDef", Name="MMT_ArchiteGeneBase", Abstract="True")
    sub(b, "geneClass", "MyModeTest.ArchiteGene")
    sub(b, "displayCategory", "Archite")
    sub(b, "selectionWeight", 0)
    sub(b, "canGenerateInGeneSet", "false")
    sub(b, "marketValueFactor", 2.5)
    for idx, g in enumerate(GENES, 1):
        el = sub(root, "GeneDef", ParentName="MMT_ArchiteGeneBase", MayRequire=BIOTECH_PKG)
        sub(el, "geneClass", "MyModeTest.ArchiteGene")
        sub(el, "displayCategory", "Archite")
        sub(el, "selectionWeight", 0)
        sub(el, "canGenerateInGeneSet", "false")
        sub(el, "defName", "MMT_Gene_" + g["suffix"])
        sub(el, "label", g["name"])
        sub(el, "description", g["desc"])
        sub(el, "iconPath", f"{TEX_REL}/Genes/{g['suffix']}")
        sub(el, "displayOrderInCategory", idx)
        sub(el, "biostatCpx", g.get("biostatCpx", 4))
        sub(el, "biostatMet", g.get("biostatMet", 0))
        sub(el, "biostatArc", g.get("biostatArc", 1))
        for k, v in g.get("geneBool", {}).items():
            sub(el, k, fmt(v))
        write_stat_box(el, "statOffsets", g.get("statOffsets"))
        write_stat_box(el, "statFactors", g.get("statFactors"))
        write_cap_mods(el, g.get("capMods"))
        if g.get("abilities"):
            ab = sub(el, "abilities")
            for a in g["abilities"]:
                sub(ab, "li", a)
        if g.get("custom"):
            cd = sub(el, "customEffectDescriptions")
            for c in g["custom"]:
                sub(cd, "li", c)
        ext_xml(el, "MyModeTest.ArchiteGeneExtension", g.get("ext", {}), g.get("actions", []), f"{TEX_REL}/Genes/{g['suffix']}")
    return to_xml_bytes(root)


def build_vials_xml() -> bytes:
    root = new_root()
    b = sub(root, "ThingDef", Name="MMT_GeneVialBase", Abstract="True")
    sub(b, "thingClass", "ThingWithComps")
    sub(b, "category", "Item")
    sub(b, "drawerType", "MapMeshOnly")
    sub(b, "useHitPoints", "true")
    sub(b, "selectable", "true")
    sub(b, "altitudeLayer", "Item")
    sub(b, "tickerType", "Never")
    sub(b, "alwaysHaulable", "true")
    sub(b, "stackLimit", 1)
    sub(b, "tradeability", "None")
    sb = sub(b, "statBases")
    for k, v in [("MarketValue", 1600), ("MaxHitPoints", 60), ("Mass", 0.35), ("Flammability", 0.2), ("DeteriorationRate", 0)]:
        sub(sb, k, v)
    tc = sub(b, "thingCategories")
    sub(tc, "li", "ItemsMisc")
    gd = sub(b, "graphicData")
    sub(gd, "graphicClass", "Graphic_Single")
    sub(gd, "drawSize", 0.85)

    for g in GENES:
        s = g["suffix"]
        min_rank = g.get("minRank", 6)
        el = sub(root, "ThingDef", ParentName="MMT_GeneVialBase", MayRequire=BIOTECH_PKG)
        sub(el, "defName", f"MMT_GeneVial_{s}")
        sub(el, "label", f"超凡基因液：{g['name']}")
        sub(el, "description", f"封装着超凡基因「{g['name']}」的活性基因液（不可制造、不可直接饮用）。\n\n使用方法：对小人使用（右键或选中后点使用按钮），选择目标后远程/接触注射，直接植入异种基因且无需超凡胶囊；目标已拥有该基因时不会消耗基因液。\n\n回收：植入后，携带者在基因 gizmo 栏点击「提取超凡基因液」即可随时无损还原为本物品（重灌满能量），反复转移使用。\n\n效果概要：{g['desc']}")
        gd2 = sub(el, "graphicData")
        sub(gd2, "texPath", f"{TEX_REL}/Vials/{s}")
        sub(gd2, "graphicClass", "Graphic_Single")
        sub(gd2, "drawSize", 0.85)

        comps = sub(el, "comps")
        sub(comps, "li", Class="CompProperties_Forbiddable")
        us = sub(comps, "li", Class="CompProperties_Usable")
        sub(us, "useJob", "UseItem")
        sub(us, "useLabel", "植入超凡基因")
        sub(us, "useDuration", 0)
        sub(us, "showUseGizmo", "true")
        tg = sub(comps, "li", Class="CompProperties_Targetable")
        sub(tg, "compClass", "CompTargetable_SinglePawn")
        ce = sub(comps, "li")
        sub(ce, "compClass", "MyModeTest.CompTargetEffect_ImplantArchiteGene")

        mods = sub(el, "modExtensions")
        ext = sub(mods, "li", Class="MyModeTest.MMTCollectibleExtension")
        sub(ext, "collectibleKind", 1)
        sub(ext, "minRank", min_rank)
        sub(ext, "geneDef", f"MMT_Gene_{s}")
        w = 0.35 if min_rank >= 7 else 1.0
        for k in ("enemyWeight", "eliteWeight", "bossWeight", "dungeonWeight", "mazeWeight", "worldBossWeight", "armoryWeight"):
            sub(ext, k, w)
    return to_xml_bytes(root)


# ==================== 20 超凡植入物 ====================

IMPLANTS = [
    dict(suffix="HomeBeaconCore", name="家园信标核心", part="Brain", part_cn="脑部", minRank=6,
         desc="植入脑部的空间信标核心。被动免死：携带者遭遇致命伤害时取消死亡、恢复健康体征并立即跨地图传回己方主基地。初始 1 次充能，不自动回充；可在健康面板点击「材料充能」消耗 能量结晶×3 恢复 1 次，耗尽不摧毁核心。",
         ext=dict(cheatDeathKind=2, maxCharges=1, rechargeTicks=0, rechargeThing="MMT_EnergyCrystal", rechargeItemCount=3, rechargeAmount=1), actions=[],
         visual="一颗镶嵌着碧蓝跃迁晶核的金色脑域信标核心，表面刻满星图回路并悬浮着微型传送环", colors=((40, 170, 255), (255, 210, 90))),
    dict(suffix="SoulLinkTeleporter", name="羁绊跃迁器", part="Brain", part_cn="脑部", minRank=6,
         desc="脑部双向跃迁植入物：提供两个主动按钮「跃迁至队友」（我传送到指定队友）与「召唤队友」（把指定队友传到我身边）。两个按钮共用 2 次充能池，每 2.5 天自动回充 1 次。",
         ext=dict(maxCharges=2, rechargeTicks=150000),
         actions=[
             Act("跃迁至队友", "打开队友列表，将自己跨地图传送到所选队友身边。", S("TeleportToTeammate")),
             Act("召唤队友", "打开队友列表，将所选队友跨地图传送到自己身边（若自己在商队则拉入商队）。", S("SummonTeammate")),
         ],
         visual="银白色对称双环脑机跃迁装置，中央蓝紫电弧连接两端芯片触点", colors=((90, 140, 255), (210, 170, 255))),
    dict(suffix="SomaSynthesizer", name="维生合成仪", part="Torso", part_cn="躯干", minRank=6,
         desc="躯干内维生营养合成装置。主动「一键饱食」将自身饱食拉满并清除营养不良与食物中毒；被动在饱食低于 30% 时每小时自动合成补充 6% 饱食度。共享池 3 次，每 1 天自动回充 1 次。",
         ext=dict(maxCharges=3, rechargeTicks=60000, passiveFeedPerHour=0.06),
         actions=[Act("一键饱食", "立即将自身饱食度拉满，治愈营养不良与食物中毒。", S("RefillNeeds", radius=0, mask=1))],
         visual="圆筒形青铜与翡翠色营养合成炉核心，透明视窗内绿色营养液翻腾冒泡", colors=((50, 200, 110), (230, 190, 80))),
    dict(suffix="StasisSleepNode", name="静滞休眠节点", part="Brain", part_cn="脑部", minRank=6,
         desc="脑干静滞调节芯片：被动睡意积累降低 50%。主动「一键深眠」立即补满清醒值并赋予 60 分钟（游戏内约 1 小时）的「深眠焕醒」增益（睡意增速 ×0.4、移速 +10%）。共享池 3 次，每 1.5 天回充 1 次。",
         stageFactors={"RestFallRateFactor": 0.5},
         ext=dict(maxCharges=3, rechargeTicks=90000),
         actions=[Act("一键深眠清醒", "立即将清醒值拉满，并附加一段时间睡意积累大幅降低的焕醒增益。", Combo(S("RefillNeeds", radius=0, mask=2), S("BuffAround", hediffDef="MMT_Buff_WakeRefresh", intParam=2500, radius=0)))],
         visual="冰蓝色月牙形低温休眠舱芯片，周围凝结着细小冰晶与静滞波纹", colors=((80, 190, 255), (220, 250, 255))),
    dict(suffix="JoyResonator", name="欢愉共鸣器", part="Brain", part_cn="脑部", minRank=6,
         desc="脑部神经愉悦放大器：被动娱乐下降速度降低 50%。主动「一键娱乐」让自身与周围 5 格内队友娱乐值全部拉满，并获得「超凡欢愉」心情（+15，持续 1 天）。共享池 3 次，每 1.5 天回充 1 次。",
         stageFactors={"JoyFallRateFactor": 0.5},
         ext=dict(maxCharges=3, rechargeTicks=90000),
         actions=[Act("一键娱乐", "使自身与周围 5 格队友娱乐值全满，并获得 +15 超凡欢愉心情（1 天）。", S("RefillNeeds", radius=5, mask=4, thoughtDef="MMT_Thought_Euphoria"))],
         visual="粉金色声波共振圆环芯片，环形琴弦放射出彩色音符状光波", colors=((255, 110, 200), (255, 215, 120))),
    dict(suffix="MindClarityChip", name="清心冥想芯片", part="Brain", part_cn="脑部", minRank=6,
         desc="脑部情绪净化芯片。主动「清心开悟」清除自身最多 5 条负面心情记忆，并随机激发一次灵感（若无可触发灵感则改为获得「超凡顿悟」+12 心情）。共享池 2 次，每 2 天回充 1 次。",
         ext=dict(maxCharges=2, rechargeTicks=120000),
         actions=[Act("清心开悟", "移除自身最多 5 条负面心情记忆，并激发随机灵感（或顿悟心情）。", Combo(S("CleanseMood", radius=0, intParam=5), S("GrantInspiration", radius=0, thoughtDef="MMT_Thought_Epiphany")))],
         visual="白玉与淡金构成的菩提叶形冥想芯片，中心一点青色灵火澄澈明亮", colors=((150, 230, 210), (255, 235, 180))),
    dict(suffix="PhaseBlinkSpine", name="相位闪烁脊椎", part="Spine", part_cn="脊椎", minRank=6,
         desc="脊椎空间相位跳跃装置。被动：受击时有 25% 概率向周围 8 格随机安全点闪烁（内置 20 秒冷却，不耗次数）。主动「相位闪烁」立即向周围 12 格内随机安全方向瞬移脱离包围。主动共享池 4 次，每 1 天回充 1 次。",
         ext=dict(maxCharges=4, rechargeTicks=60000, blinkOnHitRadius=8, blinkOnHitCooldownTicks=1200, blinkOnHitChance=0.25),
         actions=[Act("相位闪烁", "立即向周围 12 格内的随机安全落点瞬移（主动不携带队友）。", S("BlinkRandom", radius=12))],
         visual="蓝紫色多节脊椎骨形机械植入体，每一节之间跳跃着闪烁的空间裂隙电弧", colors=((110, 80, 255), (120, 230, 255))),
    dict(suffix="TitanAegisHeart", name="泰坦守护炉心", part="Heart", part_cn="心脏", minRank=6,
         desc="以心脏为核心驱动的守护炉心。被动光环：持续给自身与周围 8 格队友维持「炉心微力场」（承伤降低 8%，离开范围后 10 秒内逐渐消失）。主动「炉心过载」赋予周围 12 格队友 25 秒「泰坦守护力场」（承伤降低 30%）。主动共享池 3 次，不自动回充，能量结晶×5 充 1 次。",
         ext=dict(maxCharges=3, rechargeTicks=0, rechargeThing="MMT_EnergyCrystal", rechargeItemCount=5, rechargeAmount=1,
                  auraBuffRadius=8, auraBuffHediff="MMT_Buff_AuraMinor", auraBuffDurationTicks=600),
         actions=[Act("炉心过载", "自身与周围 12 格队友获得 25 秒强减伤力场（承伤降低 30%）。", S("BuffAround", radius=12, hediffDef="MMT_Buff_TitanAegis", intParam=1500))],
         visual="赤金与熔岩橙色的机械心脏炉心，外部包裹厚重泰坦装甲瓣与环形散热片", colors=((235, 110, 40), (255, 215, 90))),
    dict(suffix="ClimateDomeCore", name="生态穹顶核心", part="Torso", part_cn="躯干", minRank=6,
         desc="环境适应与局部天象控制核心：被动舒适温度下限 -15℃、上限 +15℃。主动双按钮共用 3 次池（每 2 天回充 1 次）：「驱散天灾」终止热浪/寒潮/日蚀/耀斑/毒气沉降/火山冬天/闪雷风暴并切换晴朗；「祈雨」立即切换本图天气为降雨。",
         stageOffsets={"ComfyTemperatureMin": -15, "ComfyTemperatureMax": 15},
         ext=dict(maxCharges=3, rechargeTicks=120000),
         actions=[
             Act("驱散天灾", "驱散本图常见恶性环境条件（热浪、寒潮、日蚀、耀斑、毒雨等）并将天气切换为晴朗。", S("WeatherControl", gameConditions=BAD_WEATHERS, weatherDef="Clear")),
             Act("祈雨唤云", "将本图天气切换为降雨（可用于灭火或配合喜雨作物）。", S("WeatherControl", gameConditions=[], weatherDef="Rain")),
         ],
         visual="透明玻璃穹顶包裹的微缩生态圈植入核心，半边飘着微雨半边洒满阳光，底部是翠绿地表", colors=((80, 200, 220), (180, 255, 140))),
    dict(suffix="NanoforgeCore", name="纳米重构核心", part="Torso", part_cn="躯干", minRank=6,
         desc="微观纳米制造群核心。主动「基地大保养」瞬间修满周围 25 格内所有己方受损建筑耐久，并将自身穿戴/装备的防具与武器耐久全部修满。共享池 3 次，每 3 天回充 1 次。",
         ext=dict(maxCharges=3, rechargeTicks=180000),
         actions=[Act("基地大保养", "瞬间修复周围 25 格己方受损建筑及自身装备耐久至满值。", S("RepairBuildings", radius=25))],
         visual="银灰色精密纳米蜂群机械核心，无数微型六边形纳米机械正从核心涌出修补金属裂纹", colors=((170, 180, 195), (120, 255, 200))),
    dict(suffix="SanguinePump", name="超压造血泵", part="Heart", part_cn="心脏", minRank=6,
         desc="高压造血循环泵：被动持续促进造血与凝血（每 41 秒降低失血与伤口严重度），免疫获取速度 ×1.5。主动「应急输血」立即大幅降低自身失血并削减可愈伤严重度。共享池 3 次，每 2 天回充 1 次。",
         stageFactors={"ImmunityGainSpeed": 1.5}, ext=dict(maxCharges=3, rechargeTicks=120000, bloodPumpTick=True),
         actions=[Act("应急输血", "立即大幅削减自身失血程度（降低 85%）并快速恢复可愈伤。", S("HealPulse", radius=0, floatParam=0.85, mask=0))],
         visual="深红色压力泵式人造心脏，两侧连接银色加压血管管路与发光血氧指示环", colors=((220, 40, 60), (255, 170, 120))),
    dict(suffix="OverclockSpine", name="超频运动脊椎", part="Spine", part_cn="脊椎", minRank=6,
         desc="超频神经传导脊椎。主动「机体超频」赋予自身与周围 6 格队友 60 秒「超凡超频」增益（移速/工作速度 ×1.35，近战命中提升，愈合加快）。共享池 3 次，每 2 天回充 1 次。",
         ext=dict(maxCharges=3, rechargeTicks=120000),
         actions=[Act("机体超频", "自身及周围 6 格队友获得 60 秒移速/工作/近战命中提升的超频增益。", S("BuffAround", radius=6, hediffDef="MMT_Buff_ArchiteSurge", intParam=3600))],
         visual="亮橙色超频芯片与黑色碳纤维脊椎骨节结合体，表面电流纹路正在高速闪烁", colors=((255, 130, 30), (255, 235, 120))),
    dict(suffix="DominationPulseCore", name="支配脉冲核心", part="Brain", part_cn="脑部", minRank=6,
         desc="精神支配脉冲发生器。主动「混乱风暴」影响周围 10 格敌人：非 Boss 敌人有 50% 概率陷入狂暴互殴、其余强制眩晕 4 秒；Boss 抵抗狂暴改为短眩晕 1.5 秒。共享池 3 次，每 3 天回充 1 次（周围无敌方目标时不消耗次数）。",
         ext=dict(maxCharges=3, rechargeTicks=180000),
         actions=[Act("混乱风暴", "周围 10 格普通敌人 50% 狂暴互殴或眩晕 4 秒，Boss 改为短眩晕 1.5 秒。", S("CrowdControl", radius=10, floatParam=0.5, intParam=240, intParam2=90))],
         visual="紫黑色尖刺灵能皇冠形脑域核心，中心眼球状晶石放射出扭曲心智的紫色波纹", colors=((160, 50, 220), (255, 90, 180))),
    dict(suffix="StasisFieldEmitter", name="时滞力场发生器", part="Torso", part_cn="躯干", minRank=6,
         desc="局部时间迟滞力场发生器。主动「局部时停」强制周围 10 格敌人眩晕 5 秒（Boss 抗性强仅眩晕 2.5 秒），纯定身不引发狂暴。共享池 2 次，每 4 天回充 1 次（周围无敌方目标时不消耗次数）。",
         ext=dict(maxCharges=2, rechargeTicks=240000),
         actions=[Act("局部时停", "使周围 10 格敌人定身眩晕 5 秒（Boss 为 2.5 秒），纯控制不狂暴。", S("CrowdControl", radius=10, floatParam=0, intParam=300, intParam2=150))],
         visual="青铜沙漏与银色时钟齿轮嵌套在圆柱力场环中的核心，蓝色时间凝滞光环向外扩散", colors=((90, 200, 255), (230, 190, 100))),
    dict(suffix="EMPDisruptorCore", name="电磁震荡核心", part="Torso", part_cn="躯干", minRank=6,
         desc="高能电磁脉冲发生核心。主动「电磁脉冲爆发」以自身为中心释放半径 12 格 EMP 冲击（对机械体与电子设备毁灭性，对生物安全无火焰伤害），并使范围内敌方机械体额外瘫痪眩晕 5 秒。共享池 3 次，每 3 天回充 1 次。",
         ext=dict(maxCharges=3, rechargeTicks=180000),
         actions=[Act("电磁脉冲爆发", "释放半径 12 格 EMP 冲击波并额外瘫痪范围内敌方机械体 5 秒（不伤血肉之躯）。", S("EmpPulse", radius=12, intParam=1500, intParam2=300, damageDef="EMP"))],
         visual="蓝白高压电浆球核心环绕四根铜线圈电极，刺眼的蓝白电弧在电极之间爆裂跳跃", colors=((50, 160, 255), (190, 245, 255))),
    dict(suffix="MagneticRetrieverCore", name="磁力收纳核心", part="Torso", part_cn="躯干", minRank=6,
         desc="强磁场牵引收纳核心。主动「磁力牵引」将周围 20 格内地面所有散落物品瞬间聚拢到使用者脚下（战场舔包与打扫仓库神器）。共享池 4 次，每 1 天回充 1 次（无物品可拉时不扣次数）。",
         ext=dict(maxCharges=4, rechargeTicks=60000),
         actions=[Act("磁力牵引", "将周围 20 格地面散落物品全部聚拢到自身所在格附近。", S("MagnetPull", radius=20))],
         visual="U 形红银双色超强磁石核心，周围金属零件、武器与资源块正被磁力光束吸向中心", colors=((235, 70, 60), (200, 210, 225))),
    dict(suffix="NeuralSkillInjector", name="神经灌注芯片", part="Brain", part_cn="脑部", minRank=6,
         desc="超凡知识灌注脑机芯片。主动「知识灌注」直接向植入者意识中灌注 8000 点历练经验（用于 MMT 历练升级与历练点体系）。共享池 2 次，每 7 天回充 1 次。",
         ext=dict(maxCharges=2, rechargeTicks=420000),
         actions=[Act("知识灌注", "立即向植入者注入 8000 点历练经验（受 MMT 历练体系规则管理）。", S("GrantProgressXp", radius=0, intParam=8000))],
         visual="黑金芯片底座上悬浮着打开的发光书籍与数据流页面，无数金色符文流入脑部神经接口", colors=((255, 195, 50), (110, 190, 255))),
    dict(suffix="AutoMedRegenerator", name="纳米医疗核心", part="Heart", part_cn="心脏", minRank=6,
         desc="心脏级医疗纳米母巢。主动「纳米群疗」深度治疗自身与周围 6 格内队友（削减 60% 失血与可愈伤严重度），并附加 2 小时愈合加速增益（伤口愈合 ×3、免疫 ×2）。共享池 2 次，每 4 天回充 1 次。",
         ext=dict(maxCharges=2, rechargeTicks=240000),
         actions=[Act("纳米群疗", "自身与周围 6 格队友恢复 60% 失血/可愈伤严重度，并获得 2 小时愈合加速增益。", S("HealPulse", radius=6, floatParam=0.6, hediffDef="MMT_Buff_NanoHeal", intParam2=5000, mask=0))],
         visual="珍珠白与荧光绿十字标志的纳米医疗核心，圆润医疗胶囊状外壳展开露出绿色生命光轮", colors=((70, 230, 140), (245, 250, 245))),
    dict(suffix="ThornReflectorShell", name="棱镜反伤甲", part="Torso", part_cn="躯干", minRank=6,
         desc="纯被动植入反射甲壳：自然利刃与钝器护甲各 +0.06；植入者受到攻击造成实际伤害时，将其中 35%（单次上限 120 点）以原伤害类型反弹给攻击者（带防互弹保护，不会与敌方反伤陷入死循环）。",
         stageOffsets={"ArmorRating_Sharp": 0.06, "ArmorRating_Blunt": 0.06},
         ext=dict(reflectFraction=0.35), actions=[],
         visual="彩虹棱镜切面构成的晶体胸甲核心，尖锐棱面反射出耀眼折光与向外弹射的能量光束", colors=((190, 150, 255), (120, 240, 255))),
    dict(suffix="OrbitalStrikeUplink", name="天基打击信标", part="Brain", part_cn="脑部", minRank=7,
         desc="SS 级天基轨道武器上行链路。主动「轨道裁决」自动锁定当前地图距离自身至少 8 格以外的敌人位置降下 4 处轨道能量轰炸（每处半径 5 格、高爆伤害，自动避让自己周围近身区，不误伤自己）。共享池 3 次，不自动回充，能量结晶×6 充 1 次。",
         ext=dict(maxCharges=3, rechargeTicks=0, rechargeThing="MMT_EnergyCrystal", rechargeItemCount=6, rechargeAmount=1),
         actions=[Act("轨道裁决", "自动选择 4 个距离自己 8 格以外的敌方目标位置降下天基轰炸（自动避开自身近身安全区）。", S("OrbitalStrike", intParam=4, radius=5, intParam2=55, floatParam=8, damageDef="Bomb"))],
         visual="黑曜石与赤红金边卫星接收锅形脑部信标，顶部一束猩红激光直指苍穹，天空回响着轨道准星光环", colors=((220, 50, 60), (255, 190, 80))),
]


def build_implant_items_xml() -> bytes:
    root = new_root()
    for im in IMPLANTS:
        s = im["suffix"]
        min_rank = im.get("minRank", 6)
        el = sub(root, "ThingDef", ParentName="MMT_BodyPartBase")
        sub(el, "defName", f"MMT_Implant_{s}")
        sub(el, "label", im["name"])
        sub(el, "description", f"{im['desc']}\n\n安装：通过原版医疗手术「安装{im['name']}」在目标 Human 的{im['part_cn']}植入（耗材：药品×1 + 本植入物×1，无需研究解锁）。\n取出：在健康手术面板选择「移除{im['name']}」，取出后自动归还本物品，可移植给他人。\n\n本物品不可制造、不可交易获取。")
        sub(el, "techLevel", "Spacer")
        tc = sub(el, "thingCategories")
        sub(tc, "li", "BodyPartsBionic")
        sub(el, "tradeability", "None")
        sb = sub(el, "statBases")
        for k, v in [("MarketValue", 3000), ("Mass", 0.8), ("MaxHitPoints", 90), ("DeteriorationRate", 0)]:
            sub(sb, k, v)
        gd = sub(el, "graphicData")
        sub(gd, "texPath", f"{TEX_REL}/Implants/{s}")
        sub(gd, "graphicClass", "Graphic_Single")
        sub(gd, "drawSize", 0.85)

        mods = sub(el, "modExtensions")
        ext = sub(mods, "li", Class="MyModeTest.MMTCollectibleExtension")
        sub(ext, "collectibleKind", 2)
        sub(ext, "minRank", min_rank)
        w = 0.4 if min_rank >= 7 else 1.0
        for k in ("enemyWeight", "eliteWeight", "bossWeight", "dungeonWeight", "mazeWeight", "worldBossWeight", "armoryWeight"):
            sub(ext, k, w)
    return to_xml_bytes(root)


def build_implant_hediffs_xml() -> bytes:
    root = new_root()
    for im in IMPLANTS:
        s = im["suffix"]
        h = sub(root, "HediffDef")
        sub(h, "defName", f"MMT_Hediff_Implant_{s}")
        sub(h, "label", im["name"])
        sub(h, "labelNoun", im["name"])
        sub(h, "description", im["desc"])
        sub(h, "hediffClass", "MyModeTest.Hediff_ArchiteImplant")
        sub(h, "defaultLabelColor", "(0.45, 0.85, 1)")
        sub(h, "isBad", "false")
        sub(h, "spawnThingOnRemoved", f"MMT_Implant_{s}")
        sub(h, "priceImpact", "true")
        stages = sub(h, "stages")
        li = sub(stages, "li")
        sub(li, "minSeverity", 0)
        write_stat_box(li, "statOffsets", im.get("stageOffsets"))
        write_stat_box(li, "statFactors", im.get("stageFactors"))
        ext_xml(h, "MyModeTest.ArchiteImplantExtension", im.get("ext", {}), im.get("actions", []), f"{TEX_REL}/Implants/{s}")
    return to_xml_bytes(root)


def build_implant_recipes_xml() -> bytes:
    root = new_root()
    for im in IMPLANTS:
        s = im["suffix"]
        name = im["name"]
        r = sub(root, "RecipeDef", ParentName="SurgeryInstallImplantBase")
        sub(r, "defName", f"MMT_InstallImplant_{s}")
        sub(r, "label", f"安装{name}")
        sub(r, "description", f"在{im['part_cn']}植入超凡植入物「{name}」。")
        sub(r, "jobString", f"正在安装{name}。")
        sub(r, "workAmount", 3500)
        sub(r, "surgerySuccessChanceFactor", 1.25)
        sk = sub(r, "skillRequirements")
        sub(sk, "Medicine", 8)
        ing = sub(r, "ingredients")
        i1 = sub(ing, "li")
        f1 = sub(i1, "filter")
        cats = sub(f1, "categories")
        sub(cats, "li", "Medicine")
        sub(i1, "count", 1)
        i2 = sub(ing, "li")
        f2 = sub(i2, "filter")
        tds = sub(f2, "thingDefs")
        sub(tds, "li", f"MMT_Implant_{s}")
        sub(i2, "count", 1)
        ffix = sub(r, "fixedIngredientFilter")
        fcats = sub(ffix, "categories")
        sub(fcats, "li", "Medicine")
        ftds = sub(ffix, "thingDefs")
        sub(ftds, "li", f"MMT_Implant_{s}")
        parts = sub(r, "appliedOnFixedBodyParts")
        sub(parts, "li", im["part"])
        sub(r, "addsHediff", f"MMT_Hediff_Implant_{s}")

        rr = sub(root, "RecipeDef", ParentName="SurgeryRemoveImplantBase")
        sub(rr, "defName", f"MMT_RemoveImplant_{s}")
        sub(rr, "label", f"移除{name}")
        sub(rr, "description", f"从{im['part_cn']}取出超凡植入物「{name}」，完好归还植入物物品。")
        sub(rr, "jobString", f"正在取出{name}。")
        sub(rr, "workAmount", 2500)
        sk2 = sub(rr, "skillRequirements")
        sub(sk2, "Medicine", 6)
        sub(rr, "removesHediff", f"MMT_Hediff_Implant_{s}")
    return to_xml_bytes(root)


# ==================== 20 特殊圣物 + 2 圣物线索 ====================

RELICS = [
    # ---- 普通池 relicTier=1（12 件，线索寻宝 1 阶段） ----
    dict(suffix="FeastChalice", name="丰饶圣杯", relicTier=1, stages=1, guardTier=3, minRank=6,
         desc="镌刻着丰收女神铭文的紫金圣杯，杯中琼浆永不干涸。放在殖民者背包中即可使用主动按钮「全队盛宴」：本图所有己方殖民者饱食、清醒、娱乐三项需求一键全满，清除营养不良与食物中毒，并获得「圣杯盛宴」心情（+16，持续 2 天）。共 4 次，每 3 天自动回充 1 次。",
         ch=dict(maxCharges=4, rechargeTicks=180000),
         actions=[Act("全队盛宴", "本图所有己方殖民者饱食/清醒/娱乐全满，清除营养不良与食物中毒，并获得 +16 心情（2 天）。", S("RefillNeeds", radius=-1, mask=7, thoughtDef="MMT_Thought_Feast"))],
         visual="镶嵌红宝石与翡翠的奢华紫金圣杯，杯口满溢金红色发光美酒，周围环绕麦穗与葡萄藤蔓浮雕", colors=((225, 170, 50), (220, 50, 90))),
    dict(suffix="OneiroPillow", name="梦神星枕", relicTier=1, stages=1, guardTier=3, minRank=6,
         desc="枕中织入了梦神的一缕星辉。主动「安梦疗愈」让周围 20 格内队友清醒值（休息）全部拉满，每人移除最多 3 条负面心情记忆，并获得「星枕安梦」心情（+10，持续 1 天）。共 4 次，每 2 天自动回充 1 次。",
         ch=dict(maxCharges=4, rechargeTicks=120000),
         actions=[Act("安梦疗愈", "周围 20 格队友休息值拉满、各清除最多 3 条负面心情记忆，并获得 +10 美梦心情（1 天）。", Combo(S("RefillNeeds", radius=20, mask=2), S("CleanseMood", radius=20, intParam=3, thoughtDef="MMT_Thought_Dream")))],
         visual="深蓝天鹅绒质地的柔软星纹枕头，表面刺绣银白星座连线，枕角垂落发光星尘流苏", colors=((70, 100, 230), (210, 225, 255))),
    dict(suffix="HomecomingStone", name="归乡圣石", relicTier=1, stages=1, guardTier=3, minRank=6,
         desc="温热的青金色界域之石，与主基地空间永久锚定。①被动免死（放在背包即生效）：携带者遭遇致命一击时共享圣石充能，免除本次死亡、原地半恢复并立即传送回主基地；②主动「归乡庇护」：把自身与周围 10 格内队友一并传回主基地。主动与免死共用 1 次充能，每 10 天自动回充，圣石不碎。",
         ch=dict(maxCharges=1, rechargeTicks=600000, cheatDeathKind=2),
         actions=[Act("归乡庇护", "将自身及周围 10 格内队友跨地图传回己方主基地（与携带者免死共用圣石次数）。", S("TeleportHome", radius=10))],
         visual="青金石质地的古朴心形界域石，表面天然金色纹路勾勒出家园小屋图案，外围环绕青色传送符文环", colors=((40, 170, 180), (255, 215, 100))),
    dict(suffix="FellowshipHorn", name="聚友号角", relicTier=1, stages=1, guardTier=3, minRank=6,
         desc="吹响时能跨越空间回应同伴的白银号角。提供两个主动按钮共用 3 次充能（每 5 天回充 1 次）：「前往队友身边」选择一名队友传送到其身边；「召唤队友前来」把一名队友召唤到自己身边。",
         ch=dict(maxCharges=3, rechargeTicks=300000),
         actions=[
             Act("前往队友身边", "选择一名存活队友，立即跨地图传送至其身边。", S("TeleportToTeammate")),
             Act("召唤队友前来", "选择一名存活队友，立即将其跨地图传送到自己身边。", S("SummonTeammate")),
         ],
         visual="抛光白银与玫瑰金长号角，号身缠绕藤蔓金纹并挂着一枚青蓝色友盟铃铛挂坠", colors=((200, 210, 225), (255, 180, 120))),
    dict(suffix="AegisIdol", name="不灭神像", relicTier=1, stages=1, guardTier=3, minRank=6,
         desc="巴掌大的古代守护神石像，眉心镶嵌不灭神火。被动免死（放在背包即生效）：携带者受到致死一击时取消死亡并原地恢复约一半伤势，随后神像耗损碎裂（一次性消耗品，不可回充）。",
         ch=dict(maxCharges=1, rechargeTicks=0, destroyOnEmpty=True, cheatDeathKind=1), actions=[],
         visual="古朴墨玉与黄金拼接的守护天使神像小雕塑，双手合抱一枚温暖发光的琥珀神火宝珠", colors=((240, 200, 100), (150, 160, 175))),
    dict(suffix="FateDice", name="命运骰子", relicTier=1, stages=1, guardTier=3, minRank=6,
         desc="六面刻满未知符文的晶质骰子，掷出时现实会向随机方向倾斜。主动「命运一掷」从 6 种赐福权重池中随机抽取 1 种（需求全满增益/高阶装备空投/普通圣物线索/结晶碎片礼包/强运超频/稀有矿材空投）。共 6 次，不可回充，6 次掷完后骰子碎裂。",
         ch=dict(maxCharges=6, rechargeTicks=0, destroyOnEmpty=True),
         actions=[Act("命运一掷", "随机掷出命运赐福之一（需求全满、高阶装备、圣物线索、资源礼包、强运超频或稀有矿材）。", RP(1, [
             (20, Combo(S("RefillNeeds", radius=0, mask=7, thoughtDef="MMT_Thought_Euphoria"), S("BuffAround", radius=0, hediffDef="MMT_Buff_ArchiteSurge", intParam=7200))),
             (20, S("DropLoot", intParam=2, intParam2=4, itemEntries=[{"thingDef": "MMT_EnergyCrystal", "min": 15, "max": 25, "chance": 1}])),
             (8, S("DropLoot", itemEntries=[{"thingDef": "MMT_RelicClueCommon", "min": 1, "max": 1, "chance": 1}])),
             (18, S("DropLoot", itemEntries=[
                 {"thingDef": "MMT_EnergyCrystal", "min": 20, "max": 35, "chance": 1},
                 {"thingDef": "MMT_ArchotechShard", "min": 6, "max": 10, "chance": 1},
             ])),
             (12, S("BuffAround", radius=0, hediffDef="MMT_Buff_ArchiteSurge", intParam=18000)),
             (14, S("DropLoot", itemEntries=[
                 {"thingDef": "Plasteel", "min": 40, "max": 60, "chance": 1},
                 {"thingDef": "Uranium", "min": 20, "max": 30, "chance": 1},
                 {"thingDef": "Gold", "min": 30, "max": 50, "chance": 1},
             ])),
         ]))],
         visual="半透明的琥珀晶石二十面/六面魔幻骰子，切面内封存着金、紫、红三色命运光丝，数字被神秘星纹替代", colors=((255, 185, 50), (190, 90, 255))),
    dict(suffix="SunForgeCore", name="日冕核心", relicTier=1, stages=1, guardTier=3, minRank=6,
         desc="微缩恒星表层凝聚的炽热日冕核心。主动「日冕风暴」自动锁定距离自身至少 8 格以外的敌人位置降下 3 处耀斑爆炸（自动避开近身安全区，不误伤自己）。共 5 次，不自动回充，消耗 能量结晶×4 充 1 次。",
         ch=dict(maxCharges=5, rechargeTicks=0, rechargeThing="MMT_EnergyCrystal", rechargeItemCount=4, rechargeAmount=1),
         actions=[Act("日冕风暴", "在距离自己 8 格以外的敌人处降下 3 处耀斑轰炸（自动避开自身周围安全区）。", S("OrbitalStrike", intParam=3, radius=5, intParam2=50, floatParam=8, damageDef="Bomb"))],
         visual="炽白核心被金红色日冕火环包裹的恒星碎片球体，表面喷涌出小型耀斑与日珥火舌", colors=((255, 200, 60), (255, 90, 30))),
    dict(suffix="VerdantCornucopia", name="翠神丰穰角", relicTier=1, stages=1, guardTier=3, minRank=6,
         desc="山羊角形的翡翠丰收号角，盛满自然生命力。主动「万物生长」将本图所有种植区作物瞬间催熟至可收获状态（成长度拉满）。共 4 次，每 4 天自动回充 1 次。",
         ch=dict(maxCharges=4, rechargeTicks=240000),
         actions=[Act("万物生长", "将当前地图种植区内所有作物催熟至 100% 可收获状态。", S("GrowCrops", radius=0))],
         visual="翠玉与黄金螺旋雕琢的丰收羊角，角口溢出饱满麦穗、葡萄、南瓜与闪烁绿光的新芽", colors=((50, 210, 100), (245, 205, 80))),
    dict(suffix="BottledAurora", name="极光瓶", relicTier=1, stages=1, guardTier=3, minRank=6,
         desc="瓶中封存着极地天空最绚丽的一段极光。主动「极光祝福」驱散热浪/寒潮/日蚀/火山冬天/毒雨并切换晴朗天气，同时让本图所有殖民者清除最多 2 条负面记忆、获得「极光祝福」心情（+12，2 天）与焕醒增益。共 3 次，每 4 天回充 1 次。",
         ch=dict(maxCharges=3, rechargeTicks=240000),
         actions=[Act("极光祝福", "驱散常见恶性天气切为晴朗，本图全体殖民者清除最多 2 条负心情、获得 +12 极光心情与焕醒增益。", Combo(
             S("WeatherControl", gameConditions=BAD_WEATHERS, weatherDef="Clear"),
             S("CleanseMood", radius=-1, intParam=2, thoughtDef="MMT_Thought_Aurora"),
             S("BuffAround", radius=-1, hediffDef="MMT_Buff_WakeRefresh", intParam=18000),
         ))],
         visual="精雕水晶玻璃瓶中封存着流动的翠绿与紫色极光光带，瓶塞为银色雪花造型并飘散细小冰晶", colors=((60, 240, 170), (170, 100, 255))),
    dict(suffix="PhilosopherStoneShard", name="贤者之石碎片", relicTier=1, stages=1, guardTier=3, minRank=6,
         desc="贤者之石崩落的一角，足以点铁成金。主动「点石成金」将背包与周围 8 格地面的钢铁堆转化（每 150 钢铁炼成一次，单次最多转化 16 次），随机炼成玻璃钢、黄金、铀或生化铁。共 3 次，每 2 天自动回充 1 次。",
         ch=dict(maxCharges=3, rechargeTicks=120000),
         actions=[Act("点石成金", "把背包与周围 8 格的钢铁按 150:1 转化为玻璃钢/黄金/铀/生化铁（单次上限 16 次炼化）。", S("TransmuteNearby", thingDef="Steel", intParam=150, radius=8, itemEntries=[
             {"thingDef": "Plasteel", "min": 15, "max": 25},
             {"thingDef": "Gold", "min": 20, "max": 40},
             {"thingDef": "Uranium", "min": 8, "max": 16},
             {"thingDef": "Bioferrite", "min": 8, "max": 15},
         ]))],
         visual="不规则切割的深红宝石贤者之石，内部闪耀金红两色炼金火焰与复杂的几何铭文刻痕", colors=((220, 30, 60), (255, 200, 60))),
    dict(suffix="MigratoryBell", name="迁徙圣钟", relicTier=1, stages=1, guardTier=3, minRank=6,
         desc="古朴青铜小钟，钟鸣能打开一条疏散伤员的绿色通道。主动「伤员庇护」将当前地图上所有处于倒地或重伤（健康度低于 50%）的己方殖民者立即跨地图传送回己方主基地救治。共 2 次，每 6 天自动回充 1 次（无重伤员时不消耗次数）。",
         ch=dict(maxCharges=2, rechargeTicks=360000),
         actions=[Act("伤员庇护", "立即把本图所有倒地或重伤（健康度<50%）的己方殖民者传回主基地。", S("TeleportInjuredHome", radius=0))],
         visual="刻满归乡符文的青铜古钟，钟身悬挂翠绿玉佩，钟口溢出一圈柔和的白绿治愈音波", colors=((70, 170, 130), (215, 185, 100))),
    dict(suffix="ScholarTome", name="先贤智慧圣典", relicTier=1, stages=1, guardTier=3, minRank=6,
         desc="记载着超凡者毕生知识的鎏金古籍。主动「开悟传承」让周围 15 格内己方殖民者每人获得 6000 点历练经验灌注，并清除最多 3 条负面心情记忆、附加「超凡顿悟」心情（+12，2 天）。共 3 次，每 5 天自动回充 1 次。",
         ch=dict(maxCharges=3, rechargeTicks=300000),
         actions=[Act("开悟传承", "周围 15 格队友每人获得 6000 历练经验、清除最多 3 条负心情并获得 +12 顿悟心情。", Combo(
             S("GrantProgressXp", radius=15, intParam=6000),
             S("CleanseMood", radius=15, intParam=3, thoughtDef="MMT_Thought_Epiphany"),
         ))],
         visual="深蓝皮革封面烫金浮雕的厚重圣典，书页无风自动翻开并升起金色文字符号光流", colors=((50, 90, 210), (255, 215, 100))),

    # ---- 远古池 relicTier=2（8 件，线索寻宝 2 阶段） ----
    dict(suffix="AeonHourglass", name="永恒沙漏", relicTier=2, stages=2, guardTier=4, minRank=6,
         desc="沙漏中流的不是沙，而是被凝住的时间。主动「时隙回溯领域」让周围 20 格队友三需求全满、深度治疗（削减 70% 失血与可愈伤严重度）、清除全部负面心情记忆，并获得 25 秒泰坦守护力场。共 1 次，每 15 天自动回充，不毁。",
         ch=dict(maxCharges=1, rechargeTicks=900000),
         actions=[Act("时隙回溯领域", "周围 20 格队友需求全满、恢复 70% 伤势失血、清空负面记忆并获得 25 秒强减伤力场。", Combo(
             S("RefillNeeds", radius=20, mask=7),
             S("HealPulse", radius=20, floatParam=0.7, mask=0),
             S("CleanseMood", radius=20, intParam=0),
             S("BuffAround", radius=20, hediffDef="MMT_Buff_TitanAegis", intParam=1500),
         ))],
         visual="秘银与蓝金框架的华丽沙漏，上下球体中悬浮着银色星沙与时间齿轮符文，周围时光涟漪静止", colors=((80, 170, 255), (255, 215, 120))),
    dict(suffix="AncientStarCompass", name="远古星盘", relicTier=2, stages=2, guardTier=4, minRank=6,
         desc="刻满未知星域坐标的青铜星盘。主动「星盘秘库」在世界地图上立即生成一座 V 档构成的远古秘宝库据点（守卫森严、宝库丰厚），在使用者周围空投 2 件高阶强化装备与能量结晶贺礼，并在信件中附坐标跳转；星盘随后耗尽碎裂。一次性（1 次，不回充）。",
         ch=dict(maxCharges=1, rechargeTicks=0, destroyOnEmpty=True),
         actions=[Act("星盘秘库", "在世界地图生成一座 V 档秘宝库据点（附坐标信件），现场空投高阶装备贺礼，星盘随后碎裂。", S("OpenStarVault", stringParam="MMT_SitePart_RelicSanctum", intParam=5, floatParam=2.2))],
         visual="古青铜多层同心圆星盘，刻有金色天体轨道与神秘星宿符文，中央指针发出青色星芒光束", colors=((170, 130, 60), (60, 220, 210))),
    dict(suffix="WorldAnvilFragment", name="世界熔炉碎片", relicTier=2, stages=2, guardTier=4, minRank=6,
         desc="世界初开时锻造炉的一块碎片，蕴含重铸万物的炉火。主动「熔炉重铸」弹出自己穿戴/背包的武器与防具列表，选中一件后执行只升不降的玩家向强化补掷、强化等级提升与满耐久修复。共 3 次，能量结晶×8 充 1 次，不自动回充。",
         ch=dict(maxCharges=3, rechargeTicks=0, rechargeThing="MMT_EnergyCrystal", rechargeItemCount=8, rechargeAmount=1),
         actions=[Act("熔炉重铸", "选择自身穿戴或背包中的一件武器/防具，执行只升不降强化重铸并修满耐久。", S("UpgradeEquipment", intParam=7))],
         visual="暗红熔岩纹路流淌的黑铁砧块碎片，顶部一簇永不熄灭的蓝金锻造神火熊熊燃烧", colors=((80, 80, 95), (255, 120, 40))),
    dict(suffix="CrownOfCommand", name="统御王冠", relicTier=2, stages=2, guardTier=4, minRank=6,
         desc="远古帝王的灵能王冠，仍残留着号令众生的威压。主动「王者号令」让周围 15 格敌人陷入混乱（60% 狂暴、其余眩晕 3 秒，Boss 短晕 1.5 秒），并赋予周围 12 格队友 30 秒「统御威光」增益（移速/工作/近战闪避提升）。共 4 次，每 2 天回充 1 次。",
         ch=dict(maxCharges=4, rechargeTicks=120000),
         actions=[Act("王者号令", "压制周围 15 格敌人（狂暴/眩晕），并为周围 12 格队友附加 30 秒统御威光增益。", Combo(
             S("CrowdControl", radius=15, floatParam=0.6, intParam=180, intParam2=90),
             S("BuffAround", radius=12, hediffDef="MMT_Buff_CrownCommand", intParam=1800),
         ))],
         visual="黑金尖刺帝王王冠，镶嵌七颗深紫灵能宝石，冠顶悬浮一枚威严的金紫双环王权宝珠", colors=((120, 60, 190), (240, 195, 80))),
    dict(suffix="VaultOfHeavenRelic", name="天穹宝库罗盘", relicTier=2, stages=2, guardTier=4, minRank=6,
         desc="能沟通天穹秘藏宝库的空间罗盘。主动「神赐空投」立即在使用者周围空投一批豪华补给（3 件 Band5 大师/传奇强化装备、能量结晶、远古碎晶、凭证碎片，概率附赠远古数据核心与初级凭证；不含圣物与圣物线索，杜绝无限滚圣物）。共 2 次，每 10 天自动回充 1 次。",
         ch=dict(maxCharges=2, rechargeTicks=600000),
         actions=[Act("神赐空投", "立即空投豪华补给：3 件高阶强化装备 + 结晶/碎晶/凭证碎片等（绝不掉圣物或线索）。", S("DropLoot", intParam=3, intParam2=5, itemEntries=[
             {"thingDef": "MMT_EnergyCrystal", "min": 15, "max": 25, "chance": 1},
             {"thingDef": "MMT_ArchotechShard", "min": 8, "max": 15, "chance": 1},
             {"thingDef": "MMT_AncientDatacore", "min": 1, "max": 2, "chance": 0.8},
             {"thingDef": "MMT_ClassToken", "min": 1, "max": 1, "chance": 0.5},
             {"thingDef": "MMT_ClassTokenFragment", "min": 3, "max": 5, "chance": 1},
         ]))],
         visual="白金圆盘罗盘镶嵌天蓝色空间水晶指针，四周展开的光环中落下装着宝箱的金色空投光柱", colors=((70, 180, 255), (255, 225, 140))),
    dict(suffix="PandoraHeart", name="潘多拉魔核", relicTier=2, stages=2, guardTier=4, minRank=6,
         desc="封存着古老邪神与神明赐福双重回响的禁忌魔核。主动「无差别许愿」掷一次命运：约 85% 权重为超级赐福（全队大补/团队治疗/全员灵感/巨额历练经验/豪华装备/稀有矿材），约 15% 权重为轻微反噬（使用者短暂眩晕并附带 1 天 -10 心情反噬，不销毁随身物品）。共 5 次，不可回充，耗尽碎裂。",
         ch=dict(maxCharges=5, rechargeTicks=0, destroyOnEmpty=True),
         actions=[Act("无差别许愿", "85% 超级赐福 / 15% 轻微反噬（仅眩晕+心情，不毁物品）。每次消耗 1 次，共 5 次耗尽即碎。", RP(1, [
             (20, S("RefillNeeds", radius=-1, mask=7, thoughtDef="MMT_Thought_Euphoria")),
             (18, Combo(S("HealPulse", radius=-1, floatParam=0.85, mask=0), S("BuffAround", radius=-1, hediffDef="MMT_Buff_NanoHeal", intParam=9000))),
             (12, S("GrantInspiration", radius=-1, thoughtDef="MMT_Thought_Epiphany")),
             (12, S("GrantProgressXp", radius=-1, intParam=8000)),
             (13, S("DropLoot", intParam=3, intParam2=5, itemEntries=[{"thingDef": "MMT_EnergyCrystal", "min": 15, "max": 30, "chance": 1}])),
             (10, S("DropLoot", itemEntries=[
                 {"thingDef": "Plasteel", "min": 60, "max": 100, "chance": 1},
                 {"thingDef": "Gold", "min": 40, "max": 80, "chance": 1},
                 {"thingDef": "MMT_AncientDatacore", "min": 1, "max": 3, "chance": 1},
             ])),
             (8, S("StunSelf", intParam=180, thoughtDef="MMT_Thought_PandoraBacklash")),
             (7, S("StunSelf", intParam=90, thoughtDef="MMT_Thought_PandoraBacklash")),
         ]))],
         visual="黑紫色心脏形魔核被封在破裂的金色封印环中，一半散发圣洁白光一半涌出紫黑雾气与触须状暗影", colors=((90, 30, 130), (255, 215, 120))),
    dict(suffix="OuroborosRing", name="衔尾蛇指环", relicTier=2, stages=2, guardTier=4, minRank=7,
         desc="SS 级永劫圣物，黄金衔尾蛇首尾相衔生生不息。被动免死（放在背包即生效）：携带者致命伤害被取消并原地完全恢复（满状态涅槃），指环不碎裂；共享 1 次充能，每 7 天自动回充，冷却结束再次生效。",
         ch=dict(maxCharges=1, rechargeTicks=420000, cheatDeathKind=3), actions=[],
         visual="黄金与翠玉雕琢的衔尾蛇指环特写，蛇身鳞片镶嵌细密红宝石，中央悬浮一枚翠绿永恒轮回宝珠", colors=((255, 205, 70), (40, 220, 140))),
    dict(suffix="GenesisCradle", name="创世摇篮", relicTier=2, stages=2, guardTier=4, minRank=7,
         desc="SS 级创生神器，内有微缩生命星云。主动「创生神迹」让周围 15 格所有己方队友三需求全满、可愈伤与失血恢复 90%、清空负面心情记忆、每人注入 10000 点历练经验并随机触发灵感。共 1 次，每 30 天自动回充，不毁。",
         ch=dict(maxCharges=1, rechargeTicks=1800000),
         actions=[Act("创生神迹", "周围 15 格队友需求全满、90% 伤势恢复、清空负心情、+10000 历练经验并触发随机灵感。", Combo(
             S("RefillNeeds", radius=15, mask=7),
             S("HealPulse", radius=15, floatParam=0.9, mask=0),
             S("CleanseMood", radius=15, intParam=0),
             S("GrantProgressXp", radius=15, intParam=10000),
             S("GrantInspiration", radius=15),
         ))],
         visual="透明星晶与翡翠光藤编织成的摇篮状神器，摇篮中央悬浮着一颗孕育微缩星云的翠金生命光球", colors=((50, 225, 150), (255, 230, 130))),
]


def relic_ext_dict(r) -> dict:
    return r["ch"]


def build_relics_xml() -> bytes:
    root = new_root()
    b = sub(root, "ThingDef", Name="MMT_RelicBase", Abstract="True")
    sub(b, "thingClass", "ThingWithComps")
    sub(b, "category", "Item")
    sub(b, "drawerType", "MapMeshOnly")
    sub(b, "useHitPoints", "true")
    sub(b, "selectable", "true")
    sub(b, "altitudeLayer", "Item")
    sub(b, "tickerType", "Rare")
    sub(b, "alwaysHaulable", "true")
    sub(b, "stackLimit", 1)
    sub(b, "tradeability", "None")
    sub(b, "tradeNeverStack", "true")
    sb = sub(b, "statBases")
    for k, v in [("MarketValue", 3800), ("MaxHitPoints", 100), ("Mass", 1.2), ("Flammability", 0.2), ("DeteriorationRate", 0)]:
        sub(sb, k, v)
    tc = sub(b, "thingCategories")
    sub(tc, "li", "MMT_CollectibleRelics")
    gd = sub(b, "graphicData")
    sub(gd, "graphicClass", "Graphic_Single")
    sub(gd, "drawSize", 0.85)

    for r in RELICS:
        s = r["suffix"]
        tier = r["relicTier"]
        ch = r["ch"]
        el = sub(root, "ThingDef", ParentName="MMT_RelicBase")
        sub(el, "defName", f"MMT_Relic_{s}")
        sub(el, "label", r["name"])
        pool_name = "普通圣物池（普通圣物线索寻宝 1 阶段）" if tier == 1 else "远古圣物池（远古圣物线索寻宝 2 阶段）"
        sub(el, "description", f"{r['desc']}\n\n所属卡池：{pool_name}。获得方式：不可制造，通过对应圣物线索寻宝任务获取。")
        gd2 = sub(el, "graphicData")
        sub(gd2, "texPath", f"{TEX_REL}/Relics/{s}")
        sub(gd2, "graphicClass", "Graphic_Single")
        sub(gd2, "drawSize", 0.85)
        comps = sub(el, "comps")
        sub(comps, "li", Class="CompProperties_Forbiddable")
        cc = sub(comps, "li", Class="MyModeTest.CompProperties_ArchiteCharges")
        sub(cc, "maxCharges", ch.get("maxCharges", 0))
        sub(cc, "rechargeTicks", ch.get("rechargeTicks", 0))
        sub(cc, "destroyOnEmpty", ch.get("destroyOnEmpty", False))
        if ch.get("rechargeThing"):
            sub(cc, "rechargeThing", ch["rechargeThing"])
        if "rechargeItemCount" in ch:
            sub(cc, "rechargeItemCount", ch["rechargeItemCount"])
        if "rechargeAmount" in ch:
            sub(cc, "rechargeAmount", ch["rechargeAmount"])

        mods = sub(el, "modExtensions")
        ext = sub(mods, "li", Class="MyModeTest.MMTCollectibleExtension")
        sub(ext, "collectibleKind", 3)
        sub(ext, "minRank", r.get("minRank", 6))
        sub(ext, "relicTier", tier)
        sub(ext, "questWeight", 1)
        sub(ext, "stages", r["stages"])
        sub(ext, "guardTier", r["guardTier"])
        sub(ext, "guardThreatFactor", 1.35 if tier == 1 else 1.65)
        sub(ext, "maxCharges", ch.get("maxCharges", 0))
        sub(ext, "rechargeTicks", ch.get("rechargeTicks", 0))
        if ch.get("rechargeThing"):
            sub(ext, "rechargeThing", ch["rechargeThing"])
        if ch.get("cheatDeathKind"):
            sub(ext, "cheatDeathKind", ch["cheatDeathKind"])
        if r.get("actions"):
            # 圣物动作图标默认用圣物自身图标
            for a in r["actions"]:
                a.setdefault("iconPath", f"{TEX_REL}/Relics/{s}")
            write_actions(ext, r["actions"])

    # 2 个圣物线索
    for tier, dn, name, desc, colors, visual in [
        (1, "MMT_RelicClueCommon", "圣物线索", "记载着普通圣物（12 件普通圣物池之一）封印坐标的加密残卷。\n\n使用：点击使用并确认解读。解读后开启专属寻宝任务（1 阶段外围圣所或直接圣所），前往世界地图目标圣所清剿守卫并取回圣物。普通池为 12 件 relicTier=1 的圣物。\n\n门槛：需殖民地当前 EDL 位阶达到 S 级才能解读；低于 S、关闭寻宝开关、任务池为空或地图生成失败时均不消耗线索。线索本身稀有掉落自 Boss、精英、敌人、副本宝库、迷宫 BOSS 层、世界 Boss 与命运骰子。", ((215, 180, 100), (90, 200, 220)), "一卷泛黄的古老羊皮卷轴，边缘用金线缝合，摊开处绘制着发光青色圣所星图与红色叉号标记"),
        (2, "MMT_RelicClueAncient", "远古圣物线索", "记载着远古圣物（8 件远古圣物池之一，含部分 SS 级隐藏圣物）坐标的星金密文碑片。\n\n使用：点击使用并确认解读。解读后开启两阶段寻宝任务：先清剿外围封印圣所解锁最终圣所坐标，再在最终圣所清剿守卫并拾取圣物完成任务（限时 45 天，普通线索为 30 天）。\n\n门槛：需殖民地当前 EDL 位阶达到 S 级才能解读；若抽中 SS 级圣物需殖民地 EDL 达到 SS 才会进入抽取池。低于 S、关闭寻宝开关或生成失败均不消耗线索。线索稀有掉落自 SS/S Boss、远古军械库（保底 1 个）、迷宫 BOSS 层（30 层以上概率提升）、副本宝库与世界 Boss。", ((255, 215, 90), (180, 80, 255)), "黑曜石材质的古碑残片，表面浮刻紫金双色古老星图铭文，背面嵌着一枚发光的远古钥匙晶体"),
    ]:
        el = sub(root, "ThingDef", ParentName="MMT_RelicBase")
        sub(el, "defName", dn)
        sub(el, "label", name)
        sub(el, "description", desc)
        sub(el, "stackLimit", 20)
        sub(el, "drawGUIOverlay", "true")
        sub(el, "tickerType", "Never")
        sub(el, "tradeNeverStack", "false")
        tc = sub(el, "thingCategories")
        sub(tc, "li", "ItemsMisc")
        gd2 = sub(el, "graphicData")
        sub(gd2, "texPath", f"{TEX_REL}/Relics/{dn}")
        sub(gd2, "graphicClass", "Graphic_Single")
        sub(gd2, "drawSize", 0.85)
        comps = sub(el, "comps")
        sub(comps, "li", Class="CompProperties_Forbiddable")
        us = sub(comps, "li", Class="CompProperties_Usable")
        sub(us, "useJob", "UseItem")
        sub(us, "useLabel", f"解读{name}")
        sub(us, "useDuration", 60)
        sub(us, "showUseGizmo", "true")
        uc = sub(comps, "li", Class="MyModeTest.CompProperties_UseEffectRelicClue")
        sub(uc, "relicTier", tier)
        mods = sub(el, "modExtensions")
        ext = sub(mods, "li", Class="MyModeTest.MMTCollectibleExtension")
        sub(ext, "collectibleKind", 4)
        sub(ext, "minRank", 6)

    return to_xml_bytes(root)


CLUE_META = [
    dict(dn="MMT_RelicClueCommon", name="圣物线索", tier=1,
         visual="一卷泛黄的古老羊皮卷轴，边缘用金线缝合，摊开处绘制着发光青色圣所星图与红色叉号标记",
         colors=((215, 180, 100), (90, 200, 220))),
    dict(dn="MMT_RelicClueAncient", name="远古圣物线索", tier=2,
         visual="黑曜石材质的古碑残片，表面浮刻紫金双色古老星图铭文，背面嵌着一枚发光的远古钥匙晶体",
         colors=((255, 215, 90), (180, 80, 255))),
]

PROMPTS_PATH = "docs/mmt-collectibles-texture-prompts.md"


def _lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def _shade_circle(img, cx, cy, r, c_inner, c_outer, alpha=255):
    draw_img = img
    from PIL import ImageDraw
    d = ImageDraw.Draw(draw_img)
    steps = max(4, int(r))
    for i in range(steps, 0, -1):
        t = 1.0 - i / steps
        col = _lerp(c_outer, c_inner, min(1.0, t * 1.2))
        rr = r * i / steps
        d.ellipse((cx - rr, cy - rr, cx + rr, cy + rr), fill=col + (alpha,))


def render_placeholder_png(rel_no_ext: str, kind: str, colors, seed_idx: int, sub_kind: int = 0) -> bytes:
    from PIL import Image, ImageDraw

    S = 256
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    c1, c2 = colors
    cx, cy = 128, 128

    # 底部柔光
    for r in range(108, 70, -4):
        a = int(50 * (1 - (r - 70) / 38))
        ImageDraw.Draw(img).ellipse((cx - r, cy - r, cx + r, cy + r), fill=c1 + (max(0, a),))

    d = ImageDraw.Draw(img)
    gold = (235, 205, 120, 255)
    dark = (35, 38, 52, 255)

    if kind == "gene":
        # 晶体球 + 双螺旋基因链
        _shade_circle(img, cx, cy, 74, _lerp(c1, (255, 255, 255), 0.35), tuple(max(0, int(v * 0.45)) for v in c1))
        d.ellipse((cx - 76, cy - 76, cx + 76, cy + 76), outline=c2 + (230,), width=5)
        for side in (-1, 1):
            pts = []
            for t in range(0, 65):
                ang = t / 64.0 * math.pi * 2.2
                x = cx + int(math.sin(ang + (0 if side == 1 else math.pi)) * 36)
                y = cy - 58 + t * 2
                pts.append((x, y))
            d.line(pts, fill=c2 + (255,), width=7)
        for t in range(0, 7):
            yy = cy - 48 + t * 16
            span = int(abs(math.cos(t * 1.1)) * 34)
            d.line((cx - span, yy, cx + span, yy), fill=(255, 245, 210, 220), width=4)
    elif kind == "vial":
        # 玻璃瓶身 + 发光液体 + 金属瓶盖
        body = (74, 62, 182, 204)
        d.rounded_rectangle((body[0] - 4, body[1] - 4, body[2] + 4, body[3] + 4), radius=26, fill=(210, 230, 245, 90), outline=(230, 245, 255, 220), width=5)
        d.rounded_rectangle(body, radius=22, fill=c1 + (230,))
        _shade_circle(img, 118, 140, 38, _lerp(c1, (255, 255, 255), 0.5), c1)
        # 重画瓶底透明叠层感
        d.ellipse((92, 78, 164, 192), fill=None, outline=_lerp(c2, (255, 255, 255), 0.4) + (220,), width=4)
        d.rounded_rectangle((96, 34, 160, 68), radius=8, fill=(190, 195, 210, 255), outline=dark, width=4)
        d.rectangle((102, 66, 154, 80), fill=(110, 115, 130, 255))
        d.line((90, 92, 90, 178), fill=(255, 255, 255, 200), width=7)
        d.polygon([(128, 108), (144, 134), (128, 160), (112, 134)], fill=c2 + (255,))
    elif kind == "implant":
        # 八边形金属芯片 + 引脚 + 能量核心
        pins = [(cx - 8, 22, cx + 8, 50), (cx - 8, 206, cx + 8, 234), (22, cy - 8, 50, cy + 8), (206, cy - 8, 234, cy + 8)]
        for box in pins:
            d.rectangle(box, fill=(185, 195, 210, 255), outline=dark, width=3)
        pts = []
        for k in range(8):
            ang = math.pi / 8 + k * math.pi / 4
            pts.append((cx + int(math.cos(ang) * 82), cy + int(math.sin(ang) * 82)))
        d.polygon(pts, fill=(75, 82, 98, 255), outline=gold, width=5)
        inner_pts = [(cx + (p[0] - cx) * 0.78, cy + (p[1] - cy) * 0.78) for p in pts]
        d.polygon(inner_pts, fill=(40, 46, 60, 255), outline=c1 + (255,), width=4)
        _shade_circle(img, cx, cy, 46, _lerp(c2, (255, 255, 255), 0.45), c1)
        d.ellipse((cx - 22, cy - 22, cx + 22, cy + 22), outline=gold, width=4)
    else:
        # 圣物与线索：按 seed_idx 切换徽章轮廓
        motif = (sub_kind or seed_idx) % 8
        if kind == "clue" or motif == 6:
            # 卷轴/碑片
            if kind == "clue" and seed_idx % 2 == 1:
                d.polygon([(68, 60), (184, 50), (196, 190), (60, 202)], fill=(45, 40, 65, 255), outline=c1 + (255,), width=6)
                for k in range(3):
                    yy = 84 + k * 32
                    d.line((84, yy, 172, yy - 4), fill=c2 + (240,), width=6)
                    d.ellipse((118, yy - 10, 138, yy + 10), outline=gold, width=4)
            else:
                d.rounded_rectangle((66, 52, 190, 200), radius=10, fill=(230, 210, 160, 255), outline=(160, 120, 60, 255), width=5)
                d.rounded_rectangle((52, 42, 82, 212), radius=12, fill=(190, 160, 105, 255), outline=(120, 90, 45, 255), width=4)
                d.rounded_rectangle((174, 42, 204, 212), radius=12, fill=(190, 160, 105, 255), outline=(120, 90, 45, 255), width=4)
                d.line((96, 90, 160, 140, 120, 160), fill=c1 + (255,), width=5)
                d.line((138, 134, 162, 158), fill=(210, 40, 40, 255), width=7)
                d.line((162, 134, 138, 158), fill=(210, 40, 40, 255), width=7)
        elif motif == 0:
            # 圣杯/瓶杯
            d.polygon([(76, 52), (180, 52), (164, 118), (92, 118)], fill=c1 + (255,), outline=gold, width=5)
            d.ellipse((72, 44, 184, 68), fill=c2 + (255,), outline=gold, width=4)
            d.rectangle((118, 116, 138, 172), fill=gold)
            d.polygon([(88, 198), (168, 198), (150, 170), (106, 170)], fill=gold)
            d.ellipse((106, 74, 150, 108), fill=c2 + (255,))
        elif motif == 1:
            # 指环/星环
            d.ellipse((54, 66, 202, 214), fill=gold, outline=(130, 90, 25, 255), width=5)
            d.ellipse((86, 96, 170, 184), fill=(30, 35, 50, 0))
            d.ellipse((86, 96, 170, 184), outline=gold, width=10)
            _shade_circle(img, cx, 70, 28, _lerp(c2, (255, 255, 255), 0.4), c2)
        elif motif == 2:
            # 骰子
            d.polygon([(128, 42), (202, 84), (202, 172), (128, 214), (54, 172), (54, 84)], fill=c1 + (255,), outline=gold, width=6)
            d.polygon([(128, 42), (202, 84), (128, 124), (54, 84)], fill=_lerp(c1, (255, 255, 255), 0.35) + (255,))
            for px, py in [(104, 96), (152, 96), (128, 150), (104, 168), (152, 168)]:
                d.ellipse((px - 9, py - 9, px + 9, py + 9), fill=(255, 250, 230, 255))
        elif motif == 3:
            # 王冠
            d.polygon([(58, 176), (50, 84), (96, 126), (128, 56), (160, 126), (206, 84), (198, 176)], fill=gold, outline=(120, 85, 25, 255))
            d.rounded_rectangle((56, 164, 200, 190), radius=8, fill=gold, outline=(120, 85, 25, 255), width=4)
            for gx in (86, 128, 170):
                d.ellipse((gx - 11, 146, gx + 11, 168), fill=c2 + (255,))
        elif motif == 4:
            # 宝石/核心
            pts = [(128, 40), (196, 92), (176, 178), (128, 214), (80, 178), (60, 92)]
            d.polygon(pts, fill=c1 + (255,), outline=gold, width=5)
            d.polygon([(128, 62), (170, 98), (128, 190), (86, 98)], fill=c2 + (220,))
            d.polygon([(128, 40), (170, 98), (60, 92)], fill=_lerp(c1, (255, 255, 255), 0.45) + (200,))
        elif motif == 5:
            # 号角/圣钟
            d.pieslice((60, 60, 196, 196), 200, 340, fill=c1 + (255,), outline=gold, width=5)
            d.polygon([(60, 128), (196, 128), (214, 178), (42, 178)], fill=c1 + (255,), outline=gold, width=5)
            d.ellipse((108, 180, 148, 212), fill=gold)
        else:
            # 沙漏/典籍
            d.rectangle((66, 40, 190, 56), fill=gold)
            d.rectangle((66, 200, 190, 216), fill=gold)
            d.polygon([(82, 56), (174, 56), (142, 128), (174, 200), (82, 200), (114, 128)], fill=c1 + (210,), outline=gold, width=4)
            d.polygon([(108, 170), (148, 170), (160, 196), (96, 196)], fill=c2 + (255,))

    # 高光弧
    d.arc((38, 34, 218, 214), start=205, end=280, fill=(255, 255, 255, 150), width=6)
    out = img.resize((128, 128), Image.Resampling.LANCZOS)
    buf = io.BytesIO()
    out.save(buf, format="PNG", optimize=False)
    return buf.getvalue()


def texture_specs() -> list[tuple[str, str, str, str, tuple, int, int, str]]:
    """(rel_png_dir, rel_no_ext, category_label, label, colors, seed_idx, sub_kind, visual)"""
    specs = []
    for i, g in enumerate(GENES):
        specs.append(("Genes", f"Genes/{g['suffix']}", "超凡基因图标", g["name"], g["colors"], i, 0, g["visual"]))
    for i, g in enumerate(GENES):
        specs.append(("Vials", f"Vials/{g['suffix']}", "超凡基因液物品", g["name"] + "基因液", g["colors"], i, 0, g["visual"] + "（封装在透明玻璃基因注射瓶内的液体形态）"))
    for i, im in enumerate(IMPLANTS):
        specs.append(("Implants", f"Implants/{im['suffix']}", "超凡植入物物品", im["name"], im["colors"], i, 0, im["visual"]))
    for i, r in enumerate(RELICS):
        specs.append(("Relics", f"Relics/{r['suffix']}", "特殊圣物物品", r["name"], r["colors"], i, i % 8, r["visual"]))
    for i, c in enumerate(CLUE_META):
        specs.append(("Relics", f"Relics/{c['dn']}", "圣物线索物品", c["name"], c["colors"], i, 6, c["visual"]))
    return specs


def build_texture_bytes() -> dict[str, bytes]:
    out = {}
    for _, rel_no_ext, _, _, colors, seed_idx, sub_kind, _ in texture_specs():
        kind = "gene"
        if rel_no_ext.startswith("Vials/"):
            kind = "vial"
        elif rel_no_ext.startswith("Implants/"):
            kind = "implant"
        elif rel_no_ext.startswith("Relics/"):
            kind = "clue" if "Clue" in rel_no_ext else "relic"
        rel_file = f"{TEX_ROOT}/{rel_no_ext}.png"
        out[rel_file] = render_placeholder_png(rel_no_ext, kind, colors, seed_idx, sub_kind)
    return out


def build_prompts_md() -> str:
    lines = [
        "# MMT 超凡收藏体系贴图 AI 提示词文档（82 张）",
        "",
        "> 本文件由 `tools/build_mmt_collectibles.py` 自动生成，请勿手改。",
        "> 当前状态：**82 张终稿已全部出图并导入项目**（128×128 RGBA 透明背景低分辨率终稿 PNG，保持原图宽高未缩放压缩，左下角生成水印已清除）。生成器不会覆盖已有 PNG。",
        "",
        "## 统一美术风格要求",
        "",
        "- 风格：RimWorld 原版物品图标风格、精致立体感、45° 俯视微透视或正视角图标构图、边缘清晰、金属/晶体质感强、柔和高光与明暗交界；透明背景（RGBA PNG），不要投影到地面、不要文字、不要水印、不要边框卡片。",
        "- 尺寸：保持原图宽高比例（本批终稿为 128×128 方形 RGBA 原尺寸 PNG）。",
        "- 超凡基因图标的意象必须与对应能力一眼可辨；基因液统一为玻璃注射瓶但液体颜色/核心符号与对应基因主题一致。",
        "",
        "## 文件路径与提示词明细",
        "",
    ]
    section_order = [
        ("Genes", "一、超凡基因图标（20 张，`iconPath` 引用）", "gene"),
        ("Vials", "二、超凡基因液物品贴图（20 张，`texPath` 引用）", "vial"),
        ("Implants", "三、超凡植入物物品贴图（20 张，`texPath` 引用）", "implant"),
        ("Relics", "四、特殊圣物与线索物品贴图（22 张，`texPath` 引用）", "relic"),
    ]
    for group_key, title, kind in section_order:
        lines.append(f"### {title}")
        lines.append("")
        for _, rel_no_ext, cat_label, label, colors, seed_idx, sub_kind, visual in texture_specs():
            cur_group = rel_no_ext.split("/")[0]
            if cur_group != group_key:
                continue
            full_tex_path = f"{TEX_REL}/{rel_no_ext}"
            prompt_en = (
                f"RimWorld item icon, {label} ({kind} type), {visual}, "
                "intricate 3D dimensional shading, metallic and crystal material contrast, rim light and soft specular highlights, "
                "clean silhouette centered in frame, single isolated object, orthographic game icon view, "
                "high detail fantasy sci-fi artifact, transparent background, no text, no watermark, no border, square 1:1"
            )
            lines.append(f"- 【已出图】**{label}** — `{full_tex_path}`")
            lines.append(f"  - 画面元素：{visual}。主色调 RGB {colors[0]} / 辅色 RGB {colors[1]}。")
            lines.append(f"  - 提示词：`{prompt_en}`")
        lines.append("")
    return "\n".join(lines)


XML_GENERATORS = {
    "1.7/Defs/AbilityDefs/MMT_Abilities_Archite.xml": build_abilities_xml,
    "1.7/Defs/GeneDefs/MMT_Genes_Archite.xml": build_genes_xml,
    "1.7/Defs/ThingDefs_Items/MMT_Items_ArchiteGeneVials.xml": build_vials_xml,
    "1.7/Defs/ThingDefs_Items/MMT_Items_ArchiteImplants.xml": build_implant_items_xml,
    "1.7/Defs/HediffDefs/MMT_Hediffs_ArchiteImplants.xml": build_implant_hediffs_xml,
    "1.7/Defs/RecipeDefs/MMT_Recipes_ArchiteImplants.xml": build_implant_recipes_xml,
    "1.7/Defs/ThingDefs_Items/MMT_Items_ArchiteRelics.xml": build_relics_xml,
    "1.7/Defs/ThoughtDefs/MMT_Thoughts_Archite.xml": build_thoughts_xml,
    "1.7/Defs/HediffDefs/MMT_Hediffs_ArchiteBuffs.xml": build_buffs_xml,
    "1.7/Defs/Misc/MMT_Collectibles_Config.xml": build_config_xml,
    "1.7/Defs/Misc/MMT_ThingCategory_Collectibles.xml": build_category_xml,
    "1.7/Defs/WorldObjectDefs/MMT_WorldObjects_RelicHunt.xml": build_sitepart_xml,
}


def _valid_png(path: Path) -> bool:
    if not path.is_file() or path.stat().st_size < 64:
        return False
    header = path.read_bytes()[:24]
    return header[:8] == b"\x89PNG\r\n\x1a\n"


def main() -> int:
    check = "--check" in sys.argv[1:]
    expected_xml = {rel: fn() for rel, fn in XML_GENERATORS.items()}
    png_map = build_texture_bytes()

    errors = []
    md_path = ROOT / PROMPTS_PATH
    if not check:
        if not md_path.exists():
            md_path.parent.mkdir(parents=True, exist_ok=True)
            md_path.write_bytes(build_prompts_md().encode("utf-8"))
    else:
        if not md_path.exists():
            errors.append(f"缺失提示词文档: {PROMPTS_PATH}")

    for rel, data in sorted(expected_xml.items()):
        path = ROOT / rel
        if check:
            if not path.exists():
                errors.append(f"缺失生成 XML: {rel}")
            elif path.read_bytes() != data:
                errors.append(f"生成 XML 与源表不一致: {rel}")
        else:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(data)

    for rel in sorted(png_map):
        path = ROOT / rel
        if check:
            if not _valid_png(path):
                errors.append(f"PNG 缺失或无效: {rel}")
        else:
            # 已有贴图（含正式终稿）绝不覆盖，仅在缺失时补占位图
            if not path.exists():
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(png_map[rel])

    if check:
        if errors:
            for e in errors:
                print("[FAIL] " + e)
            return 1
        print(f"[OK] 超凡收藏生成器 --check 通过（{len(expected_xml)} 个 XML 一致，{len(png_map)} 张 PNG 齐全有效）")
        return 0

    print(f"[OK] XML 已生成 {len(expected_xml)} 个；已有 PNG 全部保留，仅在缺失时补占位图；提示词文档位于 {PROMPTS_PATH}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
