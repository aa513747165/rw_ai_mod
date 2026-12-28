#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""超凡收藏体系静态验证（20 基因 + 20 植入物 + 20 圣物 + 2 线索、EDL S 门槛、不可制造、引用互查、贴图）。"""
from __future__ import annotations

import os
import re

from validate_mod import ROOT, child_text, def_map, fail, li_values, parse_xml, require_files

GENE_XML = "1.7/Defs/GeneDefs/MMT_Genes_Archite.xml"
ABILITY_XML = "1.7/Defs/AbilityDefs/MMT_Abilities_Archite.xml"
VIAL_XML = "1.7/Defs/ThingDefs_Items/MMT_Items_ArchiteGeneVials.xml"
IMPLANT_ITEM_XML = "1.7/Defs/ThingDefs_Items/MMT_Items_ArchiteImplants.xml"
IMPLANT_HEDIFF_XML = "1.7/Defs/HediffDefs/MMT_Hediffs_ArchiteImplants.xml"
BUFF_HEDIFF_XML = "1.7/Defs/HediffDefs/MMT_Hediffs_ArchiteBuffs.xml"
RECIPE_XML = "1.7/Defs/RecipeDefs/MMT_Recipes_ArchiteImplants.xml"
RELIC_XML = "1.7/Defs/ThingDefs_Items/MMT_Items_ArchiteRelics.xml"
THOUGHT_XML = "1.7/Defs/ThoughtDefs/MMT_Thoughts_Archite.xml"
CONFIG_XML = "1.7/Defs/Misc/MMT_Collectibles_Config.xml"
CATEGORY_XML = "1.7/Defs/Misc/MMT_ThingCategory_Collectibles.xml"
SITEPART_XML = "1.7/Defs/WorldObjectDefs/MMT_WorldObjects_RelicHunt.xml"
ABOUT_XML = "About/About.xml"

CONFIG_CS = "Source/MyModeTest/Collectibles/CollectibleConfig.cs"
RUNNER_CS = "Source/MyModeTest/Collectibles/ArchiteEffectRunner.cs"
CHEAT_CS = "Source/MyModeTest/Collectibles/CollectibleCheatDeath.cs"
MAZE_CS = "Source/MyModeTest/Quests/Maze/MMTMazeSpineWorker.cs"
DUNGEON_CS = "Source/MyModeTest/Quests/Dungeon.cs"
WORLDBOSS_CS = "Source/MyModeTest/Quests/WorldBoss.cs"
CHAIN_CS = "Source/MyModeTest/Quests/RpgQuestChain.cs"

STAT_WHITELIST = {
    "MoveSpeed", "InjuryHealingFactor", "ImmunityGainSpeed", "RestFallRateFactor", "JoyFallRateFactor",
    "JoyGainFactor", "RestRateMultiplier", "WorkSpeedGlobal", "IncomingDamageFactor", "PsychicSensitivity",
    "ShootingAccuracyFactor_Long", "ShootingAccuracyFactor_Medium", "GlobalLearningFactor", "ArmorRating_Sharp",
    "ArmorRating_Blunt", "ArmorRating_Heat", "ComfyTemperatureMin", "ComfyTemperatureMax", "CarryingCapacity",
    "MeleeHitChance", "MeleeDodgeChance", "MiningSpeed", "ResearchSpeed", "PlantWorkSpeed", "ConstructionSpeed",
    "ShootingAccuracyPawn", "PainShockThreshold",
}

# 核实的原版引用白名单（Core + 硬依赖 DLC Royalty/Ideology/Anomaly + 可选 Biotech）
VANILLA_THINGDEFS = {"Steel", "Plasteel", "Gold", "Uranium", "Bioferrite", "Medicine", "ChunkSlagSteel"}
VANILLA_HEDIFFDEFS = {"PsychicFocus", "PsychicInvisibility", "BloodLoss", "Malnutrition", "FoodPoisoning"}
VANILLA_WEATHERS = {"Clear", "Rain", "RainyThunderstorm", "DryThunderstorm", "Fog", "FoggyRain", "SnowGentle", "SnowHard"}
VANILLA_DAMAGE = {"EMP", "Bomb", "Flame", "Burn", "Beam"}
VANILLA_GCONDITIONS = {
    "HeatWave", "ColdSnap", "Eclipse", "SolarFlare", "ToxicFallout", "VolcanicWinter", "Flashstorm", "PsychicDrone",
}
VANILLA_BODY_PARTS = {"Brain", "Heart", "Torso", "Spine"}

