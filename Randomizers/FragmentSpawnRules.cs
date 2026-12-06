using System;
using System.Collections.Generic;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal static class FragmentSpawnRules
    {
        internal static void Generate(RunData run, List<ItemInfo> items, List<FragmentBiome> biomes)
        {
            var usage = new Dictionary<int, int>();
            var fragments = items.FindAll(delegate(ItemInfo item) { return run.Fragments.ContainsKey(item.Type); });
            fragments.Sort(delegate(ItemInfo a, ItemInfo b) {
                if (a.Depth != b.Depth) return a.Depth.CompareTo(b.Depth);
                return ((int)a.Type).CompareTo((int)b.Type);
            });
            foreach (ItemInfo fragment in fragments)
            {
                var random = new SeedRandom(SeedRandom.Add(SeedRandom.Domain(run.Seed, "fragment-spawns-v2"), (int)fragment.Type));
                run.FragmentCounts.Add(fragment.Type, 2 + random.Next(GenerationOptions.MaxFragments - 1));
                int count = 3 + random.Next(GenerationOptions.MaxFragmentBiomes - 2);
                var selected = new List<int>(); var rates = new Dictionary<int, float>();
                for (int i = 0; i < count; i++)
                {
                    var choices = biomes.FindAll(delegate(FragmentBiome biome) {
                        int used; usage.TryGetValue(biome.Type, out used);
                        return biome.Depth <= Math.Max(100, fragment.Depth) && !selected.Contains(biome.Type) && used < 4;
                    });
                    // Same fallback as the reference: preserve depth and per-fragment limits if a biome is full.
                    if (choices.Count == 0) choices = biomes.FindAll(delegate(FragmentBiome biome) {
                        return biome.Depth <= Math.Max(100, fragment.Depth) && !selected.Contains(biome.Type);
                    });
                    if (choices.Count == 0) throw new InvalidOperationException("No eligible fragment biome for " + fragment.Type);
                    FragmentBiome chosen = choices[random.Next(choices.Count)];
                    selected.Add(chosen.Type);
                    int current; usage.TryGetValue(chosen.Type, out current); usage[chosen.Type] = current + 1;
                    // Reference CalcFragmentSpawnRate: (0.7 + random[0,1)) * original biome fragment rate.
                    rates.Add(chosen.Type, (float)((0.7 + random.Unit()) * chosen.Rate));
                }
                selected.Sort(); run.FragmentBiomes.Add(fragment.Type, selected); run.FragmentRates.Add(fragment.Type, rates);
            }
        }
    }
}
