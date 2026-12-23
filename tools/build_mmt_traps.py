#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""功能性建筑陷阱生成器（产物是生成物，要改就改本脚本重跑）。

12 种功能 × 4 科技阶（TA 机关 Medieval / TB 工业 Industrial / TC 太空 Spacer /
TD 自动化 Ultra）共 48 个建筑 ThingDef，全部共用 thingClass
MyModeTest.Building_MMTTrapEffect（Source/MyModeTest/Defense/MMTTraps.cs），
效果参数走 DefModExtension_MMTTrapEffect XML。原版触发机制（基类每 tick 扫描
本格新进 pawn，武装待命零开销）；TA~TC 触发即毁，TD 通电自动重装填（再武装倒计时）。

建筑菜单用原版 DesignatorDropdownGroupDef + designatorDropdown 合并：每种陷阱的
TA~TD 四阶归入同一下拉组（Security 页从 48 个按钮收敛为 12 个），保留全部 48 个
ThingDef 本体，不影响已建实例、蓝图与存档。

1.7 效果语义要点：
- 冰冻真定身用 stunTicks（StunFor 硬控）；stagger 已弱化为爬行减速，只给灵能；
- EMP 必须 damage>0（0 伤害爆炸不触发眩晕，原版 defaultDamage=50）；
- 毒镖 ToxicBuildup 用 hediffAccumulate 累加叠毒（阶段阈值 0.04/0.2/0.4/0.6）。

注意：ThingDef defName 禁止以数字结尾（原版 ErrorCheckAllDefs 红字），
故阶位后缀用 TA/TB/TC/TD 而非 T1~T4。

数据源：本文件内置映射表（KINDS × TIERS）。
产物：1.7/Defs/ThingDefs_Buildings/MMT_Buildings_Traps.xml

依赖的 hediff（手写）：1.7/Defs/HediffDefs/MMT_Hediffs_Traps.xml
依赖的研究（手写）：1.7/Defs/ResearchProjectDefs/MMT_Research_Traps.xml
贴图：1.7/Textures/Things/Building/Security/MMT_Trap<Kind>T<L>.png
      + TD 熄灭态 MMT_Trap<Kind>TD_Disarmed.png（占位图，终稿直接覆盖同名文件）

用法：
    python tools/build_mmt_traps.py --write    # 生成/覆盖
    python tools/build_mmt_traps.py --check    # 幂等校验（不一致返回 1）
