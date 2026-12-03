#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""MO 魔法属性附魔模块静态验证（Mana Odyssey 软兼容；设计见会话计划 nick-fury-groot-yellowjacket）。

校验点：
1. 11 个模块 ThingDef 齐全：MayRequire=JellyCreative.AManaOdyssey、slotKey 与效果键配对
   （武器 5 个 WeaponEnchant / 防具 6 个 ApparelEnchant）、effectReport/labelPrefix 非空、数值与设计一致；
2. 11 条配方齐全：MayRequire、recipeUsers 挂 MMT_WeaponEnhanceBench（li 带 MayRequire）、
   产物/材料档位/前置研究正确；强化台 <recipes> 列表不得反向引用（MO 缺席会产生未解析交叉引用）；
3. 效果键与 C# 侧 ModuleEffectKeys.Mo* 常量及 MoMagicEnchantStats 映射表一致；
4. 11 张占位贴图存在。
"""
from __future__ import annotations

from validate_mod import (
    assert_equal,
    child_text,
    def_map,
    fail,
    parse_xml,
    read_text,
    require_files,
)

ITEMS_XML = "1.7/Defs/ThingDefs_Items/MMT_Items_MagicModules.xml"
RECIPES_XML = "1.7/Defs/RecipeDefs/MMT_Recipes_MagicModules.xml"
BENCH_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_WeaponEnhance.xml"
MODULE_SYSTEM_CS = "Source/MyModeTest/Rpg/ModuleSystem.cs"
APPAREL_ENHANCE_CS = "Source/MyModeTest/Rpg/ApparelEnhance.cs"
MO_PKG = "JellyCreative.AManaOdyssey"

# defName → (slotKey, [(效果键, 数值)], 配方材料档)
MODULES = {
    "MMT_WeaponModMoCastSpeed": ("WeaponEnchant", [("MoCastSpeed", "0.08")], "low"),
    "MMT_WeaponModMoMagicDamage": ("WeaponEnchant", [("MoMagicDamage", "0.08")], "low"),
    "MMT_WeaponModMoPotency": ("WeaponEnchant", [("MoSpellPotency", "0.06")], "low"),
    "MMT_WeaponModMoRange": ("WeaponEnchant", [("MoCastRange", "0.08")], "low"),
    "MMT_WeaponModMoStrike": ("WeaponEnchant", [("MoSpellStrikeDamage", "0.10")], "low"),
    "MMT_ApparelModMoManaReserve": ("ApparelEnchant", [("MoManaReserve", "15")], "mid"),
    "MMT_ApparelModMoManaRegen": ("ApparelEnchant", [("MoManaRegen", "0.15")], "mid"),
    "MMT_ApparelModMoManaCost": ("ApparelEnchant", [("MoManaCostFactor", "-0.06")], "mid"),
    "MMT_ApparelModMoCooldown": ("ApparelEnchant", [("MoCooldownFactor", "-0.06")], "mid"),
    "MMT_ApparelModMoSummon": ("ApparelEnchant", [("MoSummonPower", "0.08")], "mid"),
    "MMT_ApparelModMoSpellPrice": ("ApparelEnchant", [("MoSpellPrice", "-0.08")], "mid"),
}

# 效果键 → MO StatDef defName（与 ApparelEnhance.cs MoMagicEnchantStats.KeyToStatDefName 一致）
KEY_TO_MO_STAT = {
    "MoCastSpeed": "MO_CastSpeed",
    "MoSpellPotency": "MO_SpellPotency",
    "MoMagicDamage": "MO_MagicDamage",
    "MoCastRange": "MO_CastRange",
    "MoManaCostFactor": "MO_ManaCostFactor",
    "MoCooldownFactor": "MO_CooldownFactor",
    "MoManaReserve": "MO_ManaReserve",
    "MoManaRegen": "MO_ManaRegen",
    "MoSummonPower": "MO_SummonPower",
    "MoSpellStrikeDamage": "MO_SpellStrikeDamage",
    "MoSpellPrice": "MO_SpellPrice",
}

TEX_DIR = "1.7/Textures/Things/Item/MMT/MagicMod"


def _module_extension(thing_def):
    for li in thing_def.findall("modExtensions/li"):
        if li.attrib.get("Class") == "MyModeTest.ModuleExtension":
            return li
    fail(f"{child_text(thing_def, 'defName')} 未挂 ModuleExtension")
    return None


def validate_magic_modules() -> None:
    require_files([ITEMS_XML, RECIPES_XML, BENCH_XML, MODULE_SYSTEM_CS, APPAREL_ENHANCE_CS])

    # 1. 模块 ThingDef
    items = def_map(parse_xml(ITEMS_XML))
    for def_name, (slot_key, effects, _tier) in MODULES.items():
        node = items.get(def_name)
        if node is None:
            fail(f"缺少模块 ThingDef: {def_name}")
            continue
        assert_equal(node.attrib.get("MayRequire"), MO_PKG, f"{def_name} MayRequire")
        ext = _module_extension(node)
        assert_equal(child_text(ext, "slotKey"), slot_key, f"{def_name} slotKey")
        child_text(ext, "labelPrefix")
        child_text(ext, "effectReport")
        actual = [(e.findtext("key"), e.findtext("valuePerItem")) for e in ext.findall("effects/li")]
        assert_equal(actual, effects, f"{def_name} effects")
        tex = child_text(node, "graphicData/texPath")
        assert_equal(tex, f"Things/Item/MMT/MagicMod/{def_name}", f"{def_name} texPath")

    # 2. 配方
    recipes = def_map(parse_xml(RECIPES_XML))
    for def_name, (_slot_key, _effects, tier) in MODULES.items():
        recipe_name = "MMT_Make" + def_name[len("MMT_"):]
        recipe = recipes.get(recipe_name)
        if recipe is None:
            fail(f"缺少配方 RecipeDef: {recipe_name}")
            continue
        assert_equal(recipe.attrib.get("MayRequire"), MO_PKG, f"{recipe_name} MayRequire")
        # recipeUsers 挂强化台且 li 带 MayRequire（强化台 recipes 列表反向引用会在 MO 缺席时炸交叉引用）
        users = recipe.findall("recipeUsers/li")
        if not any(u.text and u.text.strip() == "MMT_WeaponEnhanceBench"
                   and u.attrib.get("MayRequire") == MO_PKG for u in users):
            fail(f"{recipe_name} recipeUsers 缺少带 MayRequire 的 MMT_WeaponEnhanceBench")
        product = recipe.find("products")
        if product is None or len(product) != 1 or product[0].tag != def_name:
            fail(f"{recipe_name} 产物应为 {def_name} ×1")
        ingredient_defs = sorted(
            li.findtext("filter/thingDefs/li") for li in recipe.findall("ingredients/li"))
        expected_ingredients = sorted(
            ["MMT_QuenchOil", "MMT_EnergyCrystal"] if tier == "low" else ["MMT_QuenchOil", "MMT_Titanium"])
        assert_equal(ingredient_defs, expected_ingredients, f"{recipe_name} 材料")
        research = recipe.findtext("researchPrerequisites/li")
        expected_research = "MMT_WeaponEnchantment" if tier == "low" else "MMT_ApparelEnchantment"
        assert_equal(research, expected_research, f"{recipe_name} 前置研究")
    # 强化台不得反向登记 MO 配方（MO 缺席时未解析交叉引用红字）
    bench_text = read_text(BENCH_XML)
    for def_name in MODULES:
        recipe_name = "MMT_Make" + def_name[len("MMT_"):]
        if recipe_name in bench_text:
            fail(f"强化台 <recipes> 不得登记 {recipe_name}（应走配方侧 recipeUsers MayRequire）")

    # 3. C# 侧：效果键常量与 MO StatDef 映射
    module_system = read_text(MODULE_SYSTEM_CS)
    apparel_enhance = read_text(APPAREL_ENHANCE_CS)
    for key, mo_stat in KEY_TO_MO_STAT.items():
        if f'public const string {key} = "{key}"' not in module_system:
            fail(f"ModuleEffectKeys 缺少常量 {key}")
        if f'ModuleEffectKeys.{key}, "{mo_stat}"' not in apparel_enhance:
            fail(f"MoMagicEnchantStats.KeyToStatDefName 缺少 {key} → {mo_stat}")
    if "class MoMagicEnchantStats" not in apparel_enhance:
        fail("ApparelEnhance.cs 缺少 MoMagicEnchantStats（MO 分支消费端）")

    # 4. 贴图
    require_files([f"{TEX_DIR}/{def_name}.png" for def_name in MODULES])

    print(f"magic_modules: OK（MO 附魔模块 {len(MODULES)} 个，武器 5 + 防具 6）")


SUITES = {"magic_modules": validate_magic_modules}
