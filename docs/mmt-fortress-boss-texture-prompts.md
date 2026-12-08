# 钢铁环垒（三层机械要塞 Boss）AI 贴图提示词文档

> 配套设计文档 `docs/mmt-giant-fortress-design.md`；贴图规范见 `docs/mmt-gcf-boss-guide.md` §4 与 `GiantCreatureFramework/1.7/AgentSkills/manuals/sprite_prompts_and_matting.md`。
> 当前状态：**已全部出终稿（2026-12-07）**，经 `tools/matte_giant_fortress_textures.py` 绿幕抠图+去溢色后覆盖占位图（护盾环源图已透明直接复制）；各 rig 的 pivotPixel/parentSocketPixel/muzzlePixel 已按实图复核校正（测量脚本 `tools/measure_fortress_sockets.py`），主要变更：炮塔 pivot (256,333)/枪口 (256,35)、激光基座 pivot (256,287)、P2 井 pivot (256,235)/炮口 (255,220)、雷达基座上移 (256,80)，P2 残骸图无雷达故 P2 rig 移除雷达节点。

## 通用要求

- 512×512 RGBA PNG，**俯视 90° 正交**，部件统一朝 12 点（上方=前方）。
- 画风 1「工业矢量喷枪」：硬朗几何剪影、干净板块缝线、喷枪软渐变、无描边卡通感、无写实锈迹照片感。
- GCF 绿幕流程：纯 `#00FF00` 背景、前景色满足 `G-max(R,B)<=20`（能量青辉光区域注意：青色 G=214 会被抠掉，出图时辉光改为**白色芯+青晕**，抠图后用代码染色或后期补青）。
- 关节连接处画足不透明重叠区（炮塔基座、发射器基座、雷达桅杆底），避免骨骼运动时露缝。
- 六槽色板（对齐概念图）：

| 槽位 | 色值 | 用途 |
| --- | --- | --- |
| 主色亮 | `#6B7B8C` | 装甲高光面（光源左上） |
| 主色中 | `#46525E` | 装甲固有色 |
| 主色暗 | `#2A3138` | 装甲背光/凹槽 |
| 结构色 | `#1E2429` | 深色框架/内构 |
| 点缀色 | `#35D6E8` 能量青 + `#E8862A` 警戒橙 | 能量发光/警示灯 |
| 最深色 | `#14181C` | 轮廓暗部 |

## 部件提示词（9 张）

### 1. FortressOuter.png（P1 整盘，root）
元素：完整环形要塞俯视全览——外圈厚重环形防御墙（24 块装甲板放射缝线+12 盏警戒橙灯）、中环深色甲板（同心环检修线）、中央穹顶（核心被覆盖，穹顶一圈青色舷窗）；左右两侧各一座炮塔基座丘（(120,200)/(392,200)），四座圆形导弹井盖（(170,150)/(342,150)/(170,362)/(342,362)），顶部雷达基座 (256,120)。整体严肃冰冷的重工业军事风。
提示词：`top-down orthodox view, circular sci-fi military fortress platform, thick outer ring wall with radial armor panels and small orange warning lights, dark inner deck with concentric service lines, central armored dome with cyan portholes, two turret pedestal mounds on left and right, four round missile silo hatches, small radar pedestal at top, industrial vector airbrush style, steel blue-gray palette #46525E with cyan and orange accents, clean hard silhouettes, soft airbrush gradients, pure green screen background #00FF00, 512x512`

### 2. FortressMid.png（P2 整盘，root）
元素：同上要塞但**外环墙已被摧毁**——断续的残骸装甲板（9 段带缺口，断口参差露出深色内构）、甲板烧灼黑斑、四座导弹井**全开**（黑洞井口+井沿青色应急光）、中央井控区。整体战损感但结构仍完整可辨。
提示词：`top-down orthodox view, battle-damaged circular sci-fi fortress, outer ring wall destroyed into broken armor segments with jagged gaps exposing dark inner structure, scorched deck with burn marks, four open missile silo pits with cyan emergency rim lights, central silo control platform, industrial vector airbrush style, steel blue-gray palette with orange warning lights, pure green screen background #00FF00, 512x512`

### 3. FortressCore.png（P3 整盘，root）
元素：圆形核心平台——六辐支撑结构、边缘六座激光发射器基座（六边形分布，半径约 150px，基座带青色供能点）、中央暴露的高能反应堆（同心环结构，白炽核心+青色强辉光，过载感）。
提示词：`top-down orthodox view, exposed circular reactor core platform of a sci-fi fortress, six radial support struts, six laser emitter pedestals arranged in a hexagon with cyan power nodes, central glowing reactor with concentric rings, white-hot core with intense cyan energy glow, overloaded energy look, industrial vector airbrush style, steel blue-gray and cyan palette, pure green screen background #00FF00, 512x512`

