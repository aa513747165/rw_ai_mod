#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""强化/精炼合并与双属性附魔静态验证（由 tools/validate_new.py 自动发现）。"""
from __future__ import annotations

from pathlib import Path

from validate_mod import assert_equal, child_text, def_map, fail, parse_xml, require_files

CONFIG_XML = "1.7/Defs/Misc/MMT_EnchantConfig.xml"
MODULES_PATCH_XML = "1.7/Patches/MMT_Patch_EnchantModules.xml"
LEVEL_STATS_PATCH_XML = "1.7/Patches/MMT_Patch_EnhanceLevelStats.xml"
MERGE_PATCH_XML = "1.7/Patches/MMT_Patch_IsekaiForgeMerge.xml"
W_PATCH_XML = "1.7/Patches/MMT_Patch_WeaponEnhancement.xml"
A_PATCH_XML = "1.7/Patches/MMT_Patch_ApparelEnhancement.xml"
SHIELD1_XML = "1.7/Defs/ThingDefs_Items/MMT_Items_ChargeShield.xml"
SHIELD2_XML = "1.7/Defs/ThingDefs_Items/MMT_Items_ShieldTiers.xml"
W_MODULES_XML = "1.7/Defs/ThingDefs_Items/MMT_Items_WeaponModules.xml"
A_MODULES_XML = "1.7/Defs/ThingDefs_Items/MMT_Items_ApparelModules.xml"
W_RECIPES_XML = "1.7/Defs/RecipeDefs/MMT_Recipes_WeaponEnhance.xml"
A_RECIPES_XML = "1.7/Defs/RecipeDefs/MMT_Recipes_ApparelEnhance.xml"
BENCH_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_WeaponEnhance.xml"
JOBS_XML = "1.7/Defs/JobDefs/MMT_Jobs.xml"

CS_CONFIG = "Source/MyModeTest/Rpg/EnchantConfig.cs"
CS_BRIDGE = "Source/MyModeTest/Rpg/IsekaiForgeMerge.cs"
CS_UPGRADE = "Source/MyModeTest/Rpg/EnchantUpgradeJob.cs"
CS_STATPARTS = "Source/MyModeTest/Rpg/EnhanceLevelStatParts.cs"
CS_COMMON = "Source/MyModeTest/Core/EnhanceCommon.cs"
CS_WEAPON = "Source/MyModeTest/Rpg/WeaponEnhance.cs"
CS_APPAREL = "Source/MyModeTest/Rpg/ApparelEnhance.cs"
CS_MODULE = "Source/MyModeTest/Rpg/ModuleSystem.cs"
CS_SETTINGS = "Source/MyModeTest/Core/MMTSettings.cs"
CS_MOD = "Source/MyModeTest/Core/MyModeTestMod.cs"
CS_LOOTROLL = "Source/MyModeTest/Rpg/LootRoll.cs"
CS_WORLDBOSS = "Source/MyModeTest/Quests/WorldBoss.cs"
PROMPTS_MD = "docs/mmt-rune-modules-texture-prompts.md"

# 17 个 Isekai RuneDef 去重映射（目标为 None 的走代码近远程特殊分支，此处给候选目标集合）
RUNE_MAP_EXPECTED = {
    "Isekai_RuneDef_Fury": {"MMT_WeaponModSwift"},
    "Isekai_RuneDef_Precision": {"MMT_WeaponModAccurate"},
    "Isekai_RuneDef_Vampirism": {"MMT_WeaponModLifeLeech", "MMT_WeaponModRangedLeech"},
    "Isekai_RuneDef_Frost": {"MMT_WeaponModFrost"},
    "Isekai_RuneDef_Sharpness": {"MMT_WeaponModPierce"},
    "Isekai_RuneDef_Devastation": {"MMT_WeaponModSharp"},
    "Isekai_RuneDef_Thunder": {"MMT_WeaponModThunder"},
    "Isekai_RuneDef_Flame": {"MMT_WeaponModFlame"},
    "Isekai_RuneDef_Havoc": {"MMT_WeaponModSplash"},
    "Isekai_RuneDef_Evasion": {"MMT_ApparelModEvasion"},
    "Isekai_RuneDef_Resistance": {"MMT_ApparelModAbsorb"},
    "Isekai_RuneDef_Bulwark": {"MMT_ApparelModAbsorb"},
    "Isekai_RuneDef_Regeneration": {"MMT_ApparelModRegen"},
    "Isekai_RuneDef_Warding": {"MMT_ApparelModGrit"},
    "Isekai_RuneDef_Vitality": {"MMT_ApparelModImmunity"},
    "Isekai_RuneDef_Swiftness": {"MMT_ApparelModSwift"},
    "Isekai_RuneDef_Fortitude": {"MMT_ApparelModDurability"},
}

