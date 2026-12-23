using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// 三级调谐/突破凭证共用规则（2026-12-23）：
    /// 初级 = MMT_ClassToken（原凭证改名），高级 = MMT_ClassTokenAdvanced，传奇 = MMT_ClassTokenLegendary。
    /// MO/武术额外槽第 1/2/3 次扩槽分别用初级/高级/传奇；
    /// 魔核与体术突破按当前阶（体术按当前上限）0~5 / 6~11 / 12~16 分别用初级/高级/传奇。
    /// </summary>
    public static class ManaTokenTiers
    {
        public const int Primary = 0;
        public const int Advanced = 1;
        public const int Legendary = 2;

        public const string PrimaryDefName = "MMT_ClassToken";
        public const string AdvancedDefName = "MMT_ClassTokenAdvanced";
        public const string LegendaryDefName = "MMT_ClassTokenLegendary";

        private static ThingDef primaryDef;
        private static ThingDef advancedDef;
        private static ThingDef legendaryDef;

        public static ThingDef DefForGrade(int grade)
        {
            switch (grade)
            {
                case Advanced:
                    if (advancedDef == null)
                        advancedDef = DefDatabase<ThingDef>.GetNamedSilentFail(AdvancedDefName);
                    return advancedDef;
                case Legendary:
                    if (legendaryDef == null)
                        legendaryDef = DefDatabase<ThingDef>.GetNamedSilentFail(LegendaryDefName);
                    return legendaryDef;
                default:
                    if (primaryDef == null)
                        primaryDef = DefDatabase<ThingDef>.GetNamedSilentFail(PrimaryDefName);
                    return primaryDef;
            }
        }

        public static string LabelForGrade(int grade)
        {
            switch (grade)
            {
                case Advanced: return "高级凭证";
                case Legendary: return "传奇凭证";
                default: return "初级凭证";
            }
        }

        public static int GradeOfDef(ThingDef def)
        {
            if (def == null)
                return -1;
            if (def.defName == AdvancedDefName)
                return Advanced;
            if (def.defName == LegendaryDefName)
                return Legendary;
            if (def.defName == PrimaryDefName)
                return Primary;
            return -1;
        }

        /// <summary>调谐档位：当前额外槽 0/1/2 对应第 1/2/3 次扩槽 → 初级/高级/传奇。</summary>
        public static int TuneGrade(int extraSlots)
        {
            return extraSlots <= 0 ? Primary : extraSlots == 1 ? Advanced : Legendary;
        }

        /// <summary>突破档位：当前阶 0~5 → 初级（升至 1~6 阶），6~11 → 高级（升至 7~12 阶），12~16 → 传奇（升至 13~17 阶）。</summary>
        public static int BreakthroughGrade(int currentStage)
        {
            return currentStage < 6 ? Primary : currentStage < 12 ? Advanced : Legendary;
        }

        /// <summary>本次调谐所需凭证档位（调用方按 MO 或武术各自的当前额外槽传入）。</summary>
        public static Thing FindTokenInInventory(Pawn pawn, int grade)
        {
            ThingDef def = DefForGrade(grade);
            if (pawn?.inventory == null || def == null)
                return null;
            foreach (Thing t in pawn.inventory.innerContainer)
            {
                if (t != null && t.def == def && t.stackCount > 0)
                    return t;
            }
            return null;
        }

        /// <summary>扣减背包中指定的凭证堆 1 个（先确认在背包且数量足够）。</summary>
        public static bool ConsumeOne(Pawn pawn, Thing token)
        {
            if (pawn?.inventory == null || token == null || token.stackCount <= 0)
                return false;
            if (!pawn.inventory.innerContainer.Contains(token))
                return false;
            token.SplitOff(1).Destroy();
            return true;
        }
    }
}
