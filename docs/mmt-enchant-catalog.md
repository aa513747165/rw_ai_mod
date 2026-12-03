# MMT 附魔效果总览

> 手工维护的附魔模块目录（非脚本生成物）。数据源：
> `1.7/Defs/ThingDefs_Items/MMT_Items_WeaponModules.xml`、`MMT_Items_ApparelModules.xml`、`MMT_Items_MagicModules.xml`；
> 效果键语义定义在 `Source/MyModeTest/Rpg/ModuleSystem.cs`（`ModuleEffectKeys`）。
> 改模块 Def 后请同步本表。最后同步：2026-12-03（附魔品质掷点）。

## 体系规则

- **安装**：模块在装备强化台（`MMT_WeaponEnhanceBench`）制作，右键强化台安装到台内武器/防具；同词条不可重复。
- **槽位**：武器/防具基础 1 槽，强化 +7 解锁第 2 槽、+13 解锁第 3 槽；MO 魔法模块与普通附魔共用槽位。
- **品质掷点**：安装词条时按装备**当前品质**掷一次乘数并定死（随词条持久化），词条全部效果值（含代价项，如速射的 -命中）统一 × 该乘数；检视面板词条名后显示掷点（如「锋利(×1.32)」），附魔完成消息同步提示。品质低于一般的装备**不可附魔**（强化台附魔项置灰；掉落附魔不受门禁限制，按装备实际品质掷点）。重铸升品质**不重掷**，重附魔（覆盖旧词条）才重新掷点；无品质组件的装备按一般品质处理。
- **随机附魔**：掉落掷点（LootRoll）沿用同一模块池按档位分组，数值与手工附魔等值（同样吃品质掷点）。
- **危险特效**（爆炸/落雷/毒气/烟幕/反伤等）可在装备 gizmo 或 Mod 设置中关闭，表中标注「危险」。
- **MO 魔法模块**全部 `MayRequire="JellyCreative.AManaOdyssey"`：MO 未安装时模块与配方不加载，已装词条静默失效；仅对觉醒法师有意义。

### 品质掷点区间表

| 品质 | 乘数区间 |
|---|---|
| 劣质 / 较差 | 不可附魔 |
| 一般 | 0.50 ~ 1.00 |
| 良好 | 0.80 ~ 1.20 |
| 极佳 | 1.00 ~ 1.50 |
| 大师 | 1.00 ~ 2.00 |
| 传奇 | 固定 ×2.00（不掷点） |

实现：区间表与掷点在 `Source/MyModeTest/Core/EnhanceCommon.cs` 的 `EnchantQualityRoll`；乘数存于武器/防具强化 comp 的 `enchantRolls`（存档键 `weaponEnchantRolls` / `apparelEnchantRolls`，旧档词条自动补 ×1.0）；全部消费端走 `GetEffectSum`，每词条每次合计多 1 次乘法，几乎零开销。

### 档位材料与前置研究

| 档位 | 材料 | 武器前置 | 防具前置 |
|---|---|---|---|
| 低级 | 淬火油×2 + 能量结晶×3 | MMT_WeaponEnchantment | MMT_ApparelEnchantment |
| 中级 | 淬火油×3 + 钛×8 | 同上 | 同上 |
| 高级 | 淬火油×4 + 远古合金×10 | 同上 | 同上 |
| 极品 | 淬火油×5 + 远古碎晶×5 + 数据核心×1 | 同上 | 同上 |

MO 魔法模块：武器向按低级档材料（Crafting 6），防具向按中级档材料（Crafting 8），配方仅在 MO 安装时出现。

---

## 武器附魔模块（46 个，slotKey = WeaponEnchant）

### 低级（4）

| 模块 | defName | 效果键 / 数值 | 效果 |
|---|---|---|---|
| 锋利 | MMT_WeaponModSharp | WeaponDamageFactor 0.08 | 伤害 +8% |
| 精准 | MMT_WeaponModAccurate | WeaponHitChance 0.08 | 命中 +8% |
| 轻巧 | MMT_WeaponModSwift | WeaponCooldownFactor -0.08 | 冷却 -8% |
| 穿透 | MMT_WeaponModPierce | WeaponArmorPen 0.15 | 护甲穿透 +15% |

### 中级（5）

