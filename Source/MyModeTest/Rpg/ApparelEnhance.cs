using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 防具强化参数：等级上限、每级护甲加成、满级奖励、成功率表与材料阶梯（XML 可配置）。
    /// 经 XPath 补丁挂到全体防具（跨 Mod 兼容，见 MMT_Patch_ApparelEnhancement.xml）；
    /// 护盾腰带被补丁排除（走 ShieldEnhancement 线）。
    /// </summary>
    public class CompProperties_ApparelEnhancement : CompProperties
    {
        /// <summary>强化等级上限（默认 15）。</summary>
        public int maxLevel = 15;

        /// <summary>已废弃的旧每级护甲绝对加值（保留字段兼容旧补丁 XML，新公式使用 armorRelativePerLevel）。</summary>
        public float armorAddPerLevel = 0f;
        /// <summary>每件防具自身护甲相对每级倍率（0.04 = 每级该件护甲 +4%，三防同乘，不再叠加到 pawn 属性）。</summary>
        public float armorRelativePerLevel = 0.04f;
        /// <summary>每件穿戴防具给穿戴者的移速加成系数（0.008 = 每级 +0.8%，全身取单件最大而非累加）。</summary>
        public float moveSpeedBonusPerLevel = 0.008f;
        /// <summary>防具每级质量减免（线性，0.02 = 每级 -2%，质量因子下限 0.70）。</summary>
        public float massReductionPerLevel = 0.02f;
        /// <summary>装备最大耐久每级线性加成（0.06 = +6%×L）。</summary>
        public float maxHitPointsLinearPerLevel = 0.06f;
        /// <summary>装备最大耐久每级二次加成（默认 0，纯线性成长）。</summary>
        public float maxHitPointsQuadPerLevel = 0f;

        /// <summary>满级额外护甲加成（乘法，0.10 = 三防再 ×1.10）。</summary>
        public float finalLevelArmorBonus = 0.10f;

        /// <summary>满级额外隔温加成（乘法，0.20 = 保暖/隔温再 ×1.20）。</summary>
        public float finalLevelInsulationBonus = 0.20f;

        /// <summary>各级成功率表（第 i 项 = 强化到 i+1 级），缺省时用代码内置默认表。</summary>
        public List<float> successRates;

        /// <summary>材料阶梯表（目标等级 ≤ maxLevel 的第一个段位生效）。</summary>
        public List<EnhanceTierMaterials> materialTiers;

        public CompProperties_ApparelEnhancement()
        {
            compClass = typeof(CompApparelEnhancement);
        }
    }

    /// <summary>
    /// 防具强化 Comp：强化等级（赌博线，本件护甲相对倍率成长）+ 附魔词条列表（确定线，模块物品安装）。
    /// 消费端：护甲/隔温/pawn 属性走 StatWorker 补丁；减伤/EMP 防护走 IWornDamageAbsorber；
    /// 受击回血/反击特效走 IWornPostDamageHandler。附魔槽位：基础 1，+7 解锁第 2 槽，+13 解锁第 3 槽。
    /// </summary>
    public class CompApparelEnhancement : ThingComp, IEnchantable, IWornDamageAbsorber, IWornPostDamageHandler
    {
        /// <summary>内置默认成功率表（强化到 1~15 级）：与武器同款（1-3 必成，15 级 5%）。</summary>
        private static readonly float[] DefaultRates =
        {
            1f, 1f, 1f,
            0.8f, 0.8f, 0.8f,
            0.6f, 0.6f, 0.6f,
            0.4f, 0.4f, 0.4f,
            0.2f, 0.2f,
            0.05f,
        };

        /// <summary>当前强化等级（0-15，存档持久化）。</summary>
        private int level;

        /// <summary>已安装附魔词条（模块物品 def，存档持久化；效果从 def 的 ModuleExtension 读取）。</summary>
        private List<ThingDef> enchants = new List<ThingDef>();

        /// <summary>旧档兼容品质乘数（仅 Scribe 兼容保留，不再参与计算）。</summary>
        private List<float> enchantRolls = new List<float>();

        /// <summary>各词条稀有度索引（0~8 = F~SSS，与 enchants 同序；null 用于旧档识别）。</summary>
        private List<int> enchantRarities;

        /// <summary>各词条阶级（1~5 = I~V，与 enchants 同序；null 用于旧档识别）。</summary>
        private List<int> enchantTiers;

        /// <summary>词条效果聚合缓存（按 key 一次性汇总，AddEnchant / 读档时置空重建）。</summary>
        private Dictionary<string, float> effectSumCache;

        /// <summary>是否有实际强化或附魔（0 级无词条时所有乘加因子均为恒等值）。</summary>
        public bool HasEnhancementOrEnchants
        {
            get { return level > 0 || (enchants != null && enchants.Count > 0); }
        }

        /// <summary>是否有附魔词条（GetEffectSum 只取决于词条，不含强化等级）。</summary>
        public bool HasEnchants
        {
            get { return enchants != null && enchants.Count > 0; }
        }

        /// <summary>危险受击特效开关（荆棘/放电/毒雾；默认开，存档持久化，旧档缺省回退 true）。</summary>
        private bool triggerEffectsEnabled = true;

        /// <summary>敌人掉落装备的价值折扣标记（手工强化/附魔/升阶一次后清除）。</summary>
        private bool valueDiscounted;

        public bool ValueDiscounted
        {
            get { return valueDiscounted; }
            set { valueDiscounted = value; }
        }

        private CompProperties_ApparelEnhancement Props
        {
            get { return (CompProperties_ApparelEnhancement)props; }
        }

        /// <summary>设置门控：本防具是否开放强化效果。</summary>
        private bool Eligible
        {
            get { return EnhanceLadder.ApparelEquipEligible(parent.def); }
        }

        /// <summary>当前强化等级。</summary>
        public int Level
        {
            get { return level; }
        }

        /// <summary>下一强化等级。</summary>
        public int NextLevel
        {
            get { return level + 1; }
        }

        /// <summary>是否已达最高强化等级。</summary>
        public bool IsMaxLevel
        {
            get { return level >= Props.maxLevel; }
        }

        /// <summary>已安装附魔词条（只读）。</summary>
        public IReadOnlyList<ThingDef> Enchants
        {
            get { return enchants; }
        }

        /// <summary>IEnchantable：旧档兼容乘数表（恒 1）。</summary>
        public IReadOnlyList<float> EnchantRolls
        {
            get { return enchantRolls; }
        }

        /// <summary>IEnchantable：各词条稀有度索引（0~8）。</summary>
        public IReadOnlyList<int> EnchantRarities
        {
            get { return enchantRarities; }
        }

        /// <summary>IEnchantable：各词条阶级（1~5）。</summary>
        public IReadOnlyList<int> EnchantTiers
        {
            get { return enchantTiers; }
        }

        /// <summary>附魔槽位数：基础 1，+7 第 2 槽，+13 第 3 槽。</summary>
        public int EnchantSlots
        {
            get { return 1 + (level >= 7 ? 1 : 0) + (level >= 13 ? 1 : 0); }
        }

        /// <summary>IEnchantable：本装备接受的模块槽位类别。</summary>
        public string ModuleSlotKey
        {
            get { return "ApparelEnchant"; }
        }

        /// <summary>危险受击特效是否开启（荆棘/放电/毒雾；gizmo 开关）。</summary>
        public bool TriggerEffectsEnabled
        {
            get { return triggerEffectsEnabled; }
        }

        /// <summary>能否安装某词条：仅同词条不重复（槽满也可装——直接覆盖最早装的词条）。</summary>
        public bool CanAddEnchant(ThingDef moduleDef)
        {
            return moduleDef != null && !enchants.Contains(moduleDef);
        }

        /// <summary>安装词条（默认 F 稀有度 I 阶）；槽满覆盖最早装的并返回被覆盖 def。</summary>
        public ThingDef AddEnchant(ThingDef moduleDef)
        {
            return AddEnchant(moduleDef, 0, 1);
        }

        /// <summary>安装指定稀有度/阶级词条；四并行列表同步增删。</summary>
        public ThingDef AddEnchant(ThingDef moduleDef, int rarityIndex, int tier)
        {
            if (!CanAddEnchant(moduleDef))
                return null;
            EnchantConfig.AlignEnchantLists(enchants, ref enchantRolls, ref enchantRarities, ref enchantTiers);
            ThingDef overwritten = null;
            if (enchants.Count >= EnchantSlots && enchants.Count > 0)
            {
                overwritten = enchants[0];
                enchants.RemoveAt(0);
                enchantRarities.RemoveAt(0);
                enchantTiers.RemoveAt(0);
                enchantRolls.RemoveAt(0);
            }
            enchants.Add(moduleDef);
            enchantRarities.Add(EnchantConfig.ClampRarity(rarityIndex));
            enchantTiers.Add(EnchantConfig.ClampTier(tier));
            enchantRolls.Add(1f);
            effectSumCache = null;
            valueDiscounted = false;
            return overwritten;
        }

        /// <summary>安全写入：仅在有剩余槽位且不重复时追加，绝不覆盖已有词条。</summary>
        public bool TryAddEnchantDirect(ThingDef moduleDef, int rarityIndex, int tier)
        {
            if (!CanAddEnchant(moduleDef) || enchants.Count >= EnchantSlots)
                return false;
            EnchantConfig.AlignEnchantLists(enchants, ref enchantRolls, ref enchantRarities, ref enchantTiers);
            enchants.Add(moduleDef);
            enchantRarities.Add(EnchantConfig.ClampRarity(rarityIndex));
            enchantTiers.Add(EnchantConfig.ClampTier(tier));
            enchantRolls.Add(1f);
            effectSumCache = null;
            return true;
        }

        /// <summary>旧档符文迁移：直接追加不触发槽满覆盖；同模块已存在则取较大稀有度与阶级合并。</summary>
        public void AddMigratedEnchant(ThingDef moduleDef, int rarityIndex, int tier)
        {
            if (moduleDef == null)
                return;
            EnchantConfig.AlignEnchantLists(enchants, ref enchantRolls, ref enchantRarities, ref enchantTiers);
            int existing = enchants.IndexOf(moduleDef);
            int r = EnchantConfig.ClampRarity(rarityIndex);
            int t = EnchantConfig.ClampTier(tier);
            if (existing >= 0)
            {
                if (r > enchantRarities[existing]) enchantRarities[existing] = r;
                if (t > enchantTiers[existing]) enchantTiers[existing] = t;
            }
            else
            {
                enchants.Add(moduleDef);
                enchantRarities.Add(r);
                enchantTiers.Add(t);
                enchantRolls.Add(1f);
            }
            effectSumCache = null;
        }

        public bool CanUpgradeEnchantTier(int index)
        {
            return index >= 0 && index < enchants.Count && enchantTiers != null
                && index < enchantTiers.Count && enchantTiers[index] < 5;
        }

        public void UpgradeEnchantTier(int index)
        {
            if (!CanUpgradeEnchantTier(index))
                return;
            enchantTiers[index]++;
            effectSumCache = null;
            valueDiscounted = false;
        }

        /// <summary>词条效果合计（按 稀有度倍率 × 阶级倍率 缩放；纯开关型 key 不缩放）；按 key 缓存。</summary>
        public float GetEffectSum(string key)
        {
            if (effectSumCache == null)
                effectSumCache = EnchantConfig.BuildEffectSumCache(enchants, enchantRarities, enchantTiers);
            return effectSumCache.TryGetValue(key, out float sum) ? sum : 0f;
        }

        // ---- 聚合属性（StatWorker 补丁消费；均先过设置门控） ----

        /// <summary>每件防具自身的等级护甲相对倍率（1 + 4%×L，乘在本件基础护甲上，不再加给 pawn 三防）。</summary>
        public float LevelArmorFactor
        {
            get { return 1f + Props.armorRelativePerLevel * level; }
        }

        /// <summary>每件穿戴防具贡献给穿戴者的等级移速加值（0.8%×L，全身取单件最大）。</summary>
        public float LevelMoveSpeedBonus
        {
            get { return Props.moveSpeedBonusPerLevel * level; }
        }

        public float LevelMassFactor
        {
            get { return Mathf.Max(0.7f, 1f - Props.massReductionPerLevel * level); }
        }

        public float LevelMaxHitPointsFactor
        {
            get { return Mathf.Min(2.5f, 1f + Props.maxHitPointsLinearPerLevel * level + Props.maxHitPointsQuadPerLevel * level * level); }
        }

        /// <summary>护甲词条倍率：(1 + 词条护甲加成) × 满级奖励（与等级相对倍率 LevelArmorFactor 一起乘在本件基础护甲上）。</summary>
        public float ArmorFactor
        {
            get
            {
                return (1f + GetEffectSum(ModuleEffectKeys.ApparelArmorFactor))
                    * (IsMaxLevel ? 1f + Props.finalLevelArmorBonus : 1f);
            }
        }

        /// <summary>利刃护甲倍率（总倍率 × 词条利刃加成）。</summary>
        public float ArmorSharpFactor
        {
            get { return ArmorFactor * (1f + GetEffectSum(ModuleEffectKeys.ApparelArmorSharpFactor)); }
        }

        /// <summary>钝器护甲倍率。</summary>
        public float ArmorBluntFactor
        {
            get { return ArmorFactor * (1f + GetEffectSum(ModuleEffectKeys.ApparelArmorBluntFactor)); }
        }

        /// <summary>热能护甲倍率。</summary>
        public float ArmorHeatFactor
        {
            get { return ArmorFactor * (1f + GetEffectSum(ModuleEffectKeys.ApparelArmorHeatFactor)); }
        }

        /// <summary>保暖倍率（词条加成 × 满级奖励）。</summary>
        public float InsulationColdFactor
        {
            get
            {
                return (1f + GetEffectSum(ModuleEffectKeys.ApparelInsulationColdFactor))
                    * (IsMaxLevel ? 1f + Props.finalLevelInsulationBonus : 1f);
            }
        }

        /// <summary>隔温倍率（词条加成 × 满级奖励）。</summary>
        public float InsulationHeatFactor
        {
            get
            {
                return (1f + GetEffectSum(ModuleEffectKeys.ApparelInsulationHeatFactor))
                    * (IsMaxLevel ? 1f + Props.finalLevelInsulationBonus : 1f);
            }
        }

        /// <summary>强化到下一级的成功率（满级为 0；结果 × 设置倍率）。</summary>
        public float NextLevelSuccessRate
        {
            get { return IsMaxLevel ? 0f : SuccessRateFor(NextLevel); }
        }

        /// <summary>强化到 targetLevel 级的成功率（XML 表缺项/越界时回退内置默认表）。</summary>
        public float SuccessRateFor(int targetLevel)
        {
            if (targetLevel < 1 || targetLevel > Props.maxLevel)
                return 0f;
            float baseRate;
            if (Props.successRates != null && Props.successRates.Count >= targetLevel)
                baseRate = Props.successRates[targetLevel - 1];
            else if (targetLevel <= DefaultRates.Length)
                baseRate = DefaultRates[targetLevel - 1];
            else
                return 0f;
            return MMTSettings.AdjustEnhanceRate(baseRate);
        }

        /// <summary>强化到下一级的材料条目（阶梯表）。</summary>
        public List<EnhanceMaterialOption> NextLevelOptions
        {
            get { return EnhanceLadder.OptionsFor(Props.materialTiers, NextLevel) ?? new List<EnhanceMaterialOption>(); }
        }

        /// <summary>IEnhanceable：强化 comp 所属装备。</summary>
        public Thing ParentThing
        {
            get { return parent; }
        }

        /// <summary>掷一次强化：按下一级成功率判定，成功则等级 +1。材料由作业侧先行消耗。</summary>
        public bool DoEnhance()
        {
            if (IsMaxLevel)
                return false;
            if (Rand.Chance(NextLevelSuccessRate))
            {
                EnhanceCondition.Preserve(parent, delegate { level++; });
                valueDiscounted = false;
                return true;
            }
            return false;
        }

        /// <summary>掉落掷点/迁移直接写入强化等级（不耗材料、不走成功率，保持耐久百分比）。</summary>
        public void SetLevelForLoot(int newLevel)
        {
            int target = Mathf.Clamp(newLevel, 0, Props.maxLevel);
            EnhanceCondition.Preserve(parent, delegate { level = target; });
        }

        /// <summary>物品标签：首个带前缀的附魔词条加"前缀·"，再追加强化等级后缀。</summary>
        public override string TransformLabel(string label)
        {
            string prefix = null;
            for (int i = 0; i < enchants.Count; i++)
            {
                string p = enchants[i].GetModExtension<ModuleExtension>()?.labelPrefix;
                if (!p.NullOrEmpty())
                {
                    prefix = p;
                    break;
                }
            }
            string text = prefix != null ? prefix + "·" + label : label;
            return level > 0 ? text + " +" + level : text;
        }

        public override string CompInspectStringExtra()
        {
            if (level <= 0 && enchants.Count == 0)
                return null;
            string text = null;
            if (level > 0)
                text = "强化等级: +" + level + "（本件护甲 +" + ((LevelArmorFactor - 1f) * 100f).ToString("F0")
                    + "%，全身移速最多 +" + (LevelMoveSpeedBonus * 100f).ToString("F1") + "%）";
            if (enchants.Count > 0)
            {
                string names = "";
                for (int i = 0; i < enchants.Count; i++)
                {
                    if (i > 0)
                        names += "、";
                    int r = enchantRarities != null && i < enchantRarities.Count ? enchantRarities[i] : 0;
                    int t = enchantTiers != null && i < enchantTiers.Count ? enchantTiers[i] : 1;
                    names += enchants[i].label + " [" + EnchantConfig.RarityLabel(r) + "·" + EnchantConfig.TierLabel(t) + "]";
                    names += CompWeaponEnhancement.ModuleScaleTag(enchants[i].GetModExtension<ModuleExtension>(), r, t);
                }
                text = (text == null ? "" : text + "\n") + "附魔（" + enchants.Count + "/" + EnchantSlots + "）: " + names;
            }
            return text;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            effectSumCache = null;
            Scribe_Values.Look(ref valueDiscounted, "valueDiscounted", false);
            Scribe_Values.Look(ref level, "apparelEnhanceLevel", 0);
            Scribe_Collections.Look(ref enchants, "apparelEnchants", LookMode.Def);
            Scribe_Collections.Look(ref enchantRolls, "apparelEnchantRolls", LookMode.Value);
            Scribe_Collections.Look(ref enchantRarities, "apparelEnchantRarities", LookMode.Value);
            Scribe_Collections.Look(ref enchantTiers, "apparelEnchantTiers", LookMode.Value);
            // 默认值必须写 true：旧存档缺节点时保持"危险特效开启"，与字段初值一致
            Scribe_Values.Look(ref triggerEffectsEnabled, "apparelTriggerFx", true);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (enchants == null)
                    enchants = new List<ThingDef>();
                EnchantConfig.AlignEnchantLists(enchants, ref enchantRolls, ref enchantRarities, ref enchantTiers);
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;
            // 只有装了危险受击词条（荆棘/放电/毒雾）才出开关 gizmo
            if (GetEffectSum(ModuleEffectKeys.ApparelReflectDamage) + GetEffectSum(ModuleEffectKeys.ApparelShockBurst)
                + GetEffectSum(ModuleEffectKeys.ApparelToxicCloud) <= 0f)
                yield break;
            Command_Toggle toggle = new Command_Toggle();
            toggle.defaultLabel = "危险受击特效";
            toggle.defaultDesc = "关闭后此防具的荆棘反伤/放电/毒雾不再触发（防误伤友军与引燃基地）。";
            toggle.isActive = () => triggerEffectsEnabled;
            toggle.toggleAction = delegate { triggerEffectsEnabled = !triggerEffectsEnabled; };
            toggle.icon = parent.def.uiIcon;
            yield return toggle;
        }

        // ---- IWornDamageAbsorber（PreApplyDamage 统一补丁消费）：EMP 防护 + 承伤减免 ----

        public bool TryAbsorbDamage(Pawn pawn, ref DamageInfo dinfo)
        {
            if (!Eligible)
                return false;
            // 法拉第词条：全额吸收 EMP（含眩晕来源伤害归零）；承伤减免已由 MMT_WornDamageAbsorbPatch 全身汇总一次结算
            if (dinfo.Def == DamageDefOf.EMP && GetEffectSum(ModuleEffectKeys.ApparelEmpProtection) > 0f)
                return true;
            return false;
        }

        // ---- IWornPostDamageHandler（PostApplyDamage 统一补丁消费）：受击回血 + 反击特效 ----

        public void PostWearerDamageApplied(Pawn pawn, DamageInfo dinfo, float totalDamageDealt)
        {
            if (!Eligible || pawn == null || pawn.Dead)
                return;
            Map map = pawn.Map;
            Thing attacker = dinfo.Instigator;
            // 危险受击特效门控：防具 gizmo 开关 + 设置总开关（荆棘/放电/毒雾）
            bool hazardOn = triggerEffectsEnabled && MMTSettings.ApparelHazardEffects;

            // ---- 复苏：按承伤 × 系数治疗自身伤口（每次上限 2 点） ----
            float healOnHit = GetEffectSum(ModuleEffectKeys.ApparelHealOnHit);
            if (healOnHit > 0f && totalDamageDealt > 0f)
            {
                float budget = Mathf.Min(2f, totalDamageDealt * healOnHit);
                List<Hediff> injuries = pawn.health.hediffSet.hediffs;
                for (int i = 0; i < injuries.Count && budget > 0f; i++)
                {
                    if (injuries[i] is Hediff_Injury injury && injury.Severity > 0f)
                    {
                        float heal = Mathf.Min(budget, injury.Severity);
                        injury.Severity -= heal;
                        budget -= heal;
                    }
                }
            }

            // ---- 荆棘（危险特效）：反弹承伤 × 系数给攻击者 ----
            float reflect = GetEffectSum(ModuleEffectKeys.ApparelReflectDamage);
            if (reflect > 0f && hazardOn && MMTSettings.EnableApparelThorns && totalDamageDealt > 0f
                && attacker != null && attacker != pawn && map != null)
            {
                DamageInfo reflectInfo = new DamageInfo(dinfo.Def, totalDamageDealt * reflect, 0f, -1f, pawn);
                attacker.TakeDamage(reflectInfo);
                MoteMaker.ThrowText(attacker.DrawPos, map, "荆棘", new Color(0.6f, 0.8f, 0.3f), 1f);
            }

            // ---- 放电（危险特效）：受击概率眩晕攻击者 90tick ----
            float shock = GetEffectSum(ModuleEffectKeys.ApparelShockBurst);
            if (shock > 0f && hazardOn && MMTSettings.EnableApparelDischarge && map != null
                && attacker is Pawn attackerPawn && !attackerPawn.Dead && attackerPawn.stances?.stunner != null
                && Rand.Chance(Mathf.Min(0.4f, shock)))
            {
                attackerPawn.stances.stunner.StunFor(90, pawn, false);
                MoteMaker.ThrowText(attackerPawn.DrawPos, map, "放电", new Color(0.6f, 0.8f, 1f), 1f);
            }

            // ---- 毒雾（危险特效）：受击概率在自身位置放毒气（Biotech ToxGas，无则回退攻击者毒性积累） ----
            float toxicCloud = GetEffectSum(ModuleEffectKeys.ApparelToxicCloud);
            if (toxicCloud > 0f && hazardOn && MMTSettings.EnableApparelToxicCloud && map != null
                && Rand.Chance(toxicCloud))
            {
                if (ModsConfig.BiotechActive)
                {
                    GasUtility.AddGas(pawn.Position, map, GasType.ToxGas, 2.9f);
                }
                else if (attacker is Pawn toxicVictim && !toxicVictim.Dead
                    && toxicVictim.RaceProps != null && toxicVictim.RaceProps.IsFlesh)
                {
                    Hediff buildup = toxicVictim.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.ToxicBuildup);
                    if (buildup == null)
                    {
                        buildup = toxicVictim.health.AddHediff(HediffDefOf.ToxicBuildup);
                        buildup.Severity = 0.10f;
                    }
                    else
                    {
                        buildup.Severity += 0.10f;
                    }
                }
                MoteMaker.ThrowText(pawn.DrawPos, map, "毒雾", new Color(0.5f, 0.8f, 0.3f), 1f);
            }
        }
    }

    /// <summary>
    /// 防具强化数值统一补丁（ildump 核实 1.7 StatWorker.GetValueUnfinalized(StatRequest, bool) 有方法体，
    /// 且目标 stat 全部用默认 StatWorker 无子类重写）：
    /// 防具自身维度（护甲三防/保暖/隔温，乘系数）与穿戴者维度（移速/负重/闪避/工作速度/痛阈/射击精度/崩溃阈值/心灵敏感/愈合/免疫）。
    /// </summary>
    [HarmonyPatch(typeof(StatWorker), "GetValueUnfinalized")]
    public static class Patch_ApparelEnhanceStats
    {
        /// <summary>StatWorker.stat 字段访问（1.7 为保护字段，Harmony FieldRef 免反射开销）。</summary>
        private static readonly AccessTools.FieldRef<StatWorker, StatDef> StatField =
            AccessTools.FieldRefAccess<StatWorker, StatDef>("stat");

        public static void Postfix(StatWorker __instance, StatRequest req, ref float __result)
        {
            StatDef stat = __instance == null ? null : StatField(__instance);
            if (stat == null)
                return;
            // ---- 防具自身维度：先判 5 个目标 stat 再取 comp，非目标防具属性直接返回 ----
            if (req.Thing is Apparel apparel)
            {
                bool sharp = stat == StatDefOf.ArmorRating_Sharp;
                bool blunt = stat == StatDefOf.ArmorRating_Blunt;
                bool heat = stat == StatDefOf.ArmorRating_Heat;
                bool insCold = stat == StatDefOf.Insulation_Cold;
                bool insHeat = stat == StatDefOf.Insulation_Heat;
                if (!sharp && !blunt && !heat && !insCold && !insHeat)
                    return;
                if (!EnhanceLadder.ApparelEquipEligible(apparel.def))
                    return;
                CompApparelEnhancement comp = apparel.TryGetComp<CompApparelEnhancement>();
                if (comp == null || !comp.HasEnhancementOrEnchants)
                    return;
                if (sharp)
                    __result = __result * comp.LevelArmorFactor * comp.ArmorSharpFactor;
                else if (blunt)
                    __result = __result * comp.LevelArmorFactor * comp.ArmorBluntFactor;
                else if (heat)
                    __result = __result * comp.LevelArmorFactor * comp.ArmorHeatFactor;
                else if (insCold)
                    __result *= comp.InsulationColdFactor;
                else
                    __result *= comp.InsulationHeatFactor;
                return;
            }
            // ---- 穿戴者维度：循环外一次解析 key 与加/乘类型，单遍扫防具；MO 属性额外计入主手武器 ----
            // 注意：不再向 pawn 三防写等级护甲（原生 ArmorUtility 最后会把 pawn 三防再当一层身体甲结算，写入会双加甲）。
            Pawn pawn = req.Pawn;
            if (pawn == null)
                return;
            bool pawnArmor = stat == StatDefOf.ArmorRating_Sharp
                || stat == StatDefOf.ArmorRating_Blunt || stat == StatDefOf.ArmorRating_Heat;
            if (pawnArmor)
                return;
            bool isMoveSpeed = stat == StatDefOf.MoveSpeed;
            string key = null;
            bool additive = false;
            bool isMo = false;
            if (stat == StatDefOf.MoveSpeed)
                key = ModuleEffectKeys.ApparelMoveSpeed;
            else if (stat == StatDefOf.CarryingCapacity)
            {
                key = ModuleEffectKeys.ApparelCarryCapacity;
                additive = true;
            }
            else if (stat == StatDefOf.MeleeDodgeChance)
            {
                key = ModuleEffectKeys.ApparelDodgeChance;
                additive = true;
            }
            else if (stat == StatDefOf.WorkSpeedGlobal)
                key = ModuleEffectKeys.ApparelWorkSpeedFactor;
            else if (stat == StatDefOf.PainShockThreshold)
            {
                key = ModuleEffectKeys.ApparelPainShockThreshold;
                additive = true;
            }
            else if (stat == StatDefOf.ShootingAccuracyPawn)
                key = ModuleEffectKeys.ApparelShootingAccuracy;
            else if (stat == StatDefOf.MentalBreakThreshold)
            {
                key = ModuleEffectKeys.ApparelMentalThreshold;
                additive = true;
            }
            else if (stat == StatDefOf.PsychicSensitivity)
                key = ModuleEffectKeys.ApparelPsychicSensitivity;
            else if (stat == StatDefOf.InjuryHealingFactor)
                key = ModuleEffectKeys.ApparelHealingFactor;
            else if (stat == StatDefOf.ImmunityGainSpeedFactor)
                key = ModuleEffectKeys.ApparelImmunitySpeed;
            else if (MoMagicEnchantStats.TryGetKey(stat, out string moKey, out bool moAdditive))
            {
                key = moKey;
                additive = moAdditive;
                isMo = true;
            }
            else
            {
                return;
            }

            float sum = 0f;
            float maxLevelMove = 0f;
            if (pawn.apparel != null)
            {
                foreach (Apparel ap in pawn.apparel.WornApparel)
                {
                    CompApparelEnhancement comp = ap.TryGetComp<CompApparelEnhancement>();
                    if (comp == null || !EnhanceLadder.ApparelEquipEligible(ap.def))
                        continue;
                    if (isMoveSpeed)
                    {
                        // 等级移速取单件最大值（避免穿 5 件叠出数倍移速），词条移速仍可加和但受总倍率上限约束
                        if (comp.Level > 0)
                            maxLevelMove = Mathf.Max(maxLevelMove, comp.LevelMoveSpeedBonus);
                        if (comp.HasEnchants)
                            sum += comp.GetEffectSum(key);
                    }
                    else if (comp.HasEnchants)
                    {
                        sum += comp.GetEffectSum(key);
                    }
                }
            }
            if (isMoveSpeed)
            {
                __result *= Mathf.Clamp(1f + maxLevelMove + sum, 0.5f, 1.3f);
                return;
            }
            if (key == ModuleEffectKeys.ApparelPainShockThreshold)
            {
                // 痛阈词条全身加和上限 +8%（防 SSS 堆叠把痛阈顶满永不倒地）
                __result += Mathf.Clamp(sum, -0.2f, 0.08f);
                return;
            }
            if (isMo)
            {
                ThingWithComps primary = pawn.equipment?.Primary;
                if (primary != null && EnhanceLadder.EquipEligible(primary.def))
                {
                    CompWeaponEnhancement weaponComp = primary.TryGetComp<CompWeaponEnhancement>();
                    if (weaponComp != null && weaponComp.HasEnchants)
                        sum += weaponComp.GetEffectSum(key);
                }
            }
            // 注意不能 sum <= 0 短路：硬撑/灵壁等词条本就是负值
            if (sum == 0f)
                return;
            if (additive)
                __result += sum;
            else
                __result *= 1f + sum;
        }
    }

    /// <summary>
    /// MO 魔法属性词条消费助手（Mana Odyssey 软兼容，MMT 对其零编译期依赖）：
    /// 效果键 → MO StatDef 按 defName 惰性解析（MO 缺席时解析结果为空表，整体静默失效）；
    /// pawn 维度合计 = 穿戴防具词条 + 主手武器词条（同一组 Mo* 键两侧共用）。
    /// 合成规则：魔力上限（点数制）加法，其余乘法（负值词条自然降属性，下限由 MO StatDef 的 minValue 钳制）。
    /// </summary>
    public static class MoMagicEnchantStats
    {
        /// <summary>效果键 → MO StatDef defName。</summary>
        private static readonly Dictionary<string, string> KeyToStatDefName = new Dictionary<string, string>
        {
            { ModuleEffectKeys.MoCastSpeed, "MO_CastSpeed" },
            { ModuleEffectKeys.MoSpellPotency, "MO_SpellPotency" },
            { ModuleEffectKeys.MoMagicDamage, "MO_MagicDamage" },
            { ModuleEffectKeys.MoCastRange, "MO_CastRange" },
            { ModuleEffectKeys.MoManaCostFactor, "MO_ManaCostFactor" },
            { ModuleEffectKeys.MoCooldownFactor, "MO_CooldownFactor" },
            { ModuleEffectKeys.MoManaReserve, "MO_ManaReserve" },
            { ModuleEffectKeys.MoManaRegen, "MO_ManaRegen" },
            { ModuleEffectKeys.MoSummonPower, "MO_SummonPower" },
            { ModuleEffectKeys.MoSpellStrikeDamage, "MO_SpellStrikeDamage" },
            { ModuleEffectKeys.MoSpellPrice, "MO_SpellPrice" },
        };

        /// <summary>MO StatDef → 效果键（惰性构建一次；MO 缺席时为空表）。</summary>
        private static Dictionary<StatDef, string> statToKey;

        /// <summary>反查表（首次访问时按 defName 解析全部 MO StatDef）。</summary>
        private static Dictionary<StatDef, string> StatToKey
        {
            get
            {
                if (statToKey == null)
                {
                    statToKey = new Dictionary<StatDef, string>();
                    foreach (KeyValuePair<string, string> pair in KeyToStatDefName)
                    {
                        StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(pair.Value);
                        if (stat != null)
                            statToKey[stat] = pair.Key;
                    }
                }
                return statToKey;
            }
        }

        /// <summary>
        /// 若 stat 是 MO 魔法属性则应用附魔词条合计并返回 true（无词条时原样返回 true 短路后续分支）；
        /// 非 MO 属性（或 MO 缺席）返回 false。
        /// </summary>
        public static bool TryGetKey(StatDef stat, out string key, out bool additive)
        {
            key = null;
            additive = false;
            if (stat == null || !StatToKey.TryGetValue(stat, out key))
                return false;
            additive = key == ModuleEffectKeys.MoManaReserve;
            return true;
        }

        public static bool TryApply(StatDef stat, Pawn pawn, ref float value)
        {
            if (pawn == null || !TryGetKey(stat, out string key, out bool additive))
                return false;
            float sum = SumKey(pawn, key);
            if (sum == 0f)
                return true;
            if (additive)
                value += sum;
            else
                value *= 1f + sum;
            return true;
        }

        /// <summary>穿戴防具与主手武器的指定词条效果合计。</summary>
        private static float SumKey(Pawn pawn, string key)
        {
            float sum = 0f;
            if (pawn.apparel != null)
            {
                foreach (Apparel ap in pawn.apparel.WornApparel)
                {
                    CompApparelEnhancement comp = ap.TryGetComp<CompApparelEnhancement>();
                    if (comp != null && EnhanceLadder.ApparelEquipEligible(ap.def))
                        sum += comp.GetEffectSum(key);
                }
            }
            ThingWithComps primary = pawn.equipment?.Primary;
            if (primary != null && EnhanceLadder.EquipEligible(primary.def))
            {
                CompWeaponEnhancement weaponComp = primary.TryGetComp<CompWeaponEnhancement>();
                if (weaponComp != null)
                    sum += weaponComp.GetEffectSum(key);
            }
            return sum;
        }
    }
}
