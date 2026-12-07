# MMT Boss 血条 HUD — AI 出图提示词集（喂图模型用）

> **状态**：2026-12-03 已出图并接入（除世界 Boss 专用框体外全部落地，BossHud.cs 已接线 `1.7/Textures/UI/BossHud/`，缺图回退纯色）。词缀图标按落地 defName 改名：Vampire→`MMT_AffixIcon_Leech`、Aegis→`MMT_AffixIcon_HardSkin`、Thunder→`MMT_AffixIcon_StormCaller`；框体实际出图为科幻风单张 `MMT_BossBar_Frame_SciFi`，落盘改名 `MMT_BossBar_Frame`（用户选定稿，风格与本文档"做旧金属"约束有偏差，后续可按 §一 提示词重出覆盖同名文件）。
> **2026-12-07 改版注记**：血条框体已改为移植自 GCF GiantBossHealthBarHUD 的纯代码绘制装甲框体，`MMT_BossBar_Frame` 不再被代码引用，§一（框体）与 §世界 Boss 专用框体两节提示词随之作废；段位徽章/词缀图标/阶段徽记贴图仍在用，提示词继续有效。
> 与 `mmt-skillfx-texture-prompts.md`、`mmt-dungeon-texture-prompts.md` 同格式。
> 用法：**完整提示词 = 全局风格前缀 + 条目提示词 + 负面词**。生图前先让 AI 详述贴图元素再生成（AGENTS.md 约定）。
> 落盘路径统一 `1.7/Textures/UI/BossHud/`，实施时先用 Pillow 占位图让功能跑通，AI 终稿直接覆盖同名文件（Def/代码零改动）。

## 背景

Boss 血条 HUD（§5.4）首版用 `GUI.DrawTexture(rect, BaseContent.WhiteTex)` 纯色绘制，美化迭代时引入三组贴图：

1. **血条框体**：盖在 HP 填充层之上的装饰边框。代码按 Rect 整体拉伸绘制，不做九宫格切片，所以贴图必须按**最大条尺寸 420×30 等比出图（512×64）**，四角与边线细节要经得起整体缩放；HP 填充仍用纯色矩形画在框体下层，框体内部区域必须透明。
2. **段位徽章**：血条左端的段位标识（A/S/SS/SSS/世界Boss 五枚），64×64 方形，透明底。
3. **词缀图标**：§5.2 十枚词缀各一枚 32×32 图标，透明底，同时用于血条词缀标签与 inspect 面板（backlog）。

## 〇、全局风格前缀与负面词

**风格前缀（UI_STYLE，HUD 贴图专用）**：

```
RimWorld UI mod asset, stylized hand-painted dark fantasy HUD element,
semi-realistic worn metal with soft cel shading, muted desaturated colors,
clean sharp silhouette, centered single object, transparent background,
game UI icon quality, slight inner glow on decorative lines
```

**负面词（NEGATIVE）**：

```
text, letters, watermark, logo, photorealistic, photograph, 3D render,
busy background, scene, character face, blurry edges, oversaturated neon
```

**本包补充约束**：

- 全部 RGBA 透明底 PNG；徽章/图标类 RGB 带色（不走代码染色），框体类可带色但避免大面积高饱和；
- 视觉语言向原版 UI 靠拢：做旧深色金属 + 细描边，**不要**现代科幻霓虹风；
- 图标在 32×32 实际尺寸下必须可读——单一主体、大剪影、少细节，禁止多元素拼贴。

## 一、血条框体 `MMT_BossBar_Frame`（512×64）— 已出图（科幻风变体，见头部状态注）

**元素详述**：横向长方形装饰边框，深色做旧钢铁，四角各一枚铆钉，上下边线为双层（外粗内细），内嵌一道细凹槽；左右两端各有一个小型菱形收口头；整体哑光、边缘有轻微磨损高光。内部长方形区域完全透明（HP 条从下层透出）。

```
ornate horizontal health bar frame, long rectangular dark worn-steel border,
four corner rivets, double-lined top and bottom edges with a thin engraved
groove, small diamond-shaped end caps on left and right, matte finish with
subtle worn highlights, hollow transparent interior, wide aspect ratio
```

## 二、血条框体·世界Boss 版 `MMT_BossBar_Frame_WorldBoss`（512×64）— 待出图（当前回退复用通用框体）

**元素详述**：同一框体结构，材质升级为黑曜石基底 + 沿边线流动的暗紫-青蓝渐变能量纹（像虚空裂隙渗光），四角铆钉改为尖刺状，整体更厚重、更具压迫感；内部同样透明。渐变保持暗调，不能亮到喧宾夺主。

```
same horizontal health bar frame but obsidian-black heavy metal, dark purple
to teal energy veins flowing along the border lines like light seeping from
void cracks, spiked corner studs instead of rivets, thicker and more
menacing silhouette, hollow transparent interior, wide aspect ratio
```

