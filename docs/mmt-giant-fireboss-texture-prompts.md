[# 熔核巨像（GCF 三阶段 Boss）贴图 AI 提示词文档

> 状态：**v2 外展撑行构图已出图（2026-12-09）**。Arm/Leg 两张 AI 终稿已经
> `tools/matte_giant_fire_boss_textures.py` 抠图覆盖；rig 已按实图重新标定——
> 臂枢轴肩球 (256,440)、腿枢轴髋球 (254,97)，baseAngle 左臂 -40/右臂 +40/左腿 +20/右腿 -20。
> 拼装预览：`python tools/make_giant_fire_boss_preview.py`
> （产物 `docs/temp/giant_fire_colossus_preview.png`）。
> v1（2026-12-07 直立垂绘版，4 张已抠图终稿）**废弃原因**：RimWorld 主相机为正上方
> 90° 正交俯视，站立人形的双臂垂直垂于体侧、双腿在躯干正下方，投影几乎全部落入
> 躯干剪影内——游戏内手和脚大多时间不可见，断肢与挥拳动画读不出来。
> v2 改为「猩猩撑行」X 形外展构图（同 GCF 官方机械蝎思路：四肢全部伸出躯干轮廓）：
> **双臂向两侧前方外展、巨拳撑地（拳头落在躯干前角 10 点半/1 点半方向），
> 双腿缩短外八、足掌露出躯干后下角（5 点/7 点方向）**。
> 重画范围：**仅 `Arm.png` / `Leg.png` 两张**；`Torso.png` / `Head.png` 沿用 v1 终稿不动。
> 绿幕流程不变：纯 `#00FF00` 背景、部件间留宽间距、前景色满足 G-max(R,B)≤20 不被误抠，
> 详细参数见 `GiantCreatureFramework/1.7/AgentSkills/manuals/sprite_prompts_and_matting.md`，
> 抠图脚本 `tools/matte_giant_fire_boss_textures.py`（源目录缺件自动跳过）。

## 硬性规格（GCF 骨架约束，与 MMT 建筑贴图不同）

- 每张 **512×512 RGBA PNG**，俯视 90° 正交构图（不是 3/4 视角、不是正视图）。
- **不是四朝向**：朝向由骨骼旋转表达，每张图只画一个姿态。
- 关节处要画足不透明重叠区（枢轴附近要饱满），否则挥臂/迈步时露缝。
- **俯视可读性第一原则（v2 新增）**：部件的识别特征（拳、足）必须画在"伸出躯干剪影后
  能被看到"的位置上；任何"贴着身体垂下去"的元素在正俯视图里等于不存在。

## v2 总构图（俯视落点示意，躯干中心为原点，+y=屏幕南）

```
            头 (0, -1.3格)
       拳●  躯干  ●拳      ← 拳垫中心目标：躯干前角斜外 0.6~1.2 格
      （左臂 baseAngle -35~-45） （右臂 +35~+45）
            躯干
       足▼      ▼足        ← 足掌中心目标：躯干后下角外 0.3~0.8 格
      （左腿 baseAngle +15~+25）（右腿 -15~-25）
```

外展全靠 rig 的 `baseAngle` 旋转表达，**贴图本体仍沿竖直轴绘制**（便于 AI 出图与标定）：
臂改为**朝上绘制**（拳在顶、肩球在底），腿保持朝下绘制（髋球在顶、足掌在底）但大幅缩短。

## 部件清单与枢轴约定 v2（rig 节点见 `GCFBoss/Defs/GiantRigDefs/MMT_GiantRigs_FireColossus.xml`）

| 文件 | 部件 | 朝向约定 | 枢轴 pivotPixel（目标） | 挂载点（躯干图上，不变） |
| --- | --- | --- | --- | --- |
| `Torso.png` | 熔核躯干 | 沿用 v1，不重画 | (256,256) | — |
| `Head.png` | 黑曜岩颅 | 沿用 v1，不重画 | (256,410) 颈底 | (256,95) |
| `Arm.png` | 撑地巨臂+拳背穹丘（左右共用） | **朝上绘制**：肩球在底 (256,~440)，拳在顶 (256,~110) | (256,440) 肩球 | 左 (120,150) / 右 (392,150) |
| `Leg.png` | 短柱腿+宽足掌（左右共用） | 朝下绘制：髋球在顶 (254,~97)，足掌在 (256,~404) | (254,97) 髋球 | 左 (175,425) / 右 (337,425) |

## rig 同步改动清单（v2 已执行完毕，2026-12-09）

1. 三阶段 rig 统一：`arm_left` `baseAngle` 0 → **-40**、`arm_right` → **+40**（拳摆到躯干前角）；
   `leg_left` 0 → **+20**、`leg_right` → **-20**（足掌外八露出后下角）。动画关键帧全部是
   相对角度，无需改动画。
2. 已按实图重新标定：`Arm` 的 `pivotPixel` = (256,440) 肩球、`Leg` 的 `pivotPixel` = (254,97) 髋球；
   躯干侧 `parentSocketPixel` 不变。
3. drawSize 沿用（臂 3.2/3.8/4.4、腿 2.8/3.3/3.9）；实图落点：拳垫中心 ≈ 躯干中心外
   (-2.4,-2.4)/(+2.4,-2.4) 格，足掌中心 ≈ (-1.2,+3.0)/(+1.2,+3.0) 格，均在躯干剪影外。
4. 验收：拼装预览四肢全部落在躯干剪影外 ✓；`python tools/validate_new.py giantfireboss` ✓。

## 通用风格提示词（画风2 生物厚涂，黑曜岩+熔岩，沿用 v1）

> Top-down 90° orthodox view, game asset sprite, single volcanic rock golem body part,
> thick painterly style, obsidian-black basalt plates with glowing lava cracks
> (orange #E25822 to bright #FF9A3C gradients), dark warm-brown outline,
> lit from upper-left, saturated magma glow from within, centered on pure #00FF00 green background,
> generous opaque overlap near the joint, no shadow cast on ground, no text, no watermark.

## 分部件元素详述与提示词 v2

### 1. Arm.png（重画，朝上绘制，肩球在底、拳在顶）

**元素详述**：正上方俯视一条斜撑落地的石巨臂。底部（画布下方 (256,~430)）是肩关节圆丘——
要画得饱满不透明（与躯干肩部凸起重叠的关节区）；自肩球向上是粗短的柱状前臂，
由 2~3 环玄武岩甲片串成（俯视圆柱的同心甲环质感，甲片间熔岩缝发光）；
顶端（画布上方 (256,~120)）是**拳背穹丘**——俯视看到的是拳头的手背：
扁圆台形，宽度为前臂的 1.6~1.8 倍（约 170~190px 宽），顶面 4 块指节甲环列，
中央嵌一小颗熔核（直径 ~40px），穹丘前缘（朝上的一侧）指节凸出。
整条臂沿画布竖直中轴绘制，总长（肩球心→拳背心）约 300px。

> massive golem arm seen straight from above, planted knuckle-walker pose:
> a round shoulder ball joint at the BOTTOM center of the canvas, a short thick columnar
> forearm of stacked basalt ring-plates rising upward, topped by a huge flat-topped
> knuckle dome (the back of the fist seen from above) at the TOP center, 1.7x wider than
> the forearm, four knuckle plates on its top face with a small glowing molten core
> in the center, vertical composition along the canvas centerline.

### 2. Leg.png（重画，朝下绘制，缩短+宽足掌）

**元素详述**：正上方俯视一条短粗的石柱后腿。顶部 (256,~110) 是髋关节圆丘
（饱满不透明重叠区）；向下只有两小段玄武岩柱（大腿+小腿，总长明显短于 v1）；
底部 (256,~390) 是**宽大的顶视脚背**：扁宽椭圆（约 180×110px），脚背中央一道熔岩缝，
前缘（朝下的一侧）3~4 块趾甲巨石凸出。整条腿沿竖直中轴，髋球心→足掌心约 280px。

> short massive golem hind leg seen straight from above: a round hip ball joint at the
> TOP center of the canvas, two short basalt pillar segments below it, ending in a wide
> flat foot seen from above at the BOTTOM — a broad oval instep with a glowing lava crack
> down the middle and 3-4 protruding toe rocks on the lower edge, clearly wider than the
> leg column, vertical composition along the canvas centerline.

## 阶段换皮（可选，终稿阶段再定）

P2「裂甲熔流」/P3「熔核暴走」当前与 P1 共用贴图（阶段差异靠 drawSize 缩放 + 阶段辉光色
reactorGlowColor + 熔核光环频率表达）。如需更强视觉差异，可追加 `Torso_P2/P3.png` 等
（P2 甲壳崩裂露出大面积熔岩、P3 白炽半透），并改对应 rig 节点的 texPath。
](C:\Users\aa563\Desktop\Kimi_Agent_图像生成请求)/