| 模块 | defName | 效果键 / 数值 | 效果 |
|---|---|---|---|
| 致命 | MMT_WeaponModDeadly | WeaponCritChance 0.05 | 暴击率 +5%（暴击双倍伤害） |
| 疾风 | MMT_WeaponModGale | WeaponCooldownFactor -0.12；WeaponWarmupFactor -0.20 | 冷却 -12%，瞄准 -20% |
| 重击 | MMT_WeaponModHeavy | WeaponDamageFactor 0.12；WeaponKnockback 1 | 伤害 +12%，近战命中击退 |
| 速射 | MMT_WeaponModRapid | WeaponCooldownFactor -0.15；WeaponHitChance -0.04 | 冷却 -15%，命中 -4%（取舍） |
| 极速 | MMT_WeaponModBlitz | WeaponCooldownFactor -0.65；WeaponDamageFactor -0.75 | 冷却 -65%，伤害 -75%（极端取舍） |

### 高级（23）

| 模块 | defName | 效果键 / 数值 | 效果 |
|---|---|---|---|
| EMP弹 | MMT_WeaponModEmp | WeaponEmp 0.5 | 对机械伤害 +50% 并短路眩晕 |
| 燃烧弹 | MMT_WeaponModIncendiary | WeaponIncendiary 1 | 命中点燃目标 |
| 吸血 | MMT_WeaponModLifeLeech | WeaponLifeLeech 0.05 | 近战伤害 5% 转为治疗（仅近战） |
| 破盾 | MMT_WeaponModShieldBreaker | WeaponShieldBreaker 0.5 | 被护盾拦截时额外消耗护盾 50% 能量 |
| 冰霜 | MMT_WeaponModFrost | WeaponFrost 1 | 命中减速 20%（3 秒） |
| 爆裂 | MMT_WeaponModExplode | WeaponExplode 0.25 | 命中 25% 触发小爆炸（半径 1.9，伤害 = 本次 ×0.35；危险） |
| 毒气 | MMT_WeaponModGas | WeaponGas 0.25 | 命中 25% 落点放毒气（无 Biotech 回退毒性积累；危险） |
| 压制 | MMT_WeaponModSuppress | WeaponSuppression 0.10 | 命中 10% 眩晕 90 tick（1.5 秒） |
| 缴械 | MMT_WeaponModDisarm | WeaponDisarm 0.05 | 命中 5% 打掉目标主手武器 |
| 剧毒 | MMT_WeaponModToxic | WeaponToxic 0.08 | 命中附加毒性积累 +8%（仅血肉） |
| 虫敌 | MMT_WeaponModInsectBane | WeaponInsectBane 0.4 | 对昆虫追加 40% 伤害 |
| 急救 | MMT_WeaponModMending | WeaponMending 2.0 | 命中同派系友军按伤害 ×2 治疗（净治疗为正） |
| 守护 | MMT_WeaponModGuardian | WeaponGuardian 0.2 | 持有期间承伤 -20%（减免上限 -50%） |
| 悟战 | MMT_WeaponModInsight | WeaponSkillExp 1 | 每次有效命中获得武器技能经验 |
| 长程 | MMT_WeaponModLongRange | WeaponRangeBonus 2 | 射程 +2 格（仅远程） |
| 神射 | MMT_WeaponModDeadeye | WeaponHitChance 0.16 | 命中 +16% |
| 扩容 | MMT_WeaponModMagazine | WeaponBurstShots 2 | 连发弹数 +2（仅连发远程，保底 1） |
| 致盲 | MMT_WeaponModBlinding | WeaponBlinding 1 | 命中致盲（视力 -30%，5 秒，重复命中刷新） |
| 蚀甲 | MMT_WeaponModCorrode | WeaponArmorShred 1 | 命中蚀甲（利刃/钝器护甲 -25%，5 秒，重复命中刷新） |
| 放血 | MMT_WeaponModBleed | WeaponBleed 1 | 命中流血积累 +3%（仅血肉） |
| 烟幕 | MMT_WeaponModSmoke | WeaponSmoke 0.25 | 命中 25% 落点放烟幕（危险） |
| 屠夫 | MMT_WeaponModSlaughter | WeaponFleshBane 0.3 | 对血肉目标追加 30% 伤害 |
| 破城 | MMT_WeaponModDemolition | WeaponDemolition 0.5 | 对建筑/墙体追加 50% 伤害 |

### 极品（14）

