# 精英支援小队 贴图 AI 提示词

精英支援小队（医疗兵/盾牌兵/自爆兵/增益兵，设计 `docs/mmt-elite-support-design.md`）配套贴图。
当前全部为 Pillow 占位图/复用现有贴图；终稿直接覆盖同名文件，零 Def 改动。

## 1. `1.7/Textures/Things/Building/MMT_EliteShieldWall.png`（能量墙，占位中）

- 用途：盾牌兵「定点护盾力场」生成的 1 格能量墙段（3 段并排成墙），Transparent 着色器。
- 画布：方形（建议 256×256），主体居中，四周留透明边。
- 元素详述：一面竖直的半透明能量光幕，青蓝色调（科幻能量护盾质感）；光幕内部有六边形蜂窝状能量网格纹理，自下而上亮度渐强；上下边缘有明亮的能量收束线；整体发光感强但保持半透明（Alpha 40%-70%），不能画成实体墙。
- 风格：俯视 45° 游戏的平面贴图，无透视；与 RimWorld 护盾腰带受击特效同色系（青蓝 #66CCFF）。
- 状态：**占位图已生成（Pillow 青色渐变光幕），待 AI 终稿覆盖**。

## 复用现有贴图（无需出图）

| 用途 | 贴图 |
|---|---|
| 护盾受击环 mote（MMT_Mote_EliteShieldRing） | `Things/Mote/MMT_TargetRing.png`（代码染青色） |
| 引爆警示圈 | `Things/Mote/MMT_TargetCircle.png`（DrawWarningCircle 代码脉冲染红） |
| 技能图标 ×7 | `UI/RoM/` 已有图标（Heal/advancedheal/Shield/bloodshield/blink/Emergency/anthem） |
