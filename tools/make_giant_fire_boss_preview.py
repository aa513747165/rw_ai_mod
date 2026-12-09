# -*- coding: utf-8 -*-
# 熔核巨像拼装预览：解析 GiantRigDef（pivot/socket/baseAngle/drawSize/layerOffset），
# 按 GCF 装配逻辑把各部件贴图拼成俯视图。
# 用法：
#   python tools/make_giant_fire_boss_preview.py                      # P1 单图 → docs/temp/giant_fire_colossus_preview.png
#   python tools/make_giant_fire_boss_preview.py --rig MMT_GiantFireRig_P2
#   python tools/make_giant_fire_boss_preview.py --all                # 三阶段横向拼接 → docs/temp/giant_fire_colossus_preview_stages.png
import argparse
import os

import xml.etree.ElementTree as ET
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RIGS_XML = os.path.join(ROOT, "GCFBoss", "Defs", "GiantRigDefs", "MMT_GiantRigs_FireColossus.xml")
TEX_ROOT = os.path.join(ROOT, "GCFBoss", "Textures")
OUT_SINGLE = os.path.join(ROOT, "docs", "temp", "giant_fire_colossus_preview.png")
OUT_STAGES = os.path.join(ROOT, "docs", "temp", "giant_fire_colossus_preview_stages.png")
TEX_RES = 512  # textureResolution
BG = (24, 24, 28, 255)


def parse_vec(text, default=(0, 0)):
    if not text:
        return default
    nums = [float(v) for v in text.strip().strip("()").split(",")]
    return nums[0], nums[1]


def load_rig(def_name):
    for rig in ET.parse(RIGS_XML).getroot():
        if rig.findtext("defName") != def_name:
            continue
        nodes = []
        for node in rig.find("nodes"):
            nodes.append({
                "id": node.findtext("nodeId"),
                "parent": node.findtext("parentId"),
                "tex": node.findtext("texPath"),
                "drawSize": parse_vec(node.findtext("drawSize"), (1, 1)),
                "pivot": parse_vec(node.findtext("pivotPixel")),
                "socket": parse_vec(node.findtext("parentSocketPixel")),
                "baseAngle": float(node.findtext("baseAngle") or 0),
                "layer": int(node.findtext("layerOffset") or 0),
            })
        return nodes
    raise SystemExit(f"找不到 rig {def_name}")


def render_rig(def_name, cell, verbose=False):
    """按 rig 装配部件，返回自动裁剪到内容包围盒的画布。"""
    nodes = load_rig(def_name)
    by_id = {n["id"]: n for n in nodes}
    torso = by_id["torso"]

    canvas = Image.new("RGBA", (cell * 12, cell * 12), BG)
    center = (canvas.width // 2, canvas.height // 2)
    torso_scale = torso["drawSize"][0] * cell / TEX_RES

    for node in sorted(nodes, key=lambda n: n["layer"]):
        img = Image.open(os.path.join(TEX_ROOT, node["tex"] + ".png")).convert("RGBA")
        scale = node["drawSize"][0] * cell / TEX_RES
        w = max(1, round(img.width * scale))
        img = img.resize((w, w), Image.BICUBIC)
        pivot = (node["pivot"][0] * scale, node["pivot"][1] * scale)
        # baseAngle 为屏幕顺时针角度，PIL rotate 为逆时针，故取负
        img = img.rotate(-node["baseAngle"], resample=Image.BICUBIC, center=pivot)
        if node["id"] == "torso":
            ox, oy = center[0] - pivot[0], center[1] - pivot[1]
        else:
            ox = center[0] + (node["socket"][0] - torso["pivot"][0]) * torso_scale - pivot[0]
            oy = center[1] + (node["socket"][1] - torso["pivot"][1]) * torso_scale - pivot[1]
        canvas.alpha_composite(img, (round(ox), round(oy)))
        if verbose:
            print(f"{node['id']:10s} layer={node['layer']:+d} base={node['baseAngle']:+.0f} "
                  f"drawSize={node['drawSize'][0]:.1f} pivot=({node['pivot'][0]:.0f},{node['pivot'][1]:.0f})")

    bbox = canvas.getbbox()
    return canvas.crop(bbox) if bbox else canvas


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--rig", default="MMT_GiantFireRig_P1")
    ap.add_argument("--cell", type=int, default=100, help="每地图格像素数")
    ap.add_argument("--all", action="store_true", help="三阶段横向拼接一张图")
    ap.add_argument("--out", default=None)
    args = ap.parse_args()

    if args.all:
        cell = min(args.cell, 62)  # 三阶段拼图像素小一些
        stages = []
        for def_name in ("MMT_GiantFireRig_P1", "MMT_GiantFireRig_P2", "MMT_GiantFireRig_P3"):
            stages.append((def_name, render_rig(def_name, cell)))
            print(f"{def_name} 渲染完成")
        pad = 30
        label_h = 34
        total_w = sum(img.width for _, img in stages) + pad * (len(stages) + 1)
        total_h = max(img.height for _, img in stages) + pad * 2 + label_h
        out = Image.new("RGBA", (total_w, total_h), BG)
        draw = ImageDraw.Draw(out)
        x = pad
        for i, (def_name, img) in enumerate(stages):
            y = pad + label_h + (total_h - pad * 2 - label_h - img.height) // 2
            out.alpha_composite(img, (x, y))
            draw.text((x + 6, pad), f"P{i + 1}", fill=(255, 200, 120, 255))
            x += img.width + pad
        out_path = args.out or OUT_STAGES
    else:
        out = render_rig(args.rig, args.cell, verbose=True)
        out_path = args.out or OUT_SINGLE

    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    out.save(out_path)
    print("预览输出:", out_path)


if __name__ == "__main__":
    main()