| 模块 | defName | 效果键 / 数值 | 效果 |
|---|---|---|---|
| 处决 | MMT_WeaponModExecute | WeaponExecute 1 | 目标血量 <20% 时伤害 ×2 |
| 连锁闪电 | MMT_WeaponModChainLightning | WeaponChainLightning 1 | 命中弹射 2 格内另一敌对目标（50% 伤害） |
| 时空折叠 | MMT_WeaponModTimeFold | WeaponTimeFold 1 | 击杀后本次攻击冷却归零 |
| 过载 | MMT_WeaponModOverload | WeaponDamageFactor 0.25；WeaponCooldownFactor 0.15 | 伤害 +25%，冷却 +15%（取舍） |
| 赌徒诅咒 | MMT_WeaponModGambler | WeaponDamageFactor 2.0；WeaponHitChance -0.90 | 伤害 ×3，命中 -90%（极端取舍） |
| 镇暴 | MMT_WeaponModRiot | WeaponDamageFactor -0.50；WeaponSuppression 0.35 | 伤害 -50%，命中 35% 眩晕 |
| 引雷 | MMT_WeaponModStormCall | WeaponStormCall 0.025 | 命中 2.5% 在命中点召唤落雷（危险） |
| 必中 | MMT_WeaponModSureHit | WeaponGuaranteedHit 0.35；WeaponWarmupFactor 0.30 | 每发 35% 概率必中，瞄准 +30% |
| 嗜血 | MMT_WeaponModVampire | WeaponLifeLeech 0.10 | 近战伤害 10% 转为治疗（仅近战） |
| 磁暴 | MMT_WeaponModDisruptor | WeaponEmp 1.0 | 对机械伤害 +100% 并短路眩晕 |
| 暴虐 | MMT_WeaponModBrutal | WeaponCritDamage 1 | 暴击伤害 ×3（多追加 1 次等额伤害） |
| 威慑 | MMT_WeaponModTerror | WeaponTerror 0.15 | 命中 15% 恐慌逃跑（对倒地/机械无效） |
| 汲取 | MMT_WeaponModRangedLeech | WeaponRangedLeech 0.03 | 远程伤害 3% 转为治疗 |
| 尸爆 | MMT_WeaponModCorpseBurst | WeaponCorpseBurst 1 | 击杀时尸体触发小爆炸（半径 1.5，伤害 = 本次 ×0.5；危险） |

---

## 防具附魔模块（24 个，slotKey = ApparelEnchant）

### 低级（5）

| 模块 | defName | 效果键 / 数值 | 效果 |
|---|---|---|---|
| 强固 | MMT_ApparelModFortify | ApparelArmorFactor 0.10 | 三防护甲 +10% |
| 御刃 | MMT_ApparelModBladeWard | ApparelArmorSharpFactor 0.15 | 利刃护甲 +15% |
| 壁垒 | MMT_ApparelModBulwark | ApparelArmorBluntFactor 0.15 | 钝器护甲 +15% |
| 保暖 | MMT_ApparelModWarmth | ApparelInsulationColdFactor 0.25 | 保暖 +25% |
| 隔温 | MMT_ApparelModCooling | ApparelInsulationHeatFactor 0.25 | 隔温 +25% |

### 中级（9）

| 模块 | defName | 效果键 / 数值 | 效果 |
|---|---|---|---|
| 御热 | MMT_ApparelModHeatWard | ApparelArmorHeatFactor 0.20 | 热能护甲 +20% |
| 吸收 | MMT_ApparelModAbsorb | ApparelDamageTakenFactor -0.08 | 承伤 -8%（多件叠加，上限 -50%） |
| 灵巧 | MMT_ApparelModEvasion | ApparelDodgeChance 0.05 | 近战闪避 +5% |
| 疾行 | MMT_ApparelModSwift | ApparelMoveSpeed 0.15 | 移速 +15% |
| 负重 | MMT_ApparelModPorter | ApparelCarryCapacity 15 | 携带重量 +15 |
| 镇痛 | MMT_ApparelModNumbing | ApparelPainShockThreshold 0.10 | 疼痛休克阈值 +10% |
| 稳手 | MMT_ApparelModSteady | ApparelShootingAccuracy 0.05 | 射击精度 +5% |
| 硬撑 | MMT_ApparelModGrit | ApparelMentalThreshold -0.04 | 精神崩溃阈值 -4%（更抗压） |
| 免疫 | MMT_ApparelModImmunity | ApparelImmunitySpeed 0.15 | 免疫速度 +15% |

### 高级（7）

| 模块 | defName | 效果键 / 数值 | 效果 |
|---|---|---|---|
| 复苏 | MMT_ApparelModRecovery | ApparelHealOnHit 0.10 | 受击按承伤 10% 治疗伤口（每次上限 2 点） |
| 法拉第 | MMT_ApparelModEmpShield | ApparelEmpProtection 1 | 此防具全额吸收 EMP 伤害（含眩晕） |
| 勤勉 | MMT_ApparelModDiligent | ApparelWorkSpeedFactor 0.10 | 全局工作速度 +10% |
| 荆棘 | MMT_ApparelModThorns | ApparelReflectDamage 0.15 | 受击反弹承伤 15% 给攻击者（危险） |
| 放电 | MMT_ApparelModDischarge | ApparelShockBurst 0.25 | 受击 25% EMP 眩晕近战攻击者 90 tick（危险） |
| 灵壁 | MMT_ApparelModMindWard | ApparelPsychicSensitivity -0.20 | 心灵敏感度 -20% |
| 再生 | MMT_ApparelModRegen | ApparelHealingFactor 0.25 | 伤口愈合速度 +25% |

