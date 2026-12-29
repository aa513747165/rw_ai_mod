# 采石机 / 研磨机 / 筛子 三阶建筑 — 全新科技风三视图 AI 生图提示词

> **范围**：采石机、研磨机、筛子三条线的手动 / 电动 / 自动三阶，共 **9 台建筑 × 3 朝向 = 27 张主贴图**。
> **设计原则**：**100% 全新设计，不参考、不垫旧贴图**；三阶共用同一套工业设计语言，看起来像同一个制造商的「深岩精工（StrataForge）」模块化矿料处理产品线，并且全部是金属工业科技风——**手动阶是黄铜传动的人力机械样机，不是木磨盘/木筛框**。
> **状态（2026-12-29）**：**27 张终稿已全部出图并导入覆盖**（导入时按同机三视图统一缩放并留出透明边、底部基线对齐），Def 三视图接线与黑遮罩已完成，详见 §六。
> **用法**：完整提示词 = `STYLE` + 对应视图条目提示词 + `NEGATIVE`。所有图先出 **1024×1024**，再 LANCZOS 缩到目标尺寸（1×1 → 128×128；2×2 → 256×256）。

---

## 〇、全局风格前缀、负面词与视角铁律

### 0.1 风格前缀（STYLE）

```
RimWorld 1.7 production building sprite, orthographic elevated camera looking along one cardinal grid axis, camera elevation about 40 degrees above the ground plane, three-quarter top-down view showing a broad top surface and a readable front side wall, strictly non-isometric projection: horizontal world edges remain perfectly horizontal, depth edges recede straight up-screen, vertical height edges go straight up-screen, light source from upper-left, thick clean dark charcoal outline (#181d24, never pure black) around the outer silhouette and along major armor panel seams, soft hand-painted cel shading with 3 distinct value steps, crisp bevel highlights and subtle edge wear on painted metal, muted low-to-medium saturation industrial sci-fi palette, single self-contained machine occupying 80-88% of canvas width with generous transparent margin, feet near the lower part of canvas and tallest top parts near the upper part, volumetric solid construction, clean readable silhouette at small game scale, RGBA transparent background, no ground tile
```

### 0.2 负面词（NEGATIVE）

```
text, letters, numbers, warning label text, watermark, logo, photorealistic, photograph, realistic 3D render, octane render, isometric view, 45-degree isometric diamond base, diagonal horizontal edges, side-scrolling platformer side view, flat pure front orthographic elevation without visible top, extreme bird's-eye plan view without side walls, oversaturated neon cyberpunk, magenta glow, purple neon, heavy bloom, airbrush, smooth blurry gradients, wood planks, wooden sieve frame, medieval stone millstone, multiple separate machines, scenery, ground tile, concrete floor, cast drop shadow outside the machine
```

### 0.3 三视图命名与旋转铁律（已用 1.7 原版贴图核实）

RimWorld 的 `Graphic_Multi` 后缀名**不是**「从哪个方向看过去」的直觉命名。本 Mod 这批建筑 `interactionCellOffset` 都是 `(0,0,-1)`，原版像素比对结果如下：

| 文件后缀 | 机器正面（操作面）在画面中的位置 | 镜头正对着的那一面 | 左右关系（相对机器自身左右） |
|---|---|---|---|
| `_north`（**主视图/正面视图**，也是这些建筑的默认摆放图） | 正面朝镜头，在**画面下方** | 正面操作面（控制面板/进料口/前出料槽正面） | 机器左侧在画面左，机器右侧在画面右 |
| `_east` | 正面朝**画面左侧** | 机器的**右侧面**（右侧机身/侧挂电机/侧传动） | 正面端面在左边缘，背面端面在右边缘 |
| `_south` | 正面背离镜头，朝**画面远端上方** | 机器的**背面/尾部**（背板、散热、后电机、后检修门） | 与 `_north` 左右镜像对调 |

**生成顺序与垫图一致性（强烈建议按此流程，不要让 AI 三次盲画同一台机器）**：

1. **先生成 T2（电动阶）`MMT_ElectricGrinder_north` 或 `MMT_ElectricChunkDrill_north` 作为整套色彩与材质基准**；同批把 §1 的统一规范与已认可的基准图一起喂给模型。
2. 每台机器**先出 `_north` 主视图**并人工验收元素是否齐全；再出该机 `_east`、`_south` 时，**把本机已验收的 `_north` 作为参考图（image reference / character-sheet reference）一起喂入**，并在提示词开头加：
   `Reference image shows the exact same machine from its front view. Re-draw this identical machine (same parts, proportions, colors, rivet positions and accent placement) rotated in 3D so that ...`
3. `_east` 与 `_south` 要真的重新绘制视角，**禁止**把 `_north` 做 2D 图片旋转或镜像后直接交付；出图后若发现「正面跑到右边」「背面还在正面朝镜头」，用对应视图提示词重出。
4. 提示词里禁止模型写文字，编号、铭牌用**纯几何色块与指示灯**代替；不要加入大片霓虹外发光。

---

## 一、系列统一视觉圣经（9 台机器共用）

### 1.1 固定色板（写进每一条提示词的颜色语义里）

- **深色底座与内腔** Charcoal `#232a33`：底盘、料斗内壁、滚筒缝隙、屏幕边框。
- **主装甲枪灰蓝** Gunmetal `#39434f`：机身主体面板、立柱、外壳，约占机身 45%。
- **次装甲冷钢灰** Steel `#687787`：切角框架、护板、料斗外壁、筛箱边框，约占 25%。
- **棱边高光银** Edge silver `#a7b4c2`：只用于受光的顶部棱线、螺栓、导轨、金属网丝高光。
- **描边深炭色** `#181d24`：4~6 像素等效外轮廓（以 256 尺寸为准），内部分件缝线略细。
- **警示琥珀黄** `#d8a438`：仅小面积用在底座四角 2~3 道斜向警示纹或旋钮尖端（≤3% 面积）。
- **三阶专属强调色**（这是三阶一眼可辨的核心）：
  - **手动阶 Manual**：黄铜 `#b9843d` + 亮黄铜 `#d4a65a` 齿轮/手轮/曲柄/包角，配一枚小型暖琥珀指示灯 `#f0b44c`；**不要青蓝发光件**，科技感应来自精密黄铜机械、液压杆与深色钢架。
  - **电动阶 Electric**：青蓝动力漆 `#2c96a8` 电机壳/饰条 + 小面积冰青指示灯与状态灯条 `#6ad8e2`（纯亮面色块即可，忌大面积光晕），配带散热片的电机与黑色电缆导管。
  - **自动阶 Auto**：更深的装甲枪灰机身 + 冷青色能量缝 `#5bd4dc` 与深青模块插槽 `#23707e`；比电动阶更封闭、更厚重，带自动料斗/机械夹爪/侧挂模块舱/传感器短桅杆，同样控制发光面积（≤5%）。

### 1.2 9 台机器共享的造型母题（每条提示词默认包含）

1. **切角八边形低矮底盘**：`#232a33` 厚底座 + `#687787` 切角包边，四角小支脚与 4 颗圆头螺栓，前沿两小段琥珀黄斜纹角标。
2. **切角箱体与折面护板**：所有方箱都带 45° 小切角（chamfered corners），顶面受光偏亮、左侧面中调、右侧面偏暗，棱线有一条细银灰高光。
3. **家族化百叶散热槽**：3~4 道平行的 `#232a33` 深色窄横槽，嵌在侧面或背面护板凹槽里。
4. **管路与卡箍**：深灰橡胶软管/钢制导管的折线走管，每隔一段有一个银灰金属卡箍环。
5. **螺栓与面板分割线**：大护板四角有小圆铆钉，接缝是清晰细黑线，不画锈迹斑斑的废土风（保持干净工业科技风）。
6. **正面识别锚点**：所有机器正面（`_north` 画面下方那一面）都有**偏左或居左的深色小控制窗 + 右侧窄状态灯槽**的固定搭配（手动阶状态槽为暖琥珀点、电动/自动阶为青蓝短灯条），强化「同一家族产品」印象。

### 1.3 尺寸与格数总表

| 链 | 手动（Tier 1） | 电动（Tier 2） | 自动（Tier 3） |
|---|---|---|---|
| 采石机 | `MMT_ChunkDrill`，2×2，256×256 | `MMT_ElectricChunkDrill`，2×2，256×256 | `MMT_AutoChunkDrill`，2×2，256×256 |
| 研磨机 | `MMT_HandGrinder`，**1×1**，128×128 | `MMT_ElectricGrinder`，**1×1**，128×128 | `MMT_AutoGrinder`，**2×2**，256×256 |
| 筛子 | `MMT_HandSieve`，2×2，256×256 | `MMT_ElectricSieve`，2×2，256×256 | `MMT_AutoSieve`，2×2，256×256 |

---

## 二、采石机三阶（2×2，各 3 张，共 9 张）

> 链内三阶剪影递进：T1 = 开放式四柱龙门钻架 + 大手轮绞盘（通透、能看到中央钻杆与螺旋钻头）；T2 = 半封闭龙门导轨架 + 顶置青蓝电动主轴箱（钻孔功能不变）；T3 = 重型全封闭龙门机站 + 四夹爪自动卡盘 + 侧模块舱与后部排屑输送台。中央竖直螺旋钻杆是这条链永不改变的识别符号，三根钻杆都落在底座中心略偏前的井口环内，**不要画成纯水平打井机，也不要画成原版深钻机造型**。