"""
from __future__ import annotations

import io
import sys

OUT_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_Traps.xml"
TEX_DIR = "Things/Building/Security"

# 阶位模板：sev = 施加的 hediff 严重度（对应阶段表 minSeverity 档），
# ticks = hediff 持续 tick（3/5/8/12 秒）
TIERS = [
    dict(n=1, suffix="TA", label="机关型", research="MMT_TrapTrickery",
         hp=40, work=1500, skill=3, sev="0.30", ticks=180,
         cost=[("MMT_ComponentMedieval", 2), ("MMT_Bronze", 15), ("WoodLog", 10)]),
    dict(n=2, suffix="TB", label="工业型", research="MMT_TrapEngineering",
         hp=60, work=2500, skill=5, sev="0.45", ticks=300,
         cost=[("MMT_SteelBar", 20), ("MMT_Mechanism", 1), ("MMT_Wire", 10)]),
    dict(n=3, suffix="TC", label="太空型", research="MMT_TrapPrecision",
         hp=90, work=4000, skill=7, sev="0.60", ticks=480,
         cost=[("MMT_AdvMechanism", 2), ("MMT_IntegratedCircuit", 4), ("MMT_Ceramics", 20)]),
    dict(n=4, suffix="TD", label="自动型", research="MMT_TrapAutomation",
         hp=140, work=6000, skill=9, sev="0.80", ticks=720,
         cost=[("MMT_UltraComponent", 1), ("MMT_Microchip", 2), ("MMT_StelliteAlloy", 20)]),
]

# 爆炸/燃烧系附加火药材料；魔法系附加能量材料（按阶）
EXPLOSIVE_EXTRA = {
    2: [("MMT_Sulfur", 10), ("MMT_Coal", 10)],
    3: [("MMT_Sulfur", 20), ("MMT_Coal", 20)],
    4: [("MMT_Sulfur", 30), ("MMT_Coal", 30)],
}
MAGIC_EXTRA = {
    3: [("MMT_EnergyCrystal", 5)],
    4: [("MMT_CrystalEssence", 3)],
}

# 效果条目字段：kind 必填，其余按类选用（radius/damageDef/damage/armorPen/
# hediff/sev(默认取 tier.sev，可条目级覆盖)/ticks/stagger/stun/accumulate/
# bounce/bounceRange/arcTint）
def _h(hediff, radius, stagger=0, stun=0, accumulate=False, sev=None):
    """Hediff 条目工厂：sev/ticks 按阶填入（sev 为 None 时取 tier.sev）。"""
    return dict(kind="Hediff", hediff=hediff, radius=radius, stagger=stagger,
                stun=stun, accumulate=accumulate, sev=sev)


# 12 种陷阱：key / 中文名 / 类别 / 描述要点 / 每阶效果条目（len=4）
KINDS = [
    dict(key="Freeze", name="冰冻陷阱", extra=None,
         desc="触发后喷出急冻寒气，将敌人当场冻结（眩晕定身），解冻后仍四肢僵冷。",
         # 1.7 stagger 已弱化为爬行减速，真冻结用 StunFor 硬控（1.5/2.5/4/6 秒）
         effects=lambda t: [_h("MMT_Hediff_TrapFreeze", (0, 1.5, 2.5, 3.5)[t],
                               stun=(90, 150, 240, 360)[t])]),
    dict(key="Slow", name="减速陷阱", extra=None,
         desc="触发后喷出强力粘液，缠住敌人的双腿，大幅降低移动速度。",
         effects=lambda t: [_h("MMT_Hediff_TrapSlow", (1.5, 2.5, 3.5, 4.5)[t])]),
    dict(key="EMP", name="EMP 陷阱", extra="explosive",
         desc="触发后释放电磁脉冲，瘫痪范围内的机械体、炮塔与护盾。",
         # EMP 伤害必须 >0（原版 EMP defaultDamage=50，伤害 0 的爆炸不触发眩晕）
         effects=lambda t: [dict(kind="Explosion", damageDef="EMP",
                                 radius=(1.9, 2.9, 3.9, 4.9)[t],
                                 damage=(25, 35, 50, 80)[t])]),
    dict(key="Smoke", name="迷烟陷阱", extra=None,
         desc="触发后炸开刺激性烟雾，呛入双眼的敌人难以瞄准。",
         effects=lambda t: [_h("MMT_Hediff_TrapSmoke", (1.5, 2.5, 3.5, 4.5)[t])]),
    dict(key="Spike", name="地刺陷阱", extra=None,
         desc="触发后弹出高硬度地刺，贯穿踩上者的躯体并造成撕裂伤。",
         effects=lambda t: [dict(kind="Damage", damageDef="Stab", radius=0,
                                 damage=(60, 90, 130, 180)[t],
                                 armorPen=(0.35, 0.45, 0.60, 0.80)[t]),
                            _h("MMT_Hediff_TrapBleed", 0)]),
    dict(key="Bomb", name="爆炸陷阱", extra="explosive",
         desc="触发后引爆高爆炸药，对范围内敌人造成爆炸伤害。",
         effects=lambda t: [dict(kind="Explosion", damageDef="Bomb",
                                 radius=(1.5, 2.2, 2.9, 3.9)[t],
                                 damage=(40, 70, 110, 160)[t])]),
    dict(key="Flame", name="燃烧陷阱", extra="explosive",
         desc="触发后引爆燃烧装药，爆炸气浪席卷四周并引燃可燃物。",
         effects=lambda t: [dict(kind="Explosion", damageDef="Flame",
                                 radius=(1.9, 2.9, 3.9, 4.9)[t],
                                 damage=(20, 35, 55, 85)[t])]),
    dict(key="Toxic", name="毒镖陷阱", extra=None,
         desc="触发后射出淬毒毒镖并炸开毒雾，敌人体内毒素持续累积。",
         # 原版 ToxicBuildup 阶段阈值 0.04/0.2/0.4/0.6，毒素须累加（反复触发叠毒）
         effects=lambda t: [_h("ToxicBuildup", (0, 1.5, 2.5, 3.5)[t],
                               accumulate=True, sev=(0.25, 0.32, 0.40, 0.50)[t])]),
    dict(key="Acid", name="酸蚀陷阱", extra=None,
         desc="触发后泼溅强酸，灼伤敌人的同时腐蚀其护甲防护层。",
         effects=lambda t: [dict(kind="Damage", damageDef="Burn", radius=0,
                                 damage=(15, 25, 40, 60)[t], armorPen=0.2),
                            _h("MMT_Hediff_TrapAcid", (0, 0.9, 1.5, 2.2)[t])]),
    dict(key="Saw", name="锯刃陷阱", extra=None,
         desc="触发后弹出高速旋转的锯刃，切割踩上者并造成严重撕裂出血。",
         effects=lambda t: [dict(kind="Damage", damageDef="Cut", radius=0,
                                 damage=(40, 65, 95, 140)[t],
                                 armorPen=(0.25, 0.35, 0.45, 0.60)[t]),
                            _h("MMT_Hediff_TrapBleed", 0)]),
    dict(key="Chain", name="雷链陷阱", extra="magic",
         desc="触发后释放灌注的雷电，在敌群之间跳跃连锁电击。",
         effects=lambda t: [dict(kind="ChainLightning",
                                 bounce=(3, 5, 7, 9)[t],
                                 bounceRange=(4.0, 5.0, 6.0, 7.0)[t],
                                 damage=(14, 20, 28, 40)[t],
                                 armorPen=(0.2, 0.3, 0.4, 0.5)[t],
                                 arcTint="0.6,0.8,1.0")]),
    dict(key="Psychic", name="灵能震荡陷阱", extra="magic",
         desc="触发后释放灵能冲击，震荡范围内敌人的大脑，使其眩晕恍惚。",
         effects=lambda t: [_h("MMT_Hediff_TrapPsychicStun", (1.5, 2.5, 3.5, 4.5)[t],
                               stagger=(120, 200, 300, 420)[t])]),
]

AUTO_REARM_TICKS = 1800  # TD 再武装时长（30 秒）
REARM_POWER_W = 300      # TD 再武装期间耗电


def _fmt(v) -> str:
    if isinstance(v, float):
        s = f"{v:.2f}".rstrip("0").rstrip(".")
        return s if s else "0"
    return str(v)


def _entry_xml(e: dict, tier: dict) -> list[str]:
    lines = ["        <li>", f"          <kind>{e['kind']}</kind>"]
    if "radius" in e and e["radius"]:
        lines.append(f"          <radius>{_fmt(e['radius'])}</radius>")
    if "damageDef" in e:
        lines.append(f"          <damageDefName>{e['damageDef']}</damageDefName>")
    if e.get("damage"):
        lines.append(f"          <damageAmount>{_fmt(e['damage'])}</damageAmount>")
    if e.get("armorPen"):
        lines.append(f"          <armorPenetration>{_fmt(e['armorPen'])}</armorPenetration>")
    if "hediff" in e:
        lines.append(f"          <hediffDefName>{e['hediff']}</hediffDefName>")
        sev = e.get("sev") if e.get("sev") is not None else tier["sev"]
        lines.append(f"          <hediffSeverity>{_fmt(sev)}</hediffSeverity>")
        lines.append(f"          <hediffTicks>{tier['ticks']}</hediffTicks>")
        if e.get("accumulate"):
            lines.append("          <hediffAccumulate>true</hediffAccumulate>")
    if e.get("stagger"):
        lines.append(f"          <staggerTicks>{e['stagger']}</staggerTicks>")
    if e.get("stun"):
        lines.append(f"          <stunTicks>{e['stun']}</stunTicks>")
    if e.get("bounce"):
        lines.append(f"          <bounceCount>{e['bounce']}</bounceCount>")
        lines.append(f"          <bounceRange>{_fmt(e['bounceRange'])}</bounceRange>")
    if e.get("arcTint"):
        lines.append(f"          <arcTint>{e['arcTint']}</arcTint>")
    lines.append("        </li>")
    return lines


def _group_name(kind: dict) -> str:
    return f"MMT_TrapGroup{kind['key']}"


def _trap_xml(kind: dict, ti: int, kind_index: int) -> list[str]:
    tier = TIERS[ti]
    tn = tier["n"]
    def_name = f"MMT_Trap{kind['key']}{tier['suffix']}"
    tex = f"{TEX_DIR}/{def_name}"
    auto = tn == 4
    ui_order = round(30.0 + kind_index * 0.1, 1)
    cost = list(tier["cost"])
    if kind["extra"] == "explosive":
        cost += EXPLOSIVE_EXTRA.get(tn, [])
    elif kind["extra"] == "magic":
        cost += MAGIC_EXTRA.get(tn, [])
    auto_note = "通电自动重装填，触发后进入再武装倒计时。" if auto else "触发即毁。"
    lines = [
        f'  <ThingDef ParentName="MMT_TrapBase">',
        f"    <defName>{def_name}</defName>",
        f"    <label>{kind['name']}·{tier['label']}</label>",
        f"    <description>{kind['desc']}\\n\\n{auto_note}</description>",
        f"    <uiOrder>{_fmt(ui_order)}</uiOrder>",
        f"    <designatorDropdown>{_group_name(kind)}</designatorDropdown>",
        "    <graphicData>",
        f"      <texPath>{tex}</texPath>",
        "    </graphicData>",
        "    <statBases>",
        f"      <MaxHitPoints>{tier['hp']}</MaxHitPoints>",
        f"      <WorkToBuild>{tier['work']}</WorkToBuild>",
        "    </statBases>",
        "    <costList>",
    ]
    for item, count in cost:
        lines.append(f"      <{item}>{count}</{item}>")
    lines += [
        "    </costList>",
        f"    <constructionSkillPrerequisite>{tier['skill']}</constructionSkillPrerequisite>",
        "    <researchPrerequisites>",
        f"      <li>{tier['research']}</li>",
        "    </researchPrerequisites>",
    ]
    if auto:
        lines += [
            "    <building>",
            "      <trapDestroyOnSpring>false</trapDestroyOnSpring>",
            "    </building>",
            "    <comps>",
            '      <li Class="CompProperties_Power">',
            "        <compClass>CompPowerTrader</compClass>",
            f"        <basePowerConsumption>{REARM_POWER_W}</basePowerConsumption>",
            "      </li>",
            "    </comps>",
        ]
    lines += [
        "    <modExtensions>",
        '      <li Class="MyModeTest.DefModExtension_MMTTrapEffect">',
        "        <effects>",
    ]
    for e in kind["effects"](ti):
        lines += _entry_xml(e, tier)
    lines += [
        "        </effects>",
    ]
    if auto:
        lines += [
            f"        <autoRearmTicks>{AUTO_REARM_TICKS}</autoRearmTicks>",
            f"        <disarmedTexPath>{tex}_Disarmed</disarmedTexPath>",
            f"        <rearmPowerW>{REARM_POWER_W}</rearmPowerW>",
        ]
    lines += [
        "      </li>",
        "    </modExtensions>",
        "  </ThingDef>",
    ]
    return lines


def build_xml() -> str:
    out = io.StringIO()
    out.write('<?xml version="1.0" encoding="utf-8"?>\n')
    out.write("<Defs>\n")
    out.write("  <!-- 本文件由 tools/build_mmt_traps.py 生成，请勿手改（要改就改脚本重跑）。\n")
    out.write("       12 种功能陷阱 × 4 科技阶（TA 机关 / TB 工业 / TC 太空 / TD 自动化）。\n")
    out.write("       TA~TC 触发即毁；TD 通电自动重装填（再武装倒计时，断电暂停）。\n")
    out.write("       建筑菜单按 12 种陷阱各合并为一个原版下拉组，点开选择 TA~TD 科技阶。 -->\n\n")
    for kind in KINDS:
        for line in (
            "  <DesignatorDropdownGroupDef>",
            f"    <defName>{_group_name(kind)}</defName>",
            f"    <label>{kind['name']}</label>",
            "    <iconSource>Placed</iconSource>",
            "    <useGridMenu>false</useGridMenu>",
            "  </DesignatorDropdownGroupDef>",
        ):
            out.write(line + "\n")
        out.write("\n")
    # 抽象基类：共享原版陷阱机制（进格触发、隐蔽、不可相邻、友军免疫）
    out.write('  <ThingDef Name="MMT_TrapBase" ParentName="BuildingBase" Abstract="True">\n')
    out.write("    <thingClass>MyModeTest.Building_MMTTrapEffect</thingClass>\n")
    out.write("    <graphicData>\n")
    out.write("      <graphicClass>Graphic_Single</graphicClass>\n")
    out.write("      <drawSize>(1,1)</drawSize>\n")
    out.write("      <damageData><rect>(0.1,0,0.8,0.3)</rect></damageData>\n")
    out.write("    </graphicData>\n")
    out.write("    <uiIconOffset>(0,-0.14)</uiIconOffset>\n")
    out.write("    <altitudeLayer>Building</altitudeLayer>\n")
    out.write("    <rotatable>false</rotatable>\n")
    out.write("    <tickerType>Normal</tickerType>\n")
    out.write("    <stealable>false</stealable>\n")
    out.write("    <minifiedDef>MinifiedThing</minifiedDef>\n")
    out.write("    <leaveResourcesWhenKilled>false</leaveResourcesWhenKilled>\n")
    out.write("    <uiOrder>30</uiOrder>\n")
    out.write("    <thingCategories><li>BuildingsSecurity</li></thingCategories>\n")
    out.write("    <statBases>\n")
    out.write("      <Mass>2</Mass>\n")
    out.write("      <Flammability>0.5</Flammability>\n")
    out.write("      <Beauty>-4</Beauty>\n")
    out.write("      <TrapSpringChance>1.0</TrapSpringChance>\n")
    out.write("    </statBases>\n")
    out.write("    <designationCategory>Security</designationCategory>\n")
    out.write("    <building>\n")
    out.write("      <isTrap>true</isTrap>\n")
    out.write("      <trapDestroyOnSpring>true</trapDestroyOnSpring>\n")
    out.write("      <trapPeacefulWildAnimalsSpringChanceFactor>0.25</trapPeacefulWildAnimalsSpringChanceFactor>\n")
    out.write("      <expandHomeArea>false</expandHomeArea>\n")
    out.write("      <ai_chillDestination>false</ai_chillDestination>\n")
    out.write("    </building>\n")
    out.write("    <placeWorkers><li>PlaceWorker_NeverAdjacentTrap</li></placeWorkers>\n")
    out.write("  </ThingDef>\n")
    for kind_index, kind in enumerate(KINDS):
        out.write("\n")
        for ti in range(4):
            for line in _trap_xml(kind, ti, kind_index):
                out.write(line + "\n")
            out.write("\n")
    out.write("</Defs>\n")
    return out.getvalue()


def main() -> int:
    check = "--check" in sys.argv
    content = build_xml()
    try:
        old = open(OUT_XML, encoding="utf-8").read()
    except FileNotFoundError:
        old = None
    if check:
        if old != content:
            print(f"[FAIL] {OUT_XML} 与生成器输出不一致，请重跑 --write")
            return 1
        print(f"[OK] {OUT_XML} 幂等")
        return 0
    if old == content:
        print(f"[SKIP] {OUT_XML} 无变化")
        return 0
    with open(OUT_XML, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)
    print(f"[WRITE] {OUT_XML}（{len(KINDS) * len(TIERS)} 个陷阱）")
    return 0


if __name__ == "__main__":
    sys.exit(main())
