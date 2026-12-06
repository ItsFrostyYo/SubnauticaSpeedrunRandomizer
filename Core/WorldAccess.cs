using System;
using System.Collections.Generic;
using UWE;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal static class WorldAccess
    {
        private static readonly Dictionary<TechType, TechType[]> drops = new Dictionary<TechType, TechType[]> {
            { TechType.LimestoneChunk, new[] { TechType.Copper, TechType.Titanium } },
            { TechType.SandstoneChunk, new[] { TechType.Silver, TechType.Gold, TechType.Lead } },
            { TechType.ShaleChunk, new[] { TechType.Diamond, TechType.Gold, TechType.Lithium } },
            { TechType.ScrapMetal, new[] { TechType.Titanium } },
            { TechType.Stalker, new[] { TechType.StalkerTooth } },
            { TechType.Gasopod, new[] { TechType.GasPod } },
            { TechType.CrashHome, new[] { TechType.CrashPowder } }
        };

        internal static int BiomeDepth(int biome)
        {
            string family = ExtraRandomizer.Family(biome);
            switch (family) {
                case "safeshallows": return 0;
                case "kelp": return 50;
                case "grassyplateaus": case "sparsereef": return 100;
                case "mushroomforest": case "crashzone": return 150;
                case "mountains": case "dunes": case "cragfield": case "seatreaderpath":
                case "underwaterislands": case "mesas": return 200;
                case "bloodkelp": case "kooshzone": case "jellyshroomcaves": return 250;
                case "grandreef": return 300;
                case "deepgrandreef": return 450;
                case "canyon": case "skeletoncave": case "bonesfield":
                case "ghosttree": case "treecove": case "lostriverjunction":
                case "lostrivercorridor": return 600;
                case "inactivelavazone": return 950;
                case "activelavazone": return 1300;
                default: return 300;
            }
        }

        internal static void Generate(RunData run)
        {
            if (run.ExtraMappings.Count == 0) return;
            Generate(run, LootDistributionData.Load("Balance/EntityDistributions"), WorldEntityDatabase.main.infos);
        }

        internal static void Generate(RunData run, LootDistributionData native, Dictionary<string, WorldEntityInfo> infos)
        {
            var affected = new HashSet<TechType>(run.ExtraMappings.Keys);
            foreach (var pair in drops) if (affected.Contains(pair.Key)) affected.UnionWith(pair.Value);
            var depths = new Dictionary<TechType, int>();
            foreach (var biome in native.dstDistribution) {
                if (!ExtraRandomizer.Natural((int)biome.Key)) continue;
                int depth = BiomeDepth((int)biome.Key);
                foreach (var prefab in biome.Value.prefabs) {
                    WorldEntityInfo info;
                    if (prefab.count <= 0 || prefab.probability <= 0 || !infos.TryGetValue(prefab.classId, out info)) continue;
                    TechType type;
                    if (run.GenerationVersion >= 10 && run.ExtraMappings.ContainsKey(info.techType)) continue;
                    if (!run.ExtraMappings.TryGetValue(info.techType, out type)) type = info.techType;
                    RecordSource(depths, type, depth);
                }
            }
            if (run.GenerationVersion >= 10) foreach (ExtraSpawn site in run.ExtraSpawns) {
                WorldEntityInfo info;
                if (infos.TryGetValue(site.ClassId, out info))
                    RecordSource(depths, info.techType, BiomeDepth(site.Biome));
            }
            foreach (TechType type in affected) {
                int depth;
                if (depths.TryGetValue(type, out depth)) run.ResourceDepths[type] = depth;
            }
            foreach (var pair in ExtraRandomizer.EggPairsByCreature) {
                int depth;
                if (!run.ResourceDepths.TryGetValue(pair.Value, out depth)) continue;
                if (pair.Key == TechType.CrashHome) run.ResourceDepths[TechType.Crash] = depth;
                else if (Catalog.Items.Exists(item => item.Type == pair.Key && item.Category == "EggsHatched"))
                    run.ResourceDepths[pair.Key] = depth;
            }
        }

        private static void RecordSource(Dictionary<TechType, int> depths, TechType type, int depth)
        {
            Record(depths, type, depth);
            TechType[] yields;
            if (drops.TryGetValue(type, out yields))
                foreach (TechType yield in yields) Record(depths, yield, depth);
        }

        private static void Record(Dictionary<TechType, int> depths, TechType type, int depth)
        {
            int previous;
            if (!depths.TryGetValue(type, out previous) || depth < previous) depths[type] = depth;
        }

        internal static bool ComesFromOrdinaryShallowsOutcrop(RunData run, TechType material)
        {
            TechType outcrop;
            return run.ExtraMappings.TryGetValue(TechType.LimestoneChunk, out outcrop) &&
                Array.IndexOf(drops[outcrop], material) >= 0;
        }

        internal static bool IsMovedShallowMineral(RunData run, TechType type)
        {
            int depth;
            if (!run.ResourceDepths.TryGetValue(type, out depth) || depth > 50) return false;
            foreach (var pair in drops)
                if ((pair.Key == TechType.LimestoneChunk || pair.Key == TechType.SandstoneChunk || pair.Key == TechType.ShaleChunk)
                    && run.ExtraMappings.ContainsKey(pair.Key) && Array.IndexOf(pair.Value, type) >= 0) return true;
            return run.ExtraMappings.ContainsKey(type) && Catalog.Items.Exists(item => item.Type == type && item.Category == "RawMaterials");
        }
    }
}