### 2.1 手动采石机 `MMT_ChunkDrill`（黄铜人力龙门钻架）

**元素详述（立体构成）**：

- **底层**：2×2 切角八边形重型钢底座（宽约占画布 78%，深与宽接近），中央开一个深色方形钻孔井口，井口外圈是厚钢环；底座前缘两侧各一块小琥珀斜纹角标。四角是粗壮冷钢立柱，立柱外侧有铆钉与黄铜套环，立柱顶端由前后两根横梁连成开放式龙门架（中间留空可直视内部）。
- **中央钻具**：从龙门中心垂下一根粗钻杆，上半段是银灰钢活塞杆，下半段是深钢色锥形螺旋钻头（3~4 圈明显的斜向螺旋刃棱），钻头尖端伸入中央井口环上方；井口周围散落 3~4 颗很小的灰色矿石碎块。
- **人力传动（手动阶核心）**：机器**右侧**（local +X）安装一套黄铜手摇绞盘——一个大直径黄铜轮圈配 6 根辐条的立式大手轮（轮圈平面平行于机器右侧面），外伸一根带深色圆头握把的曲柄；手轮轴通过一条深色链条/连杆连到龙门中央的黄铜齿轮减速箱。左后侧有一根小型液压辅助杆和黄铜压力表圆盘（表盘用米白圆面+一根黑指针色块，无字）。
- **正面（local -Z）**：底座前方伸出一块可拉出的接料浅托盘，托盘内有几块暗银灰色粗矿石；正面左下角嵌固定家族控制窗（这里是纯机械刻度窗：深色框+3 道浅色刻痕，无数字），右侧一枚暖琥珀小指示灯。
- **背面与左右侧面**：背面是龙门后横梁、两只黄铜轴承座、垂下的链条与盘绕在后立柱上的深灰绳索；机器左侧面有一组三孔百叶散热窗与一根黄铜横杆，右侧面被大手轮占据。

#### `MMT_ChunkDrill_north.png`（正面朝镜头）

```
STYLE + a manual hand-crank gantry rock drill rig, open-frame industrial brass-and-steel mechanical prototype, viewed from its FRONT operator side facing the viewer at the bottom of the canvas. Thick dark charcoal octagonal skid base with cold-steel corner trim and tiny amber corner hazard chevrons. Four stout steel guide columns with brass collar rings rise from the corners, joined by an open overhead portal crossbeam frame with a clear open top center. In the exact center hangs a heavy vertical drill string: upper silver hydraulic piston shaft, lower dark-steel conical auger bit with three bold diagonal helical flutes, tip entering a thick round steel bore collar set into a square dark well opening in the base; 3-4 tiny grey ore chips beside the collar. On the machine's RIGHT side (right edge of image) a large prominent vertical brass handwheel with six spokes and a crank arm with a dark round grip ball, its wheel plane parallel to the right side wall, linked by a dark drive chain to a brass gearbox block under the top beam. Rear-left visible over the frame a small brass pressure gauge dial (plain cream disc, single black needle mark, no numbers) and a short brass hydraulic cylinder. On the front side facing the viewer: a pull-out shallow steel ore catch tray holding a few chunky dull-silver coarse ore lumps, at the front-left corner a small recessed dark rectangular mechanical gauge window with three tiny pale tick marks and NO text, and one small warm amber indicator dot (#f0b44c) on the right. Palette strictly charcoal #232a33, gunmetal #39434f, steel #687787, silver edge highlights #a7b4c2, and brass accents #b9843d / #d4a65a, no cyan glow, clean hand-painted metal facets, square footprint aligned with screen horizontal axis, transparent background
```

#### `MMT_ChunkDrill_east.png`（正面朝左，右侧面朝镜头）

```
STYLE + Reference: draw the exact same manual brass-and-steel gantry rock drill rig as a matching side view, rotated so the machine's FRONT (catch tray side) points to the LEFT edge of the canvas and its RIGHT side wall faces the camera. Strictly non-isometric cardinal-axis orthographic view with horizontal steel edges perfectly horizontal and depth receding straight up-screen. Now the RIGHT side wall faces the viewer head-on: the large brass handwheel dominates the center of the visible side wall (6 spokes, thick brass rim, dark central axle hub, offset crank handle projecting outward toward viewer), brass bearing block mounted on a steel side plate with four rivets, and a dark drive chain going upward to the overhead crossbeam gearbox. The front catch tray with coarse grey ore lumps is clearly visible protruding on the LEFT side of the silhouette, and the small front mechanical tick window and single amber indicator dot are seen at a narrow angle on the far-left end edge. On the right-rear side of the silhouette show the back portal column, coiled dark rope on a small side drum and the edge of the brass pressure gauge. Center vertical drill rod and helical auger bit visible behind the handwheel through the open gantry frame, entering the steel bore collar on the charcoal octagonal base. Same charcoal #232a33, gunmetal #39434f, steel #687787, brass #b9843d / #d4a65a palette, thick #181d24 outlines, no cyan glow, transparent background
```

#### `MMT_ChunkDrill_south.png`（背面朝镜头，正面在远端上方）

```
STYLE + Reference: draw the exact same manual brass-and-steel gantry rock drill rig seen from its BACK side: machine back faces the viewer at the bottom of the canvas, front catch-tray side points away toward the top of the image. Strictly non-isometric cardinal-axis orthographic view (horizontal edges horizontal, depth receding up-screen, verticals vertical). Prominent rear structure: rear steel crossbeam connecting the back columns, two chunky brass pillow-block bearing housings bolted to a dark rear machinery plate, hanging dark drive chain and a vertical lubrication pipe with brass clamps, a rear maintenance panel with 4 dark horizontal louver slots and four corner rivets. The big brass handwheel is now on the LEFT edge of the image (because viewing from behind reverses left-right), seen partly edge-on behind the left rear column; on the RIGHT rear corner show the brass pressure gauge back casing and brass hydraulic assist cylinder. Through the open rear gantry see the top brass gearbox, silver piston rod and the upper part of the dark helical auger inside the bore collar; only a tiny sliver of the front catch tray peeks out at the far top edge of the footprint. Charcoal octagonal skid base with steel trim and amber corner chevrons, palette charcoal #232a33, gunmetal #39434f, steel #687787, brass #b9843d / #d4a65a, no cyan glow, transparent background
```

---

### 2.2 电动采石机 `MMT_ElectricChunkDrill`（青蓝电机龙门钻架）

**元素详述（立体构成）**：

- **家族延续**：保留 2×2 切角八边形底座、中央方井+厚钢环、四角钢立柱与龙门顶框，但立柱内侧增加**银灰直线导轨条**，钻架由「开放式人字架」升级为**半封闭切角电机龙门**：顶部中央是一个方正切角的青蓝动力主轴箱（`#2c96a8` 主壳 + 深灰散热鳍片顶盖 + 一圈银灰法兰），主轴箱两侧有横向握把状吊装耳。
- **钻具**：主轴箱正下方接粗壮银色主轴套筒，下面伸入井口的是更粗壮、工业感更强的**双螺旋钢钻头**（更密更锐的螺旋刃，金属切面高光），井口内隐隐有一圈极细青蓝反光（只是小色块，不是大光晕）。
- **右侧动力与左侧配电**：右侧面外挂一台卧式青蓝变频电机（圆筒+4 圈深色散热片+银灰端盖风扇罩，风扇罩画成深色圆盘+十字格栅色块），底部伸出粗黑电缆导管沿底座走线并带两个金属卡箍。左侧是直立的小型配电箱（枪灰切角盒、一道青蓝竖条状态灯、下方百叶散热槽）。
- **正面**：左侧固定家族控制面板（倾斜小操作盒，深色斜面屏幕 `#232a33` 内嵌两条简短冰青 `#6ad8e2` 状态光条，**无文字**，屏幕下 3 颗小圆按钮色块），右侧长条冰青状态灯槽；前方有一个窄金属接屑槽（比手动的浅托盘更规整，两侧有导轨挡板）。

#### `MMT_ElectricChunkDrill_north.png`（正面朝镜头）

```
STYLE + an electric-powered gantry rock drill rig, semi-enclosed industrial sci-fi machine viewed from its FRONT operator side facing the viewer at the bottom of the canvas. Shared product-family silhouette: thick charcoal octagonal skid base with cold-steel chamfered trim and tiny amber corner chevrons, four heavy gunmetal corner columns with inner silver linear guide rails, connected by a sturdy overhead portal frame. Center of the overhead portal carries a boxy chamfered teal-cyan electric spindle housing (#2c96a8) with a dark gunmetal cooling-fin top cover, a silver flange ring underneath and small steel lifting lugs. Below the spindle housing a thick silver drive sleeve drives a heavy dark-steel double-helical drill bit descending into a chunky round steel bore collar on the square dark center well. Mounted on the machine's RIGHT side (right side of image): a horizontal cylindrical teal finned electric motor (#2c96a8 body, 4 dark cooling rings, round silver fan cover with dark cross grille) with a thick black cable conduit running down to the base secured by two silver clamps. On the machine's LEFT side: an upright compact gunmetal electrical cabinet with a narrow vertical teal status strip and 4 dark louver vents. Front face facing viewer: on the left a tilted operator control pod with a dark angled screen containing two short crisp cyan indicator bars (#6ad8e2, pure flat bright color, no text, no glow bloom) and three tiny round buttons below; on the right a narrow horizontal cyan status light slot; at the bottom front a neat steel chip-collection trough with raised guide lips. Palette charcoal #232a33, gunmetal #39434f, steel #687787, silver #a7b4c2, teal #2c96a8 accent, tiny cyan #6ad8e2 accents, subtle amber corner marks only, transparent background
```

