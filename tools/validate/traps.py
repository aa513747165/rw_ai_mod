#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""功能性建筑陷阱静态验证（新链，由 tools/validate_new.py 自动发现）：

- 生成器 tools/build_mmt_traps.py --check 幂等；
- 48 个陷阱 Def（12 种 × TA~TD，defName 禁止数字结尾故用字母阶位）字段完整：
  thingClass/贴图存在/造价材料 defName 有效/研究前置存在/modExtension 效果条目合法；
- 建筑菜单 12 个原版 DesignatorDropdownGroupDef 下拉组：每种陷阱 TA~TD 四阶归入同组，
  iconSource=Placed、useGridMenu=false（文字下拉），uiOrder 组内一致、组间递增且同组 uiOrder 落在原版陷阱区间；
- TD 自动化（trapDestroyOnSpring=false + CompPowerTrader + autoRearmTicks + 熄灭态贴图存在），
  TA~TC 触发即毁；
- 引用的 hediff（MMT_Hediffs_Traps.xml 6 个 + 原版 ToxicBuildup）存在且带 Disappears 兜底；
- 研究链 MMT_TrapTrickery→…→MMT_TrapAutomation 存在且 techLevel 递阶；
- C# 框架关键路径在（SpringSub 覆盖/再武装/断电暂停）。
"""
from __future__ import annotations

import os
import subprocess
import sys

from validate_mod import child_text, def_map, fail, parse_xml, require_files

GENERATOR = "tools/build_mmt_traps.py"
TRAPS_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_Traps.xml"
HEDIFF_XML = "1.7/Defs/HediffDefs/MMT_Hediffs_Traps.xml"
RESEARCH_XML = "1.7/Defs/ResearchProjectDefs/MMT_Research_Traps.xml"
CS_FILE = "Source/MyModeTest/Defense/MMTTraps.cs"
TEX_DIR = "1.7/Textures/Things/Building/Security"

KINDS = ["Freeze", "Slow", "EMP", "Smoke", "Spike", "Bomb",
         "Flame", "Toxic", "Acid", "Saw", "Chain", "Psychic"]
TIER_RESEARCH = ["MMT_TrapTrickery", "MMT_TrapEngineering",
                 "MMT_TrapPrecision", "MMT_TrapAutomation"]
TIER_TECH = ["Medieval", "Industrial", "Spacer", "Ultra"]
# 造价引用的 MMT 材料 defName（须在某资源/物品 XML 里定义；WoodLog 为原版）
MMT_COST_ITEMS = [
    "MMT_ComponentMedieval", "MMT_Bronze", "MMT_SteelBar", "MMT_Mechanism",
    "MMT_Wire", "MMT_Sulfur", "MMT_Coal", "MMT_AdvMechanism",
    "MMT_IntegratedCircuit", "MMT_Ceramics", "MMT_EnergyCrystal",
    "MMT_UltraComponent", "MMT_Microchip", "MMT_StelliteAlloy",
    "MMT_CrystalEssence",
]
MMT_HEDIFFS = ["MMT_Hediff_TrapFreeze", "MMT_Hediff_TrapSlow", "MMT_Hediff_TrapAcid",
               "MMT_Hediff_TrapBleed", "MMT_Hediff_TrapSmoke", "MMT_Hediff_TrapPsychicStun"]


def _text(path: str) -> str:
    with open(path, encoding="utf-8") as f:
        return f.read()


def validate_traps() -> None:
    require_files([TRAPS_XML, HEDIFF_XML, RESEARCH_XML, CS_FILE])

    # ---- 生成器幂等 ----
    env = dict(os.environ, PYTHONIOENCODING="utf-8")
    r = subprocess.run([sys.executable, GENERATOR, "--check"], env=env,
                       capture_output=True, text=True, encoding="utf-8", errors="replace")
    if r.returncode != 0:
        fail(f"陷阱生成器幂等校验失败：{(r.stdout + r.stderr).strip()}")

    # ---- 建筑菜单下拉组：12 组（12 种陷阱 × 组内 4 科技阶），替代 48 个平铺按钮 ----
    trap_root = parse_xml(TRAPS_XML)
    groups = {}
    for node in trap_root:
        if node.tag != "DesignatorDropdownGroupDef":
            continue
        gname = node.findtext("defName")
        if not gname or gname in groups:
            fail(f"下拉组 defName 缺失或重复：{gname}")
        groups[gname] = node
    expected_groups = {f"MMT_TrapGroup{kind}" for kind in KINDS}
    if set(groups) != expected_groups:
        fail(f"陷阱下拉组集合不符：实际 {sorted(groups)}，期望 {sorted(expected_groups)}")

    # ---- 48 个陷阱 Def ----
    traps = def_map(trap_root)
    for ki, kind in enumerate(KINDS):
        gname = f"MMT_TrapGroup{kind}"
        group = groups[gname]
        if not child_text(group, "label"):
            fail(f"下拉组 {gname} 缺少 label")
        if child_text(group, "iconSource") != "Placed":
            fail(f"下拉组 {gname} iconSource 应为 Placed")
        if child_text(group, "useGridMenu") != "false":
            fail(f"下拉组 {gname} useGridMenu 应为 false（文字下拉列表）")
        expected_order = round(30.0 + ki * 0.1, 1)
        for ti, suffix in enumerate(("TA", "TB", "TC", "TD"), start=1):
            name = f"MMT_Trap{kind}{suffix}"
            d = traps.get(name)
            if d is None:
                fail(f"缺少陷阱 ThingDef {name}")
            if d.findtext("designationCategory") not in (None, "Security"):
                fail(f"{name} designationCategory 应为 Security（或继承基类）")
            if d.findtext("designatorDropdown") != gname:
                fail(f"{name} designatorDropdown 应为 {gname}")
            if d.findtext("canGenerateDefaultDesignator") == "false":
                fail(f"{name} canGenerateDefaultDesignator 不可为 false（否则不进原版下拉组构建循环）")
            ui_order = d.findtext("uiOrder")
            try:
                ui_val = float(ui_order)
            except (TypeError, ValueError):
                fail(f"{name} uiOrder 无效：{ui_order}")
            if abs(ui_val - expected_order) > 1e-6:
                fail(f"{name} uiOrder 应为 {expected_order}（组内一致、组间递增），实际 {ui_order}")
            if child_text(d, "label") is None:
                fail(f"{name} 缺少 label")
            tex = d.find("graphicData/texPath")
            if tex is None or not tex.text:
                fail(f"{name} 缺少 texPath")
            tex_file = f"1.7/Textures/{tex.text}.png"
            if not os.path.isfile(tex_file):
                fail(f"{name} 贴图缺失：{tex_file}")
            research = d.find("researchPrerequisites/li")
            if research is None or research.text != TIER_RESEARCH[ti - 1]:
                fail(f"{name} 研究前置应为 {TIER_RESEARCH[ti - 1]}")
            ext = d.find("modExtensions/li")
            if ext is None or ext.get("Class") != "MyModeTest.DefModExtension_MMTTrapEffect":
                fail(f"{name} 缺少 DefModExtension_MMTTrapEffect")
            if ext.find("effects/li") is None:
                fail(f"{name} 效果条目为空")
            destroy_node = d.find("building/trapDestroyOnSpring")
            destroy = destroy_node.text if destroy_node is not None else None
            if ti == 4:
                if destroy != "false":
                    fail(f"{name}（TD 自动化）trapDestroyOnSpring 应为 false")
                if child_text(ext, "autoRearmTicks") is None:
                    fail(f"{name} 缺少 autoRearmTicks")
                if d.find("comps/li[@Class='CompProperties_Power']") is None:
                    fail(f"{name} 缺少 CompProperties_Power（再武装耗电）")
                disarmed = child_text(ext, "disarmedTexPath")
                if disarmed is None or not os.path.isfile(f"1.7/Textures/{disarmed}.png"):
                    fail(f"{name} 熄灭态贴图缺失：{disarmed}")
            elif destroy is not None and destroy != "true":
                fail(f"{name}（T{ti} 销毁式）trapDestroyOnSpring 不应为 {destroy}")

    # ---- 造价材料 defName 存在（合并扫描全部资源/物品 XML）----
    all_defs: set[str] = set()
    import glob
    for f in glob.glob("1.7/Defs/ThingDefs_Resources/*.xml") + glob.glob("1.7/Defs/ThingDefs_Items/*.xml"):
        all_defs.update(def_map(parse_xml(f)).keys())
    for item in MMT_COST_ITEMS:
        if item not in all_defs:
            fail(f"造价材料 {item} 在 MMT 资源/物品 Def 中不存在")

    # ---- hediff：6 个 MMT hediff 存在且带 Disappears 兜底 ----
    hediffs = def_map(parse_xml(HEDIFF_XML))
    for name in MMT_HEDIFFS:
        h = hediffs.get(name)
        if h is None:
            fail(f"缺少 HediffDef {name}")
        if h.find("comps/li[@Class='HediffCompProperties_Disappears']") is None:
            fail(f"{name} 缺少 HediffCompProperties_Disappears（自动消退兜底）")
        stages = h.findall("stages/li")
        if len(stages) != 4:
            fail(f"{name} 应为 4 档阶段表（对应 TA~TD 严重度），实际 {len(stages)} 档")

    # ---- 研究链：存在 + techLevel 递阶 + 逐级前置 ----
    research = def_map(parse_xml(RESEARCH_XML))
    for i, name in enumerate(TIER_RESEARCH):
        rdef = research.get(name)
        if rdef is None:
            fail(f"缺少 ResearchProjectDef {name}")
        if child_text(rdef, "techLevel") != TIER_TECH[i]:
            fail(f"{name} techLevel 应为 {TIER_TECH[i]}")
        if child_text(rdef, "tab") != "MMT_ResearchTab":
            fail(f"{name} 未挂 MMT_ResearchTab")
        if i > 0:
            pre = rdef.find("prerequisites/li")
            if pre is None or pre.text != TIER_RESEARCH[i - 1]:
                fail(f"{name} 前置应为 {TIER_RESEARCH[i - 1]}")

    # ---- C# 框架关键路径 ----
    cs = _text(CS_FILE)
    for token in ("Building_Trap", "SpringSub", "autoRearmTicks", "PowerOutput",
                  "StaggerFor", "StunFor", "hediffAccumulate", "GenExplosion.DoExplosion",
                  "MMTChainLightningUtil.Fire", "HediffComp_Disappears",
                  "RawPawnsInRadius", "SoundDefOf.TrapSpring"):
        if token not in cs:
            fail(f"MMTTraps.cs 缺少 {token}")
    # 性能红线：不得引入每 tick 扫描类逻辑
    for banned in ("TickRare", "IsHashIntervalTick", "HarmonyPatch"):
        if banned in cs:
            fail(f"MMTTraps.cs 不得出现 {banned}（触发回调式，无常驻扫描）")


SUITES = {"traps": validate_traps}
