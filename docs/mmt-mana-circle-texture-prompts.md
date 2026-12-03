# 魔法阵仪式建筑贴图 AI 提示词（2026-12-03）

> 占位图已由 `docs/temp/gen_mana_circle_placeholders.py`（Pillow）落盘，Def/校验已通过。
> 终稿 AI 出图后**直接覆盖同名文件**（零 Def/C# 改动），替换后在本表标注「已出图」。
> 构图通则：俯视径向构图（参照 `docs/mmt-skillfx-texture-prompts.md` 第十四节），透明底 PNG；
> 法阵三件（底座/外环/内环）会以水平 quad 平铺渲染、外环顺时针内环逆时针旋转，**环纹必须严格圆心对称、
> 刻度分布不均也无所谓美感（旋转时会糊成流动感），但圆环本身必须正圆且同心**。
> 主色调：紫蓝魔法辉光（RGB ≈ 140,115,255），圣辉水晶塔可带金色点缀。

| 文件 | 尺寸 | 状态 |
|---|---|---|
| `1.7/Textures/Things/Building/Magic/MMT_ManaCircle/MMT_ManaCircle.png` | 512×512 出图（游戏按 3×3 格缩放） | **已出图**（2026-12-03，512×512 符文法阵盘，RGBA 透明底） |
| `1.7/Textures/Things/Building/Magic/MMT_ManaCircle_RingOuter.png` | 512×512 | **已出图**（紫蓝符文外环带） |
| `1.7/Textures/Things/Building/Magic/MMT_ManaCircle_RingInner.png` | 512×512 | **已出图**（淡紫白尖刺内环带） |
| `1.7/Textures/Things/Building/Magic/MMT_ManaCircle_Glow.png` | 512×512 | **已出图**（紫蓝径向柔光，白芯便于程序染色） |
| `1.7/Textures/Things/Building/Magic/MMT_RitualCandle.png` | 256×256 | **已出图**（银台白烛紫焰） |
| `1.7/Textures/Things/Building/Magic/MMT_RitualCrystalPillar.png` | 256×256 | **已出图**（石柱内嵌紫晶） |
| `1.7/Textures/Things/Building/Magic/MMT_RitualHolySpire.png` | 256×256 | **已出图**（金饰高塔+塔顶悬浮紫晶） |

## 1. 法阵底座 `MMT_ManaCircle/MMT_ManaCircle.png`

元素详述：纯俯视正圆形魔法阵盘面，深色（近黑紫）石质盘面为底，盘上铭刻多层同心符文环，
环间嵌一圈小型发光符文（约 12~16 个，均布），中央一颗亮核；可融入六芒星/八方位几何连线。
刻线发紫蓝微光但整体偏暗（动态发光由程序叠加，底座只提供"刻痕"）。
风格：奇幻仪式法阵、RimWorld 俯视图兼容、透明底（盘外全透明）、无投影无透视。

提示词：top-down view of a circular arcane ritual circle floor plate, dark violet-black stone disc,
multiple concentric glowing rune rings etched into the surface, small luminous sigils evenly spaced
between rings, faint hexagram geometry lines, bright core gem at center, purple-blue glow (140,115,255),
flat orthographic game asset, transparent background outside the disc, no perspective, no shadow cast
outside the circle, fantasy ritual magic circle, high detail, 2D sprite

## 2. 外环 `MMT_ManaCircle_RingOuter.png`（旋转用）

元素详述：透明底，只有一圈"外圈符文环带"——粗主环 + 内外细环，环带上均布 16~20 个楔形/菱形
刻度符与古文字符，紫蓝发光线条。中心区域全透明（底座会透出来）。严格同心正圆。

提示词：single concentric arcane rune ring band on fully transparent background, perfect circle,
thick main ring with thin inner and outer rim lines, evenly spaced wedge-shaped glyph marks and
ancient rune characters along the band, glowing purple-blue lines (140,115,255), top-down flat
orthographic game overlay sprite, center of image fully transparent, no disc, no fill inside

## 3. 内环 `MMT_ManaCircle_RingInner.png`（反向旋转用）

元素详述：同外环但更细更密：一圈较细的符文环带，10~12 个尖刺状/齿状刻度向内伸出，
淡紫白发光（可比外环稍亮，RGB ≈ 180,165,255）。中心全透明，严格同心。

提示词：thin concentric arcane glyph ring on fully transparent background, perfect circle, delicate
ring band with 10-12 inward-pointing spike notches, faint violet-white glowing lines (180,165,255),
top-down flat orthographic game overlay sprite, fully transparent center, no fill

## 4. 呼吸光晕 `MMT_ManaCircle_Glow.png`

元素详述：纯色径向柔光圆斑（紫蓝白芯→透明边缘），程序按呼吸节奏调透明度叠加。
无任何纹理，柔和高斯渐变即可。

提示词：soft radial glow orb, violet-blue white core fading smoothly to fully transparent edges,
pure gradient no texture, centered, game lighting overlay sprite, transparent background

## 5. 仪式烛台 `MMT_RitualCandle.png`

元素详述：1×1 格建筑，RimWorld 建筑常见 3/4 俯视视角。银质矮烛台托举一根白烛，
烛焰为紫色魔法火焰（小而稳），烛台底座有简单符文刻痕。整体小件、轮廓清晰。

提示词：3/4 top-down view small silver ritual candle holder with a single white candle, burning with
a small purple magical flame, subtle rune engravings on the base, RimWorld-style building sprite,
clean silhouette, transparent background, game asset, 2D

## 6. 魔晶立柱 `MMT_RitualCrystalPillar.png`

元素详述：1×1 格建筑，3/4 俯视。灰色石质立柱（带柱础柱头），柱身正面内嵌一枚竖直菱形
紫色魔力结晶，结晶发微光，柱身有回路刻线。庄重对称。

提示词：3/4 top-down view gray stone pillar with base and capital, a vertical diamond-shaped purple
mana crystal embedded in the front face glowing softly, circuit-like engraved lines on the pillar body,
RimWorld-style building sprite, symmetrical, solemn, transparent background, game asset, 2D

## 7. 圣辉水晶塔 `MMT_RitualHolySpire.png`

元素详述：1×1 格建筑，3/4 俯视。高耸的锥形石塔，塔顶悬浮（不接触）一枚较大的圣辉水晶，
水晶淡紫白色发光并带细小金色光点环绕，塔身有金色饰线。比魔晶立柱更华丽、更高挑。

提示词：3/4 top-down view tall tapered stone spire tower, a large radiant holy crystal floating above
its tip (not touching), crystal glowing violet-white with tiny golden sparkles orbiting, golden trim
lines on the tower body, ornate, RimWorld-style building sprite, transparent background, game asset, 2D