#### `MMT_ElectricChunkDrill_east.png`（正面朝左，右侧面朝镜头）

```
STYLE + Reference: draw the exact same electric gantry rock drill rig from its right side: machine FRONT (control pod and chip trough side) points to the LEFT edge of the canvas, and the machine's RIGHT side wall faces the camera head-on. Strict non-isometric cardinal orthographic projection: horizontal edges perfectly horizontal, depth receding straight up-screen. Dominating the visible right side wall is the large horizontal cylindrical teal-cyan finned electric motor (#2c96a8), axis running left-right along the machine's depth so we see its side cylinder with 4 dark cooling rings and the silver circular fan shroud toward the rear-right of the image, dark cross grille on the shroud face; thick black power conduit with silver clamps runs from the motor base forward along the dark steel mounting plate. Above the motor the chamfered teal spindle housing is visible on the overhead portal frame, silver spindle sleeve and heavy helical drill bit below it entering the central bore collar (seen slightly from the right, still near the horizontal center of the base). On the LEFT end of the silhouette (machine front): the angled operator control pod with two short cyan screen bars and three tiny buttons, the narrow cyan front status light slot, and the front steel chip trough. On the far right-rear edge show a sliver of the back crossbeam. Charcoal octagonal base with steel trim and amber corner chevrons, gunmetal #39434f and steel #687787 panels, restrained cyan #6ad8e2 details, thick #181d24 outlines, transparent background
```

#### `MMT_ElectricChunkDrill_south.png`（背面朝镜头，正面在远端上方）

```
STYLE + Reference: draw the exact same electric gantry rock drill rig seen from its BACK side: machine rear faces the viewer at the bottom of the canvas, front control-pod side faces away toward the top of the image. Strict non-isometric cardinal orthographic projection. The visible rear elevation shows: a large rectangular rear service hatch in gunmetal #39434f with chamfered corners, 6 dark horizontal cooling louvers and four corner bolts; below it the lower motor junction box and cable gland with the thick black cable conduit looping down to the base and clamped along the rear-right leg; a silver hydraulic damper cylinder mounted vertically beside the hatch. On the RIGHT side of the image (machine's left side when seen from front, swapped by rear view) stands the upright gunmetal electrical cabinet with its teal vertical strip partly visible on the side edge; on the LEFT side of the image the rear half and silver fan cover of the horizontal teal finned motor peek out behind the left column. Above, the teal spindle housing's dark cooling-fin top cover and rear lifting lug are visible, with the silver spindle and drill tip entering the bore collar below. Front cyan status lights are NOT visible (only tiny edge highlights at the far top front rim); no operator control screen facing the viewer. Charcoal octagonal base, steel #687787 and gunmetal #39434f body, teal #2c96a8 accents, thick #181d24 outlines, transparent background
```

---

### 2.3 自动采石机 `MMT_AutoChunkDrill`（全封闭自动钻站）

**元素详述（立体构成）**：

- **体量**：仍是 2×2 占地的钻机家族，但轮廓明显更厚重封闭：底座加宽一圈为双层切角装甲裙边，四角立柱变成粗大的**装甲门柱**（外层枪灰装甲板包裹、内缘嵌细长冰青 `#5bd4dc` 灯缝），顶部是一块封闭的四分之一厚**装甲顶盖平台**，只在中央留出主轴检修圆盖。
- **自动钻孔核心**：顶盖中央突出一套**四夹爪自动卡盘**（4 个对称的银灰机械卡爪块抱住中央主轴套筒，像大型 CNC 主轴头），主轴下方为粗螺旋钻头伸入井口环；顶盖后缘竖起一根**短传感器桅杆**，顶端一枚扁平圆柱雷达/激光测距头（顶部一圈冰青亮环，无外发光束）。
- **侧面模块舱（自动阶标志）**：机器**左右两侧**各挂一个突出的切角深青模块舱（外壳 `#2b3c48` / 深青 `#23707e` 饰条，朝外各有一条竖向冰青能量芯窗），舱顶有小散热鳍片。右侧模块舱后方同样保留一台更紧凑的全包式电机块与管路。
- **正面**：正面中部是一个嵌入式**自动出矿输送抽屉/短辊道台**（3~4 根横向银灰辊筒组成的短台面，上面放 2~3 块粗矿石，两侧黑色侧板）；家族控制窗在正面左上，变为稍大的深色触控面板（两条冰青几何状态条，无字）+ 顶部一枚青白小信号灯。
- **背面**：全封闭后装甲门（中央内嵌一块方形检修盖板和 6 道散热百叶），左右各一根粗电缆导管沿后柱下行接入底座动力接口。

#### `MMT_AutoChunkDrill_north.png`（正面朝镜头）

```
STYLE + a fully automated heavy industrial rock-drilling station, top tier of a modular sci-fi mining line, viewed from its FRONT side facing the viewer at the bottom of the canvas. Enclosed armored 2x2 machine with a wide double-layer chamfered octagonal charcoal base and gunmetal skirt. Four thick armored gate-like corner pillars wrapped in gunmetal armor plates, each inner edge carrying a very narrow flat cyan light seam (#5bd4dc, small crisp color strips, no bloom). Heavy enclosed armored roof deck on top with chamfered bevels and silver edge highlights. Centered on the roof deck: a prominent four-jaw automatic chuck assembly (four chunky silver-steel mechanical jaws gripping a central silver spindle sleeve around a dark hub cap) driving a thick double-helical drill bit down into a round steel bore collar on the center well. A short compact sensor mast rises from the rear edge of the roof deck, topped with a flat cylindrical lidar puck with a thin cyan top ring. On BOTH the left and right outer walls (clearly visible protruding left and right) hang dark slate-teal module bay pods (#2b3c48 body, #23707e trim) each with a vertical ice-cyan core slot and small top cooling fins. Front face facing viewer: an integrated automatic short roller discharge table with 4 parallel horizontal silver roller bars between dark side frames, holding 2-3 chunky grey coarse ore pieces; above-left of it a recessed dark touch panel with two small cyan geometric bars (no text) and a tiny cyan-white beacon dot above; narrow amber hazard chevrons on the front base corners only. Palette charcoal #232a33, gunmetal #39434f, steel #687787, silver #a7b4c2, restrained ice-cyan #5bd4dc and deep teal #23707e accents (under 5% area), transparent background
```

#### `MMT_AutoChunkDrill_east.png`（正面朝左，右侧面朝镜头）

```
STYLE + Reference: draw the exact same automated rock-drilling station viewed from its right side: machine FRONT (roller discharge table side) faces LEFT toward the left edge of the canvas, machine's RIGHT side wall faces the camera head-on. Strict cardinal-axis orthographic view, horizontal edges horizontal, no isometric diamond base. Center of the visible right side wall is dominated by the large protruding dark slate-teal module bay pod (#2b3c48 armor housing, #23707e bevel trim, one vertical glowing-looking but flat-colored ice-cyan slot #5bd4dc, 3 small cooling fins on its top, four mounting bolts); behind and slightly above it a compact enclosed gunmetal motor block with a thick curved power conduit and silver clamps leading into the chassis. Above, the armored roof deck extends over the right column with its narrow inner cyan seam strip, and the silver four-jaw chuck mechanism is partially visible on the roof top; the drill string descends through the central bore collar near the middle of the base. At the LEFT end of the machine: the automatic 4-roller short discharge table extends forward toward the left with grey coarse ore chunks on it, and the recessed dark touch panel is seen obliquely on the left end face. At the RIGHT end: the rear edge of the roof deck with the compact sensor mast and flat cyan-ringed lidar puck, plus a rear armored pillar. Palette charcoal #232a33, gunmetal #39434f, steel #687787, deep teal #23707e and restrained cyan #5bd4dc accents, thick #181d24 outlines, transparent background
```

#### `MMT_AutoChunkDrill_south.png`（背面朝镜头，正面在远端上方）

```
STYLE + Reference: draw the exact same automated rock-drilling station from its BACK side: rear armored wall faces the viewer at the bottom of the canvas, front roller discharge table faces away toward the top of the image. Strict cardinal-axis orthographic projection. The rear elevation is a sealed heavy armored bulkhead: broad gunmetal access door with chamfered corners, a smaller recessed square service panel in its center, two banks of 3 dark horizontal louver vents, four large corner bolts, and two thick black armored power conduits descending along the left and right rear pillars into round flange ports on the charcoal double-layer base. The sensor mast and its flat cylindrical lidar puck sit near the front edge of the roof silhouette relative to us (far side of the roof deck, clearly visible above it against transparency), while the four-jaw chuck's rear jaws and silver spindle top cap are visible on the roof top closer to us. The deep-teal side module pods flank both left and right outer edges of the silhouette (on the left and right respectively, symmetric housings with side ribs visible); on the left and right rear pillars narrow cyan vertical seams face inward and are only partly visible. No front touch screen or ore roller table facing the viewer (only a tiny strip of the front discharge side frame peeking at the very far top edge of the machine). Charcoal #232a33 base, gunmetal #39434f and steel #687787 armor, deep teal #23707e and small cyan #5bd4dc accents, thick #181d24 outlines, transparent background
```

