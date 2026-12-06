using System;
using System.Collections.Generic;
using UnityEngine;
using UWE;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal static class BlueprintRandomizer
    {
        private static readonly Dictionary<TechType, List<WorldEntityInfo>> fragmentPrefabs = new Dictionary<TechType, List<WorldEntityInfo>>();
        private static bool loaded;
        internal static void Clear() { fragmentPrefabs.Clear(); NativeFragmentHabitats.Clear(); loaded = false; }

        internal static void Generate(RunData run)
        {
            NativeFragmentHabitats.Generate(run, LootDistributionData.Load(LootDistributionData.dataPath), WorldEntityDatabase.main.infos);
            if (run.Options.DuplicateScanRewards) DuplicateScanRewards.Generate(run, Catalog.Items);
            var databoxes = new List<TechType>(Catalog.DataboxTypes);
            databoxes.Sort();
            new SeedRandom(SeedRandom.Domain(run.Seed, "native-databoxes-v9")).Shuffle(databoxes);
            for (int i = 0; i < databoxes.Count; i++)
                run.Databoxes.Add(databoxes[i], databoxes[(i + 1) % databoxes.Count]);
            if (run.Fragments.Count == 0 || run.Databoxes.Count == 0) throw new InvalidOperationException("No 2018 blueprint candidates found.");
            Plugin.Context.Logger.Info("Generated " + run.Fragments.Count + " fragment and " + run.Databoxes.Count + " databox mappings.");
        }
        internal static void Permute(Dictionary<TechType, TechType> map, List<TechType> types, SeedRandom random)
        {
            var sources = new List<TechType>(types); sources.Sort();
            var targets = new List<TechType>(sources); random.Shuffle(targets);
            for (int i = 0; i < sources.Count; i++) map.Add(sources[i], targets[i]);
        }
        internal static TechType MapDatabox(TechType original)
        {
            RunData run = RunManager.Current; TechType replacement;
            return run != null && run.Blueprints && run.Databoxes.TryGetValue(original, out replacement) ? replacement : original;
        }
        internal static TechType MapFragment(TechType original)
        {
            RunData run = RunManager.Current; TechType replacement;
            return run != null && run.Blueprints && run.Fragments.TryGetValue(original, out replacement) ? replacement : original;
        }

        internal static void ReplaceFiller(IEntitySlot slot, ref EntitySlot.Filler filler)
        {
            if (RunManager.Current.GenerationVersion >= 6) {
                filler.classId = NativeFragmentHabitats.Replace(RunManager.Current, filler.classId, SlotKeys.Get(slot));
                return;
            }
            if (RunManager.Current.GenerationVersion >= 2) return; // New saves use complete native distribution replacements below.
            if (string.IsNullOrEmpty(filler.classId)) return;
            WorldEntityInfo original;
            if (!WorldEntityDatabase.TryGetInfo(filler.classId, out original)) return;
            TechType target = MapFragment(original.techType);
            if (target == original.techType) return;
            LoadFragmentPrefabs();
            List<WorldEntityInfo> prefabs;
            if (!fragmentPrefabs.TryGetValue(target, out prefabs)) return;
            // Match the source slot geometry when possible; never insert a model in a disallowed slot.
            List<WorldEntityInfo> allowed = prefabs.FindAll(delegate(WorldEntityInfo info) { return slot.IsTypeAllowed(info.slotType); });
            if (allowed.Count == 0) return;
            var random = new SeedRandom(SeedRandom.Add(SlotKeys.Get(slot), "fragment-model"));
            filler.classId = allowed[random.Next(allowed.Count)].classId;
            // Preserve at least the native count. Scan requirements remain vanilla and are never rerolled.
        }
        internal static void ApplyDistribution(LootDistributionData distribution)
        {
            RunData run = RunManager.Current;
            if (run == null || !run.Blueprints || run.GenerationVersion < 2) return;
            if (run.GenerationVersion >= 6) {
                NativeFragmentHabitats.Prepare(distribution);
                return;
            }
            LoadFragmentPrefabs();
            foreach (LootDistributionData.DstData data in distribution.dstDistribution.Values)
                data.prefabs.RemoveAll(delegate(LootDistributionData.PrefabData prefab) {
                    WorldEntityInfo info;
                    return WorldEntityDatabase.TryGetInfo(prefab.classId, out info) && run.Fragments.ContainsKey(info.techType);
                });
            foreach (var entry in run.FragmentBiomes)
            {
                List<WorldEntityInfo> models;
                if (!fragmentPrefabs.TryGetValue(entry.Key, out models) || models.Count == 0) continue;
                foreach (int biome in entry.Value)
                {
                    LootDistributionData.DstData data;
                    if (!distribution.dstDistribution.TryGetValue((BiomeType)biome, out data))
                    {
                        data = new LootDistributionData.DstData { prefabs = new List<LootDistributionData.PrefabData>() };
                        distribution.dstDistribution.Add((BiomeType)biome, data);
                    }
                    var random = new SeedRandom(SeedRandom.Add(SeedRandom.Add(SeedRandom.Domain(run.Seed, "fragment-model-rates-v2"), (int)entry.Key), biome));
                    var weights = new List<double>(); double total = 0;
                    foreach (WorldEntityInfo model in models) { double weight = models.Count == 1 ? 1.0 : random.Unit(); weights.Add(weight); total += weight; }
                    for (int i = 0; i < models.Count; i++)
                    {
                        WorldEntityInfo model = models[i];
                        if (!distribution.srcDistribution.ContainsKey(model.classId))
                            distribution.srcDistribution.Add(model.classId, new LootDistributionData.SrcData { prefabPath = "", distribution = new List<LootDistributionData.BiomeData>() });
                        data.prefabs.Add(new LootDistributionData.PrefabData { classId = model.classId, count = 1,
                            probability = run.FragmentRates[entry.Key][biome] * (float)(weights[i] / total) });
                    }
                }
            }
            foreach (LootDistributionData.DstData data in distribution.dstDistribution.Values)
                data.prefabs.Sort(delegate(LootDistributionData.PrefabData a, LootDistributionData.PrefabData b) { return StringComparer.Ordinal.Compare(a.classId, b.classId); });
        }
        private static void LoadFragmentPrefabs()
        {
            if (loaded) return;
            foreach (var pair in WorldEntityDatabase.main.infos)
            {
                WorldEntityInfo info = pair.Value;
                if (!RunManager.Current.Fragments.ContainsKey(info.techType)) continue;
                List<WorldEntityInfo> list;
                if (!fragmentPrefabs.TryGetValue(info.techType, out list)) { list = new List<WorldEntityInfo>(); fragmentPrefabs.Add(info.techType, list); }
                list.Add(info);
            }
            foreach (var pair in fragmentPrefabs)
                pair.Value.Sort(delegate(WorldEntityInfo a, WorldEntityInfo b) { return StringComparer.Ordinal.Compare(a.classId, b.classId); });
            loaded = true;
        }
    }
}