NEW_MODULES = {
    "MMT_WeaponModSplash": ("WeaponSplash", "中级"),
    "MMT_WeaponModFlame": ("WeaponFireDamage", "高级"),
    "MMT_WeaponModThunder": ("WeaponStunChance", "极品"),
    "MMT_ApparelModDurability": ("ApparelMaxHitPoints", "中级"),
}

# 预期材料阶梯：(maxLevel, [(frozenset(defs), count, countPerLevel), ...])
EXPECTED_MATERIAL_TIERS = [
    (3, [(frozenset({"Isekai_SmallManaCore"}), 3, 0)]),
    (6, [(frozenset({"Isekai_ManaCore"}), 3, 0),
         (frozenset({"MMT_Tungsten", "MMT_Titanium"}), 2, 0)]),
    (9, [(frozenset({"Isekai_BigManaCore"}), 5, 0),
         (frozenset({"MMT_AncientAlloy"}), 3, 0)]),
    (12, [(frozenset({"MMT_EnergyCrystal"}), 8, 0),
          (frozenset({"MMT_ArchotechShard"}), 2, 0),
          (frozenset({"Isekai_HugeManaCore"}), 0, 1)]),
    (15, [(frozenset({"MMT_EnergyCrystal"}), 10, 0),
          (frozenset({"MMT_ArchotechShard"}), 3, 0),
          (frozenset({"MMT_AncientDatacore"}), 1, 0),
          (frozenset({"Isekai_ReinforcementCore"}), 0, 1)]),
]


def _read(path: str) -> str:
    return Path(path).read_text(encoding="utf-8")


def _check_material_tiers(path: str, min_blocks: int) -> None:
    root = parse_xml(path)
    blocks = root.findall(".//materialTiers")
    if len(blocks) < min_blocks:
        fail(f"{path} materialTiers 段数不足 {min_blocks}（实际 {len(blocks)}）")
    for idx, block in enumerate(blocks):
        tiers = block.findall("li")
        if len(tiers) != len(EXPECTED_MATERIAL_TIERS):
            fail(f"{path} 第 {idx} 处材料阶梯应有 5 段，实际 {len(tiers)}")
            continue
        for tier_node, (exp_max, exp_opts) in zip(tiers, EXPECTED_MATERIAL_TIERS):
            max_lv = int(child_text(tier_node, "maxLevel") or "0")
            if max_lv != exp_max:
                fail(f"{path} 材料段 maxLevel 应为 {exp_max}，实际 {max_lv}")
            got = set()
            for opt in tier_node.findall("options/li"):
                defs = frozenset(li.text for li in opt.findall("defs/li"))
                count = int(opt.findtext("count") or "0")
                cpl = int(opt.findtext("countPerLevel") or "0")
                got.add((defs, count, cpl))
            if got != set(exp_opts):
                fail(f"{path} maxLevel={exp_max} 材料与合并表不一致：{sorted(map(str, got))}")


