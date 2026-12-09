#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""防御位（Defensive Positions 移植）静态验证：XML/贴图/Keyed/C# 钩子。"""
from pathlib import Path

from validate_mod import assert_equal, child_text, def_map, fail, parse_xml, require_files

JOBS_XML = "1.7/Defs/JobDefs/MMT_DefPosJobs.xml"
KEYS_XML = "1.7/Defs/KeyBindingDefs/MMT_DefPosKeyBindings.xml"
MOTE_XML = "1.7/Defs/ThingDefs_Misc/MMT_DefPosMote.xml"
KEYED_XML = "1.7/Languages/ChineseSimplified/Keyed/MMT_DefPos.xml"
CS_DIR = Path("Source/MyModeTest/Defense")
TEX_DIR = "1.7/Textures/UI"

EXPECTED_KEYBINDINGS = (
    "MMT_DefPosGizmo", "MMT_DefPosSelectAll", "MMT_DefPosSendAll", "MMT_DefPosUndraftAll",
) + tuple(f"MMT_DefPosSquad{i}" for i in range(1, 10))

EXPECTED_KEYED = (
    "basic_label", "basic_desc", "advanced_label", "advanced_desc",
    "context_assignPosition", "context_clearPosition", "context_slotSuffix", "context_toggleAdvanced",
    "msg_noposition", "msg_noposition_partial", "msg_basicSet", "msg_advancedSet",
    "msg_basicCleared", "msg_advancedCleared", "msg_clearFailed",
    "msg_squadEmpty", "msg_squadCleared", "msg_squadAssigned",
    "msg_selectedAll", "msg_sentAllSlot", "msg_nopositionAllSlot",
    "msg_undraftedAll", "msg_nooneDrafted",
)


def validate_defpos() -> None:
    require_files([JOBS_XML, KEYS_XML, MOTE_XML, KEYED_XML])

    # JobDef：driverClass 指向移植的作业
    job_defs = def_map(parse_xml(JOBS_XML))
    if "MMT_DraftToPosition" not in job_defs:
        fail("缺少 JobDef MMT_DraftToPosition")
    else:
        assert_equal(child_text(job_defs["MMT_DraftToPosition"], "driverClass"),
                     "MyModeTest.JobDriver_MMTDraftToPosition", "归位作业 driverClass")

    # KeyBindingDef：13 个快捷键 + 分类
    key_defs = def_map(parse_xml(KEYS_XML))
    for name in EXPECTED_KEYBINDINGS:
        if name not in key_defs:
            fail(f"缺少 KeyBindingDef {name}")
    assert_equal(child_text(key_defs["MMT_DefPosGizmo"], "defaultKeyCodeA"), "T", "归位快捷键默认键")

    # Mote：贴图与淡出参数
    mote_defs = def_map(parse_xml(MOTE_XML))
    if "MMT_DefPosMote" not in mote_defs:
        fail("缺少 ThingDef MMT_DefPosMote")
    else:
        node = mote_defs["MMT_DefPosMote"]
        assert_equal(child_text(node, "thingClass"), "MoteThrown", "防御位 Mote thingClass")
        tex = child_text(node, "graphicData/texPath") or ""
        if not Path(f"1.7/Textures/{tex}.png").exists():
            fail(f"Mote 贴图缺失: 1.7/Textures/{tex}.png")

    # UI 贴图
    for f in ("MMT_DefPosButton.png", "MMT_DefPosButtonActive.png", "MMT_DefPosAtlas.png", "MMT_DefPosMote.png"):
        if not Path(f"{TEX_DIR}/{f}").exists():
            fail(f"缺少贴图 {TEX_DIR}/{f}")

    # Keyed 中文
    keyed_text = Path(KEYED_XML).read_text(encoding="utf-8-sig")
    for key in EXPECTED_KEYED:
        if f"<MMT_DefPos_{key}>" not in keyed_text:
            fail(f"Keyed 缺少 MMT_DefPos_{key}")

    # C# 钩子
    if not CS_DIR.is_dir():
        fail(f"缺少目录 {CS_DIR}")
    all_cs = "\n".join(p.read_text(encoding="utf-8") for p in CS_DIR.glob("*.cs"))
    for token in (
        "WorldComponent_MMTDefense", "GameComponent_MMTDefense",
        "JobDriver_MMTDraftToPosition", "Gizmo_DefPosQuadPanel", "Gizmo_DefPosButton",
        "DefPosSquadHandler", "DefPosSquadSelector", "DefPosReportManager",
        "GenerateGravship", "PlaceGravshipInMap", "DeinitAndRemoveMap",
        "ToggleBeautyDisplay",
    ):
        if token not in all_cs:
            fail(f"Defense/ 源码缺少: {token}")

    print("defpos: OK")


SUITES = {"defpos": validate_defpos}