---

## 三、研磨机三阶（手/电 1×1，自动 2×2，共 9 张）

> 链内统一识别符号：**顶部宽口方锥料斗 + 料斗内可见的两根平行破碎辊 + 正面下方出粉口/出粉抽屉**。
> **1×1 小尺寸铁律**（`MMT_HandGrinder` 与 `MMT_ElectricGrinder`）：最终贴图只有 128×128，机身细节必须概括成大块面——料斗口、双辊、主箱体、电机或曲柄这 **4~5 个大形体**必须一眼可辨；螺栓和小灯数量宁少勿多，不做满屏小管线。

### 3.1 手动研磨机 `MMT_HandGrinder`（1×1，黄铜双辊手摇磨）

**元素详述（立体构成）**：

- **机体**：0.8 格见方的切角钢箱体（深枪灰 `#39434f` 主身 + 冷钢灰 `#687787` 上沿切角框），底部一圈深色矮底座带 4 个小脚；箱体四个竖棱各有一条细黄铜包边护角，让「黄铜机械」特征在 128px 下也能读出来。
- **料斗与双辊**：顶部是一个向外张开的**方形截锥漏斗料斗**（外壁冷钢灰、内壁深炭灰，斗口一圈厚黄铜边环），从俯视角度能直接看到料斗里**两根并排的水平破碎钢辊**（沿机器左右方向或前后方向平行排列——统一规定**辊轴沿机器左右 X 方向平行排列，两根辊前后紧邻**，辊面有 3~4 道深色凹槽环，钢辊间有深色咬合缝）。
- **手摇曲柄**：右侧箱体伸出一根黄铜传动轴，轴端是「L」形黄铜曲柄臂 + 深炭色圆头木节形金属握把球（不要画成木锤），曲柄位置在机器右侧偏前。左侧面只有一个小齿轮观察圆盖（黄铜圆盘+中心六角螺栓色块）。
- **正面**：箱体正面下方开一个规整的**出粉抽屉口**（深色矩形开口，拉出半截浅钢灰接粉小抽屉，里面一小撮暖灰色矿粉堆成低矮小坡）；正面上沿偏左嵌家族小控制窗（3 道黄铜色刻度条，无字），偏右一颗极小暖琥珀圆点。

#### `MMT_HandGrinder_north.png`（正面朝镜头，1×1）

```
STYLE + a compact 1x1 manual twin-roller ore grinding mill, precision brass-and-gunmetal hand-cranked industrial machine, viewed from its FRONT facing the viewer at the bottom of the canvas. Bold simple block masses for a small 1x1 tile sprite (only 4-5 large readable shapes, no tiny clutter): a sturdy square chamfered steel body (#39434f main panels, #687787 bevel trim, thin brass corner straps #b9843d on the vertical edges) on a low dark charcoal footed plinth. On top a wide open square pyramidal hopper with cold-steel outer walls, deep dark interior and a thick brass rim ring; looking into the hopper from above you clearly see TWO parallel horizontal steel crushing rollers running side-by-side front-to-back spacing (axes left-to-right), each roller dark steel with 3 shallow groove bands and silver edge highlights, separated by a narrow dark bite gap. On the machine's RIGHT side a brass drive axle extends outward to an L-shaped brass crank arm ending in a single dark charcoal round ball handle. Keep the left side clean with just one small round brass gear inspection cap. On the front face facing the viewer: a neat rectangular front discharge opening with a half-pulled shallow steel powder drawer containing a small low mound of warm grey ore powder; above it on the upper-left front a tiny recessed dark brass-rimmed window with three short brass tick bars (no numbers, no letters) and one tiny warm amber dot (#f0b44c) on the right. Palette charcoal #232a33, gunmetal #39434f, steel #687787, silver highlights #a7b4c2 and brass #b9843d / #d4a65a, NO cyan lights, thick #181d24 outlines, compact square footprint aligned with horizontal screen axis, transparent background
```

#### `MMT_HandGrinder_east.png`（正面朝左，右侧面朝镜头，1×1）

```
STYLE + Reference: draw the exact same compact 1x1 manual twin-roller grinding mill from its right side: machine FRONT (powder drawer side) points to the LEFT edge of the canvas and the machine's RIGHT side wall faces the camera head-on. Strict cardinal-axis orthographic view (horizontal edges horizontal, depth receding straight up-screen, no isometric diamond). Now the brass hand-crank mechanism on the right side is the hero detail and faces the viewer: brass drive hub bolted to a round steel bearing plate on the center of the visible side wall, L-shaped brass crank arm swinging downward-forward with a dark charcoal round grip ball pointing toward the viewer, and a small partial mesh gear rim peeking beside the bearing plate. On top the wide square steel hopper with thick brass rim is seen from its right side; inside its open mouth the two parallel horizontal steel rollers are visible end-on as two adjacent dark steel circles with silver rims along the hopper interior. On the LEFT end face (machine front) the half-pulled steel powder drawer and small grey powder mound protrude slightly to the left, and the tiny dark brass-rimmed tick window is on the upper part of that narrow left end face. Keep only a few clean masses, charcoal #232a33, gunmetal #39434f, steel #687787, brass #b9843d / #d4a65a, no cyan, thick #181d24 outlines, transparent background
```

#### `MMT_HandGrinder_south.png`（背面朝镜头，正面在远端上方，1×1）

```
STYLE + Reference: draw the exact same compact 1x1 manual twin-roller grinding mill seen from its BACK: machine rear wall faces the viewer at the bottom of the canvas, front powder drawer faces away toward the top of the image. Strict cardinal-axis orthographic view. The rear of the steel body is a clean gunmetal #39434f panel framed by cold-steel #687787 chamfered trim and thin brass corner straps, with a single rectangular recessed plate containing 3 dark horizontal ventilation slots and two small brass bolts; a short vertical brass lubrication pipe runs from the lower rear panel up into the hopper support bracket. On the LEFT edge of the image (machine's right side, reversed by rear view) the brass L-shaped crank arm and its dark round ball grip are visible in profile sticking out from the side of the mill; on the right rear edge just the small brass gear inspection cap's rim is hinted. Above the body the rear sloped outer wall of the square hopper and its thick brass rim ring dominate the top third, with the back ends of the two dark parallel crushing rollers barely visible inside the top opening. No front powder drawer or amber lamp facing the viewer (only a tiny hint of the drawer lip at the far top front edge). Charcoal #232a33, gunmetal #39434f, steel #687787, brass accents #b9843d / #d4a65a, no cyan, thick #181d24 outlines, transparent background
```

---

### 3.2 电动研磨机 `MMT_ElectricGrinder`（1×1，青蓝电机辊磨）

**元素详述（立体构成）**：

- **机体**：与手磨同一轮廓尺度的切角装甲钢箱，但正面与侧面更封闭，深枪灰箱体配一条贯穿正面上沿的青蓝饰条（`#2c96a8`）。顶部同样是外张方形料斗（冷钢灰外壁、银灰包口厚环、无黄铜——黄铜件全部替换为钢与青蓝件），料斗内清晰看到**两根带齿平行破碎钢辊**（辊面用小矩形齿块交错表现，2×2 大齿块即可，保证缩小后仍是两根棍子而不是一团麻点）。
- **电动驱动**：机器**后右方/右侧面**挂一台紧凑的切角青蓝电机箱（贴合在右后侧，体积约为主箱体的 1/4~1/3），电机侧面 4 道深灰竖向散热片，电机顶一根短黑电缆导管连到主箱背部。右前侧保留一小块平整侧护板，避免右面被电机塞满看不清结构。
- **正面**：左侧家族触控小面板（深色斜面小窗内两条冰青短光条，无字）+ 右侧青蓝长条状态灯；正面下方是**封闭式出粉滑道出口**（一个略向下倾斜的矩形金属出料嘴，口内深处一小段矿粉，不出抽屉）。

#### `MMT_ElectricGrinder_north.png`（正面朝镜头，1×1）

```
STYLE + a compact 1x1 electric twin-roller ore grinding machine, sleek industrial sci-fi crusher, viewed from its FRONT side facing the viewer at the bottom of the canvas. Strong simple block shapes for a 128-pixel sprite: a square chamfered gunmetal cabinet body (#39434f) with cold-steel bevel trim (#687787), on a dark charcoal low plinth (#232a33), with one clean horizontal teal-cyan trim stripe (#2c96a8) running along the upper front edge. On top a wide flared square hopper with cold-steel outer walls and a bright silver rim ring; inside the dark hopper opening two parallel toothed steel crushing rollers are clearly visible side by side (axes running left-to-right, rollers spaced front-to-back), each roller carrying a few chunky rectangular steel tooth blocks and crisp silver top highlights with a dark bite line between them. Mounted against the rear-right / right side of the cabinet: a compact chamfered teal-cyan electric motor housing (#2c96a8) about one quarter of body volume with 4 dark cooling fins and a short black cable conduit looping from its top into the back of the cabinet. Front face facing viewer: on the left a small recessed dark angled control window with two short cyan indicator bars (#6ad8e2, flat bright color, no text) and on the right a narrow horizontal cyan status light slot; at the lower front a squared-off downward-angled steel discharge chute mouth with a small amount of grey ore powder visible inside. Palette charcoal #232a33, gunmetal #39434f, steel #687787, silver #a7b4c2, teal #2c96a8 and tiny cyan #6ad8e2 accents, no brass, thick #181d24 outlines, compact square footprint aligned horizontally, transparent background
```