### 极品（3）

| 模块 | defName | 效果键 / 数值 | 效果 |
|---|---|---|---|
| 神佑 | MMT_ApparelModAegis | ApparelArmorFactor 0.08；ApparelDamageTakenFactor -0.05 | 护甲 +8%，承伤 -5%（与吸收叠加上限 -50%） |
| 轻羽 | MMT_ApparelModFeather | ApparelMoveSpeed 0.10；ApparelDodgeChance 0.03 | 移速 +10%，闪避 +3% |
| 毒雾 | MMT_ApparelModToxicCloud | ApparelToxicCloud 0.25 | 受击 25% 自身位置放毒气（无 Biotech 改为攻击者毒性积累；危险） |

---

## MO 魔法附魔模块（11 个，需 Mana Odyssey）

pawn 维度合计（穿戴防具 + 主手武器），消费端为 `ApparelEnhance.cs` 的 `MoMagicEnchantStats`：魔力上限为加法，其余按 ×(1+合计) 乘法。武器向装武器槽（低级档材料），防具向装防具槽（中级档材料）。

### 武器附魔（5）

| 模块 | defName | 效果键 / 数值 | MO 属性（StatDef） | 效果 |
|---|---|---|---|---|
| 迅咒 | MMT_WeaponModMoCastSpeed | MoCastSpeed 0.08 | MO_CastSpeed | 施法速度 +8% |
| 奥能 | MMT_WeaponModMoMagicDamage | MoMagicDamage 0.08 | MO_MagicDamage | 魔法伤害 +8% |
| 强效 | MMT_WeaponModMoPotency | MoSpellPotency 0.06 | MO_SpellPotency | 法术效能 +6%（范围/持续/强度） |
| 延程 | MMT_WeaponModMoRange | MoCastRange 0.08 | MO_CastRange | 施法距离 +8% |
| 触法 | MMT_WeaponModMoStrike | MoSpellStrikeDamage 0.10 | MO_SpellStrikeDamage | 法术打击 +10%（近战触法伤害） |

### 防具附魔（6）

| 模块 | defName | 效果键 / 数值 | MO 属性（StatDef） | 效果 |
|---|---|---|---|---|
| 蓄魔 | MMT_ApparelModMoManaReserve | MoManaReserve 15 | MO_ManaReserve | 魔力上限 +15（加法点数） |
| 回魔 | MMT_ApparelModMoManaRegen | MoManaRegen 0.15 | MO_ManaRegen | 魔力恢复 +15% |
| 节魔 | MMT_ApparelModMoManaCost | MoManaCostFactor -0.06 | MO_ManaCostFactor | 魔力消耗 -6% |
| 凝神 | MMT_ApparelModMoCooldown | MoCooldownFactor -0.06 | MO_CooldownFactor | 法术冷却 -6% |
| 统御 | MMT_ApparelModMoSummon | MoSummonPower 0.08 | MO_SummonPower | 召唤强度 +8%（时长/增益范围/束缚数量） |
| 替偿 | MMT_ApparelModMoSpellPrice | MoSpellPrice -0.08 | MO_SpellPrice | 法术代价 -8%（减寿/诅咒类代价降低） |

---

## 结算方式速查

- **武器词条**：伤害/命中/冷却/瞄准/暴击率/护甲穿透为加法修正（在武器自身数值基础上叠加）；射程/连发为加法点数；命中特效类（EMP、冰霜、处决等）在伤害结算补丁中按值启用或作倍率/概率。消费端见 `WeaponEnhance.cs` 与命中机制补丁。
- **防具词条**：护甲类为乘法（三防再 ×(1+合计)）；承伤减免加法叠加、上限 -50%；闪避加法；移速/工作速度/愈合/免疫等为 pawn Stat 乘法；携带重量、疼痛/精神阈值为加法；反击特效（荆棘/放电/毒雾）在受击结算中触发，受 gizmo/设置门控。消费端见 `ApparelEnhance.cs`。
- **MO 词条**：合计 = 全身防具附魔 + 主手武器附魔；`MoManaReserve` 加法，其余 ×(1+合计) 乘法；StatDef 按 defName 惰性解析，MO 缺席静默失效。
