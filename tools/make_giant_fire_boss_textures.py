# -*- coding: utf-8 -*-
# 一次性贴图生成：熔核巨像（MMT_GiantFireColossus）GCF 骨骼部件占位图。
# 512×512 RGBA，俯视 90°：躯干/头朝 12 点（上方=前方）；臂/腿自顶部枢轴（肩/髋）向下垂绘。
# 风格沿用 make_fire_elemental_textures.py：深色描边岩块 + 熔岩裂纹 + 熔核辉光。
# 输出到 GCFBoss/Textures/Things/Pawn/GiantFireColossus/（终稿直接覆盖同名文件）。
import math
import os
import random

from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                   "GCFBoss", "Textures", "Things", "Pawn", "GiantFireColossus")

OUTLINE = (42, 20, 16, 255)        # 深棕黑描边（带色相，不用纯黑）
ROCK_DARK = (46, 34, 30, 255)      # 岩体暗部
ROCK_MID = (74, 56, 48, 255)       # 岩体固有色
ROCK_LIGHT = (104, 80, 66, 255)    # 岩体亮部（光源左上）
LAVA = (226, 88, 34, 255)          # 熔岩橙
LAVA_BRIGHT = (255, 154, 60, 255)  # 熔岩亮橙
CORE = (255, 215, 94, 255)         # 核心亮黄
CORE_WHITE = (255, 243, 208, 255)  # 核心白炽


def shade(color, f):
    return (int(color[0] * f), int(color[1] * f), int(color[2] * f), color[3])


def blob_points(cx, cy, rx, ry, n=14, jitter=0.18, seed=0):
    rnd = random.Random(seed)
    pts = []
    for i in range(n):
        a = 2 * math.pi * i / n
        r = 1.0 + rnd.uniform(-jitter, jitter)
        pts.append((cx + rx * r * math.cos(a), cy + ry * r * math.sin(a)))
    return pts


def draw_rock(d, pts, seed=0, light_dir=(-0.6, -0.8), cracks=3):
    """岩块：描边剪影 + 固有色 + 左上亮部 + 熔岩裂纹。"""
    cx = sum(p[0] for p in pts) / len(pts)
    cy = sum(p[1] for p in pts) / len(pts)

    def scaled(f):
        return [(cx + (p[0] - cx) * f, cy + (p[1] - cy) * f) for p in pts]

    d.polygon(scaled(1.08), fill=OUTLINE)
    d.polygon(scaled(1.0), fill=ROCK_MID)
    ox, oy = light_dir[0] * 6, light_dir[1] * 6
    light_pts = [(cx + (p[0] - cx) * 0.74 + ox, cy + (p[1] - cy) * 0.74 + oy) for p in pts]
    d.polygon(light_pts, fill=ROCK_LIGHT)
    dark_pts = [(cx + (p[0] - cx) * 0.86 - ox, cy + (p[1] - cy) * 0.86 - oy) for p in pts]
    d.polygon(dark_pts, fill=ROCK_DARK)
    d.polygon(light_pts, fill=ROCK_MID)
    rnd = random.Random(seed + 7)
    max_r = max(abs(p[0] - cx) for p in pts)
    for _ in range(cracks):
        a = rnd.uniform(0, 2 * math.pi)
        x, y = cx + rnd.uniform(-0.2, 0.2) * max_r, cy + rnd.uniform(-0.2, 0.2) * max_r
        line = [(x, y)]
        for _ in range(rnd.randint(3, 5)):
            a += rnd.uniform(-0.9, 0.9)
            x += math.cos(a) * max_r * rnd.uniform(0.18, 0.3)
            y += math.sin(a) * max_r * rnd.uniform(0.18, 0.3)
            line.append((x, y))
        d.line(line, fill=shade(LAVA, 0.55), width=5)
        d.line(line, fill=LAVA, width=3)
        d.line(line, fill=LAVA_BRIGHT, width=1)