#### `MMT_ElectricGrinder_east.png`（正面朝左，右侧面朝镜头，1×1）

```
STYLE + Reference: draw the exact same compact 1x1 electric twin-roller grinding machine viewed from its right side: machine FRONT (discharge chute and control window side) points to the LEFT edge of the canvas and its RIGHT side wall faces the camera. Strict non-isometric cardinal-axis orthographic view, horizontal steel edges perfectly horizontal, depth receding straight up-screen. On the visible right side wall the compact teal-cyan electric motor unit (#2c96a8) mounted on the rear-right side is clearly seen in its side profile: chamfered teal casing with 4 dark vertical cooling fins, silver circular end hub, and a thick black power conduit curving up and over into the back of the main cabinet with one silver clamp. Above the cabinet the flared square hopper's right outer steel wall and silver rim are visible; inside the open hopper mouth the two parallel toothed rollers are seen end-on as two adjacent dark circles with steel teeth and silver rims. On the LEFT end face (front of machine) the angled steel discharge chute mouth protrudes to the left with grey powder inside, and the small dark control window with two cyan bars sits high on that left end face; the horizontal teal trim stripe wraps around the corner. Palette charcoal #232a33, gunmetal #39434f, steel #687787, teal #2c96a8, small cyan #6ad8e2 accents, thick #181d24 outlines, no brass, transparent background
```

#### `MMT_ElectricGrinder_south.png`（背面朝镜头，正面在远端上方，1×1）

```
STYLE + Reference: draw the exact same compact 1x1 electric twin-roller grinding machine from its BACK side: rear wall faces the viewer at the bottom of the canvas, front discharge chute points away toward the top of the image. Strict cardinal-axis orthographic projection, no isometric angles. Rear composition: a broad flat gunmetal back panel (#39434f) with a recessed rectangular cooling grille of 5 dark horizontal slats framed in steel #687787; mounted on the back-right of the machine (appearing on the LEFT-rear side of the image because back view reverses left and right) the rear casing of the teal-cyan electric motor with its round dark fan grille and silver ring hub is prominent, with the black cable conduit and two silver clamps running down into a small rear junction box bolted to the lower back panel. Above the rear body the cold-steel outer back slope of the hopper and its thick silver rim ring form a clean bright band; a small teal drive belt guard box sits behind the hopper bridging motor to rollers. On the far LEFT narrow end edge (now the machine's front, seen edge-on at the far top side) only a tiny hint of the steel discharge chute lip is visible — no front control screen facing the viewer. Charcoal #232a33 plinth, gunmetal #39434f, steel #687787, teal #2c96a8 and tiny cyan status dot accents, thick #181d24 outlines, transparent background
```

---

### 3.3 自动研磨机 `MMT_AutoGrinder`（2×2，重型自动破碎站）

**元素详述（立体构成）**：

- **整机轮廓**：2×2 重型破碎机组，**不可通行的实心工业机站**（低矮但宽厚的全封闭式机身，底座加宽切角裙边，体块明显比手磨/电磨厚重一倍）。下部是一个宽方形深枪灰主柜体，正面和侧面有整块装甲门与铆钉，四角立柱式防撞柱。
- **顶部破碎腔**：顶部架设一个**大型宽口方形料斗**（几乎占满顶面宽度的 75%，外壁为分段拼接的冷钢护板、四角银灰加强棱条、上沿一圈厚实钢唇边），料斗内部可见**两根粗大重型双齿辊**（每根辊上有交错排列的大块梯形破碎齿，俯视下非常有辨识度），料斗后方连着一个突出的**驱动箱**（枪灰大盒子，两端圆轴承盖，顶部短排气百叶）。
- **自动进出料（正面核心）**：正面下半部是一条**向正面伸出的短重型输送带机头**（黑色橡胶带面 + 5~6 根横向银灰金属横档/托辊、两侧枪灰侧板），带上有一小堆灰白矿粉/细料正被送出；输送带上方嵌一条横贯正面的冰青状态灯带 `#5bd4dc`（窄而亮、无光晕）与左侧家族触控屏（深屏+两条冰青几何条，无字）。
- **模块舱与管路**：左右两侧各挂一个深青饰条模块舱（与自动采石机同族：`#2b3c48` 舱体、`#23707e` 包角、竖向冰青芯槽），舱后接一根粗钢波纹管沿侧面连到后部驱动箱。右后侧有一个小型方形集尘/散热塔（3 道宽百叶+顶盖，不画烟囱浓烟）。

#### `MMT_AutoGrinder_north.png`（正面朝镜头，2×2）

```
STYLE + a heavy fully automated twin-roller ore crushing and grinding station, top-tier industrial machine on a 2x2 footprint, viewed from its FRONT side facing the viewer at the bottom of the canvas. Massive solid enclosed lower cabinet in gunmetal #39434f with wide chamfered charcoal skid base #232a33, cold-steel armor panels #687787, reinforced corner bumper columns and clean panel seam rivets. Dominating the upper half is a very large wide-mouth square flared hopper covering about three quarters of the top footprint: segmented cold-steel outer walls, silver corner reinforcement ribs and a thick steel lip rim; inside the dark hopper opening TWO massive heavy toothed crusher rollers lie parallel side by side (axes left-to-right, rollers spaced front-to-back) with large staggered trapezoidal crusher teeth and bright silver top-edge highlights over a dark bite gap. At the rear of the hopper sits a chunky gunmetal drive gearbox block with round bearing end covers and top louver slits. Extending toward the viewer from the lower front center is a compact heavy belt discharge head: dark charcoal belt surface crossed by 5 silver metal cleat bars, framed by gunmetal side plates, carrying a small mound of pale grey ore powder; directly above this outlet a narrow horizontal ice-cyan light strip (#5bd4dc) spans the front face, and at the upper-left front a recessed dark touch screen shows two short cyan geometric bars (no text). On both left and right outer walls hang dark slate-teal module bay pods (#2b3c48 with #23707e bevels and vertical cyan core slots), with ribbed steel conduits running from the pods toward the rear gearbox. Palette charcoal #232a33, gunmetal #39434f, steel #687787, silver #a7b4c2, restrained cyan #5bd4dc and deep teal #23707e accents, tiny amber base corner chevrons only, thick #181d24 outlines, square footprint aligned with horizontal axis, transparent background
```

#### `MMT_AutoGrinder_east.png`（正面朝左，右侧面朝镜头，2×2）

```
STYLE + Reference: draw the exact same heavy automated twin-roller grinding station viewed from its right side: machine FRONT (belt discharge head side) faces LEFT toward the left edge of the canvas and the machine's RIGHT side wall faces the camera head-on. Strict cardinal-axis orthographic projection, horizontal edges perfectly horizontal, no isometric diamond base. The right side elevation clearly shows the big heavy massing: on the right outer wall a protruding dark slate-teal module bay pod (#2b3c48 body, #23707e bevels, vertical ice-cyan core slot, top cooling fins, corner mounting bolts) mounted in front of a rear-right compact dust-heat exchanger tower with three wide dark horizontal louver bands and a flat steel cap; a thick ribbed steel conduit runs from the module pod backward along the lower side wall into the rear drive gearbox. Above the right wall the large flared square hopper's segmented right outer wall with silver corner ribs and thick steel lip rim is visible, and inside the hopper mouth the two massive toothed rollers appear end-on as two adjacent heavy toothed circles. At the LEFT end of the silhouette (machine front) the short heavy belt discharge head with silver cleat bars and grey ore powder projects forward to the left, beneath the narrow horizontal cyan front light strip seen obliquely on the left end face. Palette charcoal #232a33, gunmetal #39434f, steel #687787, silver #a7b4c2, deep teal #23707e and restrained cyan #5bd4dc accents, thick #181d24 outlines, transparent background
```

#### `MMT_AutoGrinder_south.png`（背面朝镜头，正面在远端上方，2×2）

```
STYLE + Reference: draw the exact same heavy automated twin-roller grinding station from its BACK side: machine rear faces the viewer at the bottom of the canvas and the front belt discharge head faces away toward the top of the image. Strict cardinal-axis orthographic projection. The rear elevation is anchored by the large heavy gunmetal drive gearbox block directly above and partially overhanging the rear of the hopper: broad dark-steel gearbox housing with two big round silver-rimmed bearing end covers (the far one peeking on the left) and a top bank of wide horizontal cooling louvers. Below the gearbox the rear body wall is a broad armored bulkhead with a recessed central service door, two rectangular ventilation grilles of 4 dark slats each, and four heavy corner bolts. On the far LEFT and far RIGHT outer edges the rear portions of the two dark slate-teal module pods flank the body with ribbed steel conduits connecting into the rear lower cabinet. Above the gearbox only the top rear lip of the big hopper and the rear edges of the crusher teeth inside are visible; the front conveyor belt and cyan front status strip are NOT on the viewer-facing side (only a tiny sliver of the conveyor side frame peeks at the far top silhouette edge). Palette charcoal #232a33, gunmetal #39434f, steel #687787, silver #a7b4c2, deep teal #23707e and tiny cyan accents, thick #181d24 outlines, transparent background
```

