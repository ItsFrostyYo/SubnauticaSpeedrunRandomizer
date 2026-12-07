using System;
using System.Collections.Generic;
using UWE;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal static class NativeFragmentHabitats
    {
        // These 2018 distribution records spawn junk wrappers with no WorldEntityInfo tech tag.
        private static readonly Dictionary<string, TechType> wrappers = new Dictionary<string, TechType> {
            { "4b79418e-b3d7-4c14-923c-f3e47a6284e1", TechType.SeaglideFragment },
            { "8bdb65a9-1057-4e6d-bf40-94cf6dc5a129", TechType.StasisRifleFragment },
            { "ac997abf-659f-4fbe-a318-64606a161d7e", TechType.PropulsionCannonFragment }
        };
        private static Dictionary<TechType, List<string>> models;

        internal static TechType Family(string id, Dictionary<string, WorldEntityInfo> infos)
        {
            TechType type;
            WorldEntityInfo info;
            if (string.IsNullOrEmpty(id)) return TechType.None;
            if (wrappers.TryGetValue(id, out type)) return type;
            return infos.TryGetValue(id, out info) ? info.techType : TechType.None;
        }

        internal static bool IsStarter(int biome)
        {
            string family = ExtraRandomizer.Family(biome);
            return family == "safeshallows" || family == "kelp" || family == "grassyplateaus";
        }

        internal static bool KeepSite(TechType type, int biome)
        {
            // The shallow wreck tables contain stray Constructor and Stasis rows in this build.
            // Keep the requested three-family shallow roster. Both removed rows have other habitats.
            return ExtraRandomizer.Family(biome) != "safeshallows" ||
                (type != TechType.ConstructorFragment && type != TechType.StasisRifleFragment);
        }

        internal static void Prepare(LootDistributionData native)
        {
            var infos = WorldEntityDatabase.main.infos;
            foreach (var biome in native.dstDistribution) {
                int id = (int)biome.Key;
                if (ExtraRandomizer.Family(id) != "safeshallows") continue;
                biome.Value.prefabs.RemoveAll(prefab => !KeepSite(Family(prefab.classId, infos), id));
            }
        }

        private static Dictionary<TechType, List<string>> Models(Dictionary<string, WorldEntityInfo> infos)
        {
            var result = new Dictionary<TechType, List<string>>();
            foreach (var pair in infos) {
                TechType type = pair.Value.techType;
                // The September build uses ScannerRoomFragment for procedural scanner-room sites.
                if (type != TechType.ScannerRoomFragment && !Catalog.Items.Exists(item => item.Type == type && item.Category == "Fragments")) continue;
                List<string> list;
                if (!result.TryGetValue(type, out list)) { list = new List<string>(); result.Add(type, list); }
                list.Add(pair.Key);
            }
            foreach (var list in result.Values) list.Sort(StringComparer.Ordinal);
            return result;
        }

        internal static void Generate(RunData run, LootDistributionData native, Dictionary<string, WorldEntityInfo> infos)
        {
            var candidates = Models(infos);
            var habitats = new Dictionary<TechType, HashSet<int>>();
            var geometry = new Dictionary<TechType, HashSet<EntitySlot.Type>>();
            foreach (var biome in native.dstDistribution) foreach (var prefab in biome.Value.prefabs) {
                if (prefab.count <= 0 || prefab.probability <= 0 || !ExtraRandomizer.Natural((int)biome.Key)) continue;
                TechType type = Family(prefab.classId, infos);
                int id = (int)biome.Key;
                WorldEntityInfo info;
                if (!candidates.ContainsKey(type) || !KeepSite(type, id) || !infos.TryGetValue(prefab.classId, out info)) continue;
                HashSet<int> sites;
                if (!habitats.TryGetValue(type, out sites)) { sites = new HashSet<int>(); habitats.Add(type, sites); }
                sites.Add(id);
                HashSet<EntitySlot.Type> sizes;
                if (!geometry.TryGetValue(type, out sizes)) { sizes = new HashSet<EntitySlot.Type>(); geometry.Add(type, sizes); }
                sizes.Add(info.slotType);
            }
            var sources = new List<TechType>(habitats.Keys);
            sources.Sort();
            var random = new SeedRandom(SeedRandom.Domain(run.Seed, "native-fragment-habitats-v18"));
            var access = new Dictionary<TechType, int>();
            var seaglideWeights = new Dictionary<TechType, int>();
            Difficulty directDifficulty = run.Options.DirectDifficultyScale;
            foreach (TechType source in sources) {
                access.Add(source, OpenWaterDepth(habitats[source]));
                // A generic wreck site may be indoors. Seaglide needs a floor or
                // scattered site as well, even if it can also spawn inside a wreck.
                int exteriorDepth = OpenWaterDepth(habitats[source], exteriorOnly: true);
                seaglideWeights.Add(source, SeaglideWeight(directDifficulty, exteriorDepth,
                    habitats[source].Contains((int)BiomeType.GrassyPlateaus_Grass) ||
                    habitats[source].Contains((int)BiomeType.GrassyPlateaus_Sand) ||
                    habitats[source].Contains((int)BiomeType.GrassyPlateaus_TechSite_Scattered)));
            }
            var preferences = new Dictionary<TechType, List<TechType>>();
            foreach (TechType target in sources) {
                var allowed = sources.FindAll(source => {
                    if (target == TechType.SeaglideFragment) {
                        if ((source == TechType.StasisRifleFragment && directDifficulty != Difficulty.SuperHigh) ||
                            seaglideWeights[source] == 0) return false;
                        if (directDifficulty <= Difficulty.Medium && !AllStarter(habitats[source])) return false;
                    }
                    else if (target == TechType.StasisRifleFragment && source == TechType.SeaglideFragment) return false;
                    else if (source != target && (access[source] == int.MaxValue ||
                        (directDifficulty != Difficulty.SuperHigh && access[source] > access[target] + FragmentDepthAllowance(directDifficulty)))) return false;
                    if ((target == TechType.SeamothFragment || target == TechType.ConstructorFragment) && !HasStarter(habitats[source])) return false;
                    foreach (EntitySlot.Type size in geometry[source])
                        if (!candidates[target].Exists(id => infos[id].slotType == size)) return false;
                    return true;
                });
                if (target == TechType.SeaglideFragment) {
                    var order = new Dictionary<TechType, double>();
                    foreach (TechType source in allowed)
                        order.Add(source, -Math.Log(1.0 - random.Unit()) / seaglideWeights[source]);
                    allowed.Sort((a, b) => order[a].CompareTo(order[b]));
                } else random.Shuffle(allowed);
                if (directDifficulty >= Difficulty.Medium && allowed.Count > 1) {
                    // Prefer a full derangement so the original blueprint family does
                    // not remain in its native habitat when a compatible swap exists.
                    if (allowed.Remove(target)) allowed.Add(target);
                }
                preferences.Add(target, allowed);
            }
            // Insert Seaglide last so the matching can move other families to make room for
            // its highest-ranked feasible habitat. Later assignments cannot displace it.
            var assignmentOrder = new List<TechType>(sources);
            bool hasSeaglide = assignmentOrder.Remove(TechType.SeaglideFragment);
            random.Shuffle(assignmentOrder);
            assignmentOrder.Sort((a, b) => preferences[a].Count.CompareTo(preferences[b].Count));
            if (hasSeaglide) assignmentOrder.Add(TechType.SeaglideFragment);

            // First require every family to leave its native habitat at Medium and above.
            // If no complete compatible derangement exists, retry with identity choices
            // available, so every blueprint still has a valid habitat.
            if (directDifficulty >= Difficulty.Medium) {
                var swaps = new Dictionary<TechType, List<TechType>>();
                foreach (TechType target in sources)
                    swaps.Add(target, preferences[target].FindAll(source => source != target));
                bool complete = true;
                foreach (TechType target in assignmentOrder)
                    if (!Assign(target, swaps, run.Fragments, new HashSet<TechType>())) { complete = false; break; }
                if (!complete) run.Fragments.Clear();
            }
            if (run.Fragments.Count != sources.Count) {
                foreach (TechType target in assignmentOrder)
                    if (!Assign(target, preferences, run.Fragments, new HashSet<TechType>()))
                        throw new InvalidOperationException("No compatible native fragment habitat for " + target);
            }
        }

        private static int OpenWaterDepth(HashSet<int> habitats, bool exteriorOnly = false)
        {
            int depth = int.MaxValue;
            foreach (int biome in habitats) {
                string name = ((BiomeType)biome).ToString();
                if (biome >= 10000 || ExtraRandomizer.Family(biome) == "crashzone" ||
                    name.IndexOf("Barrier", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Cave", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Hidden", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Obsolete", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Unused", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (exteriorOnly && name.EndsWith("_TechSite", StringComparison.OrdinalIgnoreCase))) continue;
                depth = Math.Min(depth, WorldAccess.BiomeDepth(biome));
            }
            return depth;
        }

        private static int SeaglideWeight(Difficulty difficulty, int depth, bool grassyPlateaus)
        {
            if (depth == int.MaxValue) return 0;
            switch (difficulty) {
                case Difficulty.Low: return depth == 0 ? 12 : depth == 50 ? 4 : depth == 100 ? 1 : 0;
                case Difficulty.Medium: return depth == 0 ? 7 : depth == 50 ? 6 : depth == 100 ? 2 : 0;
                case Difficulty.High: return depth <= 50 ? 1 : depth == 100 && grassyPlateaus ? 8 : depth <= 150 ? 4 : 0;
                default: return depth <= 50 ? 1 : depth == 100 && grassyPlateaus ? 8 : 12;
            }
        }

        private static int FragmentDepthAllowance(Difficulty difficulty)
        {
            switch (difficulty) {
                case Difficulty.Medium: return 100;
                case Difficulty.High: return 250;
                default: return 0;
            }
        }

        private static bool Assign(TechType target, Dictionary<TechType, List<TechType>> preferences,
            Dictionary<TechType, TechType> assignment, HashSet<TechType> visited)
        {
            foreach (TechType source in preferences[target]) {
                if (!visited.Add(source)) continue;
                TechType displaced;
                if (assignment.TryGetValue(source, out displaced) && !Assign(displaced, preferences, assignment, visited)) continue;
                assignment[source] = target;
                return true;
            }
            return false;
        }

        private static bool HasStarter(HashSet<int> habitats)
        {
            foreach (int biome in habitats) if (IsStarter(biome)) return true;
            return false;
        }

        private static bool AllStarter(HashSet<int> habitats)
        {
            foreach (int biome in habitats) if (!IsStarter(biome)) return false;
            return habitats.Count > 0;
        }

        internal static void Clear() { models = null; }

        internal static TechType EffectiveFamily(RunData run, WorldEntityInfo source)
        {
            var infos = WorldEntityDatabase.main.infos;
            TechType type = Family(source.classId, infos), target;
            if (!run.Fragments.TryGetValue(type, out target)) return source.techType;
            if (models == null) models = Models(infos);
            foreach (string id in models[target]) if (infos[id].slotType == source.slotType) return target;
            return source.techType;
        }

        internal static string Replace(RunData run, string original, ulong key)
        {
            if (string.IsNullOrEmpty(original)) return original;
            var infos = WorldEntityDatabase.main.infos;
            TechType source = Family(original, infos);
            TechType target;
            if (!run.Fragments.TryGetValue(source, out target)) return original;
            if (source == target && !wrappers.ContainsKey(original)) return original;
            if (models == null) models = Models(infos);
            List<string> choices = models[target];
            if (run.GenerationVersion >= 9) {
                WorldEntityInfo sourceModel;
                if (!infos.TryGetValue(original, out sourceModel)) return original;
                choices = choices.FindAll(id => infos[id].slotType == sourceModel.slotType);
                if (choices.Count == 0) return original;
            }
            return choices[new SeedRandom(key).Next(choices.Count)];
        }
    }
}
