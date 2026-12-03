# MMT MO 魔法附魔模块贴图提示词

11 个 MO 魔法属性附魔模块（`1.7/Defs/ThingDefs_Items/MMT_Items_MagicModules.xml`，Mana Odyssey 软兼容）。
`1.7/Textures/Things/Item/MMT/MagicMod/` 下贴图已于 2026-12-03 由 AI 终稿同名覆盖（原为 Pillow 占位图），Def 零改动。

## 统一风格约束

- 128×128 PNG，透明背景（RGBA），RimWorld 物品图标风格：轻微俯视 3/4 视角、边缘清晰、有立体感与暗部描边。
- 主体是"精密电子附魔模块"：深色金属/陶瓷芯片底座（与现有 WeaponMod/ApparelMod 系列同族），中央嵌魔法符文核心，四周可见细小引脚/触点。
- 魔法感靠**符文辉光**表达（MO 是魔法主题），每枚模块一个主题色，符文形态按效果语义区分。
- 单物品居中，占画面约 70%，无文字、无水印。

## 逐枚元素详述与提示词

### 武器向（WeaponEnchant，低级档，色系偏攻击性）

**MMT_WeaponModMoCastSpeed 迅咒模块**（施法速度 +8%）
- 元素：芯片底座 + 青蓝色三环加速符文（同心圆弧带尾迹，像读条快进），符文有速度线拖尾。
- Prompt: RimWorld-style item icon, 128x128, transparent background, a dark metal microchip module with small pins, glowing cyan triple-ring speed rune in the center with motion trails, subtle 3/4 top-down view, clean edges, game asset, no text

**MMT_WeaponModMoMagicDamage 奥能模块**（魔法伤害 +8%）
- 元素：芯片底座 + 品红色爆裂星芒符文（八角星，中心亮点外溢能量裂纹）。
- Prompt: RimWorld-style item icon, 128x128, transparent background, a dark metal microchip module with small pins, glowing magenta eight-pointed starburst rune with energy cracks radiating from the center, subtle 3/4 top-down view, game asset, no text

**MMT_WeaponModMoPotency 强效模块**（法术效能 +6%）
- 元素：芯片底座 + 紫色放大涟漪符文（由内向外扩散的三层波纹，中心一枚竖瞳形魔眼）。
- Prompt: RimWorld-style item icon, 128x128, transparent background, a dark metal microchip module with small pins, glowing violet rune of expanding ripples around a vertical magic eye, subtle 3/4 top-down view, game asset, no text

**MMT_WeaponModMoRange 延程模块**（施法距离 +8%）
- 元素：芯片底座 + 青绿色远射箭矢符文（一支光矢穿过两重小型拱门/准环，向右上飞出）。
- Prompt: RimWorld-style item icon, 128x128, transparent background, a dark metal microchip module with small pins, glowing teal rune of a light arrow flying through two small targeting rings, subtle 3/4 top-down view, game asset, no text

**MMT_WeaponModMoStrike 触法模块**（法术打击 +10%）
- 元素：芯片底座 + 橙色刃形符文（一柄短刃轮廓被电弧缠绕，刃尖向下）。
- Prompt: RimWorld-style item icon, 128x128, transparent background, a dark metal microchip module with small pins, glowing orange rune of a short blade wreathed in electric arcs pointing downward, subtle 3/4 top-down view, game asset, no text

### 防具向（ApparelEnchant，中级档，色系偏资源/守护）

**MMT_ApparelModMoManaReserve 蓄魔模块**（魔力上限 +15）
- 元素：芯片底座 + 蓝色储能瓶符文（烧瓶/电容轮廓内液面七分满，液面发光）。
- Prompt: RimWorld-style item icon, 128x128, transparent background, a dark metal microchip module with small pins, glowing blue rune of a mana flask filled to seventy percent with luminous liquid, subtle 3/4 top-down view, game asset, no text

**MMT_ApparelModMoManaRegen 回魔模块**（魔力恢复 +15%）
- 元素：芯片底座 + 绿色循环符文（双首尾相衔的回旋箭头环绕一滴魔露）。
- Prompt: RimWorld-style item icon, 128x128, transparent background, a dark metal microchip module with small pins, glowing green rune of two circling arrows around a shining mana droplet, subtle 3/4 top-down view, game asset, no text

**MMT_ApparelModMoManaCost 节魔模块**（魔力消耗 -6%）
- 元素：芯片底座 + 金色节流符文（沙漏形，上下腔之间有细窄光缝）。
- Prompt: RimWorld-style item icon, 128x128, transparent background, a dark metal microchip module with small pins, glowing golden hourglass rune with a narrow bright slit between its chambers, subtle 3/4 top-down view, game asset, no text

**MMT_ApparelModMoCooldown 凝神模块**（法术冷却 -6%）
- 元素：芯片底座 + 靛色冥想符文（一轮弯月抱一颗静心珠，外围细微波纹收敛）。
- Prompt: RimWorld-style item icon, 128x128, transparent background, a dark metal microchip module with small pins, glowing indigo rune of a crescent moon cradling a calm pearl with converging ripples, subtle 3/4 top-down view, game asset, no text

**MMT_ApparelModMoSummon 统御模块**（召唤强度 +8%）
- 元素：芯片底座 + 绯色契约符文（五芒召唤阵简化形，中心一枚玺印方块）。
- Prompt: RimWorld-style item icon, 128x128, transparent background, a dark metal microchip module with small pins, glowing crimson rune of a simplified pentagram summoning circle with a seal stamp at its center, subtle 3/4 top-down view, game asset, no text

**MMT_ApparelModMoSpellPrice 替偿模块**（法术代价 -8%）
- 元素：芯片底座 + 银灰色替身人偶符文（一个简笔人形轮廓，胸口有交换双向箭头）。
- Prompt: RimWorld-style item icon, 128x128, transparent background, a dark metal microchip module with small pins, glowing silver-grey rune of a doll silhouette with a two-way exchange arrow on its chest, subtle 3/4 top-down view, game asset, no text

## 出图状态

- [x] 全部 11 枚：AI 终稿已于 2026-12-03 同名覆盖（来源 `Kimi_Agent_图像生成插件 (11)/MMT_MagicMod/`，128×128 RGBA，校验通过）。
