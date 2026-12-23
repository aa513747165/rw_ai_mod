using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;
using HarmonyLib;
using IsekaiLeveling;
using RimWorld;
using Verse;

namespace MyModeTest
{
    /// <summary>
    /// Isekai 魔力核心（魔核）吸收改发 MMT 历练经验：
    /// 小 Isekai_SmallManaCore=50、中 Isekai_ManaCore=150、大 Isekai_BigManaCore=450、巨 Isekai_HugeManaCore=1350（50×3ⁿ，数值由 MMT_Patch_ManaCoreXp.xml 写入 xpAmount）。
    /// 原版 DoEffect 只调 IsekaiComponent.GainXP，而统一成长桥 Patch_Unified_IsekaiGainXp 已拦截全部玩家派系 GainXP（旧行为为只扣物品不给经验）。
    /// 此处用 Transpiler 仅替换 DoEffect 内那一处 GainXP 调用，消耗颗数、批量吸收、特效、菜单与外部 Mod postfix 全保留原版流程。
    /// 配套 MMT_Patch_ManaCoreXp.xml 把 10 小↔1 大、30 小↔1 巨配方改为 9 小、27 小，保证拆分/融合经验严格守恒不刷经验。
    /// </summary>
    public static class ManaCoreAbsorbPatch
    {
        public static void GrantAbsorbXp(IsekaiComponent comp, int xp, string source)
        {
            Pawn pawn = comp?.Pawn;
            if (pawn != null && pawn.Faction != null && pawn.Faction.IsPlayer)
            {
                CompPawnProgress mmt = CompPawnProgress.Get(pawn);
                if (mmt != null)
                {
                    mmt.AddXp(xp, showMote: true);
                    return;
                }
            }
            comp?.GainXP(xp, source);
        }

        [StaticConstructorOnStartup]
        private static class DescriptionSync
        {
            private static readonly (string defName, int fallbackXp)[] Cores =
            {
                ("Isekai_SmallManaCore", 50),
                ("Isekai_ManaCore", 150),
                ("Isekai_BigManaCore", 450),
                ("Isekai_HugeManaCore", 1350),
            };

            private static readonly (string recipeName, string oldCount, string newCount)[] ConvertRecipes =
            {
                ("Isekai_SplitBigManaCore", "10", "9"),
                ("Isekai_FuseBigManaCore", "10", "9"),
                ("Isekai_SplitHugeManaCore", "30", "27"),
                ("Isekai_FuseHugeManaCore", "30", "27"),
            };

            static DescriptionSync()
            {
                foreach ((string defName, int fallbackXp) in Cores)
                {
                    ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                    if (def == null || string.IsNullOrEmpty(def.description))
                        continue;
                    int xp = def.comps?.OfType<CompProperties_UseEffectManaCore>().FirstOrDefault()?.xpAmount ?? fallbackXp;
                    string replacement = $"吸收此核心可获得 {xp} 点历练经验。";
                    string updated = Regex.Replace(def.description, @"Absorbing this core grants [0-9,]+ XP\.", replacement);
                    if (Regex.IsMatch(updated, @"吸收此核心可获得[^。\n]*经验。"))
                        updated = Regex.Replace(updated, @"吸收此核心可获得[^。\n]*经验。", replacement);
                    else
                        updated = updated.TrimEnd() + "\n\n" + replacement;
                    if (updated != def.description)
                        def.description = updated;
                }

                foreach ((string recipeName, string oldCount, string newCount) in ConvertRecipes)
                {
                    RecipeDef recipe = DefDatabase<RecipeDef>.GetNamedSilentFail(recipeName);
                    if (recipe == null || string.IsNullOrEmpty(recipe.description))
                        continue;
                    string updated = recipe.description
                        .Replace(oldCount + " small mana cores", newCount + " small mana cores")
                        .Replace(oldCount + "个小型魔力核心", newCount + "个小型魔力核心");
                    if (updated != recipe.description)
                        recipe.description = updated;
                }
            }
        }
    }

    [HarmonyPatch(typeof(CompUseEffect_ManaCore), nameof(CompUseEffect_ManaCore.DoEffect))]
    public static class Patch_ManaCoreAbsorb_RouteXp
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo gainXp = AccessTools.GetDeclaredMethods(typeof(IsekaiComponent))
                .FirstOrDefault(m => m.Name == nameof(IsekaiComponent.GainXP) && m.GetParameters().Length == 2);
            MethodInfo replacement = AccessTools.Method(typeof(ManaCoreAbsorbPatch), nameof(ManaCoreAbsorbPatch.GrantAbsorbXp));
            bool found = false;
            var result = new List<CodeInstruction>();
            foreach (CodeInstruction ins in instructions)
            {
                if (gainXp != null && (ins.opcode == OpCodes.Callvirt || ins.opcode == OpCodes.Call) && ins.operand as MethodInfo == gainXp)
                {
                    result.Add(new CodeInstruction(OpCodes.Call, replacement));
                    found = true;
                }
                else
                {
                    result.Add(ins);
                }
            }
            if (!found)
                Log.Warning("[myModeTest] 魔核吸收补丁：CompUseEffect_ManaCore.DoEffect 未找到 IsekaiComponent.GainXP 调用，保持原方法不变。");
            return result;
        }
    }
}
