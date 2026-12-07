# -*- coding: utf-8 -*-
# 一次性贴图生成：钢铁环垒（MMT_GiantFortress）GCF 骨骼部件占位图 + 护盾 mote。
# 512×512 RGBA，俯视 90°，部件统一朝 12 点（上方=前方）。
# 风格：工业矢量喷枪（画风1）——钢灰蓝装甲 + 能量青辉光 + 警戒橙点缀，对齐概念图。
# 输出：GCFBoss/Textures/Things/Pawn/GiantFortress/ 与 1.7/Textures/Things/Mote/
# （终稿直接覆盖同名文件，提示词文档 docs/mmt-fortress-boss-texture-prompts.md）。
import math
import os

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "GCFBoss", "Textures", "Things", "Pawn", "GiantFortress")
MOTE_OUT = os.path.join(ROOT, "1.7", "Textures", "Things", "Mote")

OUTLINE = (20, 24, 28, 255)        # #14181C 最深描边
STRUCT = (30, 36, 41, 255)         # #1E2429 深色结构
STEEL_DARK = (42, 49, 56, 255)     # #2A3138 钢灰蓝暗
STEEL_MID = (70, 82, 94, 255)      # #46525E 钢灰蓝中
STEEL_LIGHT = (107, 123, 140, 255) # #6B7B8C 钢灰蓝亮
CYAN = (53, 214, 232, 255)         # #35D6E8 能量青
CYAN_DIM = (34, 120, 138, 255)     # 能量青暗
ORANGE = (232, 134, 42, 255)       # #E8862A 警戒橙
WHITE = (235, 245, 250, 255)

# 节点挂点（与设计文档一致，便于终稿复核）
TURRET_L = (120, 200)
TURRET_R = (392, 200)
SILOS = [(170, 150), (342, 150), (170, 362), (342, 362)]
RADAR_BASE = (256, 120)
LASER_MOUNTS = [(256, 106), (386, 181), (386, 331), (256, 406), (126, 331), (126, 181)]


def canvas():
    return Image.new("RGBA", (512, 512), (0, 0, 0, 0))


def ring(d, c, r_out, r_in, fill):
    d.ellipse([c[0] - r_out, c[1] - r_out, c[0] + r_out, c[1] + r_out], fill=fill)
    if r_in > 0:
        d.ellipse([c[0] - r_in, c[1] - r_in, c[0] + r_in, c[1] + r_in], fill=(0, 0, 0, 0))


def disc(d, c, r, fill, outline=None, width=3):
    box = [c[0] - r, c[1] - r, c[0] + r, c[1] + r]
    d.ellipse(box, fill=fill, outline=outline, width=width)


def radial_lines(d, c, r_out, r_in, count, color, width=2, phase=0.0):
    for i in range(count):
        a = phase + 2 * math.pi * i / count
        x1, y1 = c[0] + r_in * math.cos(a), c[1] + r_in * math.sin(a)
        x2, y2 = c[0] + r_out * math.cos(a), c[1] + r_out * math.sin(a)
        d.line([x1, y1, x2, y2], fill=color, width=width)


def arc_lights(d, c, r, count, color, phase=0.0, size=4):
    for i in range(count):
        a = phase + 2 * math.pi * i / count
        x, y = c[0] + r * math.cos(a), c[1] + r * math.sin(a)
        disc(d, (x, y), size, color)


def glow_dot(img, c, r, color):
    """软辉光点：模糊圆叠加。"""
    layer = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    ld = ImageDraw.Draw(layer)
    ld.ellipse([c[0] - r, c[1] - r, c[0] + r, c[1] + r],
               fill=(color[0], color[1], color[2], 110))
    layer = layer.filter(ImageFilter.GaussianBlur(r * 0.6))
    img.alpha_composite(layer)


# ========== P1 整盘：完整环墙 ==========
def make_outer():
    img = canvas()
    d = ImageDraw.Draw(img)
    c = (256, 256)
    disc(d, c, 244, OUTLINE)
    disc(d, c, 236, STEEL_MID)                      # 外环墙
    radial_lines(d, c, 236, 188, 24, STRUCT, 3)     # 装甲板块缝线
    disc(d, c, 188, STRUCT)
    disc(d, c, 182, STEEL_DARK)                     # 内甲板
    radial_lines(d, c, 182, 118, 12, STEEL_MID, 2, phase=0.13)
    disc(d, c, 118, OUTLINE)
    disc(d, c, 112, STEEL_MID)                      # 中央穹顶（核心被覆盖）
    disc(d, c, 78, STEEL_LIGHT)
    disc(d, c, 40, STEEL_MID)
    arc_lights(d, c, 96, 8, CYAN_DIM)               # 穹顶舷窗青光
    arc_lights(d, c, 210, 12, ORANGE, phase=0.26)   # 环墙警戒灯
    # 炮塔基座丘
    for t in (TURRET_L, TURRET_R):
        disc(d, t, 58, OUTLINE)
        disc(d, t, 52, STEEL_LIGHT)
        disc(d, t, 30, STEEL_MID)
    # 导弹井盖（与 SiloClosed 节点对齐位置）
    for s in SILOS:
        disc(d, s, 44, OUTLINE)
        disc(d, s, 40, STEEL_DARK)
        disc(d, s, 16, STEEL_MID)
    # 雷达基座
    disc(d, RADAR_BASE, 28, OUTLINE)
    disc(d, RADAR_BASE, 24, STEEL_LIGHT)
    glow_dot(img, c, 30, CYAN_DIM)
    img.save(os.path.join(OUT, "FortressOuter.png"))