def draw_core(d, cx, cy, r):
    """熔核：外橙环 → 亮黄 → 白炽心。"""
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=OUTLINE)
    d.ellipse([cx - r * 0.88, cy - r * 0.88, cx + r * 0.88, cy + r * 0.88], fill=LAVA)
    d.ellipse([cx - r * 0.62, cy - r * 0.62, cx + r * 0.62, cy + r * 0.62], fill=CORE)
    d.ellipse([cx - r * 0.34, cy - r * 0.34, cx + r * 0.34, cy + r * 0.34], fill=CORE_WHITE)


def make(name, painter):
    img = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    painter(ImageDraw.Draw(img))
    img.save(os.path.join(OUT, name))
    print("生成", name)


def paint_torso(d):
    # 髋部双凸起（腿关节重叠区，socket 192/320,404）
    draw_rock(d, blob_points(192, 400, 62, 52, seed=11), seed=11, cracks=1)
    draw_rock(d, blob_points(320, 400, 62, 52, seed=12), seed=12, cracks=1)
    # 肩部双凸起（臂关节重叠区，socket 108/404,236）
    draw_rock(d, blob_points(120, 240, 66, 58, seed=13), seed=13, cracks=1)
    draw_rock(d, blob_points(392, 240, 66, 58, seed=14), seed=14, cracks=1)
    # 颈座（头关节重叠区，socket 256,150）
    draw_rock(d, blob_points(256, 160, 70, 48, seed=15), seed=15, cracks=1)
    # 主躯干
    draw_rock(d, blob_points(256, 268, 150, 168, n=18, jitter=0.14, seed=1), seed=1, cracks=5)
    # 胸口熔核（persistentVfxPixel 256,280 对齐）
    draw_core(d, 256, 280, 44)


def paint_head(d):
    # 颈部枢轴在 (256,300)，头冠在其上方
    draw_rock(d, blob_points(256, 300, 40, 30, seed=21), seed=21, cracks=0)
    draw_rock(d, blob_points(256, 218, 96, 82, n=16, jitter=0.15, seed=2), seed=2, cracks=3)
    # 双目熔光（朝 12 点，眼在头部上缘）
    d.ellipse([216, 172, 244, 196], fill=OUTLINE)
    d.ellipse([220, 176, 240, 192], fill=CORE)
    d.ellipse([268, 172, 296, 196], fill=OUTLINE)
    d.ellipse([272, 176, 292, 192], fill=CORE)
    # 头顶火焰冠裂纹汇聚
    d.line([(256, 140), (256, 190)], fill=LAVA_BRIGHT, width=3)


def paint_arm(d):
    # 肩关节枢轴 (256,96)：肩部圆丘
    draw_rock(d, blob_points(256, 100, 74, 62, seed=31), seed=31, cracks=1)
    # 上臂→前臂长条（多段岩块串联，自然垂落）
    draw_rock(d, blob_points(252, 210, 58, 92, n=14, jitter=0.13, seed=3), seed=3, cracks=2)
    draw_rock(d, blob_points(258, 330, 54, 80, n=14, jitter=0.13, seed=4), seed=4, cracks=2)
    # 巨拳（底部 256,430 附近）
    draw_rock(d, blob_points(256, 432, 76, 62, n=14, jitter=0.12, seed=5), seed=5, cracks=2)
    draw_core(d, 256, 432, 20)


def paint_leg(d):
    # 髋关节枢轴 (256,110)：髋部圆丘
    draw_rock(d, blob_points(256, 116, 68, 56, seed=41), seed=41, cracks=1)
    # 大腿→小腿
    draw_rock(d, blob_points(254, 236, 62, 100, n=14, jitter=0.13, seed=6), seed=6, cracks=2)
    draw_rock(d, blob_points(258, 366, 54, 76, n=14, jitter=0.13, seed=7), seed=7, cracks=2)
    # 足掌（底部 256,458 附近，前缘略宽）
    draw_rock(d, blob_points(256, 452, 82, 46, n=14, jitter=0.12, seed=8), seed=8, cracks=1)


def main():
    os.makedirs(OUT, exist_ok=True)
    make("Torso.png", paint_torso)
    make("Head.png", paint_head)
    make("Arm.png", paint_arm)
    make("Leg.png", paint_leg)


if __name__ == "__main__":
    main()