---

## 四、筛子三阶（全部 2×2，各 3 张，共 9 张）

> 链内统一识别符号：**方形金属筛框 + 清晰可见的网格筛面 + 筛框下方的减振支撑 + 正面筛分出料口**。
> 筛子最重要的是「一眼看出它能筛东西」：顶面一定要画出**有透视压缩的方格金属网面**（网格横线必须保持屏幕水平，纵向网丝沿深度方向直上直下，**不要画成 45° 斜菱格**）。筛料颗粒只用几种低饱和灰/铜/煤黑小色点，**不要堆满彩虹色石头**。

### 4.1 手动筛子 `MMT_HandSieve`（钢架绷网手摇筛台）

**元素详述（立体构成）**：

- **台面与筛框**：一张结实的开放框架式筛台，四角 4 根粗冷钢立柱（带切角护脚与铆钉）立在低矮切角底座框上；立柱上方托着一个略高于台面的**方形钢质筛框**（外框宽边为冷钢灰 `#687787`，四角黄铜护角包角 `#b9843d`），筛框略向正面倾斜一点（前低后高约 8~10°，俯视下正面边框略宽）。
- **筛网**：筛框中央绷着平整的**金属方格筛网**：底面是中浅钢灰色 `#7d8b98` 网面（稍暗于外框亮棱），上面画均匀 9×9 或 10×10 深钢灰网线格（水平线水平、深度线垂直向上），网线交叉处有细小高光；网上稀疏散落十几颗极小的灰/暗铜色矿粉颗粒（大小 2~4px 等效，不能盖住网面）。
- **手摇机构（手动阶识别核心）**：机器**右侧**筛框外装一套黄铜连杆摇臂——一个水平伸出的黄铜摇柄杆（末端黑色圆球握把）连接一只小型黄铜偏心摆轮（圆盘+偏心轴销色块）；左后侧装一根小型黄铜弹簧回位柱（3 圈黄铜环叠成）。
- **正面与下部**：筛框正前方挂一条较宽的**前出料斜溜槽/簸箕口**（冷钢灰三折边浅槽，向外伸出底座前沿少许，槽底有少量灰色细矿砂）；筛台下方空间通透，前下方摆着两个并排的小接料盒（深枪灰开口方盒，一个空、一个底部铺薄薄一层灰色细粉——也可以合并为一个宽双格料盒以保持简洁），正面左下角家族刻度小窗（3 道黄铜刻线）+ 右侧一颗暖琥珀小圆点。

#### `MMT_HandSieve_north.png`（正面朝镜头，2×2）

```
STYLE + a manual precision-frame shaking sieve table, industrial brass-and-steel screening rig (NO wooden frame), viewed from its FRONT operator side facing the viewer at the bottom of the canvas. Four sturdy cold-steel square legs with chamfered feet and brass collar rings stand on a low dark charcoal octagonal base frame; between the legs underneath the table are two neat open steel collection boxes (dark gunmetal open-top bins, one holding a thin layer of grey mineral powder). Above the legs a wide square steel sieve frame tilted slightly forward (front lip slightly closer to viewer), thick cold-steel outer rim (#687787) with brass corner brackets (#b9843d) and four clamping latches on its sides. The center of the sieve is an open taut metal mesh screen: mid-grey steel wire bed (#7d8b98) with a crisp regular 9x9 square grid of darker steel wire lines (horizontal grid lines perfectly horizontal on screen, depth grid lines running straight up-screen, NOT diagonal diamonds), tiny silver wire-crossing highlights, and a sparse scattering of small dull grey and muted copper-brown ore grains leaving most of the mesh clearly visible. On the machine's RIGHT side a brass eccentric rocker mechanism: a small brass flywheel disc with an offset pin linked to a horizontal brass shaker handle lever ending in a dark charcoal ball grip sticking out to the right; on the rear-left leg a small 3-ring brass return spring. Front of the sieve frame extends a folded-edge steel discharge chute toward the bottom of the image with a small amount of grey fine sand inside. Front-left corner of the frame has a tiny dark brass-rimmed window with three brass tick bars (no text) and one small warm amber indicator dot on the right. Palette charcoal #232a33, gunmetal #39434f, steel #687787, silver #a7b4c2 and brass #b9843d / #d4a65a, NO cyan glow, thick #181d24 outlines, square footprint aligned with horizontal screen axis, transparent background
```

#### `MMT_HandSieve_east.png`（正面朝左，右侧面朝镜头，2×2）

```
STYLE + Reference: draw the exact same manual steel-and-brass shaking sieve table viewed from its right side: machine FRONT (discharge chute side) points to the LEFT edge of the canvas, and the machine's RIGHT side wall faces the camera. Strict cardinal-axis orthographic view: horizontal edges perfectly horizontal, depth receding straight up-screen, vertical legs vertical, no isometric diamond base. The square sieve frame and its taut metal mesh top are seen from the side: because of the camera elevation the broad top mesh surface is still clearly visible as a compressed horizontal rectangle (wire grid lines horizontal and straight up-screen), with the steel frame's thick right rim and two steel side clamps facing us and brass corner brackets at the corners. Dominating the visible right side is the brass hand-shaking linkage: brass eccentric flywheel disc with offset pin and connecting rod bolted to a side bracket on the steel frame, driving a prominent horizontal brass rocker lever extending toward the viewer with its dark charcoal ball handle; a small brass collar spring under the frame corner. On the LEFT end of the machine (front) the folded steel discharge chute protrudes clearly to the left with grey sand inside and the tiny front tick window is on the upper part of that left edge. Below the sieve deck the two steel legs and open side bay with the small collection bin are visible, rear-left return spring glimpsed behind. Charcoal #232a33, gunmetal #39434f, steel #687787, silver #a7b4c2, brass #b9843d / #d4a65a accents, no cyan, thick #181d24 outlines, transparent background
```

#### `MMT_HandSieve_south.png`（背面朝镜头，正面在远端上方，2×2）

```
STYLE + Reference: draw the exact same manual steel-and-brass shaking sieve table seen from its BACK side: rear of the sieve frame faces the viewer at the bottom of the canvas, front discharge chute side faces away toward the top of the image. Strict cardinal-axis orthographic projection, horizontal edges horizontal, no isometric diamond. Now we see the higher back rim of the slightly forward-tilted square sieve frame: a thick cold-steel back crossbar (#687787) with three brass tensioning bolts / mesh clamping clasps along its outer face and brass corner brackets; below it a rear steel cross-brace bar joins the two stout rear legs, with a small dark grease fitting pipe and a riveted rear cross plate carrying 3 dark horizontal slots. On top the broad metal mesh surface is still clearly visible (dark steel 9x9 grid on mid-grey wire bed, horizontal lines horizontal, depth lines vertical up-screen, sparse tiny grey/copper grains). On the LEFT edge of the image (machine's right side, reversed in rear view) the brass flywheel disc and the side profile of the brass rocker handle stick out behind the left leg; on the right rear leg the small 3-ring brass return spring is clearly visible. At the far top-front edge of the machine only the far edge of the front discharge chute peeks out away from the viewer; the small front amber dot is not visible on the back face. Charcoal #232a33, gunmetal #39434f, steel #687787, brass accents #b9843d / #d4a65a, thick #181d24 outlines, transparent background
```

---

### 4.2 电动筛子 `MMT_ElectricSieve`（弹簧振动筛床）

**元素详述（立体构成）**：

- **上下分体结构**：下部是一个稳重的切角钢底座机架（四面有冷钢护板与百叶散热窗），上部通过**4 根醒目的减振弹簧**（4 根弹簧分别立在机器四角支撑柱位置，每根弹簧画成 4~5 圈深色钢环叠摞的粗螺旋柱，被上方筛箱微微压紧）悬空托着一个方正的**金属振动筛箱**（切角枪灰壳体 + 冷钢上框边 + 青蓝 `#2c96a8` 侧面饰条带）。弹簧与筛箱的悬空缝隙在侧面能看到深色空隙，这是电动振动筛最核心的结构特征。
- **筛面**：筛箱顶部敞口露出绷紧的金属筛网（规格与手筛相同的方正网线逻辑，但更细密 11×11 格，银灰网面底色略深，网格清楚），筛网上有几个圆形同心金属压圈（2~3 个扁平同心细环压在网面上，给「筛分机」工业配件感——压圈是同心圆在俯视下画成椭圆？**不要椭圆环**：保持与正方形筛框一致的同心方形细金属压框/或直接只用网格与周边 8 个压扣，避免圆透视混乱；本条统一用**8 个银灰网格压扣**）。网上散落少量暗铜、铁灰颗粒。
- **振动电机**：机器**右侧面中部**悬挂一台短粗的立式/卧式振动电机（青蓝 `#2c96a8` 圆柱机身、两端深色偏心块护罩、4 道散热筋），电机旁一根粗黑电缆导管沿弹簧外侧弯到后底座动力盒，管子上 2 个银灰卡箍。
- **正面**：正面偏左固定家族触控窗（两条短冰青状态光条）+ 偏右一条青蓝状态灯槽；筛箱正前方伸出一条规整的金属出料槽（槽内分成左右两小格浅导流肋，左侧细粉灰、右侧略大矿石粒——只用灰阶两种明度表现分级）。

#### `MMT_ElectricSieve_north.png`（正面朝镜头，2×2）