COLLECTIBLE_KIND_IDS = {1: "vial", 2: "implant", 3: "relic", 4: "clue"}


def _read(rel: str) -> str:
    with open(os.path.join(ROOT, rel), encoding="utf-8") as f:
        return f.read()


def _t(el, path: str, default: str = "") -> str:
    if el is None:
        return default
    val = el.findtext(path)
    if val is None or not val.strip():
        return default
    return val.strip()


def _non_abstract_nodes(root, tag: str) -> list:
    return [el for el in root.findall(tag) if el.attrib.get("Abstract") != "True"]


def _all_defs_map(rel: str, tag: str) -> dict:
    root = parse_xml(rel)
    result = {}
    for el in root.findall(tag):
        dn = _t(el, "defName")
        if dn:
            result[dn] = el
    return result


def _m_ext(el, cls_suffix: str):
    mods = el.find("modExtensions")
    if mods is None:
        return None
    for li in mods.findall("li"):
        cls = li.attrib.get("Class", "")
        if cls.endswith(cls_suffix):
            return li
    return None


def _is_abstract(el) -> bool:
    return el.attrib.get("Abstract") == "True"


def _tex_exists(rel_tex_no_ext: str) -> bool:
    p = os.path.join(ROOT, "1.7/Textures", rel_tex_no_ext + ".png")
    if not os.path.isfile(p):
        return False
    import struct
    with open(p, "rb") as f:
        head = f.read(24)
    if head[:8] != b"\x89PNG\r\n\x1a\n" or head[12:16] != b"IHDR":
        return False
    w, h = struct.unpack(">II", head[16:24])
    return w >= 64 and h >= 64


def _parse_csharp_enum_names(rel: str, enum_name: str) -> set:
    text = _read(rel)
    m = re.search(rf"enum\s+{enum_name}\s*\{{([^}}]+)\}}", text, re.S)
    if not m:
        fail(f"未找到 C# 枚举 {enum_name}（{rel}）")
    names = set()
    for line in m.group(1).splitlines():
        line = line.split("//")[0].strip()
        if not line or "=" not in line:
            continue
        names.add(line.split("=")[0].strip().rstrip(","))
    return names


def _walk_specs(el):
    for spec in el.iter():
        if spec.tag in ("effect", "li"):
            kind = _t(spec, "kind")
            if kind:
                yield spec


