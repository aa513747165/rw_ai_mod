#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""采石机/研磨机/筛子三阶统一科技风三视图贴图与 Def 接线校验。

- 9 台建筑均为 Graphic_Multi + CutoutComplex，可旋转且默认 North（对应 _north 正面图）；
- _south/_north/_east 主图与全黑无染色遮罩 _southm/_northm/_eastm 齐全，尺寸匹配占地，透明边距充足且三朝向互不相同；
- 冻结脚本 tools/validate_mod.py 硬编码要求的无后缀旧贴图/遮罩继续保留。
"""
from __future__ import annotations

from validate_mod import (
    assert_equal,
    child_text,
    def_map,
    fail,
    parse_xml,
    require_files,
)

GRINDER_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_Grinder.xml"
SIEVE_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_Sieve.xml"
CHUNK_DRILL_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_ChunkDrill.xml"
AUTOPROC_XML = "1.7/Defs/ThingDefs_Buildings/MMT_Buildings_AutoProcessor.xml"

# defName -> (所属 XML, 占地格数, 期望画布边长)
BUILDINGS = {
    "MMT_ChunkDrill": (CHUNK_DRILL_XML, 2, 256),
    "MMT_ElectricChunkDrill": (CHUNK_DRILL_XML, 2, 256),
    "MMT_AutoChunkDrill": (CHUNK_DRILL_XML, 2, 256),
    "MMT_HandGrinder": (GRINDER_XML, 1, 128),
    "MMT_ElectricGrinder": (GRINDER_XML, 1, 128),
    "MMT_AutoGrinder": (AUTOPROC_XML, 2, 256),
    "MMT_HandSieve": (SIEVE_XML, 2, 256),
    "MMT_ElectricSieve": (SIEVE_XML, 2, 256),
    "MMT_AutoSieve": (AUTOPROC_XML, 2, 256),
}

VIEWS = ("north", "east", "south")
TEX_ROOT = "1.7/Textures/Things/Building/Production"


def validate_ore_processing_textures() -> None:
    from PIL import Image

    paths = sorted({spec[0] for spec in BUILDINGS.values()})
    rel_files = []
    for name in BUILDINGS:
        for view in VIEWS:
            rel_files.append(f"{TEX_ROOT}/{name}/{name}_{view}.png")
            rel_files.append(f"{TEX_ROOT}/{name}/{name}_{view}m.png")
    rel_files += [
        f"{TEX_ROOT}/MMT_HandGrinder/MMT_HandGrinder.png",
        f"{TEX_ROOT}/MMT_HandGrinder/MMT_HandGrinder_m.png",
        f"{TEX_ROOT}/MMT_ElectricGrinder/MMT_ElectricGrinder.png",
        f"{TEX_ROOT}/MMT_ElectricGrinder/MMT_ElectricGrinder_m.png",
        f"{TEX_ROOT}/MMT_AutoGrinder/MMT_AutoGrinder.png",
    ]
    require_files(paths + rel_files)

    defs_by_name = {}
    for xml_path in paths:
        for def_name, node in def_map(parse_xml(xml_path)).items():
            if def_name in BUILDINGS:
                if def_name in defs_by_name:
                    fail(f"{def_name} 重复定义于多个 XML")
                defs_by_name[def_name] = node
    assert_equal(set(defs_by_name), set(BUILDINGS), "9 台采石/研磨/筛分建筑定义集合")

    expected_tex_paths = {}
    for name, (_, cells, px) in BUILDINGS.items():
        d = defs_by_name[name]
        gd = d.find("graphicData")
        if gd is None:
            fail(f"{name} 缺少 graphicData")
        tex_path = child_text(gd, "texPath")
        expected_tex_path = f"Things/Building/Production/{name}/{name}"
        assert_equal(tex_path, expected_tex_path, f"{name} texPath")
        expected_tex_paths[name] = tex_path
        assert_equal(child_text(gd, "graphicClass"), "Graphic_Multi", f"{name} graphicClass")
        assert_equal(child_text(gd, "shaderType"), "CutoutComplex", f"{name} shaderType")
        assert_equal(child_text(gd, "drawSize"), f"({cells},{cells})", f"{name} drawSize")
        assert_equal(child_text(d, "size"), f"({cells},{cells})", f"{name} size")
        assert_equal(child_text(d, "rotatable"), "true", f"{name} rotatable")
        assert_equal(child_text(d, "defaultPlacingRot"), "North", f"{name} defaultPlacingRot")
        if gd.find("drawRotated") is not None and child_text(gd, "drawRotated") == "false":
            fail(f"{name} 不应保留 drawRotated=false")

        raw_blobs = []
        for view in VIEWS:
            main_path = f"1.7/Textures/{tex_path}_{view}.png"
            with Image.open(main_path) as im:
                assert_equal(im.mode, "RGBA", f"{name}_{view} 颜色模式")
                assert_equal(im.size, (px, px), f"{name}_{view} 尺寸")
                alpha = im.getchannel("A")
                assert_equal(alpha.getextrema(), (0, 255), f"{name}_{view} 需有全透明与全不透明像素")
                bbox = alpha.point(lambda x: 255 if x > 16 else 0).getbbox()
                if bbox is None:
                    fail(f"{name}_{view} 主图为空")
                l, t, r, b = bbox
                for side, m in (("左", l), ("上", t), ("右", px - r), ("下", px - b)):
                    if m < 6:
                        fail(f"{name}_{view} {side}侧透明边距不足 6px（实际 {m}px，可能贴边/裁切）")

            mask_path = f"1.7/Textures/{tex_path}_{view}m.png"
            with Image.open(mask_path) as m:
                assert_equal(m.size, (px, px), f"{name}_{view}m 遮罩尺寸")
                m_rgba = m.convert("RGBA")
                assert_equal(m_rgba.getextrema(), ((0, 0), (0, 0), (0, 0), (255, 255)),
                             f"{name}_{view}m 遮罩必须为全黑不透明以免 stuffColor 染色")

            with open(main_path, "rb") as f:
                raw_blobs.append(f.read())
        if len(set(raw_blobs)) != 3:
            fail(f"{name} 三个朝向主图存在完全相同的文件（须为三张不同视角）")

    for legacy, main_name, has_mask in (
        ("MMT_HandGrinder", "MMT_HandGrinder_north", True),
        ("MMT_ElectricGrinder", "MMT_ElectricGrinder_north", True),
        ("MMT_AutoGrinder", "MMT_AutoGrinder_north", False),
    ):
        with open(f"{TEX_ROOT}/{legacy}/{legacy}.png", "rb") as f1, \
                open(f"{TEX_ROOT}/{legacy}/{main_name}.png", "rb") as f2:
            assert_equal(f1.read(), f2.read(), f"{legacy} 无后缀兼容主图须与 _north 一致")
        if has_mask:
            with Image.open(f"{TEX_ROOT}/{legacy}/{legacy}_m.png") as m:
                assert_equal(m.convert("RGBA").getextrema(), ((0, 0), (0, 0), (0, 0), (255, 255)),
                             f"{legacy}_m 兼容遮罩须全黑")


SUITES = {"ore_processing_textures": validate_ore_processing_textures}
