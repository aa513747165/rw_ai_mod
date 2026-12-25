using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>收藏物掉落来源（用于按来源权重抽池）。</summary>
    public enum CollectibleSource
    {
        NormalEnemy = 0,
        Elite = 1,
        Boss = 2,
        Dungeon = 3,
        Maze = 4,
        WorldBoss = 5,
        AncientArmory = 6
    }

    /// <summary>超凡收藏全局配置 Def（MMT_Collectibles_Config.xml，单条）。</summary>
    public class MMT_CollectibleConfigDef : Def
    {
        public int minDropTierIndex = 6;
        public float genePoolWeight = 1f;
        public float implantPoolWeight = 1f;
        public float normalEnemyCollectibleChance = 0.0015f;
        public float normalEnemyClueChance = 0.0005f;
        public float eliteCollectibleChance = 0.01f;
        public float eliteClueChance = 0.0025f;
        public List<float> bossDropChancesByRank = new List<float> { 0f, 0f, 0f, 0f, 0f, 0f, 0.2f, 0.35f, 0.5f };
        public float bossClueChance = 0.15f;
        public float worldBossCollectibleChance = 0.4f;
        public float worldBossClueChance = 0.4f;
        public float armoryCollectibleChance = 0.4f;
        public int minDungeonTier = 2;
        public float dungeonCollectibleChance = 0.2f;
        public float dungeonClueChance = 0.08f;
        public int mazeMinFloor = 10;
        public float mazeFloorBaseChance = 0.04f;
        public float mazeFloorStepPerTenFloors = 0.01f;
        public float mazeFloorMaxChance = 0.12f;
        public float mazeBossCollectibleChance = 0.35f;
        public float mazeBossClueChance = 0.2f;

        private static MMT_CollectibleConfigDef cached;

        public static MMT_CollectibleConfigDef Current
        {
            get
            {
                if (cached == null)
                    cached = DefDatabase<MMT_CollectibleConfigDef>.AllDefsListForReading.Count > 0
                        ? DefDatabase<MMT_CollectibleConfigDef>.AllDefsListForReading[0]
                        : new MMT_CollectibleConfigDef();
                return cached;
            }
        }
    }

    /// <summary>主动效果原语枚举（具体数值与组合全部在 XML 配置）。</summary>
    public enum ArchiteEffectKind
    {
        Combo = 0,
        RandomPool = 1,
        RefillNeeds = 2,
        CleanseMood = 3,
        GrantInspiration = 4,
        TeleportHome = 5,
        TeleportToTeammate = 6,
        SummonTeammate = 7,
        BlinkRandom = 8,
        HealPulse = 9,
        BuffAround = 10,
        RepairBuildings = 11,
        GrowCrops = 12,
        WeatherControl = 13,
        CrowdControl = 14,
        EmpPulse = 15,
        MagnetPull = 16,
        TransmuteNearby = 17,
        GrantProgressXp = 18,
        DropLoot = 19,
        StunSelf = 20,
        OrbitalStrike = 21,
        OpenStarVault = 22,
        UpgradeEquipment = 23,
        TeleportInjuredHome = 24
    }

    public class ArchiteItemCountEntry
    {
        public ThingDef thingDef;
        public int min = 1;
        public int max = 1;
        public float chance = 1f;
    }

    /// <summary>通用效果描述节点（支持 children 嵌套 Combo / RandomPool）。</summary>
    public class ArchiteEffectSpec
    {
        public ArchiteEffectKind kind = ArchiteEffectKind.Combo;
        /// <summary>作用半径：0=仅自己；N&gt;0=周围 N 格内己方人形；负数=-1 表示本图全体己方殖民者。</summary>
        public float radius = 0f;
        /// <summary>需求掩码：1=饱食，2=清醒，4=娱乐（可按位或）。</summary>
        public int mask = 1;
        public int intParam = 0;
        public int intParam2 = 0;
        public float floatParam = 1f;
        public float weight = 1f;
        public string stringParam;
        public ThingDef thingDef;
        public HediffDef hediffDef;
        public ThoughtDef thoughtDef;
        public WeatherDef weatherDef;
        public DamageDef damageDef;
        public List<GameConditionDef> gameConditions;
        public List<ArchiteItemCountEntry> itemEntries;
        public List<ArchiteEffectSpec> children;
    }

    /// <summary>一个主动按钮（多按钮共用同一充能池，cost 为该按钮消耗次数）。</summary>
    public class ArchiteActionEntry
    {
        public string label;
        public string desc;
        public string iconPath;
        public int cost = 1;
        public ArchiteEffectSpec effect;
    }

    /// <summary>三系通用物品扩展：掉落池权重、minRank、圣物寻宝参数、圣物充能与主动效果、免死参数。</summary>
    public class MMTCollectibleExtension : DefModExtension
    {
        /// <summary>分类：1=基因液，2=植入物物品，3=圣物，4=圣物线索。</summary>
        public int collectibleKind = 0;
        public int minRank = 6;
        public float enemyWeight = 1f;
        public float eliteWeight = 1f;
        public float bossWeight = 1f;
        public float dungeonWeight = 1f;
        public float mazeWeight = 1f;
        public float worldBossWeight = 1f;
        public float armoryWeight = 1f;
        public GeneDef geneDef;
        public int relicTier = 0;
        public float questWeight = 1f;
        public int stages = 1;
        public int guardTier = 3;
        public float guardThreatFactor = 1.4f;
        public int maxCharges = 0;
        public int rechargeTicks = 0;
        public ThingDef rechargeThing;
        public int rechargeItemCount = 1;
        public int rechargeAmount = 1;
        public bool destroyOnEmpty = false;
        public List<ArchiteActionEntry> actions;
        /// <summary>0=无；1=原地免死半恢复；2=免死并传回主基地；3=原地免死完全涅槃。</summary>
        public int cheatDeathKind = 0;

        public float WeightFor(CollectibleSource source)
        {
            switch (source)
            {
                case CollectibleSource.NormalEnemy: return enemyWeight;
                case CollectibleSource.Elite: return eliteWeight;
                case CollectibleSource.Boss: return bossWeight;
                case CollectibleSource.Dungeon: return dungeonWeight;
                case CollectibleSource.Maze: return mazeWeight;
                case CollectibleSource.WorldBoss: return worldBossWeight;
                case CollectibleSource.AncientArmory: return armoryWeight;
                default: return 1f;
            }
        }
    }

    /// <summary>基因与植入物共享的充能/被动扩展基类。</summary>
    public abstract class ArchiteChargeExtensionBase : DefModExtension
    {
        public int maxCharges = 0;
        public int rechargeTicks = 0;
        public int initialCharges = -1;
        public ThingDef rechargeThing;
        public int rechargeItemCount = 1;
        public int rechargeAmount = 1;
        public List<ArchiteActionEntry> actions;
        public int cheatDeathKind = 0;
        public float shieldMax = 0f;
        public float shieldRegenPerHalfMin = 15f;
        public bool clottingTick = false;
        public float passiveFeedPerHour = 0f;
        public bool bloodPumpTick = false;
        public float reflectFraction = 0f;
        public int auraBuffRadius = 0;
        public HediffDef auraBuffHediff;
        public int auraBuffDurationTicks = 600;
        public int blinkOnHitRadius = 0;
        public int blinkOnHitCooldownTicks = 1200;
        public float blinkOnHitChance = 0.25f;
    }

    public class ArchiteGeneExtension : ArchiteChargeExtensionBase
    {
    }

    public class ArchiteImplantExtension : ArchiteChargeExtensionBase
    {
    }

    /// <summary>统一充能池接口：Runner 只面向该接口扣次数与做材料充能，基因/植入物/圣物各自适配。</summary>
    public interface IArchiteChargePool
    {
        int Charges { get; }
        int MaxCharges { get; }
        bool CanAfford(int cost);
        bool TryConsume(int cost);
        string StatusSuffix { get; }
        bool HasMaterialRecharge { get; }
        bool CanRechargeMaterial { get; }
        bool TryRechargeMaterial();
        string MaterialRechargeLabel { get; }
        string MaterialRechargeDisabledReason { get; }
        void FlushPendingDestroy();
    }
}