def validate_collectibles() -> None:
    rel_files = [
        GENE_XML, ABILITY_XML, VIAL_XML, IMPLANT_ITEM_XML, IMPLANT_HEDIFF_XML, BUFF_HEDIFF_XML,
        RECIPE_XML, RELIC_XML, THOUGHT_XML, CONFIG_XML, CATEGORY_XML, SITEPART_XML, ABOUT_XML,
        CONFIG_CS, RUNNER_CS, CHEAT_CS,
    ]
    require_files(rel_files)

    # 全局 MMT 资源与 Def 名索引（用于交叉引用校验）
    mmt_thing_names = set()
    for root_dir, _, files in os.walk(os.path.join(ROOT, "1.7/Defs")):
        for fn in files:
            if not fn.endswith(".xml"):
                continue
            try:
                r = parse_xml(os.path.join(root_dir, fn))
            except Exception as exc:
                fail(f"Defs XML 解析失败 {fn}: {exc}")
            for el in r.findall("ThingDef"):
                dn = _t(el, "defName")
                if dn:
                    mmt_thing_names.add(dn)

    allowed_kinds = _parse_csharp_enum_names(CONFIG_CS, "ArchiteEffectKind")
    required_kinds = {
        "Combo", "RandomPool", "RefillNeeds", "CleanseMood", "GrantInspiration", "TeleportHome",
        "TeleportToTeammate", "SummonTeammate", "BlinkRandom", "HealPulse", "BuffAround", "RepairBuildings",
        "GrowCrops", "WeatherControl", "CrowdControl", "EmpPulse", "MagnetPull", "TransmuteNearby",
        "GrantProgressXp", "DropLoot", "StunSelf", "OrbitalStrike", "OpenStarVault", "UpgradeEquipment",
        "TeleportInjuredHome",
    }
    if not required_kinds.issubset(allowed_kinds):
        fail(f"C# ArchiteEffectKind 缺少预期枚举值：{sorted(required_kinds - allowed_kinds)}")

    thought_map = _all_defs_map(THOUGHT_XML, "ThoughtDef")
    if len(thought_map) < 6:
        fail("超凡心情 ThoughtDef 数量应 ≥6")
    for dn, t in thought_map.items():
        if _t(t, "baseMoodEffect") != "":
            fail(f"ThoughtDef {dn} 的 baseMoodEffect 必须写在 stages/li 内")
        if _t(t, "durationDays") in (None, ""):
            fail(f"ThoughtDef {dn} 缺少 durationDays")
        stages = t.find("stages")
        if stages is None or not stages.findall("li") or stages.find("li").find("baseMoodEffect") is None:
            fail(f"ThoughtDef {dn} stages/li/baseMoodEffect 结构不完整")

    buff_map = _all_defs_map(BUFF_HEDIFF_XML, "HediffDef")
    all_buff_hediff_names = set(buff_map) | VANILLA_HEDIFFDEFS
    for dn, h in buff_map.items():
        comps = h.find("comps") or []
        if not any("HediffCompProperties_MMTDuration" in li.attrib.get("Class", "") for li in comps):
            fail(f"辅助限时增益 {dn} 缺少 HediffCompProperties_MMTDuration")

    # ---------- 能力 ----------
    abil_root = parse_xml(ABILITY_XML)
    abil_map = {}
    for a in _non_abstract_nodes(abil_root, "AbilityDef"):
        dn = _t(a, "defName")
        if not dn or not dn.startswith("MMT_Ability_Archite"):
            continue
        abil_map[dn] = a
        if "Psycast" in a.attrib.get("ParentName", ""):
            fail(f"能力 {dn} 不得继承 PsycastBase（非灵能者无法施放）")
        if _t(a, "statBases/Ability_PsyfocusCost") != "" or _t(a, "statBases/Ability_EntropyGain") != "":
            fail(f"能力 {dn} 不得配置 Psyfocus/Entropy 消耗")
        if _t(a, "category") == "Sanguophage":
            fail(f"能力 {dn} 不应挂 Sanguophage 血族分类标签")
        if _t(a, "iconPath") in (None, ""):
            fail(f"能力 {dn} 缺少 iconPath")
        comps = a.find("comps")
        if comps is not None:
            for li in comps.findall("li"):
                cname = li.attrib.get("Class", "") or (li.findtext("compClass") or "")
                if ("GiveHediff" in cname or "GiveInspiration" in cname) and not li.findtext("compClass"):
                    fail(f"能力 {dn} 的 {cname} 必须显式指定 compClass（1.7 CompProperties_AbilityGiveHediff 默认 compClass 为空）")
                if "HemogenCost" in cname:
                    fail(f"能力 {dn} 不得挂血源消耗 Comp")
                hd = li.findtext("hediffDef")
                if hd and hd not in all_buff_hediff_names:
                    fail(f"能力 {dn} 引用了未知 HediffDef {hd}")
    if len(abil_map) < 10:
        fail(f"超凡冷却能力数量应 ≥10，当前 {len(abil_map)}")

    # ---------- 基因与基因液 ----------
    gene_root = parse_xml(GENE_XML)
    genes = {}
    for g in _non_abstract_nodes(gene_root, "GeneDef"):
        dn = _t(g, "defName")
        if not dn or not dn.startswith("MMT_Gene_"):
            continue
        genes[dn] = g
        if g.attrib.get("MayRequire") != "Ludeon.RimWorld.Biotech":
            fail(f"GeneDef {dn} 缺少 MayRequire Biotech")
        if _t(g, "geneClass") != "MyModeTest.ArchiteGene":
            fail(f"GeneDef {dn} geneClass 错误")
        if _t(g, "displayCategory") != "Archite":
            fail(f"GeneDef {dn} displayCategory 应为 Archite")
        if _t(g, "selectionWeight") != "0":
            fail(f"GeneDef {dn} selectionWeight 必须为 0 防随机异种人生成")
        if _t(g, "canGenerateInGeneSet") != "false":
            fail(f"GeneDef {dn} canGenerateInGeneSet 必须为 false")
        icon = _t(g, "iconPath")
        if not icon or not _tex_exists(icon):
            fail(f"GeneDef {dn} iconPath 对应贴图不存在：{icon}")
        for tag in ("statOffsets", "statFactors"):
            box = g.find(tag)
            if box is not None:
                for st in box:
                    if st.tag not in STAT_WHITELIST:
                        fail(f"GeneDef {dn} 使用了白名单外 StatDef：{st.tag}")
        for ab in li_values(g, "abilities"):
            if ab not in abil_map:
                fail(f"GeneDef {dn} abilities 引用了未定义能力 {ab}")
        if g.find("recipeMaker") is not None:
            fail(f"GeneDef {dn} 异常出现 recipeMaker")
    if len(genes) != 20:
        fail(f"超凡基因数量必须为 20，当前 {len(genes)}")

    vial_root = parse_xml(VIAL_XML)
    vials = {}
    vial_to_gene = {}
    for v in _non_abstract_nodes(vial_root, "ThingDef"):
        dn = _t(v, "defName")
        if not dn or not dn.startswith("MMT_GeneVial_"):
            continue
        vials[dn] = v
        if v.attrib.get("MayRequire") != "Ludeon.RimWorld.Biotech":
            fail(f"基因液 {dn} 缺少 MayRequire Biotech")
        if v.find("ingestible") is not None:
            fail(f"基因液 {dn} 不得配置 ingestible 防小人误食")
        if v.find("recipeMaker") is not None:
            fail(f"基因液 {dn} 不可制造（发现 recipeMaker）")
        ext = _m_ext(v, "MMTCollectibleExtension")
        if ext is None:
            fail(f"基因液 {dn} 缺少 MMTCollectibleExtension")
        if _t(ext, "collectibleKind") != "1":
            fail(f"基因液 {dn} collectibleKind 应为 1")
        gd = _t(ext, "geneDef")
        if gd not in genes:
            fail(f"基因液 {dn} geneDef 指向不存在的基因 {gd}")
        if dn in vial_to_gene:
            fail(f"基因液 {dn} 重复")
        vial_to_gene[dn] = gd
        tex = _t(v, "graphicData/texPath")
        if not tex or not _tex_exists(tex):
            fail(f"基因液 {dn} texPath 贴图不存在：{tex}")
        comps_cls = [li.attrib.get("Class", "") + " " + (li.findtext("compClass") or "") for li in (v.find("comps") or [])]
        for need in ("CompProperties_Usable", "CompTargetable_SinglePawn", "MyModeTest.CompTargetEffect_ImplantArchiteGene"):
            if not any(need in c for c in comps_cls):
                fail(f"基因液 {dn} comps 缺少 {need}")
    if len(vials) != 20:
        fail(f"基因液物品数量必须为 20，当前 {len(vials)}")
    if set(vial_to_gene.values()) != set(genes.keys()):
        fail("基因液与超凡基因不是严格 1 对 1 映射")

    # ---------- 植入物 ----------
    imp_items = {}
    for it in _non_abstract_nodes(parse_xml(IMPLANT_ITEM_XML), "ThingDef"):
        dn = _t(it, "defName")
        if not dn or not dn.startswith("MMT_Implant_"):
            continue
        imp_items[dn] = it
        if it.attrib.get("ParentName") != "MMT_BodyPartBase":
            fail(f"植入物物品 {dn} 应继承 MMT_BodyPartBase")
        if it.find("recipeMaker") is not None or it.find("costList") is not None:
            fail(f"植入物物品 {dn} 不可制造，不应有 recipeMaker/costList")
        if _t(it, "tradeability") != "None":
            fail(f"植入物物品 {dn} tradeability 应为 None")
        ext = _m_ext(it, "MMTCollectibleExtension")
        if ext is None or _t(ext, "collectibleKind") != "2":
            fail(f"植入物物品 {dn} 扩展 collectibleKind 应为 2")
        if not (6 <= int(_t(ext, "minRank") or "0") <= 8):
            fail(f"植入物物品 {dn} minRank 应在 6~8")
        tex = _t(it, "graphicData/texPath")
        if not tex or not _tex_exists(tex):
            fail(f"植入物物品 {dn} texPath 贴图不存在：{tex}")
    if len(imp_items) != 20:
        fail(f"超凡植入物物品数量必须为 20，当前 {len(imp_items)}")

    imp_hediffs = {}
    for h in _non_abstract_nodes(parse_xml(IMPLANT_HEDIFF_XML), "HediffDef"):
        dn = _t(h, "defName")
        if not dn or not dn.startswith("MMT_Hediff_Implant_"):
            continue
        imp_hediffs[dn] = h
        if _t(h, "hediffClass") != "MyModeTest.Hediff_ArchiteImplant":
            fail(f"植入物 Hediff {dn} hediffClass 错误")
        if _t(h, "isBad") != "false":
            fail(f"植入物 Hediff {dn} isBad 应为 false")
        st_box = h.find("stages/li")
        if st_box is not None:
            for tag in ("statOffsets", "statFactors"):
                b = st_box.find(tag)
                if b is not None:
                    for st in b:
                        if st.tag not in STAT_WHITELIST:
                            fail(f"植入物 Hediff {dn} 使用了白名单外 StatDef：{st.tag}")
    if len(imp_hediffs) != 20:
        fail(f"超凡植入物 Hediff 数量必须为 20，当前 {len(imp_hediffs)}")

    recipes = _all_defs_map(RECIPE_XML, "RecipeDef")
    installs = {k: v for k, v in recipes.items() if k and k.startswith("MMT_InstallImplant_")}
    removes = {k: v for k, v in recipes.items() if k and k.startswith("MMT_RemoveImplant_")}
    if len(installs) != 20 or len(removes) != 20:
        fail(f"安装/取出配方数量必须为 20/20，当前 {len(installs)}/{len(removes)}")

    for item_dn, it in imp_items.items():
        s = item_dn[len("MMT_Implant_"):]
        hdn = f"MMT_Hediff_Implant_{s}"
        rdn = f"MMT_InstallImplant_{s}"
        mdn = f"MMT_RemoveImplant_{s}"
        if hdn not in imp_hediffs or rdn not in installs or mdn not in removes:
            fail(f"植入物 {s} 缺少对应 Hediff 或安装/取出配方")
            continue
        h = imp_hediffs[hdn]
        if _t(h, "spawnThingOnRemoved") != item_dn:
            fail(f"{hdn} spawnThingOnRemoved 未指回物品 {item_dn}")
        r = installs[rdn]
        if _t(r, "addsHediff") != hdn:
            fail(f"{rdn} addsHediff 错误")
        if r.attrib.get("ParentName", "") != "SurgeryInstallImplantBase":
            fail(f"{rdn} 应继承 SurgeryInstallImplantBase")
        if _t(r, "researchPrerequisite") != "":
            fail(f"{rdn} 不应设研究门槛")
        bp = li_values(r, "appliedOnFixedBodyParts")
        if len(bp) != 1 or bp[0] not in VANILLA_BODY_PARTS:
            fail(f"{rdn} appliedOnFixedBodyParts 非法：{bp}")
        ing_things = [x for li in r.findall("ingredients/li") for x in li_values(li, "filter/thingDefs")]
        if item_dn not in ing_things:
            fail(f"{rdn} 安装材料未包含植入物物品 {item_dn}")
        rm = removes[mdn]
        if _t(rm, "removesHediff") != hdn:
            fail(f"{mdn} removesHediff 错误")
        if rm.attrib.get("ParentName", "") != "SurgeryRemoveImplantBase":
            fail(f"{mdn} 应继承 SurgeryRemoveImplantBase")

    # ---------- 圣物与线索 ----------
    relic_root = parse_xml(RELIC_XML)
    relics = {}
    clues = {}
    for el in _non_abstract_nodes(relic_root, "ThingDef"):
        dn = _t(el, "defName")
        ext = _m_ext(el, "MMTCollectibleExtension")
        if ext is None or dn is None:
            continue
        kind = _t(ext, "collectibleKind")
        if kind == "3" and dn.startswith("MMT_Relic_"):
            relics[dn] = el
        elif kind == "4" and dn in ("MMT_RelicClueCommon", "MMT_RelicClueAncient"):
            clues[dn] = el
        if _t(ext, "minRank") not in ("6", "7", "8"):
            fail(f"{dn} minRank 必须在 6~8（S/SS/SSS）")
        tex = _t(el, "graphicData/texPath")
        if not tex or not _tex_exists(tex):
            fail(f"{dn} texPath 贴图不存在：{tex}")

    if len(relics) != 20:
        fail(f"特殊圣物数量必须为 20，当前 {len(relics)}")
    tier1 = [r for r in relics.values() if _t(_m_ext(r, "MMTCollectibleExtension"), "relicTier") == "1"]
    tier2 = [r for r in relics.values() if _t(_m_ext(r, "MMTCollectibleExtension"), "relicTier") == "2"]
    if len(tier1) != 12 or len(tier2) != 8:
        fail(f"圣物池分布必须为普通 12 / 远古 8，当前 {len(tier1)}/{len(tier2)}")

    base_relic = next(el for el in relic_root.findall("ThingDef") if el.attrib.get("Name") == "MMT_RelicBase")
    if _t(base_relic, "stackLimit") != "1" or _t(base_relic, "tickerType") != "Rare":
        fail("MMT_RelicBase 必须 stackLimit=1 且 tickerType=Rare（保证充能回充与销毁计时运行）")

    for dn, r in relics.items():
        if r.find("recipeMaker") is not None:
            fail(f"圣物 {dn} 不可制造（发现 recipeMaker）")
        if _t(r, "stackLimit") not in ("", "1"):
            fail(f"圣物 {dn} stackLimit 必须为 1")
        ext = _m_ext(r, "MMTCollectibleExtension")
        t = int(_t(ext, "relicTier"))
        stages = int(_t(ext, "stages") or "0")
        if (t == 1 and stages != 1) or (t == 2 and stages != 2):
            fail(f"圣物 {dn} relicTier={t} 但 stages={stages} 不符规则")
        # 充能组件与扩展字段一致性
        comps = r.find("comps") or []
        charge_comp = next((li for li in comps if "CompProperties_ArchiteCharges" in li.attrib.get("Class", "")), None)
        if charge_comp is None:
            fail(f"圣物 {dn} 缺少 CompProperties_ArchiteCharges")
            continue
        for f in ("maxCharges", "rechargeTicks"):
            if (_t(charge_comp, f) or "0") != (_t(ext, f) or "0"):
                fail(f"圣物 {dn} 扩展与充能组件字段 {f} 不一致")
        max_ch = int(_t(charge_comp, "maxCharges") or "0")
        rech_t = int(_t(charge_comp, "rechargeTicks") or "0")
        dest_empty = (_t(charge_comp, "destroyOnEmpty") or "false") == "true"
        cheat = int(_t(ext, "cheatDeathKind") or "0")
        rt = _t(charge_comp, "rechargeThing")
        if max_ch > 0 and rech_t == 0 and not dest_empty and cheat == 0 and not rt:
            fail(f"圣物 {dn} 耗尽后无任何回充手段且又不销毁，将成为死物")
        acts = ext.find("actions")
        if acts is not None:
            for a in acts.findall("li"):
                ip = a.findtext("iconPath")
                if not ip or not _tex_exists(ip):
                    fail(f"圣物 {dn} 主动按钮 iconPath 贴图不存在：{ip}")

    if set(clues.keys()) != {"MMT_RelicClueCommon", "MMT_RelicClueAncient"}:
        fail("必须恰好包含 2 个圣物线索 MMT_RelicClueCommon / MMT_RelicClueAncient")
    for dn, c in clues.items():
        if _t(c, "stackLimit") != "20":
            fail(f"线索 {dn} stackLimit 应为 20")
        if _t(c, "drawGUIOverlay") != "true":
            fail(f"线索 {dn} stackLimit>1 必须 drawGUIOverlay=true")
        if c.findtext("graphicData/graphicClass") != "Graphic_Single":
            fail(f"线索 {dn} 单张贴图必须使用 Graphic_Single（Graphic_StackCount 在 1.7 继承 Graphic_Collection 需目录贴图）")
        if not _tex_exists(c.findtext("graphicData/texPath") or ""):
            fail(f"线索 {dn} 贴图不存在或无效：{c.findtext('graphicData/texPath')}")
        uc = next((li for li in (c.find("comps") or []) if "UseEffectRelicClue" in li.attrib.get("Class", "")), None)
        if uc is None:
            fail(f"线索 {dn} 缺少 UseEffectRelicClue")
        expected_tier = "1" if dn.endswith("Common") else "2"
        if uc is not None and _t(uc, "relicTier") != expected_tier:
            fail(f"线索 {dn} relicTier 应为 {expected_tier}")
        if c.find("recipeMaker") is not None:
            fail(f"线索 {dn} 不可制造")

    # ---------- 效果节点通用校验与防滚雪球 ----------
    spec_parents = list(genes.values()) + list(imp_hediffs.values()) + list(relics.values())
    for owner in spec_parents:
        owner_dn = _t(owner, "defName")
        for spec in _walk_specs(owner):
            kind = _t(spec, "kind")
            if kind not in allowed_kinds:
                fail(f"{owner_dn} 使用了未知 ArchiteEffectKind：{kind}")
            hd = _t(spec, "hediffDef")
            if hd and hd not in all_buff_hediff_names:
                fail(f"{owner_dn} 效果引用了未知 HediffDef：{hd}")
            td = _t(spec, "thoughtDef")
            if td and td not in thought_map:
                fail(f"{owner_dn} 效果引用了未定义 ThoughtDef：{td}")
            wd = _t(spec, "weatherDef")
            if wd and wd not in VANILLA_WEATHERS:
                fail(f"{owner_dn} 效果引用了未知 WeatherDef：{wd}")
            dd = _t(spec, "damageDef")
            if dd and dd not in VANILLA_DAMAGE:
                fail(f"{owner_dn} 效果引用了未知 DamageDef：{dd}")
            for gc in li_values(spec, "gameConditions"):
                if gc not in VANILLA_GCONDITIONS:
                    fail(f"{owner_dn} WeatherControl 使用了未知 GameConditionDef：{gc}")
            if kind == "RandomPool":
                kids = spec.find("children")
                if kids is None or len(kids.findall("li")) == 0:
                    fail(f"{owner_dn} RandomPool 必须至少有一个子效果")
            for entry in spec.findall("itemEntries/li"):
                tn = _t(entry, "thingDef")
                if tn not in mmt_thing_names and tn not in VANILLA_THINGDEFS:
                    fail(f"{owner_dn} itemEntries 引用了未知 ThingDef：{tn}")
                if kind == "DropLoot" and tn and tn.startswith("MMT_Relic_"):
                    fail(f"{owner_dn} DropLoot 掉落池禁止包含圣物 {tn}（防无限滚圣物）")
                if kind == "DropLoot" and tn == "MMT_RelicClueAncient":
                    fail(f"{owner_dn} DropLoot 掉落池禁止直接掉远古圣物线索（防跳级）")
            # 圣物物品引用禁止作为奖励掉落
            for entry in spec.findall("itemEntries/li"):
                tn = _t(entry, "thingDef")
                if kind == "DropLoot" and tn in relics:
                    fail(f"{owner_dn} DropLoot 禁止掉落圣物 {tn}")

    # ---------- 全局不可制造断言（含 recipeMaker 与产品引用） ----------
    protected_items = set(vials) | set(imp_items) | set(relics) | set(clues)
    base_names = {"MMT_BodyPartBase", "MMT_RelicBase", "MMT_GeneVialBase"}
    for root_dir, _, files in os.walk(os.path.join(ROOT, "1.7/Defs")):
        for fn in files:
            if not fn.endswith(".xml"):
                continue
            path = os.path.join(root_dir, fn)
            r = parse_xml(path)
            for td in r.findall("ThingDef"):
                dn = _t(td, "defName")
                if dn in protected_items or dn in base_names:
                    if td.find("recipeMaker") is not None:
                        fail(f"收藏物 {dn} 在 {fn} 中被配置了 recipeMaker")
            for rd in r.findall("RecipeDef"):
                for prod in rd.findall("products/li"):
                    pdn = prod.findtext("thingDef") or (prod.text or "").strip()
                    if pdn in protected_items:
                        fail(f"配方 {_t(rd, 'defName')} 在 {fn} 中直接产出收藏物 {pdn}")

    # ---------- 全局配置与 About.xml ----------
    cfg = next((el for el in parse_xml(CONFIG_XML) if el.tag.split(".")[-1] == "MMT_CollectibleConfigDef"), None)
    if cfg is None:
        fail("缺少 MMT_CollectibleConfigDef 全局配置节点")
    if _t(cfg, "minDropTierIndex") != "6":
        fail("minDropTierIndex 必须为 6（EDL S 级门槛）")
    boss_arr = li_values(cfg, "bossDropChancesByRank")
    if len(boss_arr) != 9 or any(float(x) != 0 for x in boss_arr[:6]) or any(float(x) <= 0 for x in boss_arr[6:]):
        fail("bossDropChancesByRank 必须为长度 9 且 0~5 位阶为 0、6~8 位阶大于 0 的数组")
    with open(os.path.join(ROOT, CONFIG_CS), encoding="utf-8") as f:
        cfg_cs_src = f.read()
    if not re.search(r"public\s+List<float>\s+bossDropChancesByRank\b", cfg_cs_src):
        fail("bossDropChancesByRank 必须声明为 List<float>（1.7 DirectXmlToObjectNew 不支持反序列化 T[] 数组字段）")

    about = parse_xml(ABOUT_XML)
    load_after = [li.text for li in about.findall("loadAfter/li")]
    if "Ludeon.RimWorld.Biotech" not in load_after:
        fail("About.xml loadAfter 需加入 Ludeon.RimWorld.Biotech 软依赖排序")
    deps = [li.findtext("packageId") for li in about.findall("modDependencies/li")]
    if "Ludeon.RimWorld.Biotech" in deps:
        fail("Biotech 为可选软依赖，不应加入 About.xml modDependencies")

    # 分类与据点
    cat_root = parse_xml(CATEGORY_XML)
    if not any(_t(c, "defName") == "MMT_CollectibleRelics" for c in cat_root.findall("ThingCategoryDef")):
        fail("缺少 ThingCategoryDef MMT_CollectibleRelics")
    sp_root = parse_xml(SITEPART_XML)
    sp = next((x for x in sp_root.findall("SitePartDef") if _t(x, "defName") == "MMT_SitePart_RelicSanctum"), None)
    if sp is None:
        fail("缺少 MMT_SitePart_RelicSanctum SitePartDef")
    else:
        if _t(sp, "workerClass") != "MyModeTest.SitePartWorker_MMT_Dungeon":
            fail("圣所 SitePart workerClass 错误")
        if "MMT_ExplorationSite" in li_values(sp, "tags"):
            fail("圣所 SitePart 不应挂 MMT_ExplorationSite 标签，避免混入随机扫描池被非寻宝渠道重复刷取")
        if _t(sp, "disallowsAutomaticDetectionTimerStart") != "true":
            fail("圣所 SitePart 需 disallowsAutomaticDetectionTimerStart=true 关闭原版自动检测定时袭击")
        sanctum_bosses = [li.text for li in sp.findall("modExtensions/li/bossPawnKindDefNames/li") if li.text]
        if "MMT_BossAncientGuardian" in sanctum_bosses:
            fail("圣所 Boss 白名单仍含未实装的 MMT_BossAncientGuardian")

    # ---------- C# 接线静态断言 ----------
    cs_checks = [
        (MAZE_CS, "SpawnMazeFloorBonus("),
        (DUNGEON_CS, "CollectibleLoot.SpawnDungeonBonus("),
        (WORLDBOSS_CS, "CollectibleLoot.AppendWorldBossRewards("),
        (CHAIN_CS, "CollectibleLoot.AppendArmoryRewards("),
    ]
    for rel, needle in cs_checks:
        if needle not in _read(rel):
            fail(f"掉落接线缺失：{rel} 未调用 {needle}")
    cheat_cs = _read(CHEAT_CS)
    if "Priority.First" not in cheat_cs or "nameof(Pawn.Kill)" not in cheat_cs:
        fail("免死拦截必须使用 Pawn.Kill Prefix + Priority.First 先于生命备份核心")
    if "inReflect" not in cheat_cs:
        fail("反伤补丁必须包含防递归锁 inReflect")
    maze_cs = _read(MAZE_CS)
    if maze_cs.count("SpawnMazeFloorBonus(") < 2:
        fail("迷宫普通层与 BOSS 层均应接入 SpawnMazeFloorBonus")


SUITES = {"collectibles": validate_collectibles}