```
STYLE + an electric spring-mounted vibrating screen machine, industrial sci-fi ore sieve, viewed from its FRONT side facing the viewer at the bottom of the canvas. Clear two-tier silhouette: a sturdy lower chamfered steel cabinet base (#39434f gunmetal panels, #687787 steel trim, dark louver vents on the lower sides) and above it a suspended square vibrating screen box with a clear dark air gap between base and screen box supported at the FOUR corners by FOUR chunky dark-steel coil springs (each spring drawn as 4-5 bold stacked dark steel coil rings with silver top edges, visibly compressed under the deck corners). The upper sieve box has chamfered gunmetal walls and a bright cold-steel top rim with a teal-cyan accent band (#2c96a8) wrapping its side. Its open top reveals a taut fine square metal mesh screen (11x11 dark wire grid on slightly darker steel-grey wire bed, horizontal grid lines perfectly horizontal, depth lines straight up-screen, NOT diamonds) held down by 8 small silver mesh clamp tabs around the inner rim, with a sparse dusting of small iron-grey and muted copper ore grains. Hanging on the machine's RIGHT side is a compact cylindrical teal-cyan vibrator motor (#2c96a8) with dark end-caps and 4 cooling fins; a thick black power cable conduit with two silver clamps curves from the motor down outside the right-front spring into a rear power box on the base. Front face facing viewer: at upper-left the family small dark control window with two short flat cyan status bars (#6ad8e2, no text) and a narrow cyan status slot at right; extending forward from the center-front of the sieve box is a steel discharge chute divided by a low central rib into two shallow lanes holding grey fine powder on one side and slightly larger grey ore grains on the other. Charcoal #232a33, gunmetal #39434f, steel #687787, silver #a7b4c2, teal #2c96a8 and small cyan #6ad8e2 accents, thick #181d24 outlines, transparent background
```

#### `MMT_ElectricSieve_east.png`（正面朝左，右侧面朝镜头，2×2）

```
STYLE + Reference: draw the exact same electric spring-mounted vibrating sieve machine viewed from its right side: machine FRONT (two-lane discharge chute side) points to the LEFT edge of the canvas and the machine's RIGHT side wall faces the camera head-on. Strict cardinal-axis orthographic view, horizontal edges perfectly horizontal, depth receding straight up-screen. The floating suspended structure is the star: on the visible right side you clearly see the lower steel cabinet base and above it the elevated vibrating sieve box separated by a dark shadow gap, with TWO large chunky dark-steel coil springs supporting this right side (one front-left in image toward the left, one rear toward the right — i.e. at the near and far ends of the visible right side), each spring drawn as 4-5 thick stacked steel coil rings. Mounted right between and above these springs on the visible right wall is the teal-cyan cylindrical vibrator motor (#2c96a8) with dark end caps and cooling fins; its thick black power conduit with silver clamps runs down past the rear-right spring into the lower base. Above the box the square mesh screen top is visible in compressed top-down perspective (11x11 grid with horizontal lines horizontal and depth lines straight up-screen, silver rim clamps and sparse grey/copper grains). On the LEFT end face (machine front) the divided two-lane steel discharge chute sticks out to the left and the small cyan control window sits at its upper-left. Palette charcoal #232a33, gunmetal #39434f, steel #687787, silver #a7b4c2, teal #2c96a8 and small cyan #6ad8e2 accents, thick #181d24 outlines, transparent background
```

#### `MMT_ElectricSieve_south.png`（背面朝镜头，正面在远端上方，2×2）

```
STYLE + Reference: draw the exact same electric spring-mounted vibrating sieve machine from its BACK side: machine rear faces the viewer at the bottom of the canvas and the front discharge chute points away toward the top of the image. Strict cardinal-axis orthographic projection, no isometric base. The rear view shows a lower rear cabinet backplate with a recessed rectangular ventilation grille of 5 dark horizontal slats and a bolted rear junction box on its right side (image right), from which the thick black motor power cable rises up with two silver clamps toward the vibrator motor; the suspended screen box's rear wall with a continuous teal-cyan accent stripe (#2c96a8) and its dark air gap above the rear coil springs are clearly visible. Two large dark-steel coil springs (4-5 stacked rings with silver highlights) support the rear corners of the upper sieve box and are fully visible from behind. On the LEFT edge of the image (machine's right side, reversed by rear view) the rear end and dark cap of the teal vibrator motor peek out behind the spring with its conduit curving down. On top the fine 11x11 steel mesh grid and silver rim clamps are clearly visible in compressed top-down perspective; the front two-lane discharge chute faces away at the far top edge with only its outer end lip slightly peeking out. Charcoal #232a33, gunmetal #39434f, steel #687787, teal #2c96a8 and tiny cyan indicator dot accents, thick #181d24 outlines, transparent background
```

---

### 4.3 自动筛子 `MMT_AutoSieve`（多层自动筛分塔）

**元素详述（立体构成）**：

- **轮廓与层叠**：一座紧凑而厚实的 2×2 全自动多层筛分机站。下部是全封闭枪灰装甲基座柜（宽切角底座、四角护柱、正面百叶与检修板）；中部是**上下叠放的两层振动筛箱**（两层切角枪灰筛盘叠起来，中间夹一圈冷钢隔框，两层外沿都嵌有一条细冰青 `#5bd4dc` 环缝色带，侧面有小面积**观察窗缺口**露出内部一层筛网边——让多层筛分一眼可读）。
- **顶面：后偏置料斗 + 前段可视筛面**：顶部后半部（靠机器背面）架一个**中型方形锥斗进料斗**（冷钢外壁、银灰厚口沿、深腔内壁，斗口内堆一小堆灰色矿粉），它**只占后半部顶面**，因此**顶面前半部仍留出一整块敞开的金属筛网面**（同系列正交网格，能清楚看见筛网+几颗矿石颗粒），既有多层机组感又不丢失「筛子」识别符号。
- **振动与传感**：左侧或右后侧挂一台青蓝深色调振动驱动缸（短粗圆柱+散热环），顶部后角立一根短传感器杆（带一颗小圆柱探头+冰青顶环，与自动采石机桅杆同族但稍矮）。
- **正面三分流出料（核心标志）**：正面中层向前伸出**并排 3 条窄金属出料溜槽**（3 个等宽的 U 形浅槽平行伸向画面下方，槽与槽之间有隔板），左槽装铁灰色细粒、中槽装暗铜/暖灰中粒、右槽装少量较深矿粒（只用灰、暗铜褐、深灰黑三色小颗粒，克制真实），溜槽正上方是一块家族深色触控面板（两条冰青状态条+一个小方块图标色块，无文字）和窄冰青灯条。
- **侧面模块舱**：左右两侧各有一个与自动采石/自动磨同族的深青模块舱（`#2b3c48` 舱体 + `#23707e` 饰条 + 竖向冰青芯槽），尺寸略小于自动磨的模块舱，位置在中部两层筛箱外侧。

#### `MMT_AutoSieve_north.png`（正面朝镜头，2×2）

```
STYLE + a compact fully automated multi-deck ore screening tower, top-tier sci-fi mineral separator on a 2x2 footprint, viewed from its FRONT side facing the viewer at the bottom of the canvas. Three clear stacked zones: (1) lower enclosed armored gunmetal cabinet base (#39434f panels, #232a33 chamfered skid, #687787 corner guards, clean dark louver grilles and small amber base corner chevrons); (2) midsection of TWO stacked chamfered vibrating screen trays with a cold-steel spacer band between them, each tray outer band carrying a very narrow flat ice-cyan line (#5bd4dc), plus a small side inspection window cutout on the upper tray rim revealing an inner dark mesh edge; (3) asymmetric top arrangement: on the REAR half of the top sits a medium square pyramidal feed hopper (cold-steel outer walls, silver lip rim, dark interior holding a small mound of grey ore powder), leaving the FRONT half of the top deck open so a broad square metal mesh screen is clearly visible from above (dark steel square grid on steel-grey wire bed, horizontal lines horizontal and depth lines straight up-screen, sparse small grey ore grains on it). A short squat vibration drive cylinder with cooling rings sits on the rear-right side, and a short sensor mast with a small cylindrical probe and cyan top ring rises at the rear-left corner. Flanking the left and right midsection walls are dark slate-teal module bay pods (#2b3c48 housing, #23707e bevel trim, one vertical cyan core slot each). Dominating the FRONT face facing viewer: THREE parallel narrow U-shaped steel discharge chutes side by side extending forward toward the bottom of the image with dividing walls between them, holding left lane fine iron-grey grains, middle lane muted copper-grey grains, right lane dark grey-black grains; above the chutes a recessed dark touch panel with two small cyan bars and one square geometric icon block (no text or numbers) plus a narrow cyan status light strip. Palette charcoal #232a33, gunmetal #39434f, steel #687787, silver #a7b4c2, deep teal #23707e and restrained cyan #5bd4dc accents, thick #181d24 outlines, square footprint aligned with horizontal axis, transparent background
```

#### `MMT_AutoSieve_east.png`（正面朝左，右侧面朝镜头，2×2）

