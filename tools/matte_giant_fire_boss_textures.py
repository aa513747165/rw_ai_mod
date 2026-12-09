# -*- coding: utf-8 -*-
# 熔核巨像 AI 终稿贴图处理：绿幕（#00FF00）抠图 + 去绿边溢色 + 覆盖占位图。
# 源图默认取桌面交付目录，可用 --src 覆盖；输出到 GCFBoss/Textures/Things/Pawn/GiantFireColossus/。
# 处理后打印每张图 alpha>32 的包围盒与质心，供核对 GiantRigDef 的 pivotPixel/parentSocketPixel。
import argparse
import os

from PIL import Image, ImageFilter

PARTS = ("Torso.png", "Head.png", "Arm.png", "Leg.png")

DEFAULT_SRC = os.path.expanduser(
    "~/Desktop/Kimi_Agent_图像生成请求")
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                   "GCFBoss", "Textures", "Things", "Pawn", "GiantFireColossus")


def matte(img):
    """绿幕抠图：G 显著高于 R/B 判为背景；保留像素做去绿溢色（despill）。"""
    img = img.convert("RGBA")
    px = img.load()
    w, h = img.size
    mask = Image.new("L", (w, h), 0)
    mp = mask.load()
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            is_bg = g > 90 and g - max(r, b) > 40
            spill = max(r, b) + 12
            if g > spill:  # 全像素去绿溢色（羽化边缘会混入背景绿，背景也要钳制）
                px[x, y] = (r, spill, b, a)
            mp[x, y] = 0 if is_bg else 255
    mask = mask.filter(ImageFilter.GaussianBlur(1.2))  # 边缘轻羽化
    img.putalpha(mask)
    return img


def report(img, name):
    px = img.load()
    w, h = img.size
    min_x, min_y, max_x, max_y = w, h, -1, -1
    sx = sy = n = 0
    for y in range(h):
        for x in range(w):
            if px[x, y][3] > 32:
                min_x, min_y = min(min_x, x), min(min_y, y)
                max_x, max_y = max(max_x, x), max(max_y, y)
                sx += x
                sy += y
                n += 1
    if n == 0:
        print(f"{name}: 全透明！")
        return
    print(f"{name}: bbox=({min_x},{min_y})~({max_x},{max_y}) "
          f"w={max_x - min_x + 1} h={max_y - min_y + 1} 质心=({sx // n},{sy // n})")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", default=DEFAULT_SRC)
    args = ap.parse_args()
    os.makedirs(OUT, exist_ok=True)
    for name in PARTS:
        src = os.path.join(args.src, name)
        if not os.path.isfile(src):
            print(f"跳过 {name}（源目录无此文件，保留现有贴图）")
            continue
        img = matte(Image.open(src))
        img.save(os.path.join(OUT, name))
        report(img, name)


if __name__ == "__main__":
    main()