# ========== P2 整盘：外环残骸+井阵暴露 ==========
def make_mid():
    img = canvas()
    d = ImageDraw.Draw(img)
    c = (256, 256)
    disc(d, c, 212, OUTLINE)
    disc(d, c, 206, STEEL_DARK)                     # 残存甲板（外圈已被削掉一圈）
    # 残环：断续装甲板（画 9 段留缺口）
    for i in range(9):
        a0 = 2 * math.pi * i / 9 + 0.10
        a1 = 2 * math.pi * (i + 0.62) / 9
        pts = [c]
        steps = 14
        for k in range(steps + 1):
            a = a0 + (a1 - a0) * k / steps
            pts.append((c[0] + 236 * math.cos(a), c[1] + 236 * math.sin(a)))
        d.polygon(pts, fill=STEEL_MID, outline=OUTLINE)
    radial_lines(d, c, 200, 120, 12, STRUCT, 2, phase=0.13)
    # 烧灼斑
    for (bx, by, br) in ((200, 300, 40), (330, 210, 34), (150, 200, 28), (300, 350, 30)):
        disc(d, (bx, by), br, STRUCT)
    disc(d, c, 118, OUTLINE)
    disc(d, c, 112, STEEL_DARK)                     # 中央井控区
    disc(d, c, 60, STEEL_MID)
    # 4 座开启井位（与 SiloOpen 节点对齐）
    for s in SILOS:
        disc(d, s, 48, OUTLINE)
        disc(d, s, 44, STRUCT)
        disc(d, s, 34, CYAN_DIM)
    arc_lights(d, c, 170, 10, ORANGE, phase=0.31)
    glow_dot(img, c, 36, CYAN)
    img.save(os.path.join(OUT, "FortressMid.png"))


# ========== P3 整盘：核心暴露 ==========
def make_core():
    img = canvas()
    d = ImageDraw.Draw(img)
    c = (256, 256)
    disc(d, c, 204, OUTLINE)
    disc(d, c, 198, STEEL_DARK)                     # 核心平台
    radial_lines(d, c, 198, 96, 6, STRUCT, 4)       # 六辐支撑
    disc(d, c, 96, OUTLINE)
    disc(d, c, 90, STEEL_MID)
    # 六边形激光基座（与 LaserEmitter 节点对齐）
    for m in LASER_MOUNTS:
        disc(d, m, 34, OUTLINE)
        disc(d, m, 30, STEEL_LIGHT)
        disc(d, m, 12, CYAN_DIM)
    # 中央反应堆
    disc(d, c, 62, OUTLINE)
    disc(d, c, 56, CYAN_DIM)
    disc(d, c, 38, CYAN)
    disc(d, c, 20, WHITE)
    glow_dot(img, c, 52, CYAN)
    img.save(os.path.join(OUT, "FortressCore.png"))


# ========== 机关枪炮塔（朝 12 点，枢轴=基座 (256,384)） ==========
def make_turret():
    img = canvas()
    d = ImageDraw.Draw(img)
    disc(d, (256, 384), 78, OUTLINE)                # 基座
    disc(d, (256, 384), 70, STEEL_LIGHT)
    arc_lights(d, (256, 384), 52, 8, STRUCT, size=5)  # 螺栓
    d.rounded_rectangle([206, 190, 306, 390], radius=26, fill=STEEL_MID, outline=OUTLINE, width=4)
    d.rounded_rectangle([216, 200, 296, 300], radius=18, fill=STEEL_LIGHT)  # 顶部高光
    # 双联枪管
    for x in (228, 268):
        d.rectangle([x, 92, x + 16, 260], fill=STEEL_DARK, outline=OUTLINE, width=3)
        d.rectangle([x - 3, 92, x + 19, 116], fill=STRUCT, outline=OUTLINE, width=2)  # 枪口箍
        d.rectangle([x + 4, 96, x + 12, 112], fill=CYAN_DIM)  # 枪口蓄能口
    d.rectangle([244, 150, 268, 200], fill=STRUCT, outline=OUTLINE, width=2)  # 中央供弹脊
    disc(d, (256, 236), 14, ORANGE)                 # 警戒灯
    img.save(os.path.join(OUT, "Turret.png"))


