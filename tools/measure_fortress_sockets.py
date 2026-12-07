# -*- coding: utf-8 -*-
# 钢铁环垒终稿贴图特征点测量：供 GiantRigDef pivotPixel/parentSocketPixel/muzzlePixel 复核。
# 一次性分析脚本，只读贴图不写文件。
import os

from PIL import Image

TEX = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                   "GCFBoss", "Textures", "Things", "Pawn", "GiantFortress")


def load(name):
    return Image.open(os.path.join(TEX, name)).convert("RGBA")


def clusters(pts, min_size=30, gap=24):
    """贪心聚类：按 y 排序后按距离合并，过滤小簇。"""
    pts = sorted(pts, key=lambda p: (p[1], p[0]))
    groups = []
    for x, y in pts:
        best = None
        for g in groups:
            if abs(g[0] / g[2] - x) < gap and abs(g[1] / g[2] - y) < gap:
                best = g
                break
        if best is None:
            groups.append([x, y, 1])
        else:
            best[0] += x
            best[1] += y
            best[2] += 1
    out = []
    for sx, sy, n in groups:
        if n >= min_size:
            out.append((sx // n, sy // n, n))
    return out


def bright_blobs(img, lum=180, min_size=30):
    w, h = img.size
    px = img.load()
    pts = [(x, y) for y in range(h) for x in range(w)
           if px[x, y][3] > 128 and min(px[x, y][:3]) >= lum]
    return clusters(pts, min_size)


def dark_blobs(img, lum=45, rmin=0, rmax=999, min_size=60):
    w, h = img.size
    px = img.load()
    pts = []
    for y in range(h):
        for x in range(w):
            if px[x, y][3] < 128:
                continue
            if max(px[x, y][:3]) > lum:
                continue
            r = ((x - 256) ** 2 + (y - 256) ** 2) ** 0.5
            if rmin <= r <= rmax:
                pts.append((x, y))
    return clusters(pts, min_size)


def widest_row_center(img, y_min, y_max):
    """[y_min,y_max] 内不透明像素最多的行：返回 (该行x中点, y, 宽度)。基座圆盘拟合用。"""
    w, h = img.size
    px = img.load()
    best = (0, 0, 0)
    for y in range(y_min, min(y_max, h)):
        xs = [x for x in range(w) if px[x, y][3] > 32]
        if len(xs) > best[2]:
            best = ((xs[0] + xs[-1]) // 2, y, len(xs))
    return best


print("== FortressCore：6 座激光基座（亮簇，排除中央核心 r<80） ==")
for x, y, n in bright_blobs(load("FortressCore.png")):
    r = ((x - 256) ** 2 + (y - 256) ** 2) ** 0.5
    tag = "中央核心" if r < 80 else "激光基座"
    print(f"  ({x},{y}) n={n} r={r:.0f} {tag}")

print("== FortressMid：4 口开发射井（暗簇 r=60..230） ==")
for x, y, n in dark_blobs(load("FortressMid.png"), lum=40, rmin=60, rmax=230, min_size=100):
    print(f"  ({x},{y}) n={n}")

print("== FortressOuter：炮塔丘/井盖/雷达基座（中亮簇 r=60..220） ==")
img = load("FortressOuter.png")
w, h = img.size
px = img.load()
pts = []
for y in range(h):
    for x in range(w):
        if px[x, y][3] < 128:
            continue
        r_, g_, b_ = px[x, y][:3]
        lum = (r_ + g_ + b_) / 3
        if lum < 95:  # 比深色甲板亮
            continue
        r = ((x - 256) ** 2 + (y - 256) ** 2) ** 0.5
        if 60 <= r <= 220:
            pts.append((x, y))
for x, y, n in clusters(pts, min_size=120):
    print(f"  ({x},{y}) n={n}")

print("== Turret：基座盘心（下半幅最宽行）与枪口（最上亮条） ==")
img = load("Turret.png")
cx, y, wdt = widest_row_center(img, 200, 480)
print(f"  基座最宽行: center=({cx},{y}) w={wdt}")
for x, y2, n in bright_blobs(img, lum=150, min_size=15):
    print(f"  亮簇 ({x},{y2}) n={n}")

print("== LaserEmitter：基座盘心 + 透镜 ==")
img = load("LaserEmitter.png")
cx, y, wdt = widest_row_center(img, 220, 470)
print(f"  基座最宽行: center=({cx},{y}) w={wdt}")
for x, y2, n in bright_blobs(img, lum=170, min_size=15):
    print(f"  亮簇 ({x},{y2}) n={n}")

print("== Radar：基座盘心 + 碟天线中心 ==")
img = load("Radar.png")
cx, y, wdt = widest_row_center(img, 300, 480)
print(f"  基座最宽行: center=({cx},{y}) w={wdt}")
cx2, y2, wdt2 = widest_row_center(img, 20, 160)
print(f"  碟天线最宽行: center=({cx2},{y2}) w={wdt2}")

print("== SiloOpen：导弹头（亮簇）与井口 ==")
img = load("SiloOpen.png")
for x, y, n in bright_blobs(img, lum=190, min_size=40):
    print(f"  亮簇 ({x},{y}) n={n}")