## 三、段位徽章（64×64，五枚）— 已出图

统一形制：圆角盾形徽章底（深色金属）+ 中央段位字母 + 底部月桂叶饰。五枚仅配色与字母不同，**要求 AI 先按同一模板批量描述再逐枚生成**，保证成套观感一致（字母允许后期程序合成叠加，若 AI 出字质量差则出无字底版、字母用 `Widgets.Label` 文本绘制兜底）。

| 文件 | 段位 | 配色 | 额外元素 |
|---|---|---|---|
| `MMT_TierBadge_A` | A | 暗金 `#C8A84B` | 单颗五角星 |
| `MMT_TierBadge_S` | S | 燃橙 `#D9702B` | 双星 |
| `MMT_TierBadge_SS` | SS | 绯红 `#B03030` | 三星 + 边框火焰纹 |
| `MMT_TierBadge_SSS` | SSS | 深紫 `#7A4BC8` | 三冠 + 边框电弧纹 |
| `MMT_TierBadge_World` | 世界Boss | 黑底彩虹描边 | 中央骷髅王冠 |

```
rounded shield-shaped rank badge, dark worn-metal base, embossed central
letter "{{LETTER}}" with {{COLOR}} metallic enamel, laurel wreath ornament
along the bottom edge, {{EXTRA}}, flat frontal view, readable at small size
```

## 四、词缀图标（32×32，十枚）— 已出图（落地改名映射：Vampire→Leech / Aegis→HardSkin / Thunder→StormCaller）

统一风格：深色圆底徽章 + 单色发光主体符号，剪影化、单主体。生成后以 32×32 实际尺寸验收可读性。

| 文件 | 词缀 | 主体符号（元素详述） |
|---|---|---|
| `MMT_AffixIcon_Berserk` | 狂暴 | 怒焰包裹的紧握拳头，红橙色火焰向上喷，火焰轮廓呈怒吼兽脸暗示 |
| `MMT_AffixIcon_Indomitable` | 不屈 | 一道裂纹纵横却不倒的方盾，盾面中心一点金色光核，裂纹边缘微光 |
| `MMT_AffixIcon_Tough` | 坚韧 | 层叠灰色岩甲片包裹的手臂，岩石表面哑光、缝隙填深色 |
| `MMT_AffixIcon_Swift` | 迅捷 | 三缕向后拉的青白色风轨托着一枚极简脚印，速度线锐利 |
| `MMT_AffixIcon_Regen` | 再生 | 心形轮廓中央抽出嫩绿新芽，芽尖一滴微光露珠，心形用柔绿描边 |
| `MMT_AffixIcon_Leech`（出图原稿名 Vampire） | 吸血 | 两颗滴血的尖长獠牙，暗红血珠垂落半空，背景一抹血色月牙 |
| `MMT_AffixIcon_Thorns` | 荆棘 | 深绿带刺藤蔓盘成圆环，尖刺朝外，刺尖一点金属冷光 |
| `MMT_AffixIcon_WarCry` | 督战 | 古铜号角，号口喷出同心波纹三道，波纹边缘暖金 |
| `MMT_AffixIcon_HardSkin`（出图原稿名 Aegis） | 庇佑 | 淡蓝半透明半球光罩，罩面浮一道弧形高光，罩内一点盾形核心 |
| `MMT_AffixIcon_StormCaller`（出图原稿名 Thunder） | 唤雷 | 一道分叉闪电劈在蓄雷云团上，电光白紫、云团靛蓝 |

```
circular dark emblem badge icon, single bold glowing symbol of {{SYMBOL}},
minimal silhouette readable at 32x32 pixels, rim-lit, muted rimworld UI
palette, flat frontal view
```

## 五、阶段徽记 `MMT_PhasePip`（24×24）— 已出图（世界 Boss 血条右端使用，数字代码叠加）

**元素详述**：小号菱形徽记，深色金属底 + 中央一点段位色光核，用于血条右端 P1/P2/P3 阶段指示；数字用文本叠加（不出图）。若首版阶段标记用纯文本足够，此贴图可不做。

```
small diamond-shaped metal pip, dark worn-metal with a single glowing core
dot in the center, minimal, readable at 24x24 pixels, flat frontal view
```

## 验收清单

- 全部 RGBA 透明底，尺寸符合上表；框体内部区域 alpha = 0；
- 框体横向整体拉伸到 420×30 后四角铆钉/端头菱形不变形（检查长宽比）；
- 徽章五枚并排观感成套；图标在 32×32 缩小后主体可辨认；
- 占位图先行：实施时 `docs/temp/` 脚本或 Pillow 生成纯色占位，本文档条目后标注「已出图」即终稿覆盖完成。
