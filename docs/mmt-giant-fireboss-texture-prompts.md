# 熔核巨像（GCF 三阶段 Boss）贴图 AI 提示词文档

> 状态：**已出图（2026-12-07）**。4 张 AI 终稿已交付并经 `tools/matte_giant_fire_boss_textures.py`
> 绿幕抠图+去绿边覆盖占位图；rig 的 pivotPixel/parentSocketPixel 已按实图重新标定
> （头颈 (256,95)、肩丘 (120/392,150)、髋丘 (175/337,425)；臂枢 (255,100)、腿枢 (256,85)、头枢 (256,410)、
> 熔核辉光 (256,252)）。拼装预览见 `docs/temp/giant_fire_colossus_preview.png`。
> 后续重新出图仍须遵守 GCF 绿幕流程：纯 `#00FF00` 背景、部件间留宽间距、前景色满足 G-max(R,B)≤20 不被误抠，
> 详细参数见 `GiantCreatureFramework/1.7/AgentSkills/manuals/sprite_prompts_and_matting.md`。

## 硬性规格（GCF 骨架约束，与 MMT 建筑贴图不同）

- 每张 **512×512 RGBA PNG**，俯视 90° 正交构图（不是 3/4 视角）。
- **不是四朝向**：朝向由骨骼旋转表达，每张图只画一个姿态。
- 关节处要画足不透明重叠区（枢轴附近要饱满），否则挥臂/迈步时露缝。
- 抠图后需把部件摆回下述枢轴约定（或按实际像素调整 rig 的 pivotPixel/parentSocketPixel）。

## 部件清单与枢轴约定（rig 节点见 `GCFBoss/Defs/GiantRigDefs/MMT_GiantRigs_FireColossus.xml`）

| 文件 | 部件 | 朝向约定 | 枢轴 pivotPixel | 挂载点（躯干图上） |
| --- | --- | --- | --- | --- |
| `Torso.png` | 熔核躯干（含肩/髋/颈座凸起） | 朝 12 点，胸口熔核在 (256,252) | (256,256) | — |
| `Head.png` | 黑曜岩颅（熔光双目） | 朝 12 点 | (256,410) 颈底 | (256,95) |
| `Arm.png` | 熔岩巨臂+巨拳（左右共用） | 自肩部枢轴向下垂绘，拳在底部 (254,420) | (255,100) 肩球 | 左 (120,150) / 右 (392,150) |
| `Leg.png` | 黑曜石柱腿+足掌（左右共用） | 自髋部枢轴向下垂绘，足掌在底部 (256,455) | (256,85) 髋球 | 左 (175,425) / 右 (337,425) |

## 通用风格提示词（画风2 生物厚涂，黑曜岩+熔岩）

> Top-down 90° orthodox view, game asset sprite, single volcanic rock golem body part,
> thick painterly style, obsidian-black basalt plates with glowing lava cracks
> (orange #E25822 to bright #FF9A3C gradients), dark warm-brown outline,
> lit from upper-left, saturated magma glow from within, centered on pure #00FF00 green background,
> generous opaque overlap near the joint, no shadow cast on ground, no text, no watermark.

## 分部件提示词

1. **Torso.png**：massive barrel-chested golem torso seen straight from above, broad shoulder mounds
   left and right, hip mounds at bottom, neck socket mound at top, a large circular molten core
   glowing yellow-white at chest center (slightly below middle), radial lava cracks from the core.
2. **Head.png**：angular obsidian head seen from above, brow ridge, two glowing orange eyes near
   the top edge (facing up), short neck stump at bottom center for the joint.
3. **Arm.png**：long hanging golem arm from above, shoulder ball at top center, segmented basalt
   forearm, oversized rocky fist at bottom with a small molten knuckle core.
4. **Leg.png**：massive golem leg from above, hip ball at top center, pillar-like basalt thigh and
   shin, wide flat volcanic foot at bottom.

## 阶段换皮（可选，终稿阶段再定）

P2「裂甲熔流」/P3「熔核暴走」当前与 P1 共用贴图（阶段差异靠 drawSize 缩放 + 阶段辉光色
reactorGlowColor + 熔核光环频率表达）。如需更强视觉差异，可追加 `Torso_P2/P3.png` 等
（P2 甲壳崩裂露出大面积熔岩、P3 白炽半透），并改对应 rig 节点的 texPath。