def validate_forge_merge() -> None:
    require_files([CONFIG_XML, MODULES_PATCH_XML, LEVEL_STATS_PATCH_XML, MERGE_PATCH_XML,
                   W_PATCH_XML, A_PATCH_XML, SHIELD1_XML, SHIELD2_XML,
                   W_MODULES_XML, A_MODULES_XML, W_RECIPES_XML, A_RECIPES_XML,
                   BENCH_XML, JOBS_XML, CS_CONFIG, CS_BRIDGE, CS_UPGRADE, CS_STATPARTS,
                   CS_COMMON, CS_WEAPON, CS_APPAREL, CS_MODULE, CS_SETTINGS, CS_MOD,
                   CS_LOOTROLL, CS_WORLDBOSS, PROMPTS_MD])

    # ---- 1. 全局配置 XML ----
    cfg_root = parse_xml(CONFIG_XML)
    cfg = cfg_root.find("MyModeTest.MMT_EnchantConfigDef")
    if cfg is None or child_text(cfg, "defName") != "MMT_EnchantConfig":
        fail("缺少 MMT_EnchantConfig 配置 Def（根节点 MyModeTest.MMT_EnchantConfigDef）")
    else:
        labels = [li.text for li in cfg.findall("rarityLabels/li")]
        if labels != ["F", "E", "D", "C", "B", "A", "S", "SS", "SSS"]:
            fail(f"稀有度标签错误：{labels}")
        rf = [float(li.text) for li in cfg.findall("rarityFactors/li")]
        if rf != [1.0, 1.1, 1.2, 1.3, 1.4, 1.5, 1.7, 1.9, 2.2]:
            fail(f"稀有度倍率错误：{rf}")
        tf = [float(li.text) for li in cfg.findall("tierFactors/li")]
        if tf != [1.0, 1.12, 1.25, 1.4, 1.6]:
            fail(f"阶级倍率错误（应 1.0/1.12/1.25/1.4/1.6）：{tf}")
        weights = [float(li.text) for li in cfg.findall("craftRarityWeights/li")]
        if len(weights) != 6 or sum(weights) <= 0:
            fail("craftRarityWeights 应为 6 个正权重（F~A）")
        assert_equal(child_text(cfg, "migratedRuneRarityIndex"), "5", "旧档符文迁移稀有度（A）")
        drop_chances = cfg.findall("bossModuleDropChances/li")
        if len(drop_chances) != 9:
            fail("bossModuleDropChances 应有 9 档")
        expected_costs = [
            ("5", "1", "0", "0"),
            ("10", "1", "0", "0"),
            ("20", "2", "3", "0"),
            ("35", "3", "6", "0"),
        ]
        costs = cfg.findall("tierUpCosts/li")
        if len(costs) != 4:
            fail(f"升阶材料应有 4 档，实际 {len(costs)}")
        else:
            for node, exp in zip(costs, expected_costs):
                got = tuple(node.findtext(tag) for tag in
                            ("manaEssence", "duplicateModule", "energyCrystal", "datacore"))
                if got != exp:
                    fail(f"升阶材料 {got} 应为 {exp}")
        assert_equal(child_text(cfg, "manaEssenceDef"), "Isekai_ManaEssence", "魔力精华 def")
        assert_equal(child_text(cfg, "energyCrystalDef"), "MMT_EnergyCrystal", "能量结晶 def")
        assert_equal(child_text(cfg, "datacoreDef"), "MMT_AncientDatacore", "远古数据核心 def")
        assert_equal(child_text(cfg, "archotechShardDef"), "MMT_ArchotechShard", "远古碎晶 def")
        expected_rup = [
            ("8", "0", "0"), ("15", "0", "0"), ("25", "1", "0"), ("40", "2", "0"), ("70", "4", "1"),
        ]
        rup = cfg.findall("rarityUpCosts/li")
        if len(rup) != 5:
            fail(f"模块升稀材料应有 5 档（F→E 至 B→A），实际 {len(rup)}")
        else:
            for node, exp in zip(rup, expected_rup):
                got = tuple(node.findtext(tag) for tag in ("manaEssence", "energyCrystal", "archotechShard"))
                if got != exp:
                    fail(f"模块升稀材料 {got} 应为 {exp}")

    # ---- 2. 5 处强化材料阶梯一致（武器×2 / 防具×1 / MMT护盾×3） ----
    _check_material_tiers(W_PATCH_XML, 2)
    _check_material_tiers(A_PATCH_XML, 1)
    _check_material_tiers(SHIELD1_XML, 1)
    _check_material_tiers(SHIELD2_XML, 2)
    _check_material_tiers(W_PATCH_XML, 2)

    # 新强化等级参数字段在武器/防具 patch 配置
    w_patch_text = _read(W_PATCH_XML)
    for tag in ("meleeDamageBonusPerLevel", "rangedDamageBonusPerLevel", "meleeCooldownReductionPerLevel",
                "rangedCooldownReductionPerLevel", "rangedAccuracyPerLevel", "massReductionPerLevel",
                "maxHitPointsLinearPerLevel", "maxHitPointsQuadPerLevel"):
        if f"<{tag}>" not in w_patch_text:
            fail(f"武器强化补丁缺少参数字段 {tag}")
    a_patch_text = _read(A_PATCH_XML)
    for tag in ("armorAddPerLevel", "armorRelativePerLevel", "moveSpeedBonusPerLevel", "massReductionPerLevel"):
        if f"<{tag}>" not in a_patch_text:
            fail(f"防具强化补丁缺少参数字段 {tag}")

    # ---- 3. 新模块、配方、贴图、入池一致性 ----
    w_modules = def_map(parse_xml(W_MODULES_XML))
    a_modules = def_map(parse_xml(A_MODULES_XML))
    w_recipes = def_map(parse_xml(W_RECIPES_XML))
    a_recipes = def_map(parse_xml(A_RECIPES_XML))
    bench_recipes = [li.text for li in def_map(parse_xml(BENCH_XML))["MMT_WeaponEnhanceBench"].findall("recipes/li")]
    all_mods = {**w_modules, **a_modules}
    for name, (key, _) in NEW_MODULES.items():
        if name not in all_mods:
            fail(f"缺少符文合并模块 {name}")
            continue
        node = all_mods[name]
        ext = node.find("modExtensions/li[@Class='MyModeTest.ModuleExtension']")
        keys = [child_text(li, "key") for li in ext.findall("effects/li")] if ext is not None else []
        if keys != [key]:
            fail(f"{name} 效果键应为 {[key]}，实际 {keys}")
        assert_equal(child_text(node, "stackLimit"), "1", f"{name} stackLimit（防稀有度混堆）")
        recipe = "MMT_Make" + name[len("MMT_"):]
        if recipe not in w_recipes and recipe not in a_recipes:
            fail(f"缺少模块配方 {recipe}")
        if recipe not in bench_recipes:
            fail(f"强化台未挂配方 {recipe}")
        tex_dir = "WeaponMod" if name.startswith("MMT_Weapon") else "ApparelMod"
        tex = Path(f"1.7/Textures/Things/Item/MMT/{tex_dir}/{name}.png")
        if not tex.exists():
            fail(f"{name} 缺少贴图 {tex}")
        # 词条池已改为 XML ModuleExtension 元数据驱动，不再硬编码 defName 进 LootRoll.cs
        for tag in ("category", "lootGrade", "weight", "weaponTypeLimit", "enemyPolicy"):
            if not (child_text(ext, tag) or "").strip():
                fail(f"{name} ModuleExtension 缺少元数据 {tag}")

    # ---- 4. 17 个符文映射覆盖与目标模块存在 ----
    bridge_cs = _read(CS_BRIDGE)
    for rune_name, targets in RUNE_MAP_EXPECTED.items():
        if f'"{rune_name}"' not in bridge_cs:
            fail(f"合并桥缺少符文映射 {rune_name}")
        for target in targets:
            if f'"{target}"' not in bridge_cs:
                fail(f"符文 {rune_name} 的目标模块 {target} 未写入映射代码")
            if target not in all_mods:
                fail(f"符文映射目标模块 {target} 在 XML 中不存在")

    # ---- 5. 接口/双属性存储/升阶方法实现 ----
    common_cs = _read(CS_COMMON)
    for token in ("EnchantRarities", "EnchantTiers", "AddEnchant(ThingDef moduleDef, int rarityIndex, int tier)",
                  "TryAddEnchantDirect", "ValueDiscounted",
                  "AddMigratedEnchant", "CanUpgradeEnchantTier", "UpgradeEnchantTier", "EnhanceCondition"):
        if token not in common_cs:
            fail(f"EnhanceCommon.cs 缺少 {token}")
    for path in (CS_WEAPON, CS_APPAREL):
        cs = _read(path)
        for token in ("EnchantRarities", "EnchantTiers", "AddEnchant(ThingDef moduleDef, int rarityIndex, int tier)",
                      "AddMigratedEnchant", "UpgradeEnchantTier", "CanUpgradeEnchantTier",
                      "EnchantConfig.BuildEffectSumCache", "EnhanceCondition.Preserve"):
            if token not in cs:
                fail(f"{path} 缺少 {token}")

    # ---- 6. JobDef 与升阶驱动 ----
    jobs = def_map(parse_xml(JOBS_XML))
    assert_equal(child_text(jobs.get("MMT_UpgradeEnchantTier"), "driverClass"),
                 "MyModeTest.JobDriver_UpgradeEnchantTier", "升阶 JobDef driverClass")
    for token in ("JobDriver_UpgradeEnchantTier", "ConsumeFromInventory", "UpgradeEnchantTier",
                  "ConsumeModuleDogfood", "EnchantTierUpMenu"):
        if token not in _read(CS_UPGRADE):
            fail(f"EnchantUpgradeJob.cs 缺少 {token}")
    assert_equal(child_text(jobs.get("MMT_UpgradeModuleRarity"), "driverClass"),
                 "MyModeTest.JobDriver_UpgradeModuleRarity", "模块升稀 JobDef driverClass")
    cs_rup = _read("Source/MyModeTest/Rpg/ModuleRarityUpJob.cs")
    for token in ("ModuleRarityUpMenu", "JobDriver_UpgradeModuleRarity", "BuildRarityUpMaterials"):
        if token not in cs_rup:
            fail(f"ModuleRarityUpJob.cs 缺少 {token}")
    if "CountModuleDogfood" not in _read(CS_CONFIG):
        fail("EnchantConfig.cs 缺少任意模块狗粮计数 CountModuleDogfood")

    # ---- 7. 补丁 XML 校验 ----
    mp = _read(MODULES_PATCH_XML)
    for token in ("CompProperties_EnchantModule", "<stackLimit>1</stackLimit>", "WeaponEnchant", "ApparelEnchant"):
        if token not in mp:
            fail(f"MMT_Patch_EnchantModules.xml 缺少 {token}")
    ls = _read(LEVEL_STATS_PATCH_XML)
    for token in ("StatPart_MMTWeaponLevelRangedAccuracy", "ShootingAccuracyPawn",
                  "StatPart_MMTEnhanceMass", "Mass", "StatPart_MMTEnhanceMaxHitPoints", "MaxHitPoints"):
        if token not in ls:
            fail(f"MMT_Patch_EnhanceLevelStats.xml 缺少 {token}")
    mg = _read(MERGE_PATCH_XML)
    for token in ("Isekai_CraftRune_", "Isekai_RunicStation", "PatchOperationRemove"):
        if token not in mg:
            fail(f"MMT_Patch_IsekaiForgeMerge.xml 缺少 {token}")

    # ---- 8. 合并桥与设置/掉落/改道接线 ----
    for token in ("EnableForgeSystem", "MethodType.Getter", "CompForgeEnhancement", "Patch_ForgeBuildingGizmos",
                  "Patch_ForgeBuildingFloatMenu", "MakeThing", "ForgeItemGenerator.TryApplyRandomEnhancement",
                  "nameof(Pawn.Kill)", "BossRankOf", "IsMazeMap", "Game.FinalizeInit", "MigrateLegacyForgeData"):
        if token not in bridge_cs:
            fail(f"IsekaiForgeMerge.cs 缺少 {token}")
    settings_cs = _read(CS_SETTINGS)
    if "mergeIsekaiForgeEnabled" not in settings_cs or '"mergeIsekaiForgeEnabled"' not in settings_cs:
        fail("MMTSettings 缺少 mergeIsekaiForgeEnabled 字段或持久化")
    if "s.mergeIsekaiForgeEnabled" not in _read(CS_MOD):
        fail("设置面板缺少 mergeIsekaiForgeEnabled 开关")
    if "DropBossEnchantModule" not in _read(CS_WORLDBOSS):
        fail("WorldBoss.GiveReward 缺少 Boss 模块掉落兜底调用")
    for token in ("RollModuleDropForBoss", "mc.rarityIndex = 0;", "LootRoll.RollPlayerReward"):
        if token not in bridge_cs:
            fail(f"IsekaiForgeMerge.cs 缺少新掷点接线 {token}")
    if "scaleWithRarity" not in _read(CS_CONFIG):
        fail("EnchantConfig.cs BuildEffectSumCache 未按 ModuleEffect.scaleWithRarity 逐效果判定缩放")

    # 新 key 常量与消费端
    mod_cs = _read(CS_MODULE)
    w_cs = _read(CS_WEAPON)
    sp_cs = _read(CS_STATPARTS)
    for key in ("WeaponStunChance", "WeaponFireDamage", "WeaponSplash"):
        if f'"{key}"' not in mod_cs:
            fail(f"ModuleEffectKeys 缺少常量 {key}")
        if f"ModuleEffectKeys.{key}" not in w_cs:
            fail(f"WeaponEnhance.cs 未消费新词条键 {key}")
    if "ModuleEffectKeys.ApparelMaxHitPoints" not in sp_cs:
        fail("ApparelMaxHitPoints 未在 StatPart 耐久结算中消费")

    # 魔力精华/魔核在 Isekai XML 中存在（若本地参考目录可读则校验，不可读跳过外部文件检查）
    isekai_defs = Path("D:/steamcmd/steamapps/workshop/content/294100/3657580708/Defs/ThingDefs")
    if isekai_defs.exists():
        core_names = set()
        for xml_file in list(isekai_defs.rglob("*.xml")):
            if "Forge" in xml_file.name or "Mana" in xml_file.name or xml_file.name == "ForgeItems.xml":
                for d in parse_xml(str(xml_file)).findall("ThingDef/defName"):
                    if d.text:
                        core_names.add(d.text)
        for req in ("Isekai_ManaEssence", "Isekai_SmallManaCore", "Isekai_ManaCore",
                    "Isekai_BigManaCore", "Isekai_HugeManaCore", "Isekai_ReinforcementCore"):
            if req not in core_names:
                fail(f"Isekai 外部 XML 中未找到材料 def {req}")

    print("forge_merge: OK（双属性附魔/模块升稀/任意狗粮升阶/5段魔核阶梯/17符文映射/合并桥接线齐全）")


SUITES = {"forge_merge": validate_forge_merge}