```
STYLE + Reference: draw the exact same automated multi-deck screening tower from its right side: machine FRONT (triple discharge chute side) faces LEFT toward the left edge of the canvas, and the machine's RIGHT side wall faces the camera head-on. Strict cardinal-axis orthographic view, horizontal edges perfectly horizontal, depth receding straight up-screen, no isometric diamond. On the visible right side wall, clearly readable in vertical layers: the lower gunmetal base cabinet side panel with two dark horizontal louvers and steel corner trim; above it the two stacked sieve trays with a cold-steel spacer band between them, narrow ice-cyan rim lines (#5bd4dc) along each tray and a small side inspection window showing the inner dark mesh layer. Mounted on this right side between/beside the trays is the dark slate-teal module bay pod (#2b3c48 body, #23707e bevels, vertical cyan core slot, small top fins), and behind it on the rear-right side the squat cylindrical vibration drive unit with cooling rings. On the top deck the composition reads asymmetrically in depth: toward the RIGHT (rear of machine) the square steel feed hopper rises with its silver lip rim and grey powder inside, while toward the LEFT (front of machine) a broad patch of open metal mesh top is visible with its horizontal/vertical-upward wire grid and a few grey grains. At the LEFT end face (front of machine) the three parallel U-shaped discharge chutes are seen extending forward to the left — the nearest chute full length and the other two behind/above it with their side walls, grey/copper/dark grains inside — beneath the small cyan touch panel. Charcoal #232a33, gunmetal #39434f, steel #687787, silver #a7b4c2, deep teal #23707e and restrained cyan #5bd4dc accents, thick #181d24 outlines, transparent background
```

#### `MMT_AutoSieve_south.png`（背面朝镜头，正面在远端上方，2×2）

```
STYLE + Reference: draw the exact same automated multi-deck screening tower seen from its BACK side: machine rear faces the viewer at the bottom of the canvas and the triple discharge chutes face away toward the top of the image. Strict cardinal-axis orthographic projection. Now the rear feed hopper is closer to the viewer and sits on the near half of the top silhouette: a prominent square pyramidal steel feed hopper with cold-steel rear wall, vertical silver reinforcement ribs on its back corners, thick silver lip ring and dark interior with grey powder, partially overhanging the rear service structure. Below the hopper the rear elevation shows the two stacked sieve tray rear walls with their narrow cyan rim bands and central steel spacer band, a bolted rear drive guard housing and a small vertical lubrication pipe with silver clamps. At the base rear a clean gunmetal armored service door with 6 dark horizontal louver slits and four corner bolts. The short sensor mast with its small cylindrical probe and cyan top ring stands on the RIGHT rear corner of the image (this is the machine's rear-left corner seen from the front, so left-right is correctly swapped in rear view), and the squat cylindrical vibration drive unit with cooling rings is partly visible on the LEFT rear edge behind the hopper. The two dark-teal module pods flank the far left and far right silhouette edges. Front triple discharge chutes and touch panel are on the far side pointing away (only tiny tips of the chute ends visible at the very top edge of the footprint), not facing the viewer. Charcoal #232a33, gunmetal #39434f, steel #687787, silver #a7b4c2, deep teal #23707e and small cyan #5bd4dc accents, thick #181d24 outlines, transparent background
```

---

## 五、27 张落盘路径与尺寸清单

> 全部为 `RGBA` 透明底 PNG，路径均位于 `1.7/Textures/Things/Building/Production/<目录>/` 下。

| 建筑 defName | 目录 / texPath 前缀 | `_north`（默认正面主图） | `_east` | `_south` | 最终尺寸 |
|---|---|---|---|---|---|
| `MMT_ChunkDrill` | `MMT_ChunkDrill/MMT_ChunkDrill` | `MMT_ChunkDrill_north.png` | `MMT_ChunkDrill_east.png` | `MMT_ChunkDrill_south.png` | 256×256 |
| `MMT_ElectricChunkDrill` | `MMT_ElectricChunkDrill/MMT_ElectricChunkDrill` | `MMT_ElectricChunkDrill_north.png` | `MMT_ElectricChunkDrill_east.png` | `MMT_ElectricChunkDrill_south.png` | 256×256 |
| `MMT_AutoChunkDrill` | `MMT_AutoChunkDrill/MMT_AutoChunkDrill` | `MMT_AutoChunkDrill_north.png` | `MMT_AutoChunkDrill_east.png` | `MMT_AutoChunkDrill_south.png` | 256×256 |
| `MMT_HandGrinder` | `MMT_HandGrinder/MMT_HandGrinder` | `MMT_HandGrinder_north.png` | `MMT_HandGrinder_east.png` | `MMT_HandGrinder_south.png` | **128×128** |
| `MMT_ElectricGrinder` | `MMT_ElectricGrinder/MMT_ElectricGrinder` | `MMT_ElectricGrinder_north.png` | `MMT_ElectricGrinder_east.png` | `MMT_ElectricGrinder_south.png` | **128×128** |
| `MMT_AutoGrinder` | `MMT_AutoGrinder/MMT_AutoGrinder` | `MMT_AutoGrinder_north.png` | `MMT_AutoGrinder_east.png` | `MMT_AutoGrinder_south.png` | 256×256 |
| `MMT_HandSieve` | `MMT_HandSieve/MMT_HandSieve` | `MMT_HandSieve_north.png` | `MMT_HandSieve_east.png` | `MMT_HandSieve_south.png` | 256×256 |
| `MMT_ElectricSieve` | `MMT_ElectricSieve/MMT_ElectricSieve` | `MMT_ElectricSieve_north.png` | `MMT_ElectricSieve_east.png` | `MMT_ElectricSieve_south.png` | 256×256 |
| `MMT_AutoSieve` | `MMT_AutoSieve/MMT_AutoSieve` | `MMT_AutoSieve_north.png` | `MMT_AutoSieve_east.png` | `MMT_AutoSieve_south.png` | 256×256 |

---

## 六、本次落盘接线记录（已执行）

1. **三视图接线**：9 台建筑已全部改为 `<graphicClass>Graphic_Multi</graphicClass>`，三台研磨机（`MMT_HandGrinder`、`MMT_ElectricGrinder`、`MMT_AutoGrinder`）已删掉 `<drawRotated>false</drawRotated>` 并补上 `<rotatable>true</rotatable>` 与 `<defaultPlacingRot>North</defaultPlacingRot>`；原 `<texPath>`、`<drawSize>` 与 `<size>` 均未变，造价/电力/配方等玩法字段未动。
2. **冻结校验兼容文件已保留**：`tools/validate_mod.py`（冻结不改）硬编码检查的旧文件仍存在——`MMT_HandGrinder.png`/`_m.png`、`MMT_ElectricGrinder.png`/`_m.png`（内容分别为新 `_north` 图与全黑遮罩）以及 `MMT_AutoGrinder.png`（新 `_north` 图）。游戏内 `Graphic_Multi` 只读带方向后缀的贴图。
3. **固定涂装与黑遮罩**：9 台建筑统一使用 `CutoutComplex` 并配齐 `_southm.png` / `_northm.png` / `_eastm.png` 全黑 RGBA `(0,0,0,255)` 遮罩，防止带 `stuffCategories` 的建筑被木头/石料/金属 `stuffColor` 染色。自动筛子额外从 `Cutout` 切到了 `CutoutComplex`。
4. **边距与基线处理**：源图边距较紧，导入时按每台机器三视图共享一个缩放系数（只缩不放）居中水平、对齐底部基线（约画布高度 91.5%），留出 9~32px 透明边；手磨/电磨仍为 128×128，其余 2×2 仍为 256×256。
5. **默认朝向**：所有机器默认摆放均显示 `_north` 正面图（三台筛子原有 `defaultPlacingRot North` 保持不变）。
> **进游戏复核建议**：把 9 台按 T1→T2→T3 排成三行、每台旋转 North/East/South 三列截图核对：底座四角应对齐各自占格，旋转时机身中心不应左右漂移；若某张 `_east` 或 `_south` 视觉高度差偏大，优先调整该图缩放对齐，不要靠改 `drawSize` 硬拉。

---

## 七、验收清单（27 张逐张过）

- [ ] **零旧图参考**：生成时未垫任何旧版采石/研磨/筛子贴图，也没有用 HSK 磨盘/旧木筛造型。
- [ ] **三视图朝向正确**：`_north` 正面朝镜头；`_east` 正面朝左、右侧面朝镜头；`_south` 背面朝镜头、左右与 `_north` 对调。三张都不是把同一张 2D 图旋转/翻转出来的。
- [ ] **正交非等距**：没有 45° 菱形地面，水平钢边保持水平，深度向屏幕正上方退，立柱竖直。
- [ ] **同机一致性**：同一台机器三张图上的特征件（手轮/电机位置、料斗、钻杆、出料槽、模块舱）数量、相对位置与颜色一致，确属同一三维机器。
- [ ] **家族统一**：9 台都有切角八边形底座、枪灰+冷钢主色、`#181d24` 粗描边、上左光源 3 阶明暗；三阶强调色严格分开（手动黄铜无青光、电动青蓝电机、自动深青模块舱+封闭厚重感）。
- [ ] **功能一眼可辨**：采石机有中央竖直螺旋钻头；研磨机顶部方斗内有两根平行双辊、正面出粉；筛子顶面是正交金属网格筛面（自动筛有 3 前槽+后料斗+可视筛面）。
- [ ] **小尺寸可读**：手磨/电磨缩到 128×128 后双辊、料斗、曲柄/电机、正面出粉口仍清晰，不是碎零件糊团。
- [ ] **文件合规**：RGBA 透明底、尺寸与 §五表一致、无文字/水印/地面色块/越界裁切。
