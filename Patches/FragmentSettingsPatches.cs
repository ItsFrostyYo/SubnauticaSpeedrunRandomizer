using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace ItsFrosti.SpeedrunRandomizer
{
    [HarmonyPatch(typeof(CSVEntitySpawner), "ResetSpawner")]
    internal static class FragmentDistributionPatch
    {
        private static void Postfix(LootDistributionData ___lootDistribution) { BlueprintRandomizer.ApplyDistribution(___lootDistribution); ExtraRandomizer.Apply(___lootDistribution); }
    }
    [HarmonyPatch(typeof(PDAScanner), "GetEntryData")]
    internal static class FragmentCountPatch
    {
        private static readonly Dictionary<PDAScanner.EntryData, int> originals = new Dictionary<PDAScanner.EntryData, int>();
        internal static void Restore()
        {
            foreach (var pair in originals) pair.Key.totalFragments = pair.Value;
            originals.Clear();
        }
        private static void Set(PDAScanner.EntryData data, int count)
        {
            if (!originals.ContainsKey(data)) originals.Add(data, data.totalFragments);
            data.totalFragments = count;
        }
        internal static void Apply()
        {
            RunData run = RunManager.Current;
            if (run == null || !run.Blueprints) return;
            var entries = AccessTools.Field(typeof(PDAScanner), "mapping").GetValue(null) as Dictionary<TechType, PDAScanner.EntryData>;
            if (entries == null) return;
            if (run.GenerationVersion >= 17)
                foreach (var pair in run.Fragments) {
                    PDAScanner.EntryData source, target;
                    if (!entries.TryGetValue(pair.Key, out source) || !entries.TryGetValue(pair.Value, out target)) continue;
                    int sourceCount, targetCount;
                    if (!originals.TryGetValue(source, out sourceCount)) sourceCount = source.totalFragments;
                    if (!originals.TryGetValue(target, out targetCount)) targetCount = target.totalFragments;
                    // A relocated blueprint should require no more scans than its native
                    // requirement or the fragment family the chosen habitat supported.
                    int count = Math.Min(GenerationOptions.MaxFragments, Math.Min(sourceCount, targetCount));
                    if (target.totalFragments != count) Set(target, count);
                }
            foreach (var pair in run.FragmentCounts)
            {
                PDAScanner.EntryData data;
                if (entries.TryGetValue(pair.Key, out data)) Set(data, pair.Value);
            }
        }
        private static void Postfix(TechType key, ref PDAScanner.EntryData __result)
        {
            RunData run = RunManager.Current; int count;
            if (__result == null || run == null || !run.Blueprints || !run.FragmentCounts.TryGetValue(key, out count)) return;
            Set(__result, count);
        }
    }
    [HarmonyPatch(typeof(PDAScanner), "Initialize")]
    internal static class InitializeFragmentCountsPatch
    {
        private static void Postfix() { FragmentCountPatch.Apply(); }
    }
    [HarmonyPatch(typeof(PDAScanner), "Scan")]
    internal static class DuplicateScanRewardPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var original = AccessTools.Method(typeof(CraftData), "AddToInventory", new[] { typeof(TechType), typeof(int), typeof(bool), typeof(bool) });
            var replacement = AccessTools.Method(typeof(DuplicateScanRewards), "Give");
            int matches = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(original)) { instruction.opcode = OpCodes.Call; instruction.operand = replacement; matches++; }
                yield return instruction;
            }
            if (matches != 1) throw new InvalidOperationException("Expected exactly one build-247 duplicate scan reward call, found " + matches);
        }
    }
    [HarmonyPatch(typeof(Player), "Start")]
    internal static class RecipeDiscoveryPatch
    {
        private static void Postfix(ref System.Collections.IEnumerator __result) { __result = DiscoverDuringStart(__result); }
        private static System.Collections.IEnumerator DiscoverDuringStart(System.Collections.IEnumerator original)
        {
            while (original.MoveNext()) { DiscoverStartingRecipes(); yield return original.Current; }
            DiscoverStartingRecipes();
        }
        internal static void DiscoverStartingRecipes()
        {
            RunData run = RunManager.Current;
            if (run == null || !run.Recipes || KnownTech.GetTech() == null) return;
            KnownTech.Add(TechType.EnameledGlass, false);
            if (run.GenerationVersion < 2) return;
            foreach (ItemInfo item in Catalog.Items) if (item.Category == "Eggs") KnownTech.Add(item.Type, false);
        }
    }
    [HarmonyPatch(typeof(KnownTech), "Deserialize")]
    internal static class RestoreRecipeDiscoveryPatch
    {
        private static void Postfix() { RecipeDiscoveryPatch.DiscoverStartingRecipes(); }
    }

    [HarmonyPatch(typeof(KnownTech), "Analyze", new[] { typeof(TechType), typeof(bool) })]
    internal static class StalkerToothRecipeUnlockPatch
    {
        private static void Postfix(TechType techType, bool verbose)
        {
            RunData run = RunManager.Current;
            if (techType != TechType.StalkerTooth || run == null || !run.Recipes) return;
            foreach (var recipe in run.RecipeMap)
                if (recipe.Value.Ingredients.Exists(ingredient => ingredient.techType == TechType.StalkerTooth))
                    KnownTech.Add(recipe.Key, verbose);
        }
    }
}
