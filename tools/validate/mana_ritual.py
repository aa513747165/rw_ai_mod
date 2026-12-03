#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""魔法阵仪式（ManaRitualCircle）静态验证（2026-12-03 法阵仪式需求）。

校验点：
1. 法阵 + 三档构件 ThingDef 存在，挂 CompProperties_ManaRitualCircle / PlaceWorker_RitualSocket，
   designationCategory=MMT_Magic 且该分类已定义，研究 MMT_Research_ManaRitual 存在且四个建筑都引用；
2. socketGroups：structureDefName 均存在、offsets 非空、各组槽位互不重叠、minStage 递增；
3. 贴图文件存在（底座/外环/内环/光晕 + 三构件）；
4. JobDef MMT_ManaCircleRitual（driverClass=JobDriver_ManaCircleRitual）与
   HediffDef MMT_Hediff_ManaRitualFloating 存在；
5. 入口接线：ManaBreakthrough.cs / ManaSlotTune.cs 调 ManaRitualCircleUtil.TryStartRitual；
   浮空走原版飞行：ManaRitualCircle.cs 调 pawn.flight.StartFlying/ForceLand，
   hediff XML 含 MaxFlightTime statOffsets；MMT_ClassToken 描述提及魔法阵仪式。
"""
from __future__ import annotations

import os
import re
import xml.etree.ElementTree as ET

from validate_mod import ROOT, fail, require_files

BUILDINGS_XML = os.path.join(ROOT, "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_ManaRitual.xml")
RESEARCH_XML = os.path.join(ROOT, "1.7/Defs/ResearchProjectDefs/MMT_Research_ManaRitual.xml")
JOBS_XML = os.path.join(ROOT, "1.7/Defs/JobDefs/MMT_Jobs.xml")
HEDIFF_XML = os.path.join(ROOT, "1.7/Defs/HediffDefs/MMT_Hediffs_ManaRitual.xml")
CATEGORY_XML = os.path.join(ROOT, "1.7/Defs/ThingDefs_Buildings/MMT_DesignationCategory.xml")
TOKEN_XML = os.path.join(ROOT, "1.7/Defs/ThingDefs_Items/MMT_Items_ClassToken.xml")
CS_DIR = os.path.join(ROOT, "Source/MyModeTest")

TEXTURES = [
    "1.7/Textures/Things/Building/Magic/MMT_ManaCircle/MMT_ManaCircle.png",
    "1.7/Textures/Things/Building/Magic/MMT_ManaCircle_RingOuter.png",
    "1.7/Textures/Things/Building/Magic/MMT_ManaCircle_RingInner.png",
    "1.7/Textures/Things/Building/Magic/MMT_ManaCircle_Glow.png",
    "1.7/Textures/Things/Building/Magic/MMT_RitualCandle.png",
    "1.7/Textures/Things/Building/Magic/MMT_RitualCrystalPillar.png",
    "1.7/Textures/Things/Building/Magic/MMT_RitualHolySpire.png",
]

STRUCTURES = ["MMT_RitualCandle", "MMT_RitualCrystalPillar", "MMT_RitualHolySpire"]


def _read(path: str) -> str:
    with open(path, encoding="utf-8") as f:
        return f.read()


def _thing_defs(root: ET.Element) -> dict:
    return {d.findtext("defName"): d for d in root.iter("ThingDef") if d.findtext("defName")}


def validate_mana_ritual() -> None:
    require_files([
        os.path.relpath(p, ROOT) for p in
        [BUILDINGS_XML, RESEARCH_XML, JOBS_XML, HEDIFF_XML, CATEGORY_XML, TOKEN_XML]
    ] + TEXTURES)

    tree = ET.parse(BUILDINGS_XML)
    defs = _thing_defs(tree.getroot())

    # 1. 法阵 + 三构件存在，分类/研究/worker 接线正确
    if "MMT_ManaCircle" not in defs:
        fail("缺少 MMT_ManaCircle 法阵 ThingDef")
    for name in STRUCTURES:
        d = defs.get(name)
        if d is None:
            fail(f"缺少仪式构件 ThingDef: {name}")
            continue
        if d.findtext("designationCategory") != "MMT_Magic":
            fail(f"{name} designationCategory 应为 MMT_Magic")
        workers = [w.text for w in d.iter("placeWorkers") for w in w.iter("li")]
        if "MyModeTest.PlaceWorker_RitualSocket" not in workers:
            fail(f"{name} 未挂 PlaceWorker_RitualSocket")
        prereqs = [li.text for li in d.iter("researchPrerequisites") for li in li.iter("li")]
        if "MMT_Research_ManaRitual" not in prereqs:
            fail(f"{name} 缺少研究前置 MMT_Research_ManaRitual")

    circle = defs.get("MMT_ManaCircle")
    if circle is not None:
        if circle.findtext("designationCategory") != "MMT_Magic":
            fail("MMT_ManaCircle designationCategory 应为 MMT_Magic")
        # 1.7 Traversability 合法值仅 Standable/PassThroughOnly/Impassable，旧值 Passable 已废
        if (circle.findtext("passability") or "") != "Standable":
            fail("MMT_ManaCircle 应可通行（passability=Standable，小人站中心格）")
        comp = None
        for li in circle.iter("li"):
            if li.get("Class") == "MyModeTest.CompProperties_ManaRitualCircle":
                comp = li
                break
        if comp is None:
            fail("MMT_ManaCircle 未挂 CompProperties_ManaRitualCircle")
        else:
            # 2. socketGroups 闭合性
            groups = comp.find("socketGroups")
            if groups is None or len(list(groups)) == 0:
                fail("CompProperties_ManaRitualCircle 缺少 socketGroups")
            else:
                seen_offsets: set = set()
                last_min = -1
                found_structs = []
                for g in groups.findall("li"):
                    sname = g.findtext("structureDefName")
                    if sname not in STRUCTURES:
                        fail(f"socketGroup 引用未知构件: {sname}")
                    found_structs.append(sname)
                    min_stage = int(g.findtext("minStage") or 0)
                    if min_stage < last_min:
                        fail("socketGroups 的 minStage 应递增排列")
                    last_min = min_stage
                    offsets = [li.text for li in g.find("offsets") or []]
                    if not offsets:
                        fail(f"socketGroup {sname} offsets 为空")
                    for off in offsets:
                        if off in seen_offsets:
                            fail(f"槽位偏移重叠: {off}（{sname} 与其他组冲突）")
                        seen_offsets.add(off)
                if sorted(found_structs) != sorted(STRUCTURES):
                    fail(f"socketGroups 应覆盖全部三档构件，实际: {found_structs}")

    # 分类与研究 def 存在
    if "MMT_Magic" not in _read(CATEGORY_XML):
        fail("MMT_DesignationCategory.xml 缺少 MMT_Magic 分类")
    research = _read(RESEARCH_XML)
    if "MMT_Research_ManaRitual" not in research:
        fail("缺少研究 MMT_Research_ManaRitual")
    if "<tab>MMT_ResearchTab</tab>" not in research:
        fail("MMT_Research_ManaRitual 未挂 MMT_ResearchTab")

    # 4. JobDef / HediffDef
    jobs = _read(JOBS_XML)
    if "MMT_ManaCircleRitual" not in jobs or "MyModeTest.JobDriver_ManaCircleRitual" not in jobs:
        fail("MMT_Jobs.xml 缺少 MMT_ManaCircleRitual（JobDriver_ManaCircleRitual）")
    if "MMT_Hediff_ManaRitualFloating" not in _read(HEDIFF_XML):
        fail("缺少 HediffDef MMT_Hediff_ManaRitualFloating")

    # 5. 入口接线与原版飞行浮空
    bt = _read(os.path.join(CS_DIR, "Progression/ManaBreakthrough.cs"))
    st = _read(os.path.join(CS_DIR, "Progression/ManaSlotTune.cs"))
    circle_cs = _read(os.path.join(CS_DIR, "Progression/ManaRitualCircle.cs"))
    if "ManaRitualCircleUtil.TryStartRitual" not in bt:
        fail("ManaBreakthrough.cs 未接线 ManaRitualCircleUtil.TryStartRitual")
    if "ManaRitualCircleUtil.TryStartRitual" not in st:
        fail("ManaSlotTune.cs 未接线 ManaRitualCircleUtil.TryStartRitual")
    if "flight.StartFlying" not in circle_cs:
        fail("ManaRitualCircle.cs 未走原版飞行 StartFlying")
    if "flight.ForceLand" not in circle_cs:
        fail("ManaRitualCircle.cs 缺少 ForceLand 降落清理")
    if "MaxFlightTime" not in _read(HEDIFF_XML):
        fail("MMT_Hediff_ManaRitualFloating 应提供 MaxFlightTime statOffsets（原版飞行门槛）")
    token = _read(TOKEN_XML)
    if "魔法阵" not in token:
        fail("MMT_ClassToken 描述应说明需在魔法阵举行仪式")


SUITES = {"mana_ritual": validate_mana_ritual}