### 4. Turret.png（机关枪炮塔，朝 12 点，枢轴=基座 (256,384)，炮口 (256,90)）
元素：双联装机关枪炮塔——底部圆形旋转基座（螺栓环）、梯形炮塔身、**两根平行枪管竖直向上（朝 12 点）**、枪口蓄能口青色、炮身中央供弹脊、警戒橙指示灯。
提示词：`top-down orthodox view, twin-barrel machine gun turret facing upward (12 o'clock), round rotating base with bolt ring, trapezoid turret body, two parallel gun barrels pointing straight up, cyan muzzle energy ports, central ammo feed spine, orange indicator light, industrial vector airbrush style, steel blue-gray palette, pure green screen background #00FF00, 512x512`

### 5. SiloClosed.png（导弹井·闭）
元素：圆形导弹井盖——八瓣分瓣缝、中央轮毂、外圈橙色警示虚线环。
提示词：`top-down orthodox view, closed circular missile silo hatch, eight petal segmentation seams, central hub, orange dashed warning ring, armored steel surface, industrial vector airbrush style, steel blue-gray palette with orange accents, pure green screen background #00FF00, 512x512`

### 6. SiloOpen.png（导弹井·开）
元素：敞开的导弹井——左右两扇摆开的井盖、深黑洞井口（井沿青色应急光圈）、井中待发导弹俯视（弹体同心圆：钢色弹身+橙色环带+白色弹头）。
提示词：`top-down orthodox view, open missile silo with two hatch doors swung open to the sides, deep dark pit with cyan emergency rim light, ballistic missile inside viewed from directly above (concentric circles: steel body, orange band, white nose cone), industrial vector airbrush style, pure green screen background #00FF00, 512x512`

### 7. LaserEmitter.png（激光发射器，朝 12 点，枢轴=基座 (256,300)，炮口 (256,80)）
元素：激光发射器——圆形基座、竖起的矩形发射筒、顶端**青色透镜**（白芯）、筒身供能脊青光。
提示词：`top-down orthodox view, laser emitter turret facing upward (12 o'clock), round pedestal base, raised rectangular emitter barrel, bright cyan lens at the top with white core, cyan power conduit along the body, industrial vector airbrush style, steel blue-gray and cyan palette, pure green screen background #00FF00, 512x512`

### 8. Radar.png（雷达，枢轴=桅杆底 (256,340)）
元素：雷达桅杆——底部基座、竖直桅杆、顶端碟形天线（横向椭圆碟+青色扫描弧+顶部馈源点）。
提示词：`top-down orthodox view, radar mast, round base, vertical mast, dish antenna at the top (horizontal ellipse dish with cyan scanning arc and feed point), military sensor equipment, industrial vector airbrush style, steel blue-gray palette with cyan accent, pure green screen background #00FF00, 512x512`

### 9. MMT_FortressShieldRing.png（护盾受击环 mote，放 `1.7/Textures/Things/Mote/`）
元素：能量护盾受击涟漪环——完美圆环、白芯青晕、边缘羽化、中心全透明。
提示词：`perfect circular energy shield ripple ring, white-hot core ring with soft cyan glow halo, feathered edges fading to transparent, fully transparent center and background, game VFX sprite, 512x512`（此图为 mote 不走绿幕，直接透明背景）

### 10. MMT_FortressMissile.png（导弹弹体，放 `GCFBoss/Textures/Things/Projectile/`）【已出图：AI 终稿已覆盖占位图】
元素：战术导弹弹体**侧视**（弹体竖直、弹头朝 12 点=屏幕北，飞行时贴图随弹道旋转）——橙色锥形战斗部、钢灰弹身（左高光右暗面伪立体）、中部青色能源环（呼应要塞配色）、尾部三片暗红稳定翼+喷口。
提示词：`side view of a tactical cruise missile, vertical composition with orange-red nose cone pointing up, steel gray body with subtle left highlight and right shadow for pseudo-3D, cyan energy ring band around the midsection, three dark red stabilizer fins and dark exhaust nozzle at the bottom, industrial vector airbrush style, fully transparent background, 128x128 game projectile sprite`（此图为弹体不走绿幕，直接透明背景）

## 出图后 checklist

1. 抠图（G-max(R,B)<=20 前景保留）→ 覆盖 `GCFBoss/Textures/Things/Pawn/GiantFortress/` 同名 PNG。
2. 按实图复核 `MMT_GiantRigs_Fortress.xml` 每个节点的 pivotPixel / parentSocketPixel / muzzlePixel（设计文档 §5 表格为占位标定值）。
3. 跑 `python tools/validate_new.py giantfortress`。