# ========== 导弹井（闭） ==========
def make_silo_closed():
    img = canvas()
    d = ImageDraw.Draw(img)
    c = (256, 256)
    disc(d, c, 134, OUTLINE)
    disc(d, c, 126, STEEL_MID)
    radial_lines(d, c, 126, 30, 8, STEEL_DARK, 4)   # 盖体分瓣缝
    disc(d, c, 34, STEEL_DARK, outline=OUTLINE, width=3)
    # 警戒环（橙虚线）
    for i in range(16):
        a0 = 2 * math.pi * i / 16
        a1 = a0 + 0.22
        d.arc([c[0] - 96, c[1] - 96, c[0] + 96, c[1] + 96],
              math.degrees(a0), math.degrees(a1), fill=ORANGE, width=6)
    img.save(os.path.join(OUT, "SiloClosed.png"))


# ========== 导弹井（开，导弹待发） ==========
def make_silo_open():
    img = canvas()
    d = ImageDraw.Draw(img)
    c = (256, 256)
    disc(d, c, 134, OUTLINE)
    disc(d, c, 126, STRUCT)                         # 井口深洞
    disc(d, c, 112, (16, 20, 23, 255))
    # 摆开的两扇井盖
    d.rounded_rectangle([40, 150, 96, 362], radius=18, fill=STEEL_DARK, outline=OUTLINE, width=3)
    d.rounded_rectangle([416, 150, 472, 362], radius=18, fill=STEEL_DARK, outline=OUTLINE, width=3)
    # 井沿青光
    d.ellipse([c[0] - 100, c[1] - 100, c[0] + 100, c[1] + 100], outline=CYAN_DIM, width=5)
    # 导弹俯视（弹体同心圆）
    disc(d, c, 58, STEEL_LIGHT, outline=OUTLINE, width=3)
    disc(d, c, 34, ORANGE)
    disc(d, c, 16, WHITE)
    img.save(os.path.join(OUT, "SiloOpen.png"))


# ========== 激光发射器（朝 12 点，枢轴=基座 (256,300)，炮口 (256,80)） ==========
def make_laser():
    img = canvas()
    d = ImageDraw.Draw(img)
    disc(d, (256, 300), 74, OUTLINE)                # 基座
    disc(d, (256, 300), 66, STEEL_MID)
    arc_lights(d, (256, 300), 48, 6, STRUCT, size=5)
    d.rounded_rectangle([222, 130, 290, 306], radius=22, fill=STEEL_LIGHT, outline=OUTLINE, width=4)
    d.rectangle([240, 70, 272, 150], fill=STEEL_DARK, outline=OUTLINE, width=3)  # 发射筒
    disc(d, (256, 80), 18, CYAN, outline=OUTLINE, width=3)   # 透镜
    disc(d, (256, 80), 7, WHITE)
    d.rectangle([248, 160, 264, 260], fill=CYAN_DIM)  # 供能脊
    img.save(os.path.join(OUT, "LaserEmitter.png"))


# ========== 雷达（装饰旋转，枢轴=桅杆底 (256,340)） ==========
def make_radar():
    img = canvas()
    d = ImageDraw.Draw(img)
    disc(d, (256, 340), 48, OUTLINE)                # 基座
    disc(d, (256, 340), 42, STEEL_MID)
    d.rectangle([246, 150, 266, 344], fill=STEEL_DARK, outline=OUTLINE, width=3)  # 桅杆
    d.ellipse([188, 128, 324, 172], fill=STEEL_LIGHT, outline=OUTLINE, width=3)   # 碟形天线
    d.line([256, 150, 256, 104], fill=OUTLINE, width=4)
    disc(d, (256, 100), 8, CYAN)                    # 馈源
    d.arc([188, 128, 324, 172], 200, 340, fill=CYAN_DIM, width=4)
    img.save(os.path.join(OUT, "Radar.png"))


# ========== 护盾受击环 mote ==========
def make_shield_ring():
    img = canvas()
    d = ImageDraw.Draw(img)
    c = (256, 256)
    for i, (r, a) in enumerate(((222, 40), (214, 90), (206, 170), (198, 255), (190, 170), (182, 80))):
        d.ellipse([c[0] - r, c[1] - r, c[0] + r, c[1] + r],
                  outline=(CYAN[0], CYAN[1], CYAN[2], a), width=8)
    img = img.filter(ImageFilter.GaussianBlur(2))
    img.save(os.path.join(MOTE_OUT, "MMT_FortressShieldRing.png"))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(MOTE_OUT, exist_ok=True)
    make_outer()
    make_mid()
    make_core()
    make_turret()
    make_silo_closed()
    make_silo_open()
    make_laser()
    make_radar()
    make_shield_ring()
    print("已生成 9 张占位贴图 -> %s 与 %s" % (OUT, MOTE_OUT))
