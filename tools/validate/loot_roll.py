#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""随机强化/附魔掉落静态验证（RPG 支柱一重制版，mmt-rpg-design.md §1）。

校验点：
- 74 个附魔模块（武器 49 + 防具 25）ModuleExtension 元数据完备（category/lootGrade/weight/互斥/近远程限定/enemyPolicy 等），
  每条 effect 显式声明 scaleWithRarity，模块 stackLimit=1 防稀有度混堆；
- 核心防崩护栏：Tradeoff 不进敌人池、Blitz/Riot/Gambler 代价固定、危险特效词条不进普通敌人池、
  缴械固定 ≤3% 且敌人禁用、Magazine/LongRange 固定不缩放；
- MMT_LootRollConfig.xml 三套档位区间/稀有度上限/权重表合法（普通敌人最高 A 稀有度且不出 S~SSS 词条）；
- 三套入口（RollRaiderGear / RollEliteGear / RollPlayerReward）与全调用方接线分离，随机写入只走 TryAddEnchantDirect 不覆盖；
- 防具双加甲移除（无 levelArmorSum）、总冷却单函数合并钳制、减伤全身一次汇总、
  敌人开关与玩家开关持久化拆分、MarketValue StatPart 折扣与固定词条估值。
"""
from __future__ import annotations

from pathlib import Path

from validate_mod import assert_equal, child_text, def_map, fail, parse_xml, require_files

LOOTROLL_CS = "Source/MyModeTest/Rpg/LootRoll.cs"
LOOTVALUE_CS = "Source/MyModeTest/Rpg/LootValueStat.cs"
MARKETVALUE_XML = "1.7/Patches/MMT_Patch_MarketValue.xml"
WEAPON_ENH_CS = "Source/MyModeTest/Rpg/WeaponEnhance.cs"
APPAREL_ENH_CS = "Source/MyModeTest/Rpg/ApparelEnhance.cs"
ENCHANT_CONFIG_CS = "Source/MyModeTest/Rpg/EnchantConfig.cs"
IFACE_CS = "Source/MyModeTest/Core/EquipmentInterfaces.cs"
COMMON_CS = "Source/MyModeTest/Core/EnhanceCommon.cs"
SETTINGS_CS = "Source/MyModeTest/Core/MMTSettings.cs"
MOD_CS = "Source/MyModeTest/Core/MyModeTestMod.cs"
WEAPON_XML = "1.7/Defs/ThingDefs_Items/MMT_Items_WeaponModules.xml"
APPAREL_XML = "1.7/Defs/ThingDefs_Items/MMT_Items_ApparelModules.xml"
CONFIG_XML = "1.7/Defs/Misc/MMT_LootRollConfig.xml"

MAGIC_XML = "1.7/Defs/ThingDefs_Items/MMT_Items_MagicModules.xml"

VALID_CATEGORIES = {"Offense", "Tempo", "Elemental", "Control", "Sustain", "Utility", "Tradeoff", "Magic"}
VALID_WTYPES = {"Any", "MeleeOnly", "RangedOnly"}
VALID_POLICIES = {"Normal", "EliteOnly", "BossOnly", "Never"}

EXPECTED_MELEE_ONLY = {
    "MMT_WeaponModLifeLeech", "MMT_WeaponModVampire", "MMT_WeaponModHeavy", "MMT_WeaponModSplash",
}
EXPECTED_RANGED_ONLY = {"MMT_WeaponModRangedLeech", "MMT_WeaponModMagazine", "MMT_WeaponModLongRange"}


def _read(path: str) -> str:
    return Path(path).read_text(encoding="utf-8")


def _float_li(node, tag: str) -> float:
    return float(child_text(node, tag) or "0")


def _check_module_metadata(modules: dict, slot_key: str) -> list:
    for name, node in modules.items():
        ext = node.find("modExtensions/li[@Class='MyModeTest.ModuleExtension']")
        if ext is None:
            fail(f"{name} 缺少 ModuleExtension")
            continue
        assert_equal(child_text(ext, "slotKey"), slot_key, f"{name} slotKey")
        assert_equal(child_text(node, "stackLimit"), "1", f"{name} stackLimit（防不同稀有度混堆串值）")
        cat = child_text(ext, "category") or ""
        if cat not in VALID_CATEGORIES:
            fail(f"{name} category 非法: {cat!r}")
        grade_s = child_text(ext, "lootGrade")
        if grade_s is None or not grade_s.lstrip("-").isdigit() or not (0 <= int(grade_s) <= 3):
            fail(f"{name} lootGrade 应为 0~3 整数，实际 {grade_s}")
        if _float_li(ext, "weight") <= 0:
            fail(f"{name} weight 必须为正")
        if (child_text(ext, "weaponTypeLimit") or "") not in VALID_WTYPES:
            fail(f"{name} weaponTypeLimit 非法: {child_text(ext, 'weaponTypeLimit')}")
        if (child_text(ext, "enemyPolicy") or "") not in VALID_POLICIES:
            fail(f"{name} enemyPolicy 非法: {child_text(ext, 'enemyPolicy')}")
        for btag in ("inPlayerGearLoot", "hazard"):
            if (child_text(ext, btag) or "") not in ("true", "false"):
                fail(f"{name} {btag} 必须为 true/false")

        effects = ext.findall("effects/li")
        if not effects:
            fail(f"{name} effects 为空")
        for ef in effects:
            if ef.find("key") is None or ef.find("valuePerItem") is None:
                fail(f"{name} 存在缺 key/valuePerItem 的效果项")
            if (child_text(ef, "scaleWithRarity") or "") not in ("true", "false"):
                fail(f"{name} 效果 {child_text(ef, 'key')} 缺少显式 scaleWithRarity")
        # 危险特效词条不得标记为 Normal 进普通杂兵池
        if (child_text(ext, "hazard") or "") == "true" and (child_text(ext, "enemyPolicy") or "") == "Normal":
            fail(f"{name} 标记为 hazard=true 却仍对普通敌人 Normal 开放")

    cats = lambda pred: {n for n, nd in modules.items()
                         if (nd.find("modExtensions/li[@Class='MyModeTest.ModuleExtension']") is not None
                             and pred(nd.find("modExtensions/li[@Class='MyModeTest.ModuleExtension']")))}
    return None


def _effects_dict(node) -> dict:
    ext = node.find("modExtensions/li[@Class='MyModeTest.ModuleExtension']")
    return {child_text(ef, "key"): ef for ef in ext.findall("effects/li")}


def validate_loot_roll() -> None:
    require_files([LOOTROLL_CS, LOOTVALUE_CS, MARKETVALUE_XML, WEAPON_ENH_CS, APPAREL_ENH_CS,
                   ENCHANT_CONFIG_CS, IFACE_CS, COMMON_CS, SETTINGS_CS, MOD_CS,
                   WEAPON_XML, APPAREL_XML, MAGIC_XML, CONFIG_XML])

    w_modules = def_map(parse_xml(WEAPON_XML))
    a_modules = def_map(parse_xml(APPAREL_XML))
    magic_modules = def_map(parse_xml(MAGIC_XML))
    if len(w_modules) != 49:
        fail(f"武器附魔模块应为 49 个，实际 {len(w_modules)}")
    if len(a_modules) != 25:
        fail(f"防具附魔模块应为 25 个，实际 {len(a_modules)}")
    if len(magic_modules) != 11:
        fail(f"MO 魔法附魔模块应为 11 个，实际 {len(magic_modules)}")

    _check_module_metadata(w_modules, "WeaponEnchant")
    _check_module_metadata(a_modules, "ApparelEnchant")
    for name, node in magic_modules.items():
        ext = node.find("modExtensions/li[@Class='MyModeTest.ModuleExtension']")
        sk = child_text(ext, "slotKey") if ext is not None else ""
        if sk not in ("WeaponEnchant", "ApparelEnchant"):
            fail(f"{name} slotKey 非法: {sk}")
        _check_module_metadata({name: node}, sk)
        if child_text(ext, "category") != "Magic" or child_text(ext, "enemyPolicy") != "Never" \
                or child_text(ext, "inPlayerGearLoot") != "false":
            fail(f"MO 魔法模块 {name} 必须 category=Magic、enemyPolicy=Never、inPlayerGearLoot=false（防混进非魔法装备随机池）")

    def all_cats(pred):
        out = set()
        for src in (w_modules, a_modules, magic_modules):
            for name, node in src.items():
                ext = node.find("modExtensions/li[@Class='MyModeTest.ModuleExtension']")
                if ext is not None and pred(ext):
                    out.add(name)
        return out

    # ---- 近战/远程限定清单（元数据驱动） ----
    melee_only = all_cats(lambda e: (child_text(e, "weaponTypeLimit") or "") == "MeleeOnly")
    ranged_only = all_cats(lambda e: (child_text(e, "weaponTypeLimit") or "") == "RangedOnly")
    if melee_only != EXPECTED_MELEE_ONLY:
        fail(f"MeleeOnly 武器词条集合不符：{sorted(melee_only)}")
    if ranged_only != EXPECTED_RANGED_ONLY:
        fail(f"RangedOnly 武器词条集合不符：{sorted(ranged_only)}")

    # ---- 防崩护栏抽查 ----
    tradeoffs = all_cats(lambda e: (child_text(e, "category") or "") == "Tradeoff")
    for name in tradeoffs:
        src = w_modules.get(name) or a_modules.get(name) or magic_modules[name]
        ext = src.find("modExtensions/li[@Class='MyModeTest.ModuleExtension']")
        if child_text(ext, "enemyPolicy") != "Never":
            fail(f"Tradeoff 词条 {name} 的 enemyPolicy 必须为 Never（不进敌人随机池）")

    for mod_name, keys in (
        ("MMT_WeaponModBlitz", ("WeaponCooldownFactor", "WeaponDamageFactor")),
        ("MMT_WeaponModRiot", ("WeaponDamageFactor", "WeaponSuppression")),
        ("MMT_WeaponModGambler", ("WeaponHitChance",)),
        ("MMT_WeaponModOverload", ("WeaponCooldownFactor",)),
        ("MMT_WeaponModSureHit", ("WeaponGuaranteedHit", "WeaponWarmupFactor")),
        ("MMT_WeaponModMagazine", ("WeaponBurstShots",)),
        ("MMT_WeaponModLongRange", ("WeaponRangeBonus",)),
        ("MMT_WeaponModBrutal", ("WeaponCritDamage",)),
        ("MMT_WeaponModDisarm", ("WeaponDisarm",)),
    ):
        src = w_modules[mod_name]
        efs = _effects_dict(src)
        for k in keys:
            ef = efs.get(k)
            if ef is None or child_text(ef, "scaleWithRarity") != "false":
                fail(f"{mod_name} 的 {k} 必须为固定效果 scaleWithRarity=false")

    blitz = _effects_dict(w_modules["MMT_WeaponModBlitz"])
    if _float_li(blitz["WeaponDamageFactor"], "valuePerItem") < -0.25:
        fail("Blitz 伤害代价过低，存在打空伤害配高速触发风险")

    disarm = _effects_dict(w_modules["MMT_WeaponModDisarm"])["WeaponDisarm"]
    if _float_li(disarm, "valuePerItem") > 0.03:
        fail("缴械概率不得超过 0.03")

    for name in ("MMT_ApparelModPorter", "MMT_ApparelModDiligent", "MMT_ApparelModImmunity",
                 "MMT_WeaponModSmoke", "MMT_ApparelModToxicCloud"):
        src = a_modules.get(name) or w_modules.get(name) or magic_modules[name]
        ext = src.find("modExtensions/li[@Class='MyModeTest.ModuleExtension']")
        if child_text(ext, "inPlayerGearLoot") != "false":
            fail(f"生活/烟雾毒雾类词条 {name} 不应进入装备随机附魔池（inPlayerGearLoot 应 false）")

    # ---- MMT_LootRollConfig.xml 结构合法性 ----
    cfg_nodes = parse_xml(CONFIG_XML).findall("MyModeTest.MMT_LootRollConfigDef")
    if len(cfg_nodes) != 1 or child_text(cfg_nodes[0], "defName") != "MMT_LootRollConfig":
        fail("MMT_LootRollConfig.xml 缺少 defName=MMT_LootRollConfig 的配置 Def")
    cfg = cfg_nodes[0]

    raiders = cfg.findall("raiderBands/li")
    if len(raiders) != 9:
        fail(f"raiderBands 应为 9 档（F~SSS），实际 {len(raiders)}")
    prev_chance = -1.0
    for i, b in enumerate(raiders):
        for pre in ("weapon", "armor"):
            lv0 = int(child_text(b, pre + "LevelMin") or "-1")
            lv1 = int(child_text(b, pre + "LevelMax") or "-1")
            if not (0 <= lv0 <= lv1 <= 15):
                fail(f"raiderBands[{i}] {pre} 等级区间非法: {lv0}~{lv1}")
        ch = _float_li(b, "enchantChance")
        if not (0.0 <= ch <= 1.0) or ch < prev_chance:
            fail(f"raiderBands[{i}] enchantChance 应在 0~1 且随位阶不减（实际 {ch}，前档 {prev_chance}）")
        prev_chance = ch
        rmin, rmax = int(child_text(b, "rarityMin")), int(child_text(b, "rarityMax"))
        if not (0 <= rmin <= rmax <= 5):
            fail(f"raiderBands[{i}] 普通敌人词条稀有度必须在 F~A（0~5）内，实际 {rmin}~{rmax}")
        cats = [li.text for li in b.findall("allowedCategories/li")]
        if not cats or "Tradeoff" in cats:
            fail(f"raiderBands[{i}] allowedCategories 非法或混入 Tradeoff: {cats}")

    elites = cfg.findall("eliteBands/li")
    if len(elites) != 9:
        fail(f"eliteBands 应为 9 档，实际 {len(elites)}")
    for i, b in enumerate(elites):
        rmin, rmax = int(child_text(b, "rarityMin")), int(child_text(b, "rarityMax"))
        if not (0 <= rmin <= rmax <= 8):
            fail(f"eliteBands[{i}] 稀有度区间非法: {rmin}~{rmax}")
        if not (1 <= int(child_text(b, "bossGuaranteedEnchants")) <= 3):
            fail(f"eliteBands[{i}] bossGuaranteedEnchants 应在 1~3")
    sss_e = elites[8]
    if child_text(sss_e, "bossGuaranteedEnchants") != "2" or _float_li(sss_e, "thirdEnchantChance") <= 0:
        fail("SSS 精英档应配置 Boss 保底 2 条且 thirdEnchantChance > 0（Boss 25% 第 3 条）")

    rewards = cfg.findall("rewardBands/li")
    if len(rewards) != 5:
        fail(f"rewardBands 应为 5 档（Band1~5），实际 {len(rewards)}")
    prev_lv = -1
    for i, b in enumerate(rewards):
        lv0 = int(child_text(b, "levelMin"))
        lv1 = int(child_text(b, "levelMax"))
        if lv0 < prev_lv or lv0 > lv1 or lv1 > 15:
            fail(f"rewardBands[{i}] 等级区间非法或未递增: {lv0}~{lv1}")
        prev_lv = lv0
        tc = _float_li(b, "tradeoffChance")
        if not (0.0 <= tc <= 0.1):
            fail(f"rewardBands[{i}] tradeoffChance 应在 0~0.1（Tradeoff 惊喜占比 ≤10%），实际 {tc}")
        cats = [li.text for li in b.findall("allowedCategories/li")]
        if not cats or "Tradeoff" in cats:
            fail(f"rewardBands[{i}] 主 allowedCategories 不应直接混入 Tradeoff")

    for tag, want_len in (("moduleDropGradeWeights", 20), ("bossModuleGradeWeights", 36)):
        vals = [float(li.text or "0") for li in cfg.findall(f"{tag}/li")]
        if len(vals) != want_len or any(v < 0 for v in vals):
            fail(f"{tag} 应为 {want_len} 个非负权重，实际 {len(vals)}")
        for row in range(want_len // 4):
            if sum(vals[row * 4:row * 4 + 4]) <= 0:
                fail(f"{tag} 第 {row} 档权重和必须 >0")

    # ---- C# 掷点入口与调用点分离 ----
    cs = _read(LOOTROLL_CS)
    for token in ("RollRaiderGear", "RollEliteGear", "RollEliteGearForPawn", "RollPlayerReward",
                  "FillEmptySlotsPlayer", "UpgradeGearOnly", "UpgradeGearLevelOnly",
                  "RollModuleDropForBoss", "TryAddEnchantDirect", "TryRaiderTier",
                  "nameof(PawnWeaponGenerator.TryGenerateWeaponFor)",
                  "nameof(PawnApparelGenerator.GenerateStartingApparelFor)",
                  "MMTSettings.LootRollEnabled", "MMTSettings.PlayerLootRollEnabled",
                  "MMTSettings.LootRollChanceFactor"):
        if token not in cs:
            fail(f"LootRoll.cs 缺少: {token}")
    for gone in ("RollForTier", "WeaponLow", "WeaponExtreme", "MeleeOnlyWeaponMods", "HazardMods",
                 "TierForPoints", "RollForPoints", "lootWealthFactor"):
        if gone in cs:
            fail(f"LootRoll.cs 不应再保留旧硬编码池/旧模型符号: {gone}")

    def require_tokens(path, must=(), absent=()):
        txt = _read(path)
        for t in must:
            if t not in txt:
                fail(f"{path} 缺少接线 {t}")
        for t in absent:
            if t in txt:
                fail(f"{path} 不应再调用旧接口 {t}")

    require_tokens("Source/MyModeTest/Quests/Dungeon.cs",
                   must=("LootRoll.RollPlayerReward", "RollCraftRarity"), absent=("RollForTier",))
    require_tokens("Source/MyModeTest/Rpg/IsekaiForgeMerge.cs",
                   must=("LootRoll.RollPlayerReward", "RollModuleDropForBoss", "mc.rarityIndex = 0;"),
                   absent=("RollForTier",))
    require_tokens("Source/MyModeTest/Quests/Maze/MazeLootBudget.cs",
                   must=("LootRoll.RollPlayerReward", "LootRoll.FillEmptySlotsPlayer"), absent=("RollForTier",))
    require_tokens("Source/MyModeTest/Quests/Maze/MazeLeftoverUpgrade.cs",
                   must=("LootRoll.UpgradeGearLevelOnly",), absent=("RollForTier",))
    require_tokens("Source/MyModeTest/Patches/EliteRaidPlusCompat.cs",
                   must=("LootRoll.UpgradeGearOnly",), absent=("RollForTier",))
    require_tokens("Source/MyModeTest/Quests/EliteAffix.cs", must=("LootRoll.RollEliteGearForPawn",))

    # ---- 底层数值硬顶与去双加 ----
    require_tokens(WEAPON_ENH_CS, must=(
        "TotalRangedCooldownFactor", "TotalMeleeCooldownFactor", "TryAddEnchantDirect",
        "GuardianReduce", "ModuleScaleTag", "MMT_EnchantStunCooldown",
        "Mathf.Min(0.5f, comp.GetEffectSum(ModuleEffectKeys.WeaponGuaranteedHit))",
        "Mathf.Min(0.15f, comp.GetEffectSum(ModuleEffectKeys.WeaponStunChance))",
        "Mathf.Min(0.15f, comp.GetEffectSum(ModuleEffectKeys.WeaponSuppression))",
        "Mathf.Min(0.03f, comp.GetEffectSum(ModuleEffectKeys.WeaponDisarm))",
    ))
    app_cs = _read(APPAREL_ENH_CS)
    require_tokens(APPAREL_ENH_CS, must=("LevelArmorFactor", "armorRelativePerLevel", "TryAddEnchantDirect"))
    if "levelArmorSum" in app_cs or "__result + comp.LevelArmorAdd" in app_cs:
        fail("ApparelEnhance.cs 仍存在向 pawn 三防重复加等级护甲的逻辑（双层加甲）")

    require_tokens(IFACE_CS, must=("ApplyCombinedDamageMitigation", "0.35f", "wc.GuardianReduce"))
    require_tokens(ENCHANT_CONFIG_CS, must=("ef.scaleWithRarity", "rarityUpCosts", "RarityUpCost",
                                            "ConsumeModuleDogfood", "scaleWithRarity"))
    require_tokens(COMMON_CS, must=("TryAddEnchantDirect", "bool ValueDiscounted"))

    # ---- 设置项持久化与面板 ----
    settings = _read(SETTINGS_CS)
    mod = _read(MOD_CS)
    for field in ("lootRollEnabled", "playerLootRollEnabled", "lootRollChanceFactor", "enemyGearValueFactor",
                  "raidEdlScalingEnabled", "lootValueBonusEnabled", "lootValuePerLevel", "lootValueEnchantFactor"):
        if field not in settings or f'"{field}"' not in settings:
            fail(f"MMTSettings 缺少字段或持久化 {field}")
        if f"s.{field}" not in mod:
            fail(f"设置面板缺少条目 {field}")
    if "lootWealthFactor" in settings:
        fail("MMTSettings 不应再出现已移除的 lootWealthFactor")

    # ---- MarketValue StatPart ----
    lv = _read(LOOTVALUE_CS)
    for token in ("StatPart_MMTEnhanceValue", "TransformValue", "ExplanationPart",
                  "MMTSettings.LootValueBonusEnabled", "MMTSettings.LootValuePerLevel",
                  "MMTSettings.LootValueEnchantFactor", "MMTSettings.EnemyGearValueFactor",
                  "ValueDiscounted", "HasOnlyFixedEffects"):
        if token not in lv:
            fail(f"LootValueStat.cs 缺少: {token}")
    patch = _read(MARKETVALUE_XML)
    if 'defName="MarketValue"' not in patch or "StatPart_MMTEnhanceValue" not in patch:
        fail("MMT_Patch_MarketValue.xml 未把 StatPart_MMTEnhanceValue 挂进 MarketValue parts")

    print(f"loot_roll: OK（武器 {len(w_modules)} + 防具 {len(a_modules)} + MO魔法 {len(magic_modules)} 模块元数据完备，三套掷点与全局硬顶接线齐全）")


SUITES = {"loot_roll": validate_loot_roll}